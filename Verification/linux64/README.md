# Verification

How the tool is verified: one row per scenario, written by `runToolsLocal` from `CI/launcherScenarios.json` when a scenario ran with a recording. Each platform that ran
keeps its own folder (`win64`, `linux64`, `osxarm64`) with the same table, the scenario pages, the recordings (`media/`) and the seconds each scenario took (`timings.json`).

| # | Task | Document | Media | Result | Date |
|---|------|----------|-------|--------|------|
| 15 | Choosing `joint-browser` attaches Playwright to the shared browser; "open news.ycombinator.com" then opens Hacker News in the shared window. | [15](15-menu-joint-browser.md) | [media](#media-15) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-11-20 |
| 20 | `--group "Sprint 42"` tracks the launch in that session group; the cost bar names the group. | [20](20-group.md) | [media](#media-20) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-11-20 |

## Media

<!-- media:start -->

### Media 15

| OS | Harness | Links |
|----|---------|-------|
| **linux64** | `claude` | [types](media/launcher-claude-04-types.gif) / [opens](media/launcher-claude-04-opens.gif) / [menu](media/launcher-claude-04-menu.gif) / [opens-page](media/launcher-claude-04-opens-page.gif) / [png](media/launcher-claude-04.png) |
| **linux64** | `codex` | [types](media/launcher-codex-04-types.gif) / [opens](media/launcher-codex-04-opens.gif) / [menu](media/launcher-codex-04-menu.gif) / [opens-page](media/launcher-codex-04-opens-page.gif) / [png](media/launcher-codex-04.png) |
| **linux64** | `pi` | [types](media/launcher-pi-04-types.gif) / [opens](media/launcher-pi-04-opens.gif) / [menu](media/launcher-pi-04-menu.gif) / [opens-page](media/launcher-pi-04-opens-page.gif) / [png](media/launcher-pi-04.png) |

### Media 20

| OS | Harness | Links |
|----|---------|-------|
| **linux64** | `claude` | [types](media/launcher-claude-08-types.gif) / [group](media/launcher-claude-08-group.gif) / [png](media/launcher-claude-08.png) |
| **linux64** | `codex` | [types](media/launcher-codex-08-types.gif) / [group](media/launcher-codex-08-group.gif) / [png](media/launcher-codex-08.png) |
| **linux64** | `pi` | [types](media/launcher-pi-08-types.gif) / [group](media/launcher-pi-08-group.gif) / [png](media/launcher-pi-08.png) |

<!-- media:end -->

## Timings

Seconds each scenario took (the sum of its steps), per platform and harness; written by runToolsLocal after every run.

<!-- timings:start -->

| Scenario | linux64 codex |
|---|---|
| HN | 472.8 s |
| **total** | 7.9 min (1 of 1) |
| measured | 2026-11-29 sri-MS-A2 |

<!-- timings:end -->
