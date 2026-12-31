---
name: arshu-browser
description: Drive the Arshu session's shared browser (Chromium, DevTools address in the session file) with Playwright together with the user - open pages, click, fill, read and check what changed - for any web app in any project, including an Arshu review of a flow (walk it step by step, validate every action, discuss, fix the code, re-run). Use for "drive the browser", "Arshu browser", "review this page/flow with me", "Arshu review" when no project-specific review skill applies.
---

# arshu-browser

**First output.** Before anything else, print one line, so the user can tell which browser this terminal belongs to:
`Arshu session browser: CDP 127.0.0.1:<port>`, the port taken from `cdp` in the session's file,
`<working folder>/.arshu/arshu-launcher/session.json` (a web session: `.arshu/arshu-launcher-web/session.json`; a
launcher started with `--folder`: under that folder; no such file: `Arshu session browser: no session file`).
Skip it when this conversation already shows that line.

An Arshu session (started by `runArshuLauncher.cs` or `runArshuLauncherWeb.cs`) is this terminal plus a shared
Chromium-based browser the user watches, with its DevTools protocol on the session file's `cdp` address. You drive that window
with Playwright through `browser.mjs`, the helper beside this SKILL.md (in `.claude/skills/arshu-browser/`,
or `.agents/skills/arshu-browser/` (codex and pi)): one action per call, each printing a JSON report. It
attaches to the open window and never launches or closes a browser.

## 0. Ready

The helper takes its address from `--cdp`, else `ARSHU_CDP`, else `ARSHU_CDP_PORT`, else port 9222. When the session
file's `cdp` is not the one those give, add `--cdp <cdp>` to every call, so you never drive another session's browser.

