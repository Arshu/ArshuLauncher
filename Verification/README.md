# Verification: ArshuLauncher

The central index for what was checked, by hand and by recording. Two parts: the Hacker News skill ([below](#hacker-news-skill)), and the launcher scenarios on each platform ([win64, linux64, osxarm64](#launcher-scenarios-on-each-platform-win64-linux64-osxarm64)).

## Hacker News skill

The index for checking, by hand and by recording, what the `joint-hackernews` skill does. It is read-only: nothing is ever written to Hacker News. Persona, token level and dock side are asked once at the first run; the persona cannot be changed afterwards. Media sits in [media/](media/).

Last recording: 2026-11-10 (Reader persona).

| # | Task being verified | Document | Media | Result | Date |
|---|---|---|---|---|---|
| 01 | Launching with the skill asks three questions (persona, token use, dock side) and opens Hacker News with the dock. The persona is then fixed and a second choice is refused. | [01](01-persona-and-launch.md) | [launch gif](media/hn-01-launch.gif) / [mp4](media/hn-01-launch.mp4) / [png](media/hn-01-launch.png), [persona gif](media/hn-01-persona.gif) / [mp4](media/hn-01-persona.mp4) / [png](media/hn-01-persona.png), [opens gif](media/hn-01-opens.gif) / [mp4](media/hn-01-opens.mp4) / [png](media/hn-01-opens.png) | recorded (Reader) | 2026-11-10 |
| 02 | The HN ⚙ tab opens a dock that can sit on any of four sides and shows only the sections of the chosen persona. | [02](02-dock.md) | [gif](media/hn-02-dock.gif) / [mp4](media/hn-02-dock.mp4) / [png](media/hn-02-dock.png) | recorded (Reader) | 2026-11-10 |
| 03 | The front page marks high-karma submitters, stories gaining points per hour, stories new since the last visit, and dims stories already opened. | [03](03-front-page-signals.md) | [gif](media/hn-03-signals.gif) / [mp4](media/hn-03-signals.mp4) / [png](media/hn-03-signals.png) | recorded (Reader) | 2026-11-10 |
| 04 | Stories get free keyword topic badges; the dock chips count them and filter the page. Claude can classify the rest on request. | [04](04-topic-groups.md) | [groups gif](media/hn-04-groups.gif) / [mp4](media/hn-04-groups.mp4) / [png](media/hn-04-groups.png), [classify gif](media/hn-04-classify.gif) / [mp4](media/hn-04-classify.mp4) / [png](media/hn-04-classify.png) | recorded (Reader) | 2026-11-10 |
| 05 | The 📖 on a story queues an article summary ("⏳ queued"); after Claude reads the linked article the row shows "📖 N min" with the summary as tooltip. | [05](05-article-summary.md) | [gif](media/hn-05-article.gif) / [mp4](media/hn-05-article.mp4) / [png](media/hn-05-article.png) | recorded (Reader) | 2026-11-10 |
| 06 | Discussion pages get indent guides, a highlighted poster, near-duplicate comments folded to a stub, and dark or sepia themes. | [06](06-thread-reading.md) | [gif](media/hn-06-thread.gif) / [mp4](media/hn-06-thread.mp4) / [png](media/hn-06-thread.png) | recorded (Reader) | 2026-11-10 |
| 07 | Summarise produces a box of positions citing comments, with jump links and an honest "written by Claude from X of Y comments" line. | [07](07-thread-summary.md) | [gif](media/hn-07-summary.gif) / [mp4](media/hn-07-summary.mp4) / [png](media/hn-07-summary.png) | recorded (Reader) | 2026-11-10 |
| 08 | Label comments folds attacks, snark and low-value comments to a stub with a "show" link, according to the sensitivity level. | [08](08-label-comments.md) | [gif](media/hn-08-labels.gif) / [mp4](media/hn-08-labels.mp4) / [png](media/hn-08-labels.png) | recorded (Reader) | 2026-11-10 |
| 09 | The ☆ saves stories and comments to a local file, grouped by topic and day, with notes, tags, search and Copy as Markdown. | [09](09-bookmarks.md) | [gif](media/hn-09-bookmarks.gif) / [mp4](media/hn-09-bookmarks.mp4) / [png](media/hn-09-bookmarks.png) | recorded (Reader) | 2026-11-10 |
| 10 | Contributors see early, quiet threads and unanswered Ask HN from HN's public search, free of Claude tokens. | [10](10-worth-joining.md) | [joining gif](media/hn-10-joining.gif) / [mp4](media/hn-10-joining.mp4) / [png](media/hn-10-joining.png), Contributor [launch gif](media/hn-10-launch.gif) / [mp4](media/hn-10-launch.mp4) / [png](media/hn-10-launch.png), [persona gif](media/hn-10-persona.gif) / [mp4](media/hn-10-persona.mp4) / [png](media/hn-10-persona.png), [opens gif](media/hn-10-opens.gif) / [mp4](media/hn-10-opens.mp4) / [png](media/hn-10-opens.png) | recorded (Contributor) | 2026-11-10 |
| 11 | The AI cost bar is always visible (session and group, * = estimate) with the notice that AI-written posts are not welcome; the skill never posts, votes, replies or submits. | [11](11-cost-and-guard.md) | [gif](media/hn-11-cost.gif) / [mp4](media/hn-11-cost.mp4) / [png](media/hn-11-cost.png) | recorded (Reader) | 2026-11-10 |
| 12 | Started without a skill, the launcher opens the terminal and the shared browser and the assistant asks what to do (install, doctor, browser, something else). | [12](12-launcher-without-skill.md) | opening [gif](media/launcher-01-opens.gif) / [mp4](media/launcher-01-opens.mp4) / [png](media/launcher-01-opens.png), choices [gif](media/launcher-01-choices.gif) / [mp4](media/launcher-01-choices.mp4) / [png](media/launcher-01-choices.png) | recorded; test not written | 2026-11-10 |

Which persona gets what (from modules.json): Reader = stories, look, bookmarks; Contributor = stories, look, worth joining; Maker = look, bookmarks; Researcher = bookmarks, stories, look. Features that cost Claude tokens: 04 (classify only), 05, 07, 08. The rest is free.

## How these were produced

- The recordings were made by `CI/runToolsRecord` in the ArshuTools repository: features only, scripted at human speed.
- The full behaviour tests are run by the `runToolsLocal` case `hackernews-features` in the same repository; each document names its section under "Automated check".
- The last verification date above and the Result and Date columns are filled in after each run.

## Launcher scenarios on each platform (win64, linux64, osxarm64)

How the tool is verified: one row per scenario, written by `runToolsLocal` from `CI/launcherScenarios.json` when a scenario ran with a recording. Each platform that ran
keeps its own folder (`win64`, `linux64`, `osxarm64`) with the same table, the scenario pages, the recordings (`media/`) and the seconds each scenario took (`timings.json`).

| # | Task | Document | Media | Result | Date |
|---|------|----------|-------|--------|------|
| 12 | Started without a skill, the launcher puts its terminal (claude, codex or pi starts in it) and the shared browser side by side and the assistant lists what to do (Hacker News, browser, doctor, install, something else). Claude shows an arrow-key menu; codex and pi print a list and wait for typed input. | [12 win64](win64/12-launcher-without-skill.md), [12 linux64](linux64/12-launcher-without-skill.md), [12 osxarm64](osxarm64/12-launcher-without-skill.md) | [media](#media-12) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 13 | Choosing `joint-launcher-doctor` in the menu runs the launcher's doctor and explains each problem with its fix; nothing is changed. | [13 win64](win64/13-menu-doctor.md), [13 linux64](linux64/13-menu-doctor.md), [13 osxarm64](osxarm64/13-menu-doctor.md) | [media](#media-13) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 14 | Choosing `joint-launcher-install` checks what the session still needs (terminal, browser, Node.js, Playwright) and asks before installing anything. | [14 win64](win64/14-menu-install.md), [14 linux64](linux64/14-menu-install.md), [14 osxarm64](osxarm64/14-menu-install.md) | [media](#media-14) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 15 | Choosing `joint-browser` attaches Playwright to the shared browser; "open news.ycombinator.com" then opens Hacker News in the shared window. | [15 win64](win64/15-menu-joint-browser.md), [15 linux64](linux64/15-menu-joint-browser.md), [15 osxarm64](osxarm64/15-menu-joint-browser.md) | [media](#media-15) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 16 | Started from inside a harness (claude, codex or pi typed in a plain terminal, then asked to run the launcher), the launcher puts the harness's terminal on the left and the shared browser on the right. | [16 win64](win64/16-launcher-in-harness.md), [16 linux64](linux64/16-launcher-in-harness.md), [16 osxarm64](osxarm64/16-launcher-in-harness.md) | [media](#media-16) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 17 | `--skill joint-browser --skillargs "open news.ycombinator.com"` starts the harness on that skill with that request; no menu, and Hacker News opens in the shared window. | [17 win64](win64/17-skill-and-args.md), [17 linux64](linux64/17-skill-and-args.md), [17 osxarm64](osxarm64/17-skill-and-args.md) | [media](#media-17) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 18 | `--position bottom:top --ratio 1:2` places the terminal and the browser with the terminal at the bottom and the browser above it, in the ratio 1:2. | [18 win64](win64/18-position-bottom-top.md), [18 linux64](linux64/18-position-bottom-top.md), [18 osxarm64](osxarm64/18-position-bottom-top.md) | [media](#media-18) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 19 | `--position top:bottom --ratio 1:4` places the terminal and the browser with the terminal at the top and the browser below it, in the ratio 1:4. | [19 win64](win64/19-position-top-bottom.md), [19 linux64](linux64/19-position-top-bottom.md), [19 osxarm64](osxarm64/19-position-top-bottom.md) | [media](#media-19) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 20 | `--group "Sprint 42"` tracks the launch in that session group; the cost bar names the group. | [20 win64](win64/20-group.md), [20 linux64](linux64/20-group.md), [20 osxarm64](osxarm64/20-group.md) | [media](#media-20) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-11 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 21 | `--help` prints the usage and starts nothing. | [21 win64](win64/21-usage.md), [21 linux64](linux64/21-usage.md), [21 osxarm64](osxarm64/21-usage.md) | [media](#media-21) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 22 | `--group "bad/name"` is refused with the rule for group names; nothing starts. | [22 win64](win64/22-bad-group.md), [22 linux64](linux64/22-bad-group.md), [22 osxarm64](osxarm64/22-bad-group.md) | [media](#media-22) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 23 | `--bogus` is refused by name and the usage follows; nothing starts. | [23 win64](win64/23-unknown-argument.md), [23 linux64](linux64/23-unknown-argument.md), [23 osxarm64](osxarm64/23-unknown-argument.md) | [media](#media-23) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 24 | `--skill` with no name is refused and the usage follows; nothing starts. | [24 win64](win64/24-skill-no-value.md), [24 linux64](linux64/24-skill-no-value.md), [24 osxarm64](osxarm64/24-skill-no-value.md) | [media](#media-24) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 25 | `--doctor --harness <harness>` checks that harness and the rest, and opens no window. | [25 win64](win64/25-doctor-harness.md), [25 linux64](linux64/25-doctor-harness.md), [25 osxarm64](osxarm64/25-doctor-harness.md) | [media](#media-25) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 26 | Inside a harness, `--harness <other>` starts that other harness in a terminal of its own, placed beside the shared browser; the harness the person is in stays where it is. | [26 win64](win64/26-harness-inside-harness.md), [26 linux64](linux64/26-harness-inside-harness.md), [26 osxarm64](osxarm64/26-harness-inside-harness.md) | [media](#media-26) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |
| 27 | Inside a harness, `--skill` (and `--skillargs`, `--group`) has nothing to start or record: the launcher says so and opens nothing. | [27 win64](win64/27-skill-inside-harness.md), [27 linux64](linux64/27-skill-inside-harness.md), [27 osxarm64](osxarm64/27-skill-inside-harness.md) | [media](#media-27) | win64: recorded (claude, codex, pi); asserted by runToolsLocal <br> linux64: recorded (claude, codex, pi); asserted by runToolsLocal <br> osxarm64: recorded (claude, codex, pi); asserted by runToolsLocal | win64: 2026-12-09 <br> linux64: 2026-11-29 <br> osxarm64: 2026-11-29 |

### Media

<!-- media:start -->

#### Media 12

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-01-types.gif) / [opens](win64/media/launcher-claude-01-opens.gif) / [choices](win64/media/launcher-claude-01-choices.gif) / [png](win64/media/launcher-claude-01.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-01-types.gif) / [opens](win64/media/launcher-codex-01-opens.gif) / [choices](win64/media/launcher-codex-01-choices.gif) / [png](win64/media/launcher-codex-01.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-01-types.gif) / [opens](win64/media/launcher-pi-01-opens.gif) / [choices](win64/media/launcher-pi-01-choices.gif) / [png](win64/media/launcher-pi-01.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-01-types.gif) / [opens](linux64/media/launcher-claude-01-opens.gif) / [choices](linux64/media/launcher-claude-01-choices.gif) / [png](linux64/media/launcher-claude-01.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-01-types.gif) / [opens](linux64/media/launcher-codex-01-opens.gif) / [choices](linux64/media/launcher-codex-01-choices.gif) / [png](linux64/media/launcher-codex-01.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-01-types.gif) / [opens](linux64/media/launcher-pi-01-opens.gif) / [choices](linux64/media/launcher-pi-01-choices.gif) / [png](linux64/media/launcher-pi-01.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-01-types.gif) / [opens](osxarm64/media/launcher-claude-01-opens.gif) / [choices](osxarm64/media/launcher-claude-01-choices.gif) / [png](osxarm64/media/launcher-claude-01.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-01-types.gif) / [opens](osxarm64/media/launcher-codex-01-opens.gif) / [choices](osxarm64/media/launcher-codex-01-choices.gif) / [png](osxarm64/media/launcher-codex-01.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-01-types.gif) / [opens](osxarm64/media/launcher-pi-01-opens.gif) / [choices](osxarm64/media/launcher-pi-01-choices.gif) / [png](osxarm64/media/launcher-pi-01.png) |

#### Media 13

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-02-types.gif) / [opens](win64/media/launcher-claude-02-opens.gif) / [menu](win64/media/launcher-claude-02-menu.gif) / [doctor](win64/media/launcher-claude-02-doctor.gif) / [png](win64/media/launcher-claude-02.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-02-types.gif) / [opens](win64/media/launcher-codex-02-opens.gif) / [menu](win64/media/launcher-codex-02-menu.gif) / [doctor](win64/media/launcher-codex-02-doctor.gif) / [png](win64/media/launcher-codex-02.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-02-types.gif) / [opens](win64/media/launcher-pi-02-opens.gif) / [menu](win64/media/launcher-pi-02-menu.gif) / [doctor](win64/media/launcher-pi-02-doctor.gif) / [png](win64/media/launcher-pi-02.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-02-types.gif) / [opens](linux64/media/launcher-claude-02-opens.gif) / [menu](linux64/media/launcher-claude-02-menu.gif) / [doctor](linux64/media/launcher-claude-02-doctor.gif) / [png](linux64/media/launcher-claude-02.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-02-types.gif) / [opens](linux64/media/launcher-codex-02-opens.gif) / [menu](linux64/media/launcher-codex-02-menu.gif) / [doctor](linux64/media/launcher-codex-02-doctor.gif) / [png](linux64/media/launcher-codex-02.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-02-types.gif) / [opens](linux64/media/launcher-pi-02-opens.gif) / [menu](linux64/media/launcher-pi-02-menu.gif) / [doctor](linux64/media/launcher-pi-02-doctor.gif) / [png](linux64/media/launcher-pi-02.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-02-types.gif) / [opens](osxarm64/media/launcher-claude-02-opens.gif) / [menu](osxarm64/media/launcher-claude-02-menu.gif) / [doctor](osxarm64/media/launcher-claude-02-doctor.gif) / [png](osxarm64/media/launcher-claude-02.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-02-types.gif) / [opens](osxarm64/media/launcher-codex-02-opens.gif) / [menu](osxarm64/media/launcher-codex-02-menu.gif) / [doctor](osxarm64/media/launcher-codex-02-doctor.gif) / [png](osxarm64/media/launcher-codex-02.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-02-types.gif) / [opens](osxarm64/media/launcher-pi-02-opens.gif) / [menu](osxarm64/media/launcher-pi-02-menu.gif) / [doctor](osxarm64/media/launcher-pi-02-doctor.gif) / [png](osxarm64/media/launcher-pi-02.png) |

#### Media 14

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-03-types.gif) / [opens](win64/media/launcher-claude-03-opens.gif) / [menu](win64/media/launcher-claude-03-menu.gif) / [install](win64/media/launcher-claude-03-install.gif) / [png](win64/media/launcher-claude-03.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-03-types.gif) / [opens](win64/media/launcher-codex-03-opens.gif) / [menu](win64/media/launcher-codex-03-menu.gif) / [install](win64/media/launcher-codex-03-install.gif) / [png](win64/media/launcher-codex-03.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-03-types.gif) / [opens](win64/media/launcher-pi-03-opens.gif) / [menu](win64/media/launcher-pi-03-menu.gif) / [install](win64/media/launcher-pi-03-install.gif) / [png](win64/media/launcher-pi-03.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-03-types.gif) / [opens](linux64/media/launcher-claude-03-opens.gif) / [menu](linux64/media/launcher-claude-03-menu.gif) / [install](linux64/media/launcher-claude-03-install.gif) / [png](linux64/media/launcher-claude-03.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-03-types.gif) / [opens](linux64/media/launcher-codex-03-opens.gif) / [menu](linux64/media/launcher-codex-03-menu.gif) / [install](linux64/media/launcher-codex-03-install.gif) / [png](linux64/media/launcher-codex-03.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-03-types.gif) / [opens](linux64/media/launcher-pi-03-opens.gif) / [menu](linux64/media/launcher-pi-03-menu.gif) / [install](linux64/media/launcher-pi-03-install.gif) / [png](linux64/media/launcher-pi-03.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-03-types.gif) / [opens](osxarm64/media/launcher-claude-03-opens.gif) / [menu](osxarm64/media/launcher-claude-03-menu.gif) / [install](osxarm64/media/launcher-claude-03-install.gif) / [png](osxarm64/media/launcher-claude-03.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-03-types.gif) / [opens](osxarm64/media/launcher-codex-03-opens.gif) / [menu](osxarm64/media/launcher-codex-03-menu.gif) / [install](osxarm64/media/launcher-codex-03-install.gif) / [png](osxarm64/media/launcher-codex-03.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-03-types.gif) / [opens](osxarm64/media/launcher-pi-03-opens.gif) / [menu](osxarm64/media/launcher-pi-03-menu.gif) / [install](osxarm64/media/launcher-pi-03-install.gif) / [png](osxarm64/media/launcher-pi-03.png) |

#### Media 15

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-04-types.gif) / [opens](win64/media/launcher-claude-04-opens.gif) / [menu](win64/media/launcher-claude-04-menu.gif) / [opens-page](win64/media/launcher-claude-04-opens-page.gif) / [png](win64/media/launcher-claude-04.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-04-types.gif) / [opens](win64/media/launcher-codex-04-opens.gif) / [menu](win64/media/launcher-codex-04-menu.gif) / [opens-page](win64/media/launcher-codex-04-opens-page.gif) / [png](win64/media/launcher-codex-04.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-04-types.gif) / [opens](win64/media/launcher-pi-04-opens.gif) / [menu](win64/media/launcher-pi-04-menu.gif) / [opens-page](win64/media/launcher-pi-04-opens-page.gif) / [png](win64/media/launcher-pi-04.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-04-types.gif) / [opens](linux64/media/launcher-claude-04-opens.gif) / [menu](linux64/media/launcher-claude-04-menu.gif) / [opens-page](linux64/media/launcher-claude-04-opens-page.gif) / [png](linux64/media/launcher-claude-04.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-04-types.gif) / [opens](linux64/media/launcher-codex-04-opens.gif) / [menu](linux64/media/launcher-codex-04-menu.gif) / [opens-page](linux64/media/launcher-codex-04-opens-page.gif) / [png](linux64/media/launcher-codex-04.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-04-types.gif) / [opens](linux64/media/launcher-pi-04-opens.gif) / [menu](linux64/media/launcher-pi-04-menu.gif) / [opens-page](linux64/media/launcher-pi-04-opens-page.gif) / [png](linux64/media/launcher-pi-04.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-04-types.gif) / [opens](osxarm64/media/launcher-claude-04-opens.gif) / [menu](osxarm64/media/launcher-claude-04-menu.gif) / [opens-page](osxarm64/media/launcher-claude-04-opens-page.gif) / [png](osxarm64/media/launcher-claude-04.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-04-types.gif) / [opens](osxarm64/media/launcher-codex-04-opens.gif) / [menu](osxarm64/media/launcher-codex-04-menu.gif) / [opens-page](osxarm64/media/launcher-codex-04-opens-page.gif) / [png](osxarm64/media/launcher-codex-04.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-04-types.gif) / [opens](osxarm64/media/launcher-pi-04-opens.gif) / [menu](osxarm64/media/launcher-pi-04-menu.gif) / [opens-page](osxarm64/media/launcher-pi-04-opens-page.gif) / [png](osxarm64/media/launcher-pi-04.png) |

