# Verification

How the tool is verified: one row per scenario, written by `runToolsLocal` from `CI/launcherScenarios.json` when a scenario ran with a recording. Each platform that ran
keeps its own folder (`win64`, `linux64`, `osxarm64`) with the same table, the scenario pages, the recordings (`media/`) and the seconds each scenario took (`timings.json`).

| # | Task | Document | Media | Result | Date |
|---|------|----------|-------|--------|------|
| 12 | Started without a skill, the launcher puts its terminal (claude, codex or pi starts in it) and the shared browser side by side and the assistant lists what to do (Hacker News, browser, doctor, install, something else). Claude shows an arrow-key menu; codex and pi print a list and wait for typed input. | [12](12-launcher-without-skill.md) | [media](#media-12) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 13 | Choosing `joint-launcher-doctor` in the menu runs the launcher's doctor and explains each problem with its fix; nothing is changed. | [13](13-menu-doctor.md) | [media](#media-13) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 14 | Choosing `joint-launcher-install` checks what the session still needs (terminal, browser, Node.js, Playwright) and asks before installing anything. | [14](14-menu-install.md) | [media](#media-14) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 15 | Choosing `joint-browser` attaches Playwright to the shared browser; "open news.ycombinator.com" then opens Hacker News in the shared window. | [15](15-menu-joint-browser.md) | [media](#media-15) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 16 | Started from inside a harness (claude, codex or pi typed in a plain terminal, then asked to run the launcher), the launcher puts the harness's terminal on the left and the shared browser on the right. | [16](16-launcher-in-harness.md) | [media](#media-16) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 17 | `--skill joint-browser --skillargs "open news.ycombinator.com"` starts the harness on that skill with that request; no menu, and Hacker News opens in the shared window. | [17](17-skill-and-args.md) | [media](#media-17) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 18 | `--position bottom:top --ratio 1:2` places the terminal and the browser with the terminal at the bottom and the browser above it, in the ratio 1:2. | [18](18-position-bottom-top.md) | [media](#media-18) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 19 | `--position top:bottom --ratio 1:4` places the terminal and the browser with the terminal at the top and the browser below it, in the ratio 1:4. | [19](19-position-top-bottom.md) | [media](#media-19) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 20 | `--group "Sprint 42"` tracks the launch in that session group; the cost bar names the group. | [20](20-group.md) | [media](#media-20) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-11 |
| 21 | `--help` prints the usage and starts nothing. | [21](21-usage.md) | [media](#media-21) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 22 | `--group "bad/name"` is refused with the rule for group names; nothing starts. | [22](22-bad-group.md) | [media](#media-22) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 23 | `--bogus` is refused by name and the usage follows; nothing starts. | [23](23-unknown-argument.md) | [media](#media-23) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 24 | `--skill` with no name is refused and the usage follows; nothing starts. | [24](24-skill-no-value.md) | [media](#media-24) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 25 | `--doctor --harness <harness>` checks that harness and the rest, and opens no window. | [25](25-doctor-harness.md) | [media](#media-25) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 26 | Inside a harness, `--harness <other>` starts that other harness in a terminal of its own, placed beside the shared browser; the harness the person is in stays where it is. | [26](26-harness-inside-harness.md) | [media](#media-26) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |
| 27 | Inside a harness, `--skill` (and `--skillargs`, `--group`) has nothing to start or record: the launcher says so and opens nothing. | [27](27-skill-inside-harness.md) | [media](#media-27) | recorded (claude, codex, pi); asserted by runToolsLocal | 2026-12-09 |

## Media

<!-- media:start -->

### Media 12

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-01-types.gif) / [opens](media/launcher-claude-01-opens.gif) / [choices](media/launcher-claude-01-choices.gif) / [png](media/launcher-claude-01.png) |
| **win64** | `codex` | [types](media/launcher-codex-01-types.gif) / [opens](media/launcher-codex-01-opens.gif) / [choices](media/launcher-codex-01-choices.gif) / [png](media/launcher-codex-01.png) |
| **win64** | `pi` | [types](media/launcher-pi-01-types.gif) / [opens](media/launcher-pi-01-opens.gif) / [choices](media/launcher-pi-01-choices.gif) / [png](media/launcher-pi-01.png) |

### Media 13

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-02-types.gif) / [opens](media/launcher-claude-02-opens.gif) / [menu](media/launcher-claude-02-menu.gif) / [doctor](media/launcher-claude-02-doctor.gif) / [png](media/launcher-claude-02.png) |
| **win64** | `codex` | [types](media/launcher-codex-02-types.gif) / [opens](media/launcher-codex-02-opens.gif) / [menu](media/launcher-codex-02-menu.gif) / [doctor](media/launcher-codex-02-doctor.gif) / [png](media/launcher-codex-02.png) |
| **win64** | `pi` | [types](media/launcher-pi-02-types.gif) / [opens](media/launcher-pi-02-opens.gif) / [menu](media/launcher-pi-02-menu.gif) / [doctor](media/launcher-pi-02-doctor.gif) / [png](media/launcher-pi-02.png) |

### Media 14

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-03-types.gif) / [opens](media/launcher-claude-03-opens.gif) / [menu](media/launcher-claude-03-menu.gif) / [install](media/launcher-claude-03-install.gif) / [png](media/launcher-claude-03.png) |
| **win64** | `codex` | [types](media/launcher-codex-03-types.gif) / [opens](media/launcher-codex-03-opens.gif) / [menu](media/launcher-codex-03-menu.gif) / [install](media/launcher-codex-03-install.gif) / [png](media/launcher-codex-03.png) |
| **win64** | `pi` | [types](media/launcher-pi-03-types.gif) / [opens](media/launcher-pi-03-opens.gif) / [menu](media/launcher-pi-03-menu.gif) / [install](media/launcher-pi-03-install.gif) / [png](media/launcher-pi-03.png) |

