[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Behaviour](behaviour-report.md) › Tests

# Tests

Tests are small programs that run the software with a known input and check the answer. Two kinds are reported here.

## Automated tests (made 2026-12-18)

| Tests | Passed | Failed | Skipped |
|--:|--:|--:|--:|
| 4,621 | **4,608** | **0** | 13 |

They cover every tool: the launcher, its web version, the capture host, the editor, the control panel, the cost bar and the shared parts. **Skipped** tests were not run on this computer and are not counted as passes.

### A fix worth knowing about

An earlier run on 2026-12-18 had **1 failing test** out of 4,620. The Launcher's design drawing and its code disagreed about one step (the check on whether the web host can open a session). The drawing was corrected the same day and the whole suite was run again with no failures. It is listed here so you can see that the checks do catch things.

## Scenario tests: the recorded scenarios

Each scenario starts the real Launcher in a real terminal and checks the end state. Passed / failed:

| Computer | Assistant | Passed | Failed | Latest run |
|---|---|--:|--:|---|
| Windows 11 | Claude Code | 17 | 1 | 2026-12-09 |
| Windows 11 | Codex | 18 | 0 | 2026-12-11 |
| Windows 11 | pi | 18 | 0 | 2026-12-09 |
| macOS | Claude Code | 17 | 0 | 2026-11-29 |
| macOS | Codex | 17 | 0 | 2026-11-29 |
| macOS | pi | 17 | 0 | 2026-11-29 |
| Ubuntu Linux | Claude Code | 17 | 0 | 2026-11-29 |
| Ubuntu Linux | Codex | 17 | 0 | 2026-11-29 |
| Ubuntu Linux | pi | 17 | 0 | 2026-11-29 |

### What failed

- **C1: The cost bar is in the browser and names the group.** Failed on Windows 11 with Claude Code on 2026-12-07 (it ran for 309 seconds; the same scenario passed with the other assistants on that computer). It has not been re-run since, so it still counts as a failure here.

Each scenario has its own page with a recording: [the recordings](README.md).