#### Media 16

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-05-types.gif) / [instruction](win64/media/launcher-claude-05-instruction.gif) / [placed](win64/media/launcher-claude-05-placed.gif) / [png](win64/media/launcher-claude-05.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-05-types.gif) / [instruction](win64/media/launcher-codex-05-instruction.gif) / [placed](win64/media/launcher-codex-05-placed.gif) / [png](win64/media/launcher-codex-05.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-05-types.gif) / [instruction](win64/media/launcher-pi-05-instruction.gif) / [placed](win64/media/launcher-pi-05-placed.gif) / [png](win64/media/launcher-pi-05.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-05-types.gif) / [instruction](linux64/media/launcher-claude-05-instruction.gif) / [placed](linux64/media/launcher-claude-05-placed.gif) / [png](linux64/media/launcher-claude-05.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-05-types.gif) / [instruction](linux64/media/launcher-codex-05-instruction.gif) / [placed](linux64/media/launcher-codex-05-placed.gif) / [png](linux64/media/launcher-codex-05.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-05-types.gif) / [instruction](linux64/media/launcher-pi-05-instruction.gif) / [placed](linux64/media/launcher-pi-05-placed.gif) / [png](linux64/media/launcher-pi-05.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-05-types.gif) / [instruction](osxarm64/media/launcher-claude-05-instruction.gif) / [placed](osxarm64/media/launcher-claude-05-placed.gif) / [png](osxarm64/media/launcher-claude-05.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-05-types.gif) / [instruction](osxarm64/media/launcher-codex-05-instruction.gif) / [placed](osxarm64/media/launcher-codex-05-placed.gif) / [png](osxarm64/media/launcher-codex-05.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-05-types.gif) / [instruction](osxarm64/media/launcher-pi-05-instruction.gif) / [placed](osxarm64/media/launcher-pi-05-placed.gif) / [png](osxarm64/media/launcher-pi-05.png) |

