#!/usr/bin/env node
// joint-hackernews: the helper behind the skill. `serve` is a daemon that stays attached to the joint session's browser
// (CDP, default http://127.0.0.1:9222), injects hn-inject.js into every news.ycombinator.com document (so the options
// survive navigation, including the user's own clicks), looks up what HN's CSP stops the page fetching (user karma),
// keeps the options and Claude's annotations, and reads the AI cost for the dock. The other commands talk to it over
// 127.0.0.1 with a token.
//
// READ-ONLY BY DESIGN: there is no command here that clicks, types, submits or votes, and `open` only goes to an
// allow-list of read-only HN pages. That is a recommendation and a good-faith guard, not a security boundary: the user
// owns the skill and the generic joint-browser skill is not touched.
//
// Usage: node hn.mjs <command>      (node hn.mjs help)
import { createRequire } from 'node:module';
import { spawn } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { autoPlan, describePlan } from './hn-auto.mjs';
import { BUILT_KINDS, DEFAULT_MODELS, DEFAULT_TIMEOUT_MS, articlePrompt, flattenThread, parseSummary, parseTldr, runWorker, threadPrompt } from './hn-worker.mjs';
const nowS = () => Math.floor(Date.now() / 1000);
const alg = async (q) => {                                       // HN's public Algolia search (read-only), for "worth joining"
  const r = await fetch(`https://hn.algolia.com/api/v1/${q}`, { signal: AbortSignal.timeout(10000) });
  if (!r.ok) throw new Error(`Algolia answered ${r.status}`);
  return (await r.json()).hits || [];
};

const HERE = path.dirname(fileURLToPath(import.meta.url));
const HOME = path.join(os.homedir(), '.joint-hackernews');
// the harness this skill lives under (.agents = codex, .pi = pi): the worker and the cost reader use it, so another harness's calls never mix in
const HARNESS = HERE.includes(`${path.sep}.agents${path.sep}`) ? 'codex' : HERE.includes(`${path.sep}.pi${path.sep}`) ? 'pi' : 'claude';
const AGENT = { claude: 'Claude', codex: 'Codex', pi: 'Pi' }[HARNESS];   // the name the dock shows in its labels
const CDP = process.env.JOINT_CDP || `http://127.0.0.1:${process.env.JOINT_CDP_PORT || 9222}`;
const PLAYWRIGHT_DIR = path.join(os.homedir(), '.joint-browser', 'node');
const F = { daemon: path.join(HOME, 'daemon.json'), options: path.join(HOME, 'options.json'), ann: path.join(HOME, 'annotations.json'),
  karma: path.join(HOME, 'karma.json'), costBase: path.join(HOME, 'cost-base.json'), bookmarks: path.join(HOME, 'bookmarks.json'), requests: path.join(HOME, 'requests.json'), log: path.join(HOME, 'daemon.log') };

const USAGE = `Usage: node hn.mjs <command>
  start                      start the daemon in the background (log: ${F.log}) and print its status
  serve                      the daemon in the foreground
  stop | status | restart    stop it (returns when it has exited) / what it is doing / stop then start (after editing hn.mjs or hn-inject.js)
  get [path]                 the options (or one part)      set <path> <json|text>     change an option (the page updates at once)
  reset                      options back to the defaults
  open [url]                 go to an allowed READ-ONLY HN page in the newest tab (default https://news.ycombinator.com/)
  read                       the current HN page as compact JSON (stories, or the thread's comments) for the agent to read
  annotate <file.json>       merge the agent's annotations: {stories:{id:group}, picks:{id:reason}, comments:{id:{label,reason}}, summaries:{itemId:{...}}}
  requests [--all|--claim|--fail <rid> [why]|--clear|--clear-done]
                             the persistent queue of what the user asked the agent for from the dock (classify, picks, summary, labels, article).
                             default: the queued ones; --claim marks them processing (two runs never take the same one) and returns them;
                             annotate marks them done; --fail marks one failed; --clear drops queued and processing; --clear-done drops the finished
  watch [--kinds a,b] [--interval s]
                             runs for ever; one line per queued request (the backlog first, then each new click). For a harness that wakes the agent
                             on a background process's output (Claude Code's Monitor tool). Reads requests.json only: no daemon call, no claim.
  wait [--kinds a,b] [--interval s] [--timeout s]
                             the same scan as a plain blocking command for any harness (codex, pi, Claude): returns when something is queued
                             (prints it, exit 0) or after --timeout seconds (default 540, exit 3). Then: requests --claim, work, annotate, wait again.
                             --kinds limits both (article,summary,labels,classify,picks); a request stuck in processing 10 minutes is printed again.
  auto [on|off|status] [--per-hour n]
                             handle the queue without being asked (opt-in: it spends tokens): article and summary requests go to a headless worker on the
                             cheap model, labels/classify/picks wake the harness (PLAN/PLAN_HN_AUTOHANDLE.md). status says what waits and what is not built yet.
  cost                       re-read the AI cost now
  persona [list|choose <id>]  who you are (reader, contributor, maker, researcher): chosen ONCE, then fixed; the dock shows only that persona's sections
  opps [--refresh]           the raw candidate threads behind "worth joining" (the dock scores them with your groups)
  budget frugal|balanced|thorough   how much of a page \`read\` gives the agent (fewer comments, shorter, shallower = fewer tokens); frugal also uses the free classifier only
  bookmarks [--md] [--group G] [--since YYYY-MM-DD] [--tag t]   the local bookmarks (JSON by group/date, or Markdown)
  article <story id>         the story's linked page as readable text (capped by the token-use level) + reading minutes, for the agent to summarise
  group list|add|remove <name> [--keywords a,b] [--domains x.com,y.org] [--color #rrggbb]   topic groups (add merges into an existing one)
There is no command that posts, comments, replies, votes, flags or submits, by design.`;

