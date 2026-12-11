# 20 A session group: the cost bar names it

## What it does
The person names a session group on the command line and has the cost bar started. The launch is recorded under that group and the bar names it, so every session of the group is totalled together.

## Who gets it
Anyone who wants the AI cost of several launches added up under one name.

## Cost
None: naming a group costs nothing; the cost bar only reads what the sessions already spent.

## How to verify
1. Run `dotnet run csharp/Tools/ArshuLauncher/runJointLauncher.cs -- --harness <claude|codex|pi> --group "Sprint 42" --skill joint-browser --skillargs "open news.ycombinator.com, start the AI cost bar"` in a terminal opened in the clone.
2. Expect Hacker News to load in the shared browser window.
3. Expect the cost bar at the bottom of the page to name the group `Sprint 42`; the bar re-reads the cost every 60 s, so a launch's first minute may still show the group of the session before it (`Default`).

## What must NOT happen
The group name is not saved: the next launch without --group is tracked in Default.

## Evidence
- claude: [types](media/launcher-claude-08-types.gif) / [group](media/launcher-claude-08-group.gif) / [png](media/launcher-claude-08.png)
- codex: [types](media/launcher-codex-08-types.gif) / [group](media/launcher-codex-08-group.gif) / [png](media/launcher-codex-08.png)
- pi: [types](media/launcher-pi-08-types.gif) / [group](media/launcher-pi-08-group.gif) / [png](media/launcher-pi-08.png)

Recording: generated 2026-12-11 by runToolsLocal from CI/Scenarios.json (scenario T8): one film of the run, cut between the marks of the steps; only an agent whose every step passed is written.

## Automated check
runToolsLocal `--tool launcher --variant published --scenario T8`: the layout, a page, and the cost bar read from the page naming the group `Sprint 42`.