#### Media 17

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-05-types.gif) / [opens-page](win64/media/launcher-claude-05-opens-page.gif) / [png](win64/media/launcher-claude-05.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-05-types.gif) / [opens-page](win64/media/launcher-codex-05-opens-page.gif) / [png](win64/media/launcher-codex-05.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-05-types.gif) / [opens-page](win64/media/launcher-pi-05-opens-page.gif) / [png](win64/media/launcher-pi-05.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-05-types.gif) / [opens-page](linux64/media/launcher-claude-05-opens-page.gif) / [png](linux64/media/launcher-claude-05.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-05-types.gif) / [opens-page](linux64/media/launcher-codex-05-opens-page.gif) / [png](linux64/media/launcher-codex-05.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-05-types.gif) / [opens-page](linux64/media/launcher-pi-05-opens-page.gif) / [png](linux64/media/launcher-pi-05.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-05-types.gif) / [opens-page](osxarm64/media/launcher-claude-05-opens-page.gif) / [png](osxarm64/media/launcher-claude-05.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-05-types.gif) / [opens-page](osxarm64/media/launcher-codex-05-opens-page.gif) / [png](osxarm64/media/launcher-codex-05.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-05-types.gif) / [opens-page](osxarm64/media/launcher-pi-05-opens-page.gif) / [png](osxarm64/media/launcher-pi-05.png) |