// ------------------------------------------------------------------ options
const DEFAULTS = {
  dock: 'right',
  visual: { theme: 'dark', width: 'wide', fontScale: 1, hideFooter: false },
  list: {
    karma: { on: true, threshold: 10000, topN: 0, watch: [] },
    classifier: 'keywords+claude', velocity: true, seen: true, newMarks: true,
    mute: { domains: [], users: [], words: [] },          // local only: hides rows in the page, never HN's own "hide"
    alerts: { words: [] },                                 // stories matching these get a bell and the strongest colour
    groups: [
      { name: 'AI', color: '#8b5cf6', keywords: ['ai', 'llm', 'llms', 'gpt', 'chatgpt', 'openai', 'anthropic', 'claude', 'gemini', 'deepseek', 'mistral', 'llama', 'neural', 'machine learning', 'transformer', 'diffusion', 'agent', 'agents', 'copilot', 'embedding', 'inference', 'rag', 'altman', 'sam altman', 'nvidia', 'model', 'models', 'reasoning', 'weights', 'open weight', 'minimax', 'qwen', 'grok', 'a.i.', 'prompt', 'prompts', 'harness'], domains: ['openai.com', 'anthropic.com', 'huggingface.co'] },
      { name: 'Startups', color: '#f59e0b', keywords: ['startup', 'startups', 'founder', 'founders', 'funding', 'raises', 'raised', 'series a', 'series b', 'seed round', 'y combinator', 'yc', 'ipo', 'acquires', 'acquired', 'acquisition', 'saas', 'bootstrapped', 'venture', 'vc', 'valuation', 'revenue', 'layoffs', 'unicorn', 'acquire', 'acquiring', 'buyouts', 'ceo', 'workforce', 'market value', 'hiring', 'investors'], domains: ['techcrunch.com', 'ycombinator.com', 'crunchbase.com'] },
      { name: 'Security', color: '#10b981', keywords: ['security', 'breach', 'breached', 'hacked', 'exploit', 'cve', 'malware', 'ransomware', 'phishing', 'encryption', 'privacy', 'vulnerability', 'vulnerabilities', 'zero-day', 'leak', 'leaked', 'surveillance', 'backdoor', 'cybersecurity', 'hack', 'hacker', 'hackers', 'hijack', 'hijacked', 'compromise', 'compromised', 'compromises', 'pwned', 'rce', 'jailbreaking', 'jailbreak', 'vulnerable', 'stolen', 'steals', 'fuzz', 'fuzzing', 'incident', 'certificate', 'tls', 'ssl', 'embargo', 'grapheneos', 'root shell'], domains: ['krebsonsecurity.com', 'bleepingcomputer.com', 'schneier.com'] },
      { name: 'Politics', color: '#ef4444', keywords: ['trump', 'biden', 'election', 'congress', 'senate', 'tariff', 'tariffs', 'government', 'court', 'ban', 'war', 'sanctions', 'ukraine', 'russia', 'china', 'israel', 'gaza', 'president', 'law', 'lawsuit', 'regulation', 'antitrust', 'gdpr', 'eu', 'tax', 'police', 'lawmakers', 'copyright', 'epstein', 'ofcom', 'democratic', 'charged', 'charges', 'arrested', 'penalty', 'spy', 'fed', 'universal basic income'], domains: ['nytimes.com', 'theguardian.com', 'bbc.com', 'bbc.co.uk', 'washingtonpost.com', 'politico.com', 'reuters.com'] },
      { name: 'Technical', color: '#3b82f6', keywords: ['rust', 'python', 'linux', 'kernel', 'database', 'postgres', 'postgresql', 'sqlite', 'compiler', 'programming', 'javascript', 'typescript', 'golang', 'c++', 'git', 'open source', 'protocol', 'browser', 'css', 'wasm', 'gpu', 'cpu', 'api', 'sql', 'algorithm', 'kubernetes', 'docker', 'gcc', 'jit', 'openbsd', 'freebsd', 'emacs', 'vim', 'ruby', 'php', 'webgl', 'webassembly', 'asm', 'os', 'duckdb', 'tidb', 'jepsen', 'latency', 'software', 'coding', 'code', 'github', 'android', 'dns', 'unicode', 'gui', 'microcontroller', 'microcontrollers', 'memory'], domains: ['github.com', 'gitlab.com', 'lwn.net'] },
      { name: 'Science', color: '#06b6d4', keywords: ['physics', 'biology', 'nasa', 'space', 'astronomy', 'climate', 'quantum', 'study', 'cancer', 'chemistry', 'mathematics', 'math', 'brain', 'universe', 'dna', 'battery', 'fusion', 'telescope', 'species', 'genome', 'medicine', 'vaccine', 'physicists', 'antimatter', 'radiation', 'geology', 'solar', 'energy', 'electrification', 'tides', 'medical', 'diagnosis'], domains: ['nature.com', 'science.org', 'quantamagazine.org', 'nasa.gov', 'arxiv.org'] },
    ],
  },
  discussion: { indentGuides: true, highlightOp: true, collapseDepth: 0, authorCard: true, repeats: true, labels: 1 },
  claude: { budget: 'balanced', maxComments: 150, commentChars: 350, maxDepth: 3, cheapModel: false },
  auto: { on: false, perHour: 20, models: { ...DEFAULT_MODELS } },              // handle the request queue without being asked: off until the user turns it on (it spends tokens)
  bookmarks: { path: '' },
  opportunities: { maxComments: 10, maxAgeHours: 6, includeAsk: true },   // "worth joining": early threads with few comments
  persona: 'reader',
  personaChosen: false,                         // true once the user has picked who they are; then it cannot change
  modules: ['triage', 'look', 'bookmarks'],
  identity: { user: '' },                       // the logged-in HN name, read from the page header (read-only)
};
// How much of a page `read` hands to Claude (tokens cost money): the user picks a level at the start.
const BUDGETS = {
  frugal: { maxComments: 60, commentChars: 200, maxDepth: 2 },
  balanced: { maxComments: 150, commentChars: 350, maxDepth: 3 },
  thorough: { maxComments: 400, commentChars: 700, maxDepth: 0 },
};
const clone = (x) => JSON.parse(JSON.stringify(x));
const isObj = (x) => x && typeof x === 'object' && !Array.isArray(x);
function merge(base, over) {
  if (!isObj(base) || !isObj(over)) return over === undefined ? base : over;
  const out = { ...base };
  for (const k of Object.keys(over)) out[k] = k in base ? merge(base[k], over[k]) : over[k];
  return out;
}
function setPath(obj, p, value) {
  const keys = p.split('.');
  let d = DEFAULTS, o = obj;
  for (let i = 0; i < keys.length; i++) {
    if (!isObj(d) || !(keys[i] in d)) throw new Error(`unknown option "${p}" (see: node hn.mjs get)`);
    if (i === keys.length - 1) {
      if (typeof d[keys[i]] !== typeof value && !(Array.isArray(d[keys[i]]) && Array.isArray(value))) throw new Error(`option "${p}" takes a ${Array.isArray(d[keys[i]]) ? 'list' : typeof d[keys[i]]}`);
      o[keys[i]] = value;
    } else { d = d[keys[i]]; o = o[keys[i]]; }
  }
}
const readJson = (f, d) => { try { return JSON.parse(fs.readFileSync(f, 'utf8')); } catch { return d; } };
const writeJson = (f, v) => { fs.mkdirSync(HOME, { recursive: true }); fs.writeFileSync(f, JSON.stringify(v, null, 2)); };

// ------------------------------------------------------------------ the read-only door
const OPEN_PATHS = new Set(['/', '/news', '/newest', '/front', '/ask', '/show', '/jobs', '/from', '/active', '/best', '/shownew', '/noobstories', '/classic', '/item', '/user', '/submitted', '/threads']);
const OPEN_QUERY = new Set(['id', 'p', 'next', 'site', 'day', 'n']);
function checkOpen(raw) {
  let u;
  try { u = new URL(raw); } catch { return 'not a URL'; }
  if (u.protocol !== 'https:' || u.hostname !== 'news.ycombinator.com') return 'only https://news.ycombinator.com pages';
  if (!OPEN_PATHS.has(u.pathname)) return `${u.pathname} is not a read-only page (this skill never posts, replies, votes, flags, submits or logs in)`;
  for (const k of u.searchParams.keys()) if (!OPEN_QUERY.has(k)) return `query "${k}" is not allowed`;
  return null;
}

// ------------------------------------------------------------------ daemon
function loadPlaywright() {
  for (const base of [process.cwd(), PLAYWRIGHT_DIR]) {
    const require = createRequire(path.join(base, 'joint-hackernews.cjs'));
    for (const name of ['playwright', 'playwright-core']) { try { return require(require.resolve(name)); } catch { /* next */ } }
  }
  throw new Error('no Playwright: run  node <skills>/joint-browser/browser.mjs setup');
}

function findCostReader() {
  if (process.env.HN_COST_READER) return process.env.HN_COST_READER;
  if (process.env.JOINT_COST_READER) return process.env.JOINT_COST_READER;   // the launcher's: the script, or a tool binary that carries the reader
  for (let dir of [process.cwd(), HERE]) {
    for (let i = 0; i < 8; i++, dir = path.dirname(dir)) {
      for (const rel of ['csharp/ArshuCost/ArshuCostAST.cs', 'ArshuCost/ArshuCostAST.cs', 'ArshuCostAST.cs']) {
        const f = path.join(dir, rel); if (fs.existsSync(f)) return f;
      }
    }
  }
  return null;
}

