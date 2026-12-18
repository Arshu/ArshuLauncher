[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

# Structure verification: is it built the way it was designed?

Behaviour checks try examples. Structure checks ask a different question: is the program put together correctly *inside*? To do that, the same program is written a second time in Lean4, a language in which the computer checks every logical step. The C# program that people actually run is then compared with that second copy.

Think of it as an architect's drawing checked against the finished house: the drawing has to match the building, and the drawing's own arithmetic has to be right.

## Result

| Check | The question | Latest result | Date |
|---|---|---|---|
| [Shape](shape-report.md) | Do both copies have the same outline? | **PASS** for all 9 tools | 2026-12-17 |
| [Proofs](proofs-report.md) | Is the Lean4 copy actually proved correct? | **PASS**: 14,190 statements checked, 0 unfinished | 2026-12-18 |
| [Function shape](function-shape-report.md) | Does each function in one copy have a twin in the other? | **PASS** | 2026-12-17 |

## The three parts

**[Shape verification](shape-report.md)** compares the outline of the two copies: which pieces exist, how they connect, and whether anything is dead or missing.

**[Proof verification](proofs-report.md)** checks theorems about the Lean4 copy. A test shows that one example works; a proof shows that *every possible* input works.

**[Function shape verification](function-shape-report.md)** pairs each Lean4 function with the C# method of the same name and compares them.

## What this does not cover

- **Working today, not perfect:** the design the checks compare against may itself be incomplete or wrong, and a check may be missing ([details](verification-report.md#working-today-not-perfect)).
- The checks look at the Launcher's internal development version. They do not measure the published `runJointLauncher.cs` itself.
- The Lean4 source is not published, so these results are reported, not reproducible from this repository.
- A proof shows that the Lean4 copy follows its rules. It does not by itself show that the C# program behaves the same: that is what the [behaviour checks](behaviour-report.md) and the [function shape](function-shape-report.md) pairing are for.
