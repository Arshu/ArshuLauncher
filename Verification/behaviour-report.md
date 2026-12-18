[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

# Behaviour verification: does it do what it says?

This is the check you could do yourself, if you had the time: use the software and see. We did that on real computers and recorded it, and we also let automated tests do the same thing thousands of times.

## Result

- **Screen recordings and scenarios:** 155 of 156 passed. See [the recordings](README.md) and [Tests](tests-report.md).
- **Automated tests:** 4,608 of 4,621 passed, 0 failed, 13 skipped. See [Tests](tests-report.md).

## The two parts

### 1. Visual verification: watch it work

Each feature of the Launcher is run for real: it opens a terminal and a browser side by side, a person (or an assistant) asks it to do something, and the whole screen is recorded. A scenario passes only when the result on screen matches what was expected. The same scenarios are run on **Windows 11, macOS and Ubuntu Linux**, with each of the three assistants the Launcher supports (Claude Code, Codex and pi).

[Open the recordings](README.md): one row for each scenario, with what it shows, whether it passed, and the date.

### 2. Tests: let the computer check, thousands of times

A test is a small program that runs a piece of the software with a known input and checks that the answer is the expected one. Tests are fast, so there are thousands of them, and they are re-run whenever the software changes. That catches the small mistakes a person watching a recording would miss.

[See the test results](tests-report.md).

## What failed

- **C1: The cost bar is in the browser and names the group.** Failed on Windows 11 with Claude Code on 2026-12-07 (it ran for 309 seconds; the same scenario passed with the other assistants on that computer). It has not been re-run since, so it still counts as a failure here.

## What this does not cover

**Working today, not perfect:** a scenario or a test may be missing or wrong, so a pass means "works in the cases we thought of". New cases are added as problems are found ([details](verification-report.md#working-today-not-perfect)).

Behaviour checks show that the examples we tried work. They cannot show that every possible situation works. That is the job of [structure verification](structure-report.md).