// `dotnet run` of the reader script rebuilds the exe it caches for that file, which Windows refuses while a copy of it runs (the
// launcher's cost watcher is one), and the page then shows the cost as unavailable. So the skill runs a reader of its own: the script
// is copied into a folder of its own and built there once per source (a changed script builds again), and that exe is what runs.
// The script includes the Core files it needs (#:include ../ArshuCore/X.cs, recursively): they are copied with it, in the same relative places.
function costSources(script) {
  const files = new Map();
  const walk = (f) => {
    if (files.has(f)) return;
    const text = fs.readFileSync(f, 'utf8');
    files.set(f, text);
    for (const m of text.matchAll(/^#:include\s+(\S+)/gm)) walk(path.resolve(path.dirname(f), m[1]));
  };
  walk(path.resolve(script));
  return files;
}

async function builtCostReader(script) {
  const sources = costSources(script);
  const root = [...sources.keys()].map((f) => path.dirname(f)).reduce((a, b) => { while (path.relative(a, b).startsWith('..')) a = path.dirname(a); return a; });
  const hash = crypto.createHash('sha256').update([...sources].sort(([a], [b]) => (a < b ? -1 : 1)).map(([f, text]) => path.relative(root, f) + '\n' + text).join('\n')).digest('hex').slice(0, 12);
  const dir = path.join(os.tmpdir(), 'joint-cost-reader', `hn-${hash}`);
  const exe = path.join(dir, 'bin', path.basename(script, '.cs') + (process.platform === 'win32' ? '.exe' : ''));
  if (fs.existsSync(exe)) return exe;
  fs.mkdirSync(dir, { recursive: true });
  for (const [f, text] of sources) { const to = path.join(dir, 'src', path.relative(root, f)); fs.mkdirSync(path.dirname(to), { recursive: true }); fs.writeFileSync(to, text); }
  const copy = path.join(dir, 'src', path.relative(root, path.resolve(script)));
  await new Promise((resolve, reject) => {
    const p = spawn('dotnet', ['build', copy, '-c', 'Release', '-o', path.join(dir, 'bin')], { windowsHide: true });
    let out = '';
    p.stdout.on('data', (d) => (out += d)); p.stderr.on('data', (d) => (out += d));
    p.on('error', (e) => reject(new Error('cannot start dotnet: ' + e.message)));
    p.on('close', (code) => (code === 0 && fs.existsSync(exe) ? resolve() : reject(new Error(('building the cost reader failed: ' + (out.split('\n').find((l) => l.includes(': error ')) || out.trim().split('\n')[0] || `dotnet exited ${code}`)).slice(0, 300)))));
  });
  return exe;
}

async function serve() {
  fs.mkdirSync(HOME, { recursive: true });
  const pw = loadPlaywright();
  const browser = await pw.chromium.connectOverCDP(CDP).catch((e) => { throw new Error(`no joint session browser on ${CDP} (${e.message.split('\n')[0]})`); });
  const ctx = browser.contexts()[0];
  if (!ctx) throw new Error('the browser has no default context');

  let options = merge(clone(DEFAULTS), readJson(F.options, {}));
  let annotations = merge({ stories: {}, comments: {}, summaries: {}, articles: {}, picks: {} }, readJson(F.ann, {}));
  // the queue is persistent (requests.json): each entry has a rid and a status (queued | processing | done | failed), and
  // a finished one stays for the summaries page until the user clears it. Old files (no status) count as queued.
  let requests = readJson(F.requests, []).map((r, i) => ({ rid: r.rid || 'r' + Date.now().toString(36) + i, status: 'queued', ...r }));
  const saveQueue = () => {
    if (requests.length > 200) requests = requests.filter((r) => r.status === 'queued' || r.status === 'processing').concat(requests.filter((r) => r.status === 'done' || r.status === 'failed').slice(-100));
    writeJson(F.requests, requests);
    setImmediate(() => autoRun().catch((e) => console.error('[hn] auto: ' + e.message)));   // the queue is owned here, so a change is seen without watching the file
  };
  const waiting = () => requests.filter((r) => r.status === 'queued');
  // automatic handling (PLAN/PLAN_HN_AUTOHANDLE.md). The watcher is here; the worker (article, summary) and the trigger (labels, classify, picks) are
  // built in later steps: until then their entry is null and every status says so, so a request is never reported as handled when nothing handles it.
  const AUTO_DISPATCH = { worker: null, trigger: null };   // worker is set below the handlers (it annotates through them)
  const workerStarts = [];
  let workerBusy = false;                                   // one call at a time: the rest waits queued and is taken on the next tick
  const autoView = () => {
    const plan = autoPlan(requests, Date.now(), options.auto, workerStarts);
    return { on: plan.on, perHour: options.auto.perHour, capLeft: plan.capLeft, line: describePlan(plan, AUTO_DISPATCH), built: { worker: !!AUTO_DISPATCH.worker, trigger: !!AUTO_DISPATCH.trigger } };
  };
  let autoLine = '';
  const autoRun = async () => {
    const plan = autoPlan(requests, Date.now(), options.auto, workerStarts);
    if (AUTO_DISPATCH.worker) for (const r of plan.worker) { if (workerBusy) break; if (AUTO_DISPATCH.worker.kinds.includes(r.kind)) AUTO_DISPATCH.worker(r); }
    if (AUTO_DISPATCH.trigger && plan.trigger.length) await AUTO_DISPATCH.trigger(plan.trigger);
    const line = describePlan(plan, AUTO_DISPATCH);
    if (line !== autoLine) { autoLine = line; await push(); }
  };
  const itemOf = (u) => { const m = /[?&]id=(\d+)/.exec(String(u || '')); return m ? m[1] : ''; };
  const finish = (pred, status, why) => {
    const at = new Date().toISOString(); let n = 0;
    for (const r of requests) if ((r.status === 'queued' || r.status === 'processing') && pred(r)) { r.status = status; r.doneAt = at; if (why) r.error = why; n++; }
    return n;
  };
  let cost = null;
  const karmaCache = readJson(F.karma, {});

  // bookmarks: a local JSON file, group -> date saved -> entries. The daemon owns the file; the page asks through the bridge.
  // They are NOT Hacker News "favorites" (those write to the user's HN account, which this skill never does).
  const bmPath = () => (options.bookmarks.path ? path.resolve(options.bookmarks.path) : F.bookmarks);
  let bookmarks = readJson(bmPath(), {});
  const saveBm = () => { const f = bmPath(), t = f + '.tmp'; fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(t, JSON.stringify(bookmarks, null, 2)); fs.renameSync(t, f); };
  const today = () => { const d = new Date(), p = (n) => String(n).padStart(2, '0'); return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`; };
  const GROUP_OK = /^[\w &+/-]{1,24}$/;
  const bmFind = (type, id) => {
    for (const g of Object.keys(bookmarks)) for (const d of Object.keys(bookmarks[g])) {
      const i = bookmarks[g][d].findIndex((e) => e.type === type && e.id === id);
      if (i >= 0) return { g, d, i };
    }
    return null;
  };
  const bmDrop = (at) => {
    bookmarks[at.g][at.d].splice(at.i, 1);
    if (!bookmarks[at.g][at.d].length) delete bookmarks[at.g][at.d];
    if (!Object.keys(bookmarks[at.g]).length) delete bookmarks[at.g];
  };
  const bmCmd = (m) => {
    const str = (x, n) => (typeof x === 'string' ? x.slice(0, n) : '');
    const type = m.kind === 'comment' ? 'comment' : 'story', id = String(m.id || '');
    if (!/^\d+$/.test(id)) return { ok: false, error: 'bad id' };
    const at = bmFind(type, id);
    if (m.action === 'add') {
      if (at) return { ok: true };
      const e = m.entry || {}, url = str(e.url, 500);
      const group = GROUP_OK.test(e.group || '') ? e.group : 'Others';
      const entry = { id, type, title: str(e.title, 200), url: /^https?:\/\//.test(url) ? url : `https://news.ycombinator.com/item?id=${id}`,
        domain: str(e.domain, 100), user: str(e.user, 20), points: Number(e.points) || 0, comments: Number(e.comments) || 0,
        postedAt: str(e.postedAt, 30), savedAt: new Date().toISOString(), note: '', tags: [] };
      ((bookmarks[group] ||= {})[today()] ||= []).push(entry);
    } else if (!at) return { ok: false, error: 'not bookmarked' };
    else if (m.action === 'remove') bmDrop(at);
    else if (m.action === 'note') bookmarks[at.g][at.d][at.i].note = str(m.note, 300);
    else if (m.action === 'tags') bookmarks[at.g][at.d][at.i].tags = String(m.tags || '').split(',').map((x) => x.trim().toLowerCase().replace(/^#/, '')).filter((x) => /^[\w-]{1,20}$/.test(x)).slice(0, 8);
    else if (m.action === 'move') {
      if (!GROUP_OK.test(m.group || '')) return { ok: false, error: 'bad group' };
      const entry = bookmarks[at.g][at.d][at.i];
      bmDrop(at);
      ((bookmarks[m.group] ||= {})[at.d] ||= []).push(entry);
    } else return { ok: false, error: 'unknown action' };
    saveBm(); push();
    return { ok: true };
  };
  const bmFilter = (m) => {
    const out = {};
    for (const g of Object.keys(bookmarks)) {
      if (m.group && g.toLowerCase() !== String(m.group).toLowerCase()) continue;
      for (const d of Object.keys(bookmarks[g])) {
        if (m.since && d < m.since) continue;
        const items = bookmarks[g][d].filter((x) => !m.tag || (x.tags || []).includes(String(m.tag).toLowerCase()));
        if (items.length) (out[g] ||= {})[d] = items;
      }
    }
    return out;
  };
  const bmMarkdown = (only, since, tag) => {
    const out = ['# Hacker News bookmarks', ''];
    for (const g of Object.keys(bookmarks)) {
      if (only && g.toLowerCase() !== String(only).toLowerCase()) continue;
      const days = Object.keys(bookmarks[g]).filter((d) => !since || d >= since).sort().reverse();
      if (!days.length) continue;
      out.push(`## ${g}`, '');
      for (const d of days) {
        const items = bookmarks[g][d].filter((x) => !tag || (x.tags || []).includes(String(tag).toLowerCase()));
        if (!items.length) continue;
        out.push(`### ${d}`, '');
        for (const e of items) out.push(`- [${e.title.replace(/[[\]]/g, '')}](${e.url})${e.domain ? ' (' + e.domain + ')' : ''} · ${e.user} · ${e.points} pts · [discussion](https://news.ycombinator.com/item?id=${e.id})${e.note ? ' — ' + e.note : ''}${(e.tags || []).length ? ' ' + e.tags.map((t) => '#' + t).join(' ') : ''}`);
        out.push('');
      }
    }
    return out.join('\n');
  };
  // an article for Claude to summarise, on request: the daemon fetches the story's link (HN's CSP stops the page), keeps
  // the readable text only, and caps it by the token-use level. Only a story's own link, never a private address.
  const ARTICLE_CHARS = { frugal: 3000, balanced: 6000, thorough: 12000 };
  const PRIVATE_HOST = /^(localhost|.*\.local|.*\.internal|127\.|10\.|192\.168\.|169\.254\.|172\.(1[6-9]|2\d|3[01])\.|0\.|\[?::1\]?$)/i;
  const htmlToText = (html) => {
    let h = html.replace(/<(script|style|noscript|svg|nav|header|footer|aside|form)\b[\s\S]*?<\/\1>/gi, ' ').replace(/<!--[\s\S]*?-->/g, ' ');
    const main = h.match(/<(article|main)\b[\s\S]*<\/\1>/i);
    if (main && main[0].length > 800) h = main[0];
    return h.replace(/<\/(p|div|h\d|li|tr|blockquote)>|<br\s*\/?>/gi, '\n').replace(/<[^>]+>/g, ' ')
      .replace(/&nbsp;/g, ' ').replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&#39;|&rsquo;|&lsquo;/g, "'")
      .replace(/[ \t\r\f\v]+/g, ' ').replace(/ ?\n ?/g, '\n').replace(/\n{3,}/g, '\n\n').trim();
  };
  const fetchArticle = async (id) => {
    if (!/^\d+$/.test(String(id))) return { ok: false, error: 'article <story id>' };
    const item = await (await fetch(`https://hacker-news.firebaseio.com/v0/item/${id}.json`, { signal: AbortSignal.timeout(8000) })).json();
    if (!item) return { ok: false, error: 'no such item' };
    const cap = ARTICLE_CHARS[options.claude.budget] || 6000;
    let text, host = '';
    if (item.url) {
      const u = new URL(item.url);
      host = u.hostname;
      if (!/^https?:$/.test(u.protocol) || PRIVATE_HOST.test(u.hostname)) return { ok: false, error: 'only public http(s) links are fetched' };
      const res = await fetch(u, { signal: AbortSignal.timeout(12000), redirect: 'follow', headers: { 'user-agent': 'joint-hackernews (a person reading; read-only)', accept: 'text/html,text/plain' } });
      const type = res.headers.get('content-type') || '';
      if (!res.ok) return { ok: false, error: `the site answered ${res.status}` };
      if (!/text\/(html|plain)/i.test(type)) return { ok: false, error: `not a web page (${type || 'unknown type'}): a PDF or video cannot be summarised here` };
      const raw = (await res.text()).slice(0, 1500000);
      text = /html/i.test(type) ? htmlToText(raw) : raw;
    } else text = htmlToText(String(item.text || ''));
    const words = (text.match(/\S+/g) || []).length;
    return { ok: true, id: String(id), title: item.title || '', url: item.url || '', host, words, minutes: Math.max(1, Math.round(words / 230)), truncated: text.length > cap, includedChars: Math.min(text.length, cap), text: text.slice(0, cap) };
  };
  const applyBudget = (name) => {
    const b = BUDGETS[name];
    if (!b) return { ok: false, error: 'budget: frugal | balanced | thorough' };
    setBudget(name);
    writeJson(F.options, options); push();
    return { ok: true, claude: options.claude, classifier: options.list.classifier };
  };
  const token = crypto.randomBytes(16).toString('hex');
  const stateFor = () => ({ agent: AGENT, options, annotations, cost, requests: waiting().length, auto: autoView(), queuedArticles: requests.filter((r) => r.kind === 'article' && (r.status === 'queued' || r.status === 'processing')).map((r) => r.id), queue: requests.slice(-60), bookmarks, catalog: catalogView() });
  const hnPages = () => ctx.pages().filter((p) => { try { return new URL(p.url()).hostname === 'news.ycombinator.com'; } catch { return false; } });
  const push = async () => { const st = stateFor(); await Promise.all(hnPages().map((p) => p.evaluate((s) => window.__hnApply && window.__hnApply(s), st).catch(() => {}))); };

  // karma: HN's CSP stops the page fetching, so the daemon does it (Firebase API), 6 h cache
  const fetchKarma = async (users) => {
    const out = {}, todo = [];
    for (const u of users) {
      if (!/^[A-Za-z0-9_-]{2,15}$/.test(u)) { out[u] = null; continue; }
      const c = karmaCache[u];
      if (c && Date.now() - c.at < 6 * 36e5) out[u] = c.v; else todo.push(u);
    }
    let next = 0;
    await Promise.all(Array.from({ length: Math.min(8, todo.length) }, async () => {
      while (next < todo.length) {
        const u = todo[next++];
        try {
          const r = await fetch(`https://hacker-news.firebaseio.com/v0/user/${u}.json`, { signal: AbortSignal.timeout(8000) });
          const j = r.ok ? await r.json() : null;
          out[u] = j ? { karma: j.karma, created: j.created } : null;
          karmaCache[u] = { at: Date.now(), v: out[u] };
        } catch (e) { out[u] = null; console.log(`[hn] karma lookup for ${u} failed: ${e.message}`); }   // shown as "unknown" in the page; the cause is in the log
      }
    }));
    if (todo.length) writeJson(F.karma, karmaCache);
    return out;
  };

  // cost: the repository's cost reader (ArshuCostAST.cs); an error is shown as the error, never as a number
  // the baseline lives as long as this browser instance, so restarting the daemon (fine-tuning) does not reset "$0.00"
  const browserKey = await fetch(new URL('/json/version', CDP)).then((r) => r.json()).then((j) => j.webSocketDebuggerUrl).catch(() => 'unknown');
  const savedBase = readJson(F.costBase, null);
  let costBase = savedBase && savedBase.key === browserKey ? savedBase.base : null, costBusy = false;
  const readCost = () => new Promise((resolve) => {
    if (costBusy) return resolve();
    costBusy = true;
    const reader = findCostReader();
    const done = (c) => { costBusy = false; cost = c; push().finally(resolve); };
    if (!reader) return done({ error: 'ArshuCostAST.cs not found (set HN_COST_READER)' });
    // this skill's own harness (the folder it lives in), so another harness's old sessions cannot break the number
    const readerArgs = ['--folder', process.cwd(), '--harness', HARNESS, '--json', '--no-snapshot'];
    const script = /\.cs$/i.test(reader);   // the script is built once into a folder of its own (builtCostReader); a tool binary carries the reader behind --cost
    (script ? builtCostReader(reader) : Promise.resolve(reader)).then((exe) => {
    // the standalone ArshuCostAST binary takes the arguments directly; only a tool binary carries the reader behind --cost
    // (the launcher script runJointLauncher.cs is a .cs too, but carries the reader behind --cost like its binary)
    const standalone = /^ArshuCostAST(\.exe|\.cs)?$/i.test(path.basename(reader));
    const p = spawn(exe, standalone ? readerArgs : ['--cost', ...readerArgs], { windowsHide: true });
    let out = '', err = '';
    const timer = setTimeout(() => p.kill(), 120000);
    p.stdout.on('data', (d) => (out += d)); p.stderr.on('data', (d) => (err += d));
    p.on('error', (e) => { clearTimeout(timer); done({ error: 'cannot start dotnet: ' + e.message }); });
    p.on('close', (code) => {
      clearTimeout(timer);
      try {
        const j = JSON.parse(out);
        const usd = j.total.costUsd;
        if (costBase === null) { costBase = usd; writeJson(F.costBase, { key: browserKey, base: usd }); }
        const def = (j.rows || []).find((r) => String(r.costSource || '').includes('+default:'));
        const unpriced = (j.rows || []).some((r) => r.unpriced);
        done({ usd, base: costBase, session: j.session ? j.session.costUsd : 0, group: j.group.name, groupUsd: j.group.costUsd, defaulted: def ? String(def.costSource).split('+default:')[1] : unpriced ? 'a model with no price (its cost is not counted)' : null });
      } catch {
        done({ error: ((out + err).trim().split('\n')[0] || `cost reader exited ${code}`).slice(0, 300) });
      }
    });
    }, (e) => done({ error: e.message }));
  });

  // ---- persona: chosen ONCE (options.personaChosen) and then fixed. A persona is a list of modules (data in modules.json) and a
  // token level; the dock shows only the sections of those modules. To pick again, `reset` wipes the options on purpose.
  const catalog = () => readJson(path.join(HERE, 'modules.json'), { modules: {}, personas: {} });
  const catalogView = () => {
    const c = catalog();
    return { modules: Object.fromEntries(Object.entries(c.modules).map(([k, m]) => [k, { title: m.title, about: m.about, status: m.status }])),
      personas: Object.fromEntries(Object.entries(c.personas).map(([k, p]) => [k, { title: p.title, about: p.about }])) };
  };
  const setBudget = (name) => {
    options.claude = { ...options.claude, budget: name, ...BUDGETS[name] };
    if (options.modules.includes('triage')) options.list.classifier = name === 'frugal' ? 'keywords' : 'keywords+claude';   // frugal: the free classifier only
  };
  const choosePersona = (name) => {
    const c = catalog(), id = String(name || '').trim(), p = c.personas[id];
    if (options.personaChosen) return { ok: false, error: `the persona is already chosen (${options.persona}) and cannot be changed` };
    if (!p) return { ok: false, error: `no persona "${id}"; there are: ${Object.keys(c.personas).join(', ')}` };
    const known = (p.modules || []).filter((m) => c.modules[m]?.status === 'ready');
    for (const [mid, m] of Object.entries(c.modules)) {
      if (m.status !== 'ready') continue;
      for (const [k, v] of Object.entries(known.includes(mid) ? m.set || {} : m.off || {})) setPath(options, k, v);
    }
    options.modules = known;
    options.persona = id;
    options.personaChosen = true;
    setBudget(BUDGETS[p.budget] ? p.budget : options.claude.budget);
    writeJson(F.options, options); push();
    return { ok: true, persona: id, modules: options.modules, budget: options.claude.budget };
  };


  // ---- opportunities ("worth joining"): candidate threads for the dock, read-only from HN's public search, cached 5 minutes.
  // The page classifies them with the user's own groups and scores them (early, few comments, Ask HN): free, no Claude tokens.
  let oppCache = { at: 0, items: [] };
  const fetchOpps = async (force) => {
    if (!force && oppCache.items.length && Date.now() - oppCache.at < 5 * 60000) return oppCache;
    const now = nowS(), seen = new Map();
    const queries = [`search_by_date?tags=ask_hn&numericFilters=created_at_i>${now - 12 * 3600}&hitsPerPage=50`,
      `search_by_date?tags=story&numericFilters=created_at_i>${now - 6 * 3600},points>=3&hitsPerPage=50`, 'search?tags=front_page&hitsPerPage=40'];
    for (const q of queries) {
      for (const h of await alg(q)) {
        if (!h.objectID || !h.title || seen.has(h.objectID)) continue;
        let domain = ''; try { domain = new URL(h.url).hostname.replace(/^www\./, ''); } catch { /* an Ask HN has no link */ }
        const tags = h._tags || [];
        seen.set(h.objectID, { id: String(h.objectID), title: String(h.title).slice(0, 160), domain, author: String(h.author || ''), points: h.points || 0, comments: h.num_comments || 0, at: h.created_at_i || now, ask: tags.includes('ask_hn'), show: tags.includes('show_hn') });
      }
    }
    oppCache = { at: Date.now(), items: [...seen.values()] };
    return oppCache;
  };

  // groups are dynamic: the user (dock) or Claude (after the user agreed) adds one while browsing
  const PALETTE = ['#8b5cf6', '#f59e0b', '#10b981', '#ef4444', '#06b6d4', '#3b82f6', '#ec4899', '#84cc16', '#f97316', '#14b8a6'];
  const words = (x) => (Array.isArray(x) ? x : String(x || '').split(',')).map((w) => String(w).trim().toLowerCase()).filter(Boolean).slice(0, 60);
  const groupCmd = (m) => {
    const groups = options.list.groups;
    if (m.action === 'list') return { ok: true, groups };
    const name = String(m.name || '').trim();
    if (!/^[\w &+/-]{1,24}$/.test(name) || name.toLowerCase() === 'others') return { ok: false, error: 'a group name is 1-24 letters, digits, spaces or & + / - (and is not "Others")' };
    const at = groups.findIndex((g) => g.name.toLowerCase() === name.toLowerCase());
    if (m.action === 'remove') { if (at < 0) return { ok: false, error: 'no such group' }; groups.splice(at, 1); }
    else if (m.action === 'add') {
      const kw = words(m.keywords), dom = words(m.domains);
      if (at >= 0) { groups[at].keywords = [...new Set([...groups[at].keywords, ...kw])]; groups[at].domains = [...new Set([...groups[at].domains, ...dom])]; }
      else groups.push({ name, color: /^#[0-9a-f]{6}$/i.test(m.color || '') ? m.color : PALETTE.find((c) => !groups.some((g) => g.color === c)) || '#a3a3a3', keywords: kw, domains: dom });
    } else return { ok: false, error: 'group add|remove|list' };
    writeJson(F.options, options); push();
    return { ok: true, groups: options.list.groups.map((g) => g.name) };
  };

  // the page asks for things through this binding
  await ctx.exposeBinding('__hnBridge', async (source, m) => {
    if (m.type === 'hello') return stateFor();
    if (m.type === 'karma') return fetchKarma(Array.isArray(m.users) ? m.users.slice(0, 60) : []);
    if (m.type === 'choose') { const r = choosePersona(m.name); if (!r.ok) throw new Error(r.error); return options; }
    if (m.type === 'opps') { const c = await fetchOpps(!!m.force); return { at: c.at, items: c.items }; }
    if (m.type === 'setOption') { if (m.path === 'identity.user' && !/^[A-Za-z0-9_-]{2,15}$/.test(String(m.value))) throw new Error('bad name'); setPath(options, String(m.path), m.value); writeJson(F.options, options); push(); return options; }
    if (m.type === 'bookmark') { const r = bmCmd(m); if (!r.ok) throw new Error(r.error); return bookmarks; }
    if (m.type === 'bookmarkMd') return bmMarkdown(null, null);
    if (m.type === 'budget') { const r = applyBudget(String(m.name)); if (!r.ok) throw new Error(r.error); return options; }
    if (m.type === 'addGroup') { const r = groupCmd({ action: 'add', name: m.name, keywords: m.keywords }); if (!r.ok) throw new Error(r.error); return options; }
    if (m.type === 'mute') {
      const k = { domain: 'domains', user: 'users', word: 'words' }[m.kind], v = String(m.value || '').trim().toLowerCase();
      if (!k || !/^[\w.@+ \/-]{1,60}$/.test(v)) throw new Error('bad mute');   // a domain may carry a path (github.com/user), as HN shows it
      const a = options.list.mute[k], i = a.indexOf(v);
      if (m.on === false) { if (i >= 0) a.splice(i, 1); } else if (i < 0) a.push(v);
      writeJson(F.options, options); push();
      return options;
    }
    if (m.type === 'request') {
      if (!['classify', 'summary', 'labels', 'article', 'picks'].includes(m.kind)) throw new Error('unknown request');
      if (m.kind === 'article' && !/^\d+$/.test(String(m.id))) throw new Error('bad story id');
      const url = String(m.url || ''), id = m.kind === 'article' ? String(m.id) : undefined, item = m.kind === 'summary' || m.kind === 'labels' ? itemOf(url) : '';
      const same = requests.find((r) => (r.status === 'queued' || r.status === 'processing') && r.kind === m.kind && (r.id || '') === (id || '') && (m.kind === 'article' || itemOf(r.url) === item));
      if (!same) {
        requests.push({ rid: 'r' + Date.now().toString(36) + crypto.randomBytes(2).toString('hex'), status: 'queued', kind: m.kind, id, url, title: String(m.title || '').slice(0, 160), at: new Date().toISOString() });
        saveQueue();
      }
      push();
      return { pending: waiting().length };
    }
    if (m.type === 'queue') {               // the summaries page: remove one entry, put a failed one back, or clear the finished ones
      if (m.action === 'remove') requests = requests.filter((r) => r.rid !== String(m.rid));
      else if (m.action === 'clearDone') requests = requests.filter((r) => r.status === 'queued' || r.status === 'processing');
      else if (m.action === 'requeue') { for (const r of requests) if (r.rid === String(m.rid) && (r.status === 'failed' || r.status === 'processing')) { r.status = 'queued'; delete r.error; delete r.doneAt; } }
      else throw new Error('unknown queue action');
      saveQueue(); push();
      return { queue: requests.slice(-60), annotations };
    }
    throw new Error('unknown bridge message');
  });
  await ctx.addInitScript({ content: fs.readFileSync(path.join(HERE, 'hn-inject.js'), 'utf8') });
  // the bookmarks page: one URL on the HN origin (so the bridge and the dock's link work) answered here from hn-bookmarks.html, never sent to HN
  await ctx.route((u) => u.hostname === 'news.ycombinator.com' && u.pathname === '/joint-summaries',
    (route) => route.fulfill({ status: 200, contentType: 'text/html; charset=utf-8', body: fs.readFileSync(path.join(HERE, 'hn-summaries.html'), 'utf8') }));
  await ctx.route((u) => u.hostname === 'news.ycombinator.com' && u.pathname === '/joint-bookmarks',
    (route) => route.fulfill({ status: 200, contentType: 'text/html; charset=utf-8', body: fs.readFileSync(path.join(HERE, 'hn-bookmarks.html'), 'utf8') }));
  await Promise.all(hnPages().map((p) => p.reload().catch(() => {})));   // existing HN tabs get the script

  const newestHn = () => { const l = hnPages(); return l[l.length - 1]; };
  const handlers = {
    status: async () => ({ ok: true, pid: process.pid, cdp: CDP, pages: hnPages().map((p) => p.url()), pendingRequests: waiting().length, cost, optionsFile: F.options }),
    get: async (m) => ({ ok: true, value: m.path ? m.path.split('.').reduce((a, k) => (a == null ? a : a[k]), options) : options }),
    set: async (m) => { setPath(options, m.path, m.value); writeJson(F.options, options); await push(); return { ok: true, path: m.path, value: m.value }; },
    reset: async () => { options = clone(DEFAULTS); writeJson(F.options, options); await push(); return { ok: true }; },
    open: async (m) => {
      const url = m.url || 'https://news.ycombinator.com/';
      const why = checkOpen(url);
      if (why) return { ok: false, refused: why };
      // A Hacker News tab is reused; otherwise a new tab, so the session's first page (desk.html) keeps its tab.
      const page = newestHn() || await ctx.newPage();
      await page.goto(url, { waitUntil: 'domcontentloaded' });
      await page.bringToFront();
      return { ok: true, url: page.url(), title: await page.title() };
    },
    read: async () => {
      const page = newestHn();
      if (!page) return { ok: false, error: 'no Hacker News tab is open: node hn.mjs open' };
      const data = await page.evaluate((lim) => (window.__hnRead ? window.__hnRead(lim) : null), options.claude);
      return data ? { ok: true, ...data } : { ok: false, error: 'the page script is not loaded here (reload the tab)' };
    },
    annotate: async (m) => {
      const a = m.data, str = (x, n) => (typeof x === 'string' ? x.slice(0, n) : '');
      const LABELS = new Set(['attack', 'snark', 'lowvalue', 'repeat', 'good']);
      let n = 0;
      for (const [id, g] of Object.entries(a.stories || {})) if (/^\d+$/.test(id) && typeof g === 'string') { annotations.stories[id] = str(g, 40); n++; }
      for (const [id, c] of Object.entries(a.comments || {})) if (/^\d+$/.test(id) && c && LABELS.has(c.label)) { annotations.comments[id] = { label: c.label, reason: str(c.reason, 160) }; n++; }
      if (a.picks && isObj(a.picks)) {                    // Claude's picks REPLACE the previous ones: a pick is for this moment's front page
        const next = {};
        for (const [id, r] of Object.entries(a.picks).slice(0, 12)) if (/^\d+$/.test(id)) { next[id] = { reason: str(typeof r === 'string' ? r : r && r.reason, 140), ts: new Date().toISOString().slice(0, 16).replace('T', ' ') }; n++; }
        annotations.picks = next;
      }
      for (const [id, s] of Object.entries(a.articles || {})) if (/^\d+$/.test(id) && s) { annotations.articles[id] = { tldr: str(s.tldr, 500), minutes: Math.min(999, Number(s.minutes) || 0) }; n++; }
      for (const [id, s] of Object.entries(a.summaries || {})) {
        if (!/^\d+$/.test(id) || !s) continue;
        annotations.summaries[id] = {
          overview: str(s.overview, 600), disagreement: str(s.disagreement, 600), covered: Number(s.covered) || 0, total: Number(s.total) || 0, ts: new Date().toISOString().slice(0, 16).replace('T', ' '),
          positions: (Array.isArray(s.positions) ? s.positions : []).slice(0, 8).map((p) => ({ title: str(p.title, 80), text: str(p.text, 400), ids: (Array.isArray(p.ids) ? p.ids : []).filter((i) => /^\d+$/.test(String(i))).slice(0, 6).map(String) })),
          best: (Array.isArray(s.best) ? s.best : []).filter((i) => /^\d+$/.test(String(i))).slice(0, 5).map(String),
        };
        n++;
      }
      writeJson(F.ann, annotations);
      // what was answered is done (it stays in the queue for the summaries page); an unanswered one stays queued
      const had = (o) => (o ? Object.keys(o) : []);
      let done = 0;
      done += finish((r) => r.kind === 'article' && had(a.articles).includes(r.id), 'done');
      done += finish((r) => (r.kind === 'summary' && had(a.summaries).includes(itemOf(r.url))) || (r.kind === 'labels' && had(a.comments).length > 0), 'done');
      done += finish((r) => (r.kind === 'classify' && had(a.stories).length > 0) || (r.kind === 'picks' && !!a.picks), 'done');
      saveQueue();
      await push();
      return { ok: true, merged: n, doneRequests: done };
    },
    auto: async (m) => {
      if (!['on', 'off', 'status'].includes(m.action)) return { ok: false, error: 'auto on|off|status [--per-hour n]' };
      if (m.perHour !== undefined) {
        const n = Number(m.perHour);
        if (!Number.isInteger(n) || n < 0 || n > 1000) return { ok: false, error: '--per-hour is a whole number from 0 to 1000' };
        options.auto.perHour = n;
      }
      if (m.action !== 'status') options.auto.on = m.action === 'on';
      if (m.action !== 'status' || m.perHour !== undefined) writeJson(F.options, options);
      await autoRun();
      await push();
      return { ok: true, ...autoView() };
    },
    requests: async (m) => {
      if (m.fail) { const n = finish((r) => r.rid === String(m.fail), 'failed', String(m.why || 'failed').slice(0, 200)); saveQueue(); await push(); return { ok: n > 0, failed: n }; }
      if (m.clear) { requests = requests.filter((r) => r.status === 'done' || r.status === 'failed'); saveQueue(); await push(); return { ok: true, requests: [] }; }
      if (m.clearDone) { requests = requests.filter((r) => r.status === 'queued' || r.status === 'processing'); saveQueue(); await push(); return { ok: true, requests: waiting() }; }
      const out = m.all ? requests : waiting();
      if (m.claim) { const at = new Date().toISOString(); for (const r of out) { r.status = 'processing'; r.claimedAt = at; } saveQueue(); await push(); }
      return { ok: true, requests: out };
    },
    group: async (m) => groupCmd(m),
    budget: async (m) => applyBudget(m.name),
    persona: async (m) => {
      if (m.action === 'choose') return choosePersona(m.name);
      const c = catalog();
      return { ok: true, current: options.persona, chosen: !!options.personaChosen, modules: options.modules, personas: Object.fromEntries(Object.entries(c.personas).map(([k, v]) => [k, `${v.title}: ${v.about}`])) };
    },
    opps: async (m) => { try { const c = await fetchOpps(!!m.force); return { ok: true, count: c.items.length, items: c.items }; } catch (e) { return { ok: false, error: `could not read HN's search: ${e.message}` }; } },
    bookmarks: async (m) => (m.md ? { ok: true, markdown: bmMarkdown(m.group, m.since, m.tag) } : { ok: true, bookmarks: m.group || m.since || m.tag ? bmFilter(m) : bookmarks }),
    article: async (m) => { try { return await fetchArticle(m.id); } catch (e) { return { ok: false, error: `could not fetch it: ${e.message}` }; } },
    cost: async () => { await readCost(); return { ok: true, cost }; },
    stop: async () => { setTimeout(shutdown, 100); return { ok: true }; },
  };

  // The worker (PLAN_HN_AUTOHANDLE.md step 2): the daemon fetches the page text, one tool-less call of this skill's harness turns it into JSON, the daemon
  // validates it and annotates. A failure marks the request failed with the cause; it never marks it done.
  AUTO_DISPATCH.worker = (r) => {
    workerBusy = true; workerStarts.push(Date.now());
    r.status = 'processing'; r.claimedAt = new Date().toISOString(); saveQueue();
    (async () => {
      try {
        const call = (prompt) => runWorker({ harness: HARNESS, model: options.auto.models[HARNESS] || '', prompt, cwd: process.cwd(), timeoutMs: DEFAULT_TIMEOUT_MS });
        let data;
        if (r.kind === 'summary') {
          const id = itemOf(r.url);
          if (!id) throw new Error('summary: the request has no discussion id');
          const reply = await fetch(`https://hn.algolia.com/api/v1/items/${id}`, { signal: AbortSignal.timeout(15000) });
          if (!reply.ok) throw new Error(`summary: Algolia answered ${reply.status}`);
          const thread = flattenThread(await reply.json(), options.claude);
          if (thread.included === 0) throw new Error('summary: the thread has no comments to summarise');
          const s = parseSummary(await call(threadPrompt(thread)), new Set(thread.comments.map((c) => c.id)));
          data = { summaries: { [thread.id]: { ...s, covered: thread.included, total: thread.total } } };
        } else {
          const art = await fetchArticle(r.id);
          if (!art.ok) throw new Error('article: ' + art.error);
          data = { articles: { [art.id]: { tldr: parseTldr(await call(articlePrompt(art))), minutes: art.minutes } } };
        }
        const res = await handlers.annotate({ data });
        if (!res.doneRequests) throw new Error('the annotation was kept but the request did not close');
      } catch (e) {
        finish((x) => x.rid === r.rid, 'failed', 'worker: ' + String(e.message).slice(0, 190));
        saveQueue(); await push();
        console.error(`[hn] worker failed for ${r.rid}: ${e.message}`);
      } finally { workerBusy = false; }
    })();
  };
  AUTO_DISPATCH.worker.kinds = BUILT_KINDS;

  const server = http.createServer((req, res) => {
    let body = '';
    req.on('data', (d) => { body += d; if (body.length > 2e6) req.destroy(); });
    req.on('end', async () => {
      const send = (code, v) => { res.writeHead(code, { 'content-type': 'application/json' }); res.end(JSON.stringify(v)); };
      if (req.headers['x-hn-token'] !== token) return send(403, { ok: false, error: 'bad token' });
      try {
        const m = JSON.parse(body || '{}');
        if (!handlers[m.cmd]) return send(400, { ok: false, error: 'unknown command' });
        send(200, await handlers[m.cmd](m));
      } catch (e) { send(500, { ok: false, error: e.message }); }
    });
  });
  await new Promise((r) => server.listen(0, '127.0.0.1', r));          // localhost only, never *
  writeJson(F.daemon, { port: server.address().port, pid: process.pid, token });
  console.log(`[hn] serving on 127.0.0.1:${server.address().port}, browser ${CDP}, options ${F.options}`);

  function shutdown() { try { fs.unlinkSync(F.daemon); } catch { /* gone */ } process.exit(0); }
  browser.on('disconnected', () => { console.log('[hn] browser closed'); shutdown(); });
  process.on('SIGINT', shutdown); process.on('SIGTERM', shutdown);
  readCost(); setInterval(readCost, 60000);
  setInterval(() => autoRun().catch((e) => console.error('[hn] auto: ' + e.message)), 5000);   // a stuck claim and the hourly cap expire with the clock, not with a write
  await push();
}

// ------------------------------------------------------------------ client
function daemonInfo() {
  const d = readJson(F.daemon, null);
  if (!d) return null;
  try { process.kill(d.pid, 0); return d; } catch { return null; }
}
function call(m) {
  const d = daemonInfo();
  if (!d) return Promise.resolve({ ok: false, error: 'the daemon is not running: node hn.mjs start' });
  return new Promise((resolve) => {
    const req = http.request({ host: '127.0.0.1', port: d.port, method: 'POST', headers: { 'x-hn-token': d.token, 'content-type': 'application/json' } }, (res) => {
      let b = ''; res.on('data', (x) => (b += x)); res.on('end', () => { try { resolve(JSON.parse(b)); } catch { resolve({ ok: false, error: b }); } });
    });
    req.on('error', (e) => resolve({ ok: false, error: e.message }));
    req.end(JSON.stringify(m));
  });
}
const parseValue = (s) => { try { return JSON.parse(s); } catch { return s; } };
const print = (r) => { console.log(JSON.stringify(r, null, 2)); process.exitCode = r.ok === false ? 1 : 0; };

async function start() {
  if (daemonInfo()) return print(await call({ cmd: 'status' }));
  fs.mkdirSync(HOME, { recursive: true });
  const log = fs.openSync(F.log, 'w');
  spawn(process.execPath, [fileURLToPath(import.meta.url), 'serve'], { detached: true, stdio: ['ignore', log, log], windowsHide: true, cwd: process.cwd() }).unref();
  for (let i = 0; i < 60; i++) {
    await new Promise((r) => setTimeout(r, 500));
    if (daemonInfo()) return print(await call({ cmd: 'status' }));
  }
  print({ ok: false, error: 'the daemon did not start', log: fs.readFileSync(F.log, 'utf8').slice(-800) });
}

// stop returns only once the daemon process is gone, so a `start` right after it can never meet the dying one
async function stop() {
  const d = daemonInfo(), r = await call({ cmd: 'stop' });
  if (r.ok === false || !d) return r;
  for (let i = 0; i < 50; i++) { try { process.kill(d.pid, 0); } catch { return r; } await new Promise((x) => setTimeout(x, 100)); }
  return { ok: false, error: `the daemon (pid ${d.pid}) did not exit within 5 s` };
}

const [cmd, ...rest] = process.argv.slice(2);
try {
  if (cmd === 'serve') await serve();
  else if (cmd === 'start') await start();
  else if (cmd === 'stop') print(await stop());
  else if (cmd === 'restart') { const r = await stop(); if (r.ok === false && !/not running/.test(r.error)) print(r); else await start(); }
  else if (cmd === 'status') print(await call({ cmd: 'status' }));
  else if (cmd === 'get') print(await call({ cmd: 'get', path: rest[0] }));
  else if (cmd === 'set') { if (rest.length < 2) throw new Error('set <path> <value>'); print(await call({ cmd: 'set', path: rest[0], value: parseValue(rest.slice(1).join(' ')) })); }
  else if (cmd === 'reset') {
    const r = await call({ cmd: 'reset' });
    if (r.ok === false && /daemon is not running/.test(r.error)) { fs.rmSync(F.options, { force: true }); print({ ok: true, note: 'no daemon: the options file is removed, the next start uses the defaults and asks who you are' }); }
    else print(r);
  }
  else if (cmd === 'open') print(await call({ cmd: 'open', url: rest[0] }));
  else if (cmd === 'read') { const r = await call({ cmd: 'read' }); console.log(JSON.stringify(r)); process.exitCode = r.ok === false ? 1 : 0; }   // compact: Claude pays for every token
  else if (cmd === 'annotate') { if (!rest[0]) throw new Error('annotate <file.json>'); print(await call({ cmd: 'annotate', data: JSON.parse(fs.readFileSync(rest[0], 'utf8')) })); }
  else if (cmd === 'watch' || cmd === 'wait') {
    // Phase 2, two shapes of the same scan of requests.json (no daemon call, no claim, nothing written):
    //  watch: runs for ever, one stdout line per queued request. For a harness that turns a background process's output into a wake-up (Claude Code's Monitor tool).
    //  wait:  blocks until a request is queued, prints it/them, exits 0; exits 3 after --timeout seconds with none. For any harness that can run a shell command (codex, pi, Claude).
    const val = (f, d) => { const i = rest.indexOf(f); return i >= 0 && rest[i + 1] ? rest[i + 1] : d; };
    const kinds = new Set(String(val('--kinds', 'article,summary,labels,classify,picks')).split(',').map((k) => k.trim()).filter(Boolean));
    const every = Math.max(2, Number(val('--interval', 5)) || 5) * 1000;
    const until = cmd === 'wait' ? Date.now() + Math.max(5, Number(val('--timeout', 540)) || 540) * 1000 : Infinity;
    const told = new Set();
    for (;;) {
      let found = 0;
      const q = readJson(F.requests, []);
      for (const r of Array.isArray(q) ? q : []) {
        const stuck = r.status === 'processing' && r.claimedAt && Date.now() - Date.parse(r.claimedAt) > 600000;
        const key = r.rid + (stuck ? ':stuck' : '');
        if ((r.status === 'queued' || stuck) && kinds.has(r.kind) && !told.has(key)) {
          told.add(key); found++;
          console.log(`hn-request ${r.rid} ${r.kind}${stuck ? ' (stuck in processing)' : ''} ${r.id || r.url || ''} ${String(r.title || '').replace(/\s+/g, ' ').slice(0, 80)}`.trim());
        }
      }
      if (cmd === 'wait' && found) break;
      if (Date.now() >= until) { console.log('hn-wait: no request within the timeout'); process.exitCode = 3; break; }
      await new Promise((res) => setTimeout(res, every));
    }
  }
  else if (cmd === 'requests') { const fi = rest.indexOf('--fail'); print(await call({ cmd: 'requests', all: rest.includes('--all'), claim: rest.includes('--claim'), clear: rest.includes('--clear'), clearDone: rest.includes('--clear-done'), fail: fi >= 0 ? rest[fi + 1] : undefined, why: fi >= 0 ? rest.slice(fi + 2).join(' ') : undefined })); }
  else if (cmd === 'auto') { const [action = 'status'] = rest; const pi = rest.indexOf('--per-hour'); const r = await call({ cmd: 'auto', action, perHour: pi >= 0 ? rest[pi + 1] : undefined }); print(r); process.exitCode = r.ok === false ? 1 : 0; }
  else if (cmd === 'cost') print(await call({ cmd: 'cost' }));
  else if (cmd === 'budget') print(await call({ cmd: 'budget', name: rest[0] }));
  else if (cmd === 'persona') { const [action = 'list', a] = rest; print(await call({ cmd: 'persona', action, name: a })); }
  else if (cmd === 'opps') { const r = await call({ cmd: 'opps', force: rest.includes('--refresh') }); console.log(JSON.stringify(r)); process.exitCode = r.ok === false ? 1 : 0; }
  else if (cmd === 'article') { const r = await call({ cmd: 'article', id: rest[0] }); console.log(JSON.stringify(r)); process.exitCode = r.ok === false ? 1 : 0; }
  else if (cmd === 'bookmarks') {
    const o = {};
    for (let i = 0; i < rest.length; i++) { if (rest[i] === '--md') o.md = true; else if (rest[i] === '--group') o.group = rest[++i]; else if (rest[i] === '--since') o.since = rest[++i]; else if (rest[i] === '--tag') o.tag = rest[++i]; }
    const r = await call({ cmd: 'bookmarks', ...o });
    if (r.markdown !== undefined) console.log(r.markdown); else print(r);
  }
  else if (cmd === 'group') {
    const [action, name, ...more] = rest, o = {};
    for (let i = 0; i < more.length; i += 2) o[more[i].replace(/^--/, '')] = more[i + 1];
    print(await call({ cmd: 'group', action, name, ...o }));
  }
  else { console.log(USAGE); process.exitCode = cmd && cmd !== 'help' ? 1 : 0; }
} catch (e) {
  console.error(JSON.stringify({ ok: false, error: e.message }));
  process.exitCode = 1;
}