### Media 15

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-04-types.gif) / [opens](media/launcher-claude-04-opens.gif) / [menu](media/launcher-claude-04-menu.gif) / [opens-page](media/launcher-claude-04-opens-page.gif) / [png](media/launcher-claude-04.png) |
| **win64** | `codex` | [types](media/launcher-codex-04-types.gif) / [opens](media/launcher-codex-04-opens.gif) / [menu](media/launcher-codex-04-menu.gif) / [opens-page](media/launcher-codex-04-opens-page.gif) / [png](media/launcher-codex-04.png) |
| **win64** | `pi` | [types](media/launcher-pi-04-types.gif) / [opens](media/launcher-pi-04-opens.gif) / [menu](media/launcher-pi-04-menu.gif) / [opens-page](media/launcher-pi-04-opens-page.gif) / [png](media/launcher-pi-04.png) |

### Media 16

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-05-types.gif) / [instruction](media/launcher-claude-05-instruction.gif) / [placed](media/launcher-claude-05-placed.gif) / [png](media/launcher-claude-05.png) |
| **win64** | `codex` | [types](media/launcher-codex-05-types.gif) / [instruction](media/launcher-codex-05-instruction.gif) / [placed](media/launcher-codex-05-placed.gif) / [png](media/launcher-codex-05.png) |
| **win64** | `pi` | [types](media/launcher-pi-05-types.gif) / [instruction](media/launcher-pi-05-instruction.gif) / [placed](media/launcher-pi-05-placed.gif) / [png](media/launcher-pi-05.png) |

### Media 17

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-05-types.gif) / [opens-page](media/launcher-claude-05-opens-page.gif) / [png](media/launcher-claude-05.png) |
| **win64** | `codex` | [types](media/launcher-codex-05-types.gif) / [opens-page](media/launcher-codex-05-opens-page.gif) / [png](media/launcher-codex-05.png) |
| **win64** | `pi` | [types](media/launcher-pi-05-types.gif) / [opens-page](media/launcher-pi-05-opens-page.gif) / [png](media/launcher-pi-05.png) |

### Media 18

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-06-types.gif) / [placed](media/launcher-claude-06-placed.gif) / [png](media/launcher-claude-06.png) |
| **win64** | `codex` | [types](media/launcher-codex-06-types.gif) / [placed](media/launcher-codex-06-placed.gif) / [png](media/launcher-codex-06.png) |
| **win64** | `pi` | [types](media/launcher-pi-06-types.gif) / [placed](media/launcher-pi-06-placed.gif) / [png](media/launcher-pi-06.png) |

### Media 19

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-07-types.gif) / [placed](media/launcher-claude-07-placed.gif) / [png](media/launcher-claude-07.png) |
| **win64** | `codex` | [types](media/launcher-codex-07-types.gif) / [placed](media/launcher-codex-07-placed.gif) / [png](media/launcher-codex-07.png) |
| **win64** | `pi` | [types](media/launcher-pi-07-types.gif) / [placed](media/launcher-pi-07-placed.gif) / [png](media/launcher-pi-07.png) |

### Media 20

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-08-types.gif) / [group](media/launcher-claude-08-group.gif) / [png](media/launcher-claude-08.png) |
| **win64** | `codex` | [types](media/launcher-codex-08-types.gif) / [group](media/launcher-codex-08-group.gif) / [png](media/launcher-codex-08.png) |
| **win64** | `pi` | [types](media/launcher-pi-08-types.gif) / [group](media/launcher-pi-08-group.gif) / [png](media/launcher-pi-08.png) |

### Media 21

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-09-types.gif) / [output](media/launcher-claude-09-output.gif) / [png](media/launcher-claude-09.png) |
| **win64** | `codex` | [types](media/launcher-codex-09-types.gif) / [output](media/launcher-codex-09-output.gif) / [png](media/launcher-codex-09.png) |
| **win64** | `pi` | [types](media/launcher-pi-09-types.gif) / [output](media/launcher-pi-09-output.gif) / [png](media/launcher-pi-09.png) |

### Media 22

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-10-types.gif) / [output](media/launcher-claude-10-output.gif) / [png](media/launcher-claude-10.png) |
| **win64** | `codex` | [types](media/launcher-codex-10-types.gif) / [output](media/launcher-codex-10-output.gif) / [png](media/launcher-codex-10.png) |
| **win64** | `pi` | [types](media/launcher-pi-10-types.gif) / [output](media/launcher-pi-10-output.gif) / [png](media/launcher-pi-10.png) |

