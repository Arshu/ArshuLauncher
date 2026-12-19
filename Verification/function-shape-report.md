[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Structure](structure-report.md) › Function shape

# Function shape

Function shape verification takes each function in the Lean4 copy and looks for the C# method with the same name, then compares the parameters they take. It is a *pairing*, not a proof that the two behave identically: that is what the [proofs](proofs-report.md) and [behaviour checks](behaviour-report.md) are for.

**Result: PASS** (made 2026-12-19). Every Lean4 function that should have a C# twin has one.

| Tool | Lean4 functions | With a C# twin of the same name | C# methods in total |
|---|--:|--:|--:|
| Launcher | 43 | 21 | 1,252 |
| Launcher, web page version | 51 | 34 | 1,252 |
| Capture host (screenshots, video) | 396 | 272 | 340 |
| Editor | 327 | 230 | 577 |
| Control panel | 348 | 246 | 259 |
| Cost bar | 294 | 253 | 277 |
| Shared core | 1995 | 1585 | 1,709 |
| Build tool | 167 | 136 | 170 |
| Deploy tool | 90 | 71 | 76 |

## The checks, in plain words

A gated check must be clean or the run fails. The others only count things for the developers.

- **Pure functions have a twin** (gated): Every pure Lean4 function (it only works out an answer) has a C# method of the same name, stands in for a library call, or is on a list of known gaps that may only shrink.
- **Effect functions have a twin** (gated): The same for functions that touch the outside world. A function written in C for the operating system counts as its twin.
- **Same parameters at the boundary** (gated): Where deciding meets acting, the C# takes the same parameters as the Lean4, in the same number, with the same names and in the same order.
- **Tools that share code stay equal** (gated): Tools built on the same pieces carry identical copies of them; a difference or a missing piece fails unless it is listed with a reason.
- **Same parameters everywhere** (advisory): The same parameter comparison for every paired method; the differences are a work list.
- **C# without a Lean4 twin** (information): How much the C# adds beyond the Lean4 specification: operating-system glue, test hooks and library wrappers.

## What the numbers mean

- Lean4 functions without a C# twin are not a gap in the pairing when they are library stand-ins or small helpers written in C; the check passes when no function that should be paired is missing.
- Most C# methods have no Lean4 function: they are the "host" code that talks to the operating system, which the Lean4 copy deliberately leaves out.
