# PLAN: Launcher refactor — three Active features, three example repos

Status: draft for review (2026-12-15). Nothing is committed or pushed until the owner has reviewed it locally; every push needs the
owner's go.

## Why

The site (`index.html`) and `README.md` lead with Hacker News: the hero button, the hero GIF, the `#demo` section,
the one-line `hackernews.sh` / `hackernews.ps1` scripts and `Verification/01-11`. Visitors take the launcher to be a Hacker News
tool. What the launcher really does is **one terminal + one shared browser, side by side**, and that is used for
three things, in this order of importance (owner 2026-12-15):

| Feature | What the user does with the assistant | Example skill | Example repo | How to get it |
|---|---|---|---|---|
| 1. **Active Testing** (primary) | run test scenarios and watch each step live, with recordings and a report | `joint-launcher-verify` | `Arshu/joint-launcher-verify` (new, showcase; the skill is git-ignored) | ask by email |
| 2. **Active Learning** | follow a hands-on lesson; the assistant teaches and checks each step on your machine | `local-ai-learning` | `Arshu/LocalAI` (kept as it is) | free: the launcher's catalog |
| 3. **Active Browsing** | browse a site together; the page gets new options as you read | `joint-hackernews` | `Arshu/joint-hackernews` (new) | free: one-line install or the launcher's catalog |

After the refactor ArshuLauncher is only **the launcher** (plus its two default skills, `joint-launcher` and
`joint-browser`). Hacker News becomes one example among three, and the last.

**Where the launcher came from:** it was built for the testing needs of the Arshu Surface repository (the `arshu-surface-*` test
skills), which cannot be shared. Hacker News was the demo only because it was the one skill that could be published; leading with it
hides the launcher's value. The site and README tell this in a short line and lead with Active Testing.

## Sources today (what moves from where)

| Example | Source of truth | Copies published today |
|---|---|---|
| joint-hackernews | `ArshuTools/.claude/skills/joint-hackernews` (+ `ArshuTools/Develop/joint-hackernews`) | `ArshuLauncher/skills/joint-hackernews` (copied by `ArshuTools/CI/runToolsRelease.cs`, `CopySkill`), `ArshuLauncherVerify/skills/joint-hackernews` |
| local-ai-learning | `C:\Polyglot\ArshuGithub\ArshuSkills\local-ai-learning` (moved from `C:\Polyglot\ArshuWorkshop\local-ai-learning` on 2026-12-15; its own git repo, origin `Arshu/LocalAI`) | GitHub `Arshu/LocalAI`, site `localai.arshucs.com` |
| joint-launcher-verify | `ArshuTools/Develop/joint-launcher-verify` | `ArshuGithub/ArshuSkills/joint-launcher-verify` (2026-12-15: everything the skill needs was moved there from the staged `ArshuGithub/ArshuLauncherVerify`, which was then deleted; all of it git-ignored) |

The skills stay developed in ArshuTools / ArshuWorkshop. The new repos are **publish targets**, staged like ArshuLauncher is today.

## Decisions (owner, 2026-12-15)

1. **Owner: `Arshu` for now.** The repos are `Arshu/joint-hackernews`, `Arshu/LocalAI`, `Arshu/joint-launcher-verify`.
   A GitHub org `ArshuSkills` may come later (a transfer then; GitHub keeps redirects). `C:\Polyglot\ArshuSkills` is an
   unrelated private repo (arshu-surface-* skills) and is not touched.
2. **Local clones:** `C:\Polyglot\ArshuGithub\ArshuSkills\<repo>`.
3. **LocalAI: not renamed.** `Arshu/LocalAI` keeps its name and addresses, so its built site and OCI skill layout need no rebuild;
   only its landing page and README are touched up. Its working folder moved to `C:\Polyglot\ArshuGithub\ArshuSkills\local-ai-learning`.
