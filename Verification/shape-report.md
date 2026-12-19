[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Structure](structure-report.md) › Shape

# Shape

Shape verification compares the *outline* of the C# program with the Lean4 copy it is checked against: the pieces that exist, how they connect, and whether anything is unused or missing. It says nothing about behaviour; nothing is run.

**Result: PASS** for all 9 tools (made 2026-12-19).

| Tool | Result | Failing checks | Advisory notes |
|---|---|--:|--:|
| Launcher | **PASS** | 0 | 955 |
| Launcher, web page version | **PASS** | 0 | 957 |
| Capture host (screenshots, video) | **PASS** | 0 | 794 |
| Editor | **PASS** | 0 | 794 |
| Control panel | **PASS** | 0 | 706 |
| Cost bar | **PASS** | 0 | 602 |
| Shared core | **PASS** | 0 | 3,630 |
| Build tool | **PASS** | 0 | 210 |
| Deploy tool | **PASS** | 0 | 124 |

## The checks, in plain words

Each tool is put through these checks. A gated check must be clean or the whole run fails. An advisory check only lists things for the developers to look at; it never fails the run. The advisory notes in the table above are the findings of the advisory checks.

- **Matching folders and files** (gated): The Lean4 and C# folders and files match one to one by name.
- **Dead code** (gated): Every piece of code is used somewhere; nothing is declared and never called.
- **Pure stays pure** (gated): A C# method whose Lean4 twin is pure uses no files, network, processes, clock or other effects.
- **Generated files** (gated): Files made by a generator are exactly what the generator writes now.
- **Same owner and same members** (gated): Each type and method has a Lean4 twin by name, with the same fields, cases and result kind (a value, an optional value or a value-or-error).
- **The effect boundary** (gated): The methods that mark where deciding ends and acting begins exist in both copies, are pure on the Lean4 side and do no effect directly.
- **No silent fallbacks** (gated): No quiet default value and no error swallowed in the C#, and an empty argument is passed only where the Lean4 passes the same.
- **Copies of shared text** (gated): A skill embedded in several tools is identical in every copy.
- **Everything is built and ordered** (gated): Every Lean4 file is part of the build, no Lean4 definition is declared twice, and the program's steps stay in the same order.
- **Lean4 and C interfaces** (gated): Each Lean4 call into C has a matching C function with the same types, and the other way round; the Lean4 stays within its recorded limits on mutable state, loops and partial functions.
- **Web security text checks** (gated): For the web version: the token size, response rules, authorization refusal and origin check are present in both copies.
- **Function pairing** (gated): Every Lean4 function that should have a C# twin has one (detailed in the Function shape report).
- **Repeated code, size and complexity** (advisory): Repeated stretches of code, forwarding-only methods, long or complex methods, and the size of each side.
- **Order, grouping, types and extras** (advisory): Whether members come in the same order, how helpers are grouped, unmapped field types, and pieces that exist in only one copy.

## What the columns mean

- **Failing checks:** checks that must be clean for the result to pass. It is 0 for every tool.
- **Advisory notes:** observations for the developers, such as C# code that has no Lean4 twin because it only talks to the operating system. They are not failures, and they are reported so that nothing is hidden.

## Examples of what it checks

- Nothing in the program is dead code that no one calls.
- Pure Lean4 functions do not secretly do effects, and the C# twin does not add some.
- Files that are generated are byte-for-byte the same as their source.
- No fallback shortcuts in the C# that the Lean4 copy does not have.