#### Media 18

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-06-types.gif) / [placed](win64/media/launcher-claude-06-placed.gif) / [png](win64/media/launcher-claude-06.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-06-types.gif) / [placed](win64/media/launcher-codex-06-placed.gif) / [png](win64/media/launcher-codex-06.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-06-types.gif) / [placed](win64/media/launcher-pi-06-placed.gif) / [png](win64/media/launcher-pi-06.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-06-types.gif) / [placed](linux64/media/launcher-claude-06-placed.gif) / [png](linux64/media/launcher-claude-06.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-06-types.gif) / [placed](linux64/media/launcher-codex-06-placed.gif) / [png](linux64/media/launcher-codex-06.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-06-types.gif) / [placed](linux64/media/launcher-pi-06-placed.gif) / [png](linux64/media/launcher-pi-06.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-06-types.gif) / [placed](osxarm64/media/launcher-claude-06-placed.gif) / [png](osxarm64/media/launcher-claude-06.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-06-types.gif) / [placed](osxarm64/media/launcher-codex-06-placed.gif) / [png](osxarm64/media/launcher-codex-06.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-06-types.gif) / [placed](osxarm64/media/launcher-pi-06-placed.gif) / [png](osxarm64/media/launcher-pi-06.png) |

#### Media 19

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-07-types.gif) / [placed](win64/media/launcher-claude-07-placed.gif) / [png](win64/media/launcher-claude-07.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-07-types.gif) / [placed](win64/media/launcher-codex-07-placed.gif) / [png](win64/media/launcher-codex-07.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-07-types.gif) / [placed](win64/media/launcher-pi-07-placed.gif) / [png](win64/media/launcher-pi-07.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-07-types.gif) / [placed](linux64/media/launcher-claude-07-placed.gif) / [png](linux64/media/launcher-claude-07.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-07-types.gif) / [placed](linux64/media/launcher-codex-07-placed.gif) / [png](linux64/media/launcher-codex-07.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-07-types.gif) / [placed](linux64/media/launcher-pi-07-placed.gif) / [png](linux64/media/launcher-pi-07.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-07-types.gif) / [placed](osxarm64/media/launcher-claude-07-placed.gif) / [png](osxarm64/media/launcher-claude-07.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-07-types.gif) / [placed](osxarm64/media/launcher-codex-07-placed.gif) / [png](osxarm64/media/launcher-codex-07.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-07-types.gif) / [placed](osxarm64/media/launcher-pi-07-placed.gif) / [png](osxarm64/media/launcher-pi-07.png) |