1. `node <this folder>/browser.mjs status`. It needs Node.js 20 or later, as Playwright does (`node --version`;
   install from nodejs.org, `winget install --id OpenJS.NodeJS.LTS -e`, `brew install node`, or on Debian/Ubuntu
   NodeSource's LTS: `curl -fsSL https://deb.nodesource.com/setup_lts.x | sudo -E bash - && sudo apt install -y
   nodejs`; the distro's own `nodejs` can be older, e.g. 18 on Ubuntu 24.04). Ask before installing.
2. `"playwright": null`: the helper uses the project's own Playwright when the project has one (`playwright` or
   `playwright-core` in its `node_modules`); otherwise ask the user, then run `node <this folder>/browser.mjs setup`
   (installs `playwright-core` with npm into `~/.arshu-browser/node`; no browser download, the shared one is used).
3. `"browser": null`: the launcher opens the browser and starts the harness at the same moment, so the browser can still be
   starting (up to about 30 s on a slow or loaded machine): run `status` again every 5 s for up to 30 s first. Only when it is still null,
   no Arshu session browser is open: ask the user to start the launcher (or to close whatever else holds the session's DevTools port).
4. Show the AI cost of the session at the bottom of every page: `node <this folder>/browser.mjs costbar start`. It
   starts a background daemon that injects a thin strip into every page, including the user's own navigation:
   on the left the tool, the browser's DevTools port ("CDP 9222", which tells two sessions apart) and the folder; on the right
   "AI cost  session $x | group G $y" (the current session, i.e. the folder's newest, and its session group's
   total over every launch in it; `*` = an estimate at a default price). It re-reads the cost every 60 s (`ARSHU_COST_REFRESH_SECONDS`, a positive whole number,
   sets another interval when the daemon starts; any other value is an error) with
   the cost reader, found by itself above the project folder: `ArshuCostAST.cs` in an ArshuTools checkout (it needs .NET), else the
   shipped binary `Tools/csharp/ArshuCost/<win64|osxarm64|linux64>/ArshuCostAST[.exe]`; nothing needs setting. The strip
   ignores the pointer, so it never blocks a click, but it is in screenshots. "AI cost: unavailable (...)" is an error:
   tell the user the message; never state a number the bar does not show. `costbar status` says whether it runs and the
   last cost; `costbar stop` removes it. The strip is on every page, the arshu-hackernews pages too (its own bar sits above it),
   and it leaves a gap of its own height under each page's content, so the last line is never behind it.
   **Session groups**: a launch is tracked in a session group, named with the launcher's `--group <name>` ("Default" when
   none is given). The bar's group total adds up every session of the current session's group, whatever launch started it,
   so several launches of one piece of work add up. `node <this folder>/browser.mjs costbar group` lists the groups with
   their sessions and cost. Groups are made by the launch (`runArshuLauncher.cs --group "Sprint 42"`), not from here.
5. Tell the user it is ready and ask what to do, unless the arguments already say it.

## 1. Drive

Do what the user asks, at human pace, in the shared window: they watch every step. The commands
(`node browser.mjs help` prints all of them with the options):

| Command | Does |
|---|---|
| `pages` | the open tabs; `--page <index>` picks one for any command (default: the newest tab) |
| `open <url>` | show a page: its tab is brought to the front and reloaded, else it opens in a new tab; how a skill opens its page, with `--name <skill name>` so the skill keeps one tab (reused whatever its address, never taken by another skill) |
| `goto <url>` / `back` / `forward` / `reload` | navigate the chosen tab (`goto` is refused on the first page) |
| `click`, `dblclick`, `hover`, `check`, `uncheck <selector>` | act on an element |
| `fill <selector> <text>` / `type <selector> <text>` / `press <key> [selector]` / `select <selector> <value>` / `upload <selector> <file>` | input |
| `snapshot [selector]` | url, title and the ARIA tree: roles, names, states; read it before choosing a selector |
| `text`, `attr`, `count <selector>` / `eval <expression>` | read the page |
| `screenshot <file> [selector]` (`--full`) | a PNG to look at; save it outside the project (a temp or scratch folder) |
| `wait <selector> [state]` / `console` | wait for an element / listen for console output |
| `newtab [url]` / `closetab` | tabs (the last tab, the shared window, is never closed) |

**The first page stays in its tab.** The session's browser opens on its first page (`desk.html` under `.arshu/`): what the
session is, and the skills at hand in four groups, embedded, folder, local and remote, each with its kind and how to get it. Never
navigate that tab away and never close it: open what a task needs with `open <url>` (it reuses and reloads the tab that already
shows that page, or a tab of this machine whose server is gone, else opens a new tab) and work there (`goto` only in a tab you
opened; `goto` on the first page is refused). When the first page's tab is gone, the launcher that started the session opens it again in a new tab,
with the skills as they are now: `<launcher> --status-page`.

Selectors are Playwright's: prefer role and text (`"role=button[name='Sign in']"`, `"text=Forgot password"`) over
CSS, as a user names things; take the names from `snapshot`. Quote each argument for your shell.

**Every action is validated.** A click that did nothing must not pass silently:
- Before acting on an element, make sure it is the one meant (`snapshot` / `text`), and the state it acts on is
  what it should be (a selection, a checked box).
- Give the action the effect it should have, so the helper asserts it: `--expect-url <part>`, `--expect-text
  <text>`, `--expect-visible <selector>`, `--expect-hidden <selector>`. `"ok": false` with `expect_failed` = the
  effect did not happen.
- Read `"clean"`: console errors and warnings, page errors, unexpected dialogs (dismissed) and failed or 4xx/5xx
  requests raised by the action are listed; exit code 2. A dialog that IS the effect (a confirm before a delete) is
  accepted with `--accept-dialog [text]`, reported as `dialogs_accepted`, and fails the action when none appears. Each is a finding to show the user, unless the
  user agreed it is expected (`--allow <regex>` then stops counting it).

## 2. Arshu review

When the user wants to review a page or a flow with you (a sign-up, a checkout, a settings page):

1. **Agree the scope**: the app's URL, the flow and its steps, the account or data to use. If the app is not running,
   ask how it starts. Look for its own run command in the project (README, AGENTS.md / CLAUDE.md, package.json
   scripts, a Makefile) and start it only when the user agrees, in the background, with its output in a log file.
   If the project has its own review skill or test harness for this, say so and offer it; this skill needs none.
2. **Walk the flow one step at a time**: say what the step will do, do it with its `--expect-*`, report what changed
   (`snapshot` / `text`, a screenshot when the look matters) and what was raised. Pause for the user's comments
   before the next step; they may also click in the window themselves, so `snapshot` again before acting after a
   pause.
3. **Keep the findings** as you go, in a short list in the conversation (step, what happened, what was expected,
   evidence: the report lines, a screenshot path). Each finding is an implementation or a test question: ask
   which.
4. **Fix with the user**: change the project's code only when the user agrees, rebuild or restart the app the
   project's way, then re-run the step (and the steps before it when they set it up) and show the result.
5. **Keep what passed**: when the user wants it, turn the agreed steps into a test in the project's own test setup
   (its Playwright tests if it has them: the same selectors and expectations), never a test that only passes here.

Nothing else: no server or test starts unless the user agrees, and the shared window stays open for the next step.
