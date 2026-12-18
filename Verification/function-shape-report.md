[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Structure](structure-report.md) › Function shape

# Function shape

Function shape verification takes each function in the Lean4 copy and looks for the C# method with the same name, then compares the parameters they take. It is a *pairing*, not a proof that the two behave identically: that is what the [proofs](proofs-report.md) and [behaviour checks](behaviour-report.md) are for.

**Result: PASS** (made 2026-12-17). Every Lean4 function that should have a C# twin has one.

| Tool | Lean4 functions | With a C# twin of the same name | C# methods in total |
|---|--:|--:|--:|
| Launcher | 43 | 21 | 1,247 |
| Launcher, web page version | 51 | 34 | 1,247 |
| Capture host (screenshots, video) | 396 | 272 | 340 |
| Editor | 327 | 230 | 577 |
| Control panel | 348 | 246 | 259 |
| Cost bar | 294 | 253 | 277 |
| Shared core | 1988 | 1580 | 1,704 |
| Build tool | 167 | 136 | 170 |
| Deploy tool | 90 | 71 | 76 |

## What the numbers mean

- Lean4 functions without a C# twin are not a gap in the pairing when they are library stand-ins or small helpers written in C; the check passes when no function that should be paired is missing.
- Most C# methods have no Lean4 function: they are the "host" code that talks to the operating system, which the Lean4 copy deliberately leaves out.