#### Media 20

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-08-types.gif) / [group](win64/media/launcher-claude-08-group.gif) / [png](win64/media/launcher-claude-08.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-08-types.gif) / [group](win64/media/launcher-codex-08-group.gif) / [png](win64/media/launcher-codex-08.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-08-types.gif) / [group](win64/media/launcher-pi-08-group.gif) / [png](win64/media/launcher-pi-08.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-08-types.gif) / [group](linux64/media/launcher-claude-08-group.gif) / [png](linux64/media/launcher-claude-08.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-08-types.gif) / [group](linux64/media/launcher-codex-08-group.gif) / [png](linux64/media/launcher-codex-08.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-08-types.gif) / [group](linux64/media/launcher-pi-08-group.gif) / [png](linux64/media/launcher-pi-08.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-08-types.gif) / [group](osxarm64/media/launcher-claude-08-group.gif) / [png](osxarm64/media/launcher-claude-08.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-08-types.gif) / [group](osxarm64/media/launcher-codex-08-group.gif) / [png](osxarm64/media/launcher-codex-08.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-08-types.gif) / [group](osxarm64/media/launcher-pi-08-group.gif) / [png](osxarm64/media/launcher-pi-08.png) |

#### Media 21

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-09-types.gif) / [output](win64/media/launcher-claude-09-output.gif) / [png](win64/media/launcher-claude-09.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-09-types.gif) / [output](win64/media/launcher-codex-09-output.gif) / [png](win64/media/launcher-codex-09.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-09-types.gif) / [output](win64/media/launcher-pi-09-output.gif) / [png](win64/media/launcher-pi-09.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-09-types.gif) / [output](linux64/media/launcher-claude-09-output.gif) / [png](linux64/media/launcher-claude-09.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-09-types.gif) / [output](linux64/media/launcher-codex-09-output.gif) / [png](linux64/media/launcher-codex-09.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-09-types.gif) / [output](linux64/media/launcher-pi-09-output.gif) / [png](linux64/media/launcher-pi-09.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-09-types.gif) / [output](osxarm64/media/launcher-claude-09-output.gif) / [png](osxarm64/media/launcher-claude-09.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-09-types.gif) / [output](osxarm64/media/launcher-codex-09-output.gif) / [png](osxarm64/media/launcher-codex-09.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-09-types.gif) / [output](osxarm64/media/launcher-pi-09-output.gif) / [png](osxarm64/media/launcher-pi-09.png) |