### Media 23

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-11-types.gif) / [output](media/launcher-claude-11-output.gif) / [png](media/launcher-claude-11.png) |
| **win64** | `codex` | [types](media/launcher-codex-11-types.gif) / [output](media/launcher-codex-11-output.gif) / [png](media/launcher-codex-11.png) |
| **win64** | `pi` | [types](media/launcher-pi-11-types.gif) / [output](media/launcher-pi-11-output.gif) / [png](media/launcher-pi-11.png) |

### Media 24

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-12-types.gif) / [output](media/launcher-claude-12-output.gif) / [png](media/launcher-claude-12.png) |
| **win64** | `codex` | [types](media/launcher-codex-12-types.gif) / [output](media/launcher-codex-12-output.gif) / [png](media/launcher-codex-12.png) |
| **win64** | `pi` | [types](media/launcher-pi-12-types.gif) / [output](media/launcher-pi-12-output.gif) / [png](media/launcher-pi-12.png) |

### Media 25

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-13-types.gif) / [output](media/launcher-claude-13-output.gif) / [png](media/launcher-claude-13.png) |
| **win64** | `codex` | [types](media/launcher-codex-13-types.gif) / [output](media/launcher-codex-13-output.gif) / [png](media/launcher-codex-13.png) |
| **win64** | `pi` | [types](media/launcher-pi-13-types.gif) / [output](media/launcher-pi-13-output.gif) / [png](media/launcher-pi-13.png) |

### Media 26

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-14-types.gif) / [instruction](media/launcher-claude-14-instruction.gif) / [placed](media/launcher-claude-14-placed.gif) / [png](media/launcher-claude-14.png) |
| **win64** | `codex` | [types](media/launcher-codex-14-types.gif) / [instruction](media/launcher-codex-14-instruction.gif) / [placed](media/launcher-codex-14-placed.gif) / [png](media/launcher-codex-14.png) |
| **win64** | `pi` | [types](media/launcher-pi-14-types.gif) / [instruction](media/launcher-pi-14-instruction.gif) / [placed](media/launcher-pi-14-placed.gif) / [png](media/launcher-pi-14.png) |

### Media 27

| OS | Harness | Links |
|----|---------|-------|
| **win64** | `claude` | [types](media/launcher-claude-15-types.gif) / [instruction](media/launcher-claude-15-instruction.gif) / [refused](media/launcher-claude-15-refused.gif) / [png](media/launcher-claude-15.png) |
| **win64** | `codex` | [types](media/launcher-codex-15-types.gif) / [instruction](media/launcher-codex-15-instruction.gif) / [refused](media/launcher-codex-15-refused.gif) / [png](media/launcher-codex-15.png) |
| **win64** | `pi` | [types](media/launcher-pi-15-types.gif) / [instruction](media/launcher-pi-15-instruction.gif) / [refused](media/launcher-pi-15-refused.gif) / [png](media/launcher-pi-15.png) |

<!-- media:end -->

## Timings

Seconds each scenario took (the sum of its steps), per platform and harness; written by runToolsLocal after every run.

<!-- timings:start -->

| Scenario | win64 claude | win64 codex | win64 pi |
|---|---|---|---|
| H1 | 29.0 s | 54.3 s | 22.4 s |
| H2 | 29.2 s | 46.8 s | 23.3 s |
| H3 | 24.9 s | 22.5 s | 18.7 s |
| T1 | 23.2 s | 28.4 s | 17.9 s |
| T2 | 45.7 s | 65.6 s | 36.8 s |
| T3 | 37.1 s | 56.3 s | 30.6 s |
| T4 | 52.4 s | 73.4 s | 44.2 s |
| T5 | 34.5 s | 37.7 s | 48.9 s |
| T6 | 22.4 s | 28.3 s | 17.1 s |
| T7 | 21.9 s | 28.3 s | 19.6 s |
| T8 | 41.0 s | 85.6 s | 28.2 s |
| T9 | 8.8 s | 8.6 s | 8.6 s |
| T10 | 9.5 s | 9.6 s | 9.3 s |
| T11 | 8.0 s | 8.2 s | 8.2 s |
| T12 | 8.1 s | 8.1 s | 7.9 s |
| T13 | 10.1 s | 10.1 s | 9.6 s |
| HN | 389.1 s | 340.7 s | 448.5 s |
| HNA | 153.9 s | 198.0 s | 142.2 s |
| HNC | 48.5 s | 73.6 s | 38.4 s |
| C1 | 308.7 s FAIL | 35.3 s | 21.7 s |
| N1 | 23.1 s | 24.9 s | 18.5 s |
| **total** | 22.2 min (21 of 21) | 20.7 min (21 of 21) | 17.0 min (21 of 21) |
| measured | 2026-12-09 I9PC | 2026-12-11 I9PC | 2026-12-09 I9PC |

<!-- timings:end -->
