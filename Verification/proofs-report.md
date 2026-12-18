[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Structure](structure-report.md) › Proofs

# Proofs

A test shows that one example works. A **proof** shows that *every possible* example works, the way a maths proof shows something is true for all numbers, not just the ones you tried. Here the proofs are written in Lean4, and Lean4 itself checks every step, so a proof cannot quietly skip a step.

**Result: PASS** (made 2026-12-18). 14,190 statements are proved across all tools, with **0 unfinished or assumed proofs**.

## What was proved, tool by tool

Functions come in two kinds. A **pure** function only works out an answer from its input, so it can be proved completely. An **effect** function touches the outside world (files, the network, other programs), so it is harder to prove and is also covered by tests.

| Tool | Pure functions proved | Effect functions proved | Proved statements | Unfinished |
|---|--:|--:|--:|--:|
| Launcher | 12 of 14 | 4 of 14 | 2,210 | 0 |
| Launcher, web page version | 24 of 25 | 3 of 14 | 2,474 | 0 |
| Capture host (screenshots, video) | 230 of 235 | 25 of 116 | 1,334 | 0 |
| Editor | 205 of 217 | 1 of 101 | 1,559 | 0 |
| Control panel | 204 of 210 | 6 of 91 | 944 | 0 |
| Cost bar | 191 of 191 | 4 of 99 | 1,013 | 0 |
| Shared core | 1444 of 1506 | 23 of 410 | 3,675 | 0 |
| Build tool | 127 of 130 | 0 of 31 | 741 | 0 |
| Deploy tool | 60 of 69 | 0 of 19 | 240 | 0 |

## What the numbers mean

- **Proved statements:** theorems Lean4 has checked, each true for all inputs.
- **Unfinished:** a proof that was skipped or assumed instead of shown. It must be 0 to pass.
- **Not everything is proved yet.** For example the Launcher has 12 of 14 pure functions proved and 4 of 14 effect functions proved. The remainder is tracked as 6 open improvement rows in the developers' reports, and is covered by [tests](tests-report.md) meanwhile.

## What a proof does not show

It shows that the *Lean4 copy* follows its stated rules. It does not by itself show that the C# program does the same. The [function shape](function-shape-report.md) pairing and the [behaviour checks](behaviour-report.md) are there for that.