#### Media 22

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-10-types.gif) / [output](win64/media/launcher-claude-10-output.gif) / [png](win64/media/launcher-claude-10.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-10-types.gif) / [output](win64/media/launcher-codex-10-output.gif) / [png](win64/media/launcher-codex-10.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-10-types.gif) / [output](win64/media/launcher-pi-10-output.gif) / [png](win64/media/launcher-pi-10.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-10-types.gif) / [output](linux64/media/launcher-claude-10-output.gif) / [png](linux64/media/launcher-claude-10.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-10-types.gif) / [output](linux64/media/launcher-codex-10-output.gif) / [png](linux64/media/launcher-codex-10.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-10-types.gif) / [output](linux64/media/launcher-pi-10-output.gif) / [png](linux64/media/launcher-pi-10.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-10-types.gif) / [output](osxarm64/media/launcher-claude-10-output.gif) / [png](osxarm64/media/launcher-claude-10.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-10-types.gif) / [output](osxarm64/media/launcher-codex-10-output.gif) / [png](osxarm64/media/launcher-codex-10.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-10-types.gif) / [output](osxarm64/media/launcher-pi-10-output.gif) / [png](osxarm64/media/launcher-pi-10.png) |

#### Media 23

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-11-types.gif) / [output](win64/media/launcher-claude-11-output.gif) / [png](win64/media/launcher-claude-11.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-11-types.gif) / [output](win64/media/launcher-codex-11-output.gif) / [png](win64/media/launcher-codex-11.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-11-types.gif) / [output](win64/media/launcher-pi-11-output.gif) / [png](win64/media/launcher-pi-11.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-11-types.gif) / [output](linux64/media/launcher-claude-11-output.gif) / [png](linux64/media/launcher-claude-11.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-11-types.gif) / [output](linux64/media/launcher-codex-11-output.gif) / [png](linux64/media/launcher-codex-11.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-11-types.gif) / [output](linux64/media/launcher-pi-11-output.gif) / [png](linux64/media/launcher-pi-11.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-11-types.gif) / [output](osxarm64/media/launcher-claude-11-output.gif) / [png](osxarm64/media/launcher-claude-11.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-11-types.gif) / [output](osxarm64/media/launcher-codex-11-output.gif) / [png](osxarm64/media/launcher-codex-11.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-11-types.gif) / [output](osxarm64/media/launcher-pi-11-output.gif) / [png](osxarm64/media/launcher-pi-11.png) |