4. **Email for Active Testing:** the owner's Gmail address, as a `mailto:` with subject "joint-launcher-verify access".
5. **Old Hacker News one-liners: removed** from ArshuLauncher, no forwarders. Links already shared to
   `Arshu/ArshuLauncher/main/hackernews.*` stop working; the new ones are in `Arshu/joint-hackernews`.
6. **Repo names** = skill names for the new repos (`LocalAI` stays).
7. **Phases (owner, revised 2026-12-15):** see the table below: new tutorial recordings for the three examples first, then publish the
   three repos, then finish ArshuLauncher with screenshots from them, then test the free download and Ask-by-email.
8. **No backward compatibility (owner):** nobody uses these repos yet, so addresses, scripts and catalog entries are overwritten
   without redirects, forwarders or migration of installed copies.
9. **Order of the three on the site and README:** Active Testing, Active Learning, Active Browsing (owner 2026-12-15).
10. **Recordings:** made with the AST Launcher, Host and Panel staged once into `ArshuGithub\ArshuSkills\Tools` (never published;
    `recordLocalAI.bat`, `recordHackerNews.bat`, `recordLauncherVerify.bat` in `ArshuSkills` run it with `--folder ..\<repo>`); the repo folders hold no binaries. One short
    clip per step, tutorial style, no scrolling to find things, the owner's real PC data (local-ai-learning: the NVIDIA/Intel comparison).
11. **Ask by email uses what the launcher already has:** a catalog entry with `"access": "email"` and `"request": "mailto:..."` (no
    `source`) shows an ask-by-email link on the launcher's first page; the reply mail carries `--install-skill <url>@sha256:<digest>`.
    Open: where that manifest address lives (a private GitHub repo needs a sign-in, so an unlisted https address, e.g. on
    launcher.arshucs.com, or share the private repo instead).

## Phases (revised 2026-12-15)

