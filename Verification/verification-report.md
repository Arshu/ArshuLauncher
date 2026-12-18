# How we know Arshu Launcher works

Arshu Launcher was written by an AI coding assistant (Claude). That is fast, but it means nobody should simply take its word for it. So it is checked in two different ways, and every result is published here, **including anything that fails**.

## The short version

| | The question | The latest result |
|---|---|---|
| [**Behaviour**](behaviour-report.md) | Does it do what it says when someone really uses it? | **155 of 156** recorded scenarios passed (Windows 11, macOS, Ubuntu Linux, with three assistants each). **4,608 of 4,621** automated tests passed, 0 failed. |
| [**Structure**](structure-report.md) | Is the code built the way it was designed? | Shape **passes** for all 9 tools. Proofs **pass**: 14,199 checked statements, 0 unfinished. Function shape **passes**. |

**1 scenario failed** and is named in the [behaviour report](behaviour-report.md). Each check has its own date, because they are not all run at the same moment. They are in the individual reports.

## Working today, not perfect

**"Verified" here means the software passed the checks we wrote, on the dates shown. It does not mean there are no mistakes.** A requirement may be missing or wrong, and so may a check: a scenario nobody thought of, or a test that checks the wrong thing. So the only honest claim is that it works **as far as we know today**.

What happens next: when a problem is found, it is fixed, a check is added so it cannot quietly come back, and these reports are made again with new dates. They will keep changing, and the software should keep getting closer to right. If you find something, please [tell us](https://github.com/Arshu/ArshuLauncher/issues).

## The two kinds of checking

**[Behaviour verification](behaviour-report.md)** looks at what the software *does*. A screen recording shows each feature working on a real computer, and automated tests run the software and compare what happens with what should happen.

**[Structure verification](structure-report.md)** looks at how the software is *built*. A second copy of the program is written in Lean4, a language in which a computer checks every logical step, and the C# code is compared with it. It has three parts: [shape](shape-report.md), [proofs](proofs-report.md) and [function shape](function-shape-report.md).

## Where to go next

| If you want to see... | Open |
|---|---|
| Screen recordings of each feature | [The recordings](README.md) |
| How many automated tests pass | [Tests](tests-report.md) |
| What was mathematically proved | [Proofs](proofs-report.md) |
| Whether the two copies of the program have the same outline | [Shape](shape-report.md) |
| Whether the same functions exist in both copies | [Function shape](function-shape-report.md) |

## More specific limits

- **There is no warranty.** See the [MIT License](../license.html). Use it at your own risk.
- **A check only covers what it looks at.** The structure checks examine the Launcher's internal development version, which has a Lean4 copy beside its C#. They do **not** measure the published `runArshuLauncher.cs` file itself, and the Lean4 source is not published.
- **They are a snapshot.** A change made after a check was run is not covered until the check is run again. These reports were made from commit f793bc0e1f plus changes not yet committed of the checking tools.
- **Some tests are skipped.** 13 of the 4,621 automated tests were not run on the computer that made this report. A skipped test is not counted as a pass.

## How to read a result

| Word | Meaning |
|---|---|
| **PASS** | The check ran and found nothing wrong. |
| **FAIL** | The check ran and found a problem. The reports say what. |
| **Skipped** | The check was not run here. It is not a pass. |
| **Advisory** | A note for the developers. It is not a failure. |