#### Media 24

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-12-types.gif) / [output](win64/media/launcher-claude-12-output.gif) / [png](win64/media/launcher-claude-12.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-12-types.gif) / [output](win64/media/launcher-codex-12-output.gif) / [png](win64/media/launcher-codex-12.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-12-types.gif) / [output](win64/media/launcher-pi-12-output.gif) / [png](win64/media/launcher-pi-12.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-12-types.gif) / [output](linux64/media/launcher-claude-12-output.gif) / [png](linux64/media/launcher-claude-12.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-12-types.gif) / [output](linux64/media/launcher-codex-12-output.gif) / [png](linux64/media/launcher-codex-12.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-12-types.gif) / [output](linux64/media/launcher-pi-12-output.gif) / [png](linux64/media/launcher-pi-12.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-12-types.gif) / [output](osxarm64/media/launcher-claude-12-output.gif) / [png](osxarm64/media/launcher-claude-12.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-12-types.gif) / [output](osxarm64/media/launcher-codex-12-output.gif) / [png](osxarm64/media/launcher-codex-12.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-12-types.gif) / [output](osxarm64/media/launcher-pi-12-output.gif) / [png](osxarm64/media/launcher-pi-12.png) |

#### Media 25

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-13-types.gif) / [output](win64/media/launcher-claude-13-output.gif) / [png](win64/media/launcher-claude-13.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-13-types.gif) / [output](win64/media/launcher-codex-13-output.gif) / [png](win64/media/launcher-codex-13.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-13-types.gif) / [output](win64/media/launcher-pi-13-output.gif) / [png](win64/media/launcher-pi-13.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-13-types.gif) / [output](linux64/media/launcher-claude-13-output.gif) / [png](linux64/media/launcher-claude-13.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-13-types.gif) / [output](linux64/media/launcher-codex-13-output.gif) / [png](linux64/media/launcher-codex-13.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-13-types.gif) / [output](linux64/media/launcher-pi-13-output.gif) / [png](linux64/media/launcher-pi-13.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-13-types.gif) / [output](osxarm64/media/launcher-claude-13-output.gif) / [png](osxarm64/media/launcher-claude-13.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-13-types.gif) / [output](osxarm64/media/launcher-codex-13-output.gif) / [png](osxarm64/media/launcher-codex-13.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-13-types.gif) / [output](osxarm64/media/launcher-pi-13-output.gif) / [png](osxarm64/media/launcher-pi-13.png) |

#### Media 26

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-14-types.gif) / [instruction](win64/media/launcher-claude-14-instruction.gif) / [placed](win64/media/launcher-claude-14-placed.gif) / [png](win64/media/launcher-claude-14.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-14-types.gif) / [instruction](win64/media/launcher-codex-14-instruction.gif) / [placed](win64/media/launcher-codex-14-placed.gif) / [png](win64/media/launcher-codex-14.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-14-types.gif) / [instruction](win64/media/launcher-pi-14-instruction.gif) / [placed](win64/media/launcher-pi-14-placed.gif) / [png](win64/media/launcher-pi-14.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-14-types.gif) / [instruction](linux64/media/launcher-claude-14-instruction.gif) / [placed](linux64/media/launcher-claude-14-placed.gif) / [png](linux64/media/launcher-claude-14.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-14-types.gif) / [instruction](linux64/media/launcher-codex-14-instruction.gif) / [placed](linux64/media/launcher-codex-14-placed.gif) / [png](linux64/media/launcher-codex-14.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-14-types.gif) / [instruction](linux64/media/launcher-pi-14-instruction.gif) / [placed](linux64/media/launcher-pi-14-placed.gif) / [png](linux64/media/launcher-pi-14.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-14-types.gif) / [instruction](osxarm64/media/launcher-claude-14-instruction.gif) / [placed](osxarm64/media/launcher-claude-14-placed.gif) / [png](osxarm64/media/launcher-claude-14.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-14-types.gif) / [instruction](osxarm64/media/launcher-codex-14-instruction.gif) / [placed](osxarm64/media/launcher-codex-14-placed.gif) / [png](osxarm64/media/launcher-codex-14.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-14-types.gif) / [instruction](osxarm64/media/launcher-pi-14-instruction.gif) / [placed](osxarm64/media/launcher-pi-14-placed.gif) / [png](osxarm64/media/launcher-pi-14.png) |

#### Media 27

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](win64/media/launcher-claude-15-types.gif) / [instruction](win64/media/launcher-claude-15-instruction.gif) / [refused](win64/media/launcher-claude-15-refused.gif) / [png](win64/media/launcher-claude-15.png) |
| **win64** | `codex` | [types](win64/media/launcher-codex-15-types.gif) / [instruction](win64/media/launcher-codex-15-instruction.gif) / [refused](win64/media/launcher-codex-15-refused.gif) / [png](win64/media/launcher-codex-15.png) |
| **win64** | `pi` | [types](win64/media/launcher-pi-15-types.gif) / [instruction](win64/media/launcher-pi-15-instruction.gif) / [refused](win64/media/launcher-pi-15-refused.gif) / [png](win64/media/launcher-pi-15.png) |
| **linux64** | `claude` | [types](linux64/media/launcher-claude-15-types.gif) / [instruction](linux64/media/launcher-claude-15-instruction.gif) / [refused](linux64/media/launcher-claude-15-refused.gif) / [png](linux64/media/launcher-claude-15.png) |
| **linux64** | `codex` | [types](linux64/media/launcher-codex-15-types.gif) / [instruction](linux64/media/launcher-codex-15-instruction.gif) / [refused](linux64/media/launcher-codex-15-refused.gif) / [png](linux64/media/launcher-codex-15.png) |
| **linux64** | `pi` | [types](linux64/media/launcher-pi-15-types.gif) / [instruction](linux64/media/launcher-pi-15-instruction.gif) / [refused](linux64/media/launcher-pi-15-refused.gif) / [png](linux64/media/launcher-pi-15.png) |
| **osxarm64** | `claude` | [types](osxarm64/media/launcher-claude-15-types.gif) / [instruction](osxarm64/media/launcher-claude-15-instruction.gif) / [refused](osxarm64/media/launcher-claude-15-refused.gif) / [png](osxarm64/media/launcher-claude-15.png) |
| **osxarm64** | `codex` | [types](osxarm64/media/launcher-codex-15-types.gif) / [instruction](osxarm64/media/launcher-codex-15-instruction.gif) / [refused](osxarm64/media/launcher-codex-15-refused.gif) / [png](osxarm64/media/launcher-codex-15.png) |
| **osxarm64** | `pi` | [types](osxarm64/media/launcher-pi-15-types.gif) / [instruction](osxarm64/media/launcher-pi-15-instruction.gif) / [refused](osxarm64/media/launcher-pi-15-refused.gif) / [png](osxarm64/media/launcher-pi-15.png) |