| Phase | What | Pushes (owner's go) | Done when |
|---|---|---|---|
| A | Record local-ai-learning as a tutorial (`..\ArshuSkills\SHOTLIST_local-ai-learning.md`), update its README and landing page with the clips and the owner's NVIDIA/Intel results | — | owner approved the clips |
| B | Record joint-hackernews the same way (one clip per feature, current skill version) | — | owner approved |
| C | Record joint-launcher-verify: the verify page, Run pressed by the owner, the live run page, the report, the Verification index | — | owner approved |
| D | Publish the three repos | `Arshu/LocalAI`, `Arshu/joint-hackernews` (new), `Arshu/joint-launcher-verify` (new, `skills/` and the runner git-ignored: `git ls-files` checked before the push) | live |
| E | Finish ArshuLauncher: Active Testing first, then Learning, then Browsing; the origin line; hero and social card from the new recordings; joint-launcher-verify in the catalog as an email skill | ArshuLauncher | site reviewed |
| F | Test the free download (joint-hackernews, local-ai-learning) and Ask by email (joint-launcher-verify): local test catalog first (`http://127.0.0.1:<port>/`, supported by the launcher), then live | — | both flows pass |

The sections below record the work already done under the first phase split (repos set up locally, ArshuLauncher cleaned up).

### Done: the example repos set up locally (first split, phase 1)

Local work (2026-12-15, not committed):

- `C:\Polyglot\ArshuGithub\ArshuSkills\joint-hackernews` (done): `git init`, nothing committed. Skill (OCI layout included: its
  blobs are content-addressed, so it is valid wherever it is served from), both scripts (skill files now from `Arshu/joint-hackernews`,
  `joint-browser` still from ArshuLauncher; sh and ps1 parse), `assets/hn-*`, `Verification/01-11` with all 51 `media/hn-*` files
  (every link checked) and its own index, README, LICENSE, `.gitattributes`.
- `C:\Polyglot\ArshuGithub\ArshuSkills\local-ai-learning` (done, not committed): the repo moved here from ArshuWorkshop (same
  commit as GitHub, `da3d9d9`; the only differences from the published files were line endings). Landing page `index.html`: kicker
  "Active Learning · a skill for Arshu Launcher", a sentence on the assistant teaching beside you, "Two ways" → "How to take it"
  (it had three cards), a **Start it** section (Windows 11 + GPU, the three PowerShell lines, the launcher's first page, link to Get set up),
  and a **Part of Arshu Launcher** section with the three Active cards (Testing "coming soon"); checked in a browser. `README.md`: Active
  Learning title and paragraph, and **Use** now starts from any folder with the launcher (the `.bat` stays for a clone).
- Neither README links to `joint-launcher-verify` yet (phase 4 adds it).
- ArshuTools: `CI/runToolsRelease.cs` `CopySkill(..., "joint-hackernews")` copies into the new clone instead of ArshuLauncher
  (new option `--hn-clone`, default `..\ArshuGithub\ArshuSkills\joint-hackernews`); the published Launcher's verification
  groups for the HN skill (~line 148) move with it; `--verified` puts joint-hackernews into its folder too (a test target).
  
Publish (owner's go):

1. `gh repo create Arshu/joint-hackernews --public`, set `origin`, push.
2. Push `Arshu/LocalAI` (landing page + README).
3. Check `localai.arshucs.com` shows the new landing page.

Nothing in ArshuLauncher changes in phase 1.

### Done: ArshuLauncher cleaned up (first split, phase 2; redone for the new order in phase E)

Done locally 2026-12-15, not committed. Besides the list below: the hero image is `assets/launcher-opens-page.gif` (the launcher's
two windows with a page opened by `joint-browser`, copied from `Verification/win64/media/launcher-claude-04-opens-page.gif`); the
Active Browsing card keeps `assets/hn-5-grouping.gif`; the Active Learning card shows a GIF served by localai.arshucs.com; the raw HN
recordings `Verification/recordings/hn-*` moved to the joint-hackernews clone too; `og:image` is `assets/social.png` (its text still
says "Pair-test any website": a new card is a follow-up). Checked: every local link and anchor resolves; the page at 1280 and 390 px.
ArshuTools `CI/runToolsRelease.cs`: `--hn-clone` added (default `..\ArshuGithub\ArshuSkills\joint-hackernews`), joint-hackernews copied
there; compiles, argument handling checked; not run (it stages files).

Remove:

- `skills/joint-hackernews/`, `hackernews.sh`, `hackernews.ps1`, `assets/hn-*.gif`, `assets/social-hn.png`,
  `Verification/01-11` and `Verification/media/hn-*` (+ the "Hacker News skill" part of `Verification/README.md`).

Change:

- `skills/skills.json`: `joint-hackernews` `source` → `https://raw.githubusercontent.com/Arshu/joint-hackernews/main/skills/joint-hackernews/manifest.json`,
  `links.repo` → the new repo; `local-ai-learning` unchanged.
- `index.html`:
  - hero: about pairing with an assistant in a shared browser; buttons "Get started" and "Three ways to use it"; hero image a
    neutral launch recording (terminal + browser), not the HN grouping GIF. Nav: "Hacker News demo" → "Active Browsing · Learning · Testing".
  - `#demo` replaced by `#active`: three cards — **Active Browsing** (an HN recording, link to `Arshu/joint-hackernews`),
    **Active Learning** (localai.arshucs.com and `Arshu/LocalAI`), **Active Testing** ("coming soon", no link until phase 4).
  - `og:image` → `assets/social.png` if it points at `social-hn.png`.
- `README.md`: the same order — what it is, the three Active features (one short paragraph + link each, Testing "coming soon"),
  then Quick start.
- `docs/FEATURE.md` §9 and `docs/USAGE.md` "Browse Hacker News together": replaced by "Example skills"; how to add a skill from
  the catalog stays.
- ArshuTools: `runToolsRelease.cs` no longer copies joint-hackernews into ArshuLauncher.

Check before the push: `grep -ri "hackernews\|hacker news"` leaves only the catalog entry and the Active Browsing card/paragraph;
every `href`/`src` of `index.html` resolves (opened in the shared browser, also at mobile width).

### Test the free skills download flow (now phase F)

3a, local (before the phase 2 push): a clean `~/AIWork` (or a temp folder) with the launcher and the **local** catalog from phase 2,
its sources pointing at the local clones served on `http://127.0.0.1`.

3b, live (after the phase 1 and 2 pushes): a clean folder with the released launcher, the live catalog.

For each of joint-hackernews and local-ai-learning, on Windows, macOS and Linux:

- The launcher's first page lists the skill under the remote catalog, free, with its site and repo links.
- **Install** downloads it (the manifest digest and every blob checked), the skill starts, its page opens in the shared browser.
- **Uninstall** removes it; installing again works.
- `--skill joint-hackernews` / `--skill local-ai-learning` on the command line installs and starts it in one go.
- The HN one-liners from `Arshu/joint-hackernews` (3b; 3a with the script's base pointed at the local server) open the two windows on the skill.

Results are written to the new repos' `Verification/` and summarised in this plan.

### Active Testing showcase (now phases C-E)

- `C:\Polyglot\ArshuGithub\ArshuSkills\joint-launcher-verify` (README + LICENSE drafted 2026-12-15, `git init`): public showcase, no
  `skills/`, `CI/`, `runVerifyLauncher.cs`. To add: a recording of the verify page and a run page (none exists yet).
- The skill's home is the git-ignored part of `ArshuSkills/joint-launcher-verify` (moved there from `ArshuGithub/ArshuLauncherVerify`
  on 2026-12-15, which was deleted): `skills/` (joint-launcher-verify, joint-browser, joint-launcher, joint-hackernews), `CI/runVerifyLauncher.cs`
  + `Scenarios.json` + `Analysis/`, `csharp/Tools/{ArshuLauncher,ArshuCost}`, `runJointLauncher.bat|.cs`, `Verification/` (16 recorded
  scenarios), `.verify/page` (4 past runs), `.joint-cost`; the old private README is `CI/README-ArshuLauncherVerify.md`. Nothing of it is
  committed. Access = decision 11 (an email entry in the catalog, then `--install-skill <manifest>@sha256:<digest>`); no private repo.
  To refresh from ArshuTools: `runToolsRelease --verified` needs an empty folder and overwrites README/.gitignore, so stage into a
  scratch folder and copy these paths over (never the README, `.gitignore`, `.gitattributes`).
- Not listed in `skills/skills.json` (nothing to download). Showing it on the launcher's first page as "ask by email" would need a
  launcher change (an `access` kind it does not know) — not in this plan.
- Links added: the Active Testing card of `index.html` and the README paragraph of ArshuLauncher; "The other two examples" in the
  joint-hackernews and local-ai-learning READMEs.
- Publish (owner's go): `gh repo create Arshu/joint-launcher-verify --public` + push + push (check `git ls-files` shows only README, LICENSE, .gitignore); ArshuLauncher and the two READMEs with the new links.

### Test the Ask-by-email flow (now phase F)

1. From the site and from the showcase README, the "Ask by email" link opens a mail to the owner's address with the subject filled in
   (checked in Windows Mail/Outlook, Gmail in the browser, macOS Mail).
2. A tester (a second GitHub account) sends the mail; the owner replies with the `--install-skill <manifest url>@sha256:<digest>` line
   (where the manifest is served is still open, decision 11).
3. The tester runs the launcher with that line, then loads joint-launcher-verify:
   the page opens, a group runs, the report is written.
4. A wrong digest is refused.
5. The reply text becomes a template for the next requests.

## Risks

- **Released launchers read `skills/skills.json` from ArshuLauncher** (`SkillsRemote`): a catalog `source` must point at a manifest
  that is live, so phase 1 is pushed before phase 2 (ordering only; no compatibility is kept, decision 8).
- **Repo size:** Verification is 372 MB; removing 01-11 does not shrink ArshuLauncher's history (no history rewrite in this plan).
- Old social cards and search results show Hacker News for a while.
- The Gmail address is public on the showcase and the site (decision 4): expect spam.
