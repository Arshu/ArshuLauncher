[All reports](verification-report.md) · [Behaviour](behaviour-report.md) · [Structure](structure-report.md)

[Structure](structure-report.md) › Shape

# Shape

Shape verification compares the *outline* of the C# program with the Lean4 copy it is checked against: the pieces that exist, how they connect, and whether anything is unused or missing. It says nothing about behaviour; nothing is run.

**Result: PASS** for all 9 tools (made 2026-12-17).

| Tool | Result | Failing checks | Advisory notes |
|---|---|--:|--:|
| Launcher | **PASS** | 0 | 950 |
| Launcher, web page version | **PASS** | 0 | 952 |
| Capture host (screenshots, video) | **PASS** | 0 | 794 |
| Editor | **PASS** | 0 | 794 |
| Control panel | **PASS** | 0 | 706 |
| Cost bar | **PASS** | 0 | 602 |
| Shared core | **PASS** | 0 | 3,620 |
| Build tool | **PASS** | 0 | 210 |
| Deploy tool | **PASS** | 0 | 124 |

## What the columns mean

- **Failing checks:** checks that must be clean for the result to pass. It is 0 for every tool.
- **Advisory notes:** observations for the developers, such as C# code that has no Lean4 twin because it only talks to the operating system. They are not failures, and they are reported so that nothing is hidden.

## Examples of what it checks

- Nothing in the program is dead code that no one calls.
- Pure Lean4 functions do not secretly do effects, and the C# twin does not add some.
- Files that are generated are byte-for-byte the same as their source.
- No fallback shortcuts in the C# that the Lean4 copy does not have.