<!-- media:end -->

### Timings

Seconds each scenario took (the sum of its steps), per platform and harness; written by runToolsLocal after every run.

<!-- timings:start -->

| Scenario | linux64 claude | linux64 codex | linux64 pi | osxarm64 claude | osxarm64 codex | osxarm64 pi | win64 claude | win64 codex | win64 pi |
|---|---|---|---|---|---|---|---|---|---|
| H1 | 28.4 s | 31.6 s | 23.6 s | 47.2 s | 27.4 s | 31.3 s | 29.0 s | 54.3 s | 22.4 s |
| H2 | 33.9 s | 23.0 s | 22.7 s | 50.1 s | 34.5 s | 30.4 s | 29.2 s | 46.8 s | 23.3 s |
| H3 | 20.8 s | 23.1 s | 17.0 s | 31.8 s | 34.0 s | 28.4 s | 24.9 s | 22.5 s | 18.7 s |
| T1 | 33.7 s | 33.1 s | 25.0 s | 33.3 s | 45.9 s | 32.7 s | 23.2 s | 28.4 s | 17.9 s |
| T2 | 45.7 s | 57.2 s | 38.3 s | 45.5 s | 55.3 s | 49.9 s | 45.7 s | 65.6 s | 36.8 s |
| T3 | 37.3 s | 54.2 s | 33.2 s | 43.7 s | 56.8 s | 39.2 s | 37.1 s | 56.3 s | 30.6 s |
| T4 | 49.7 s | 104.4 s | 57.6 s | 59.6 s | 73.0 s | 54.7 s | 52.4 s | 73.4 s | 44.2 s |
| T5 | 45.4 s | 46.0 s | 30.3 s | 37.9 s | 39.9 s | 33.5 s | 34.5 s | 37.7 s | 48.9 s |
| T6 | 21.4 s | 30.6 s | 23.4 s | 34.1 s | 36.2 s | 26.4 s | 22.4 s | 28.3 s | 17.1 s |
| T7 | 21.8 s | 30.1 s | 21.6 s | 28.8 s | 36.5 s | 26.4 s | 21.9 s | 28.3 s | 19.6 s |
| T8 | 91.2 s | 106.1 s | 66.8 s | 115.4 s | 135.8 s | 63.9 s | 41.0 s | 85.6 s | 28.2 s |
| T9 | 8.0 s | 8.0 s | 9.5 s | 17.5 s | 17.5 s | 17.4 s | 8.8 s | 8.6 s | 8.6 s |
| T10 | 9.3 s | 9.3 s | 9.4 s | 20.5 s | 20.3 s | 20.0 s | 9.5 s | 9.6 s | 9.3 s |
| T11 | 8.6 s | 8.6 s | 9.1 s | 17.6 s | 17.6 s | 17.5 s | 8.0 s | 8.2 s | 8.2 s |
| T12 | 9.0 s | 8.9 s | 8.7 s | 17.7 s | 17.6 s | 17.6 s | 8.1 s | 8.1 s | 7.9 s |
| T13 | 9.8 s | 9.3 s | 11.3 s | 19.6 s | 19.2 s | 18.9 s | 10.1 s | 10.1 s | 9.6 s |
| HN | 345.8 s | 472.8 s | 464.1 s | 354.6 s | 431.5 s | 403.1 s | 389.1 s | 340.7 s | 448.5 s |
| HNA | 160.5 s | 378.1 s | 143.9 s | 195.7 s | 212.2 s | 177.1 s | 153.9 s | 198.0 s | 142.2 s |
| HNC | 55.5 s | 122.5 s | 45.8 s | 66.3 s | 95.8 s | 54.1 s | 48.5 s | 73.6 s | 38.4 s |
| C1 | 24.3 s | 36.3 s | 19.4 s | 36.0 s | 46.0 s | 34.1 s | 308.7 s FAIL | 35.3 s | 21.7 s |
| N1 | not measured | not measured | not measured | not measured | not measured | not measured | 23.1 s | 24.9 s | 18.5 s |
| **total** | 17.7 min (20 of 21) | 26.6 min (20 of 21) | 18.0 min (20 of 21) | 21.2 min (20 of 21) | 24.2 min (20 of 21) | 19.6 min (20 of 21) | 22.2 min (21 of 21) | 20.7 min (21 of 21) | 17.0 min (21 of 21) |
| measured | 2026-11-29 sri-MS-A2 | 2026-11-29 sri-MS-A2 | 2026-11-29 sri-MS-A2 | 2026-11-29 mini | 2026-11-29 mini | 2026-11-29 mini | 2026-12-09 I9PC | 2026-12-11 I9PC | 2026-12-09 I9PC |

<!-- timings:end -->
