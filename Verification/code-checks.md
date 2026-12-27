# Code checks: shape, proof and function shape

Made on 2026-12-25 from the checking tools' own reports (commit b198c9e511). They check the Launcher's internal development variant,
which has a Lean4 port beside its C#. **They do not measure the published `runArshuLauncher.cs` itself**, and the Lean4
source is not published. What the published Launcher does on screen is in the [verification index](README.md).

| Check | What it asks | Result |
|---|---|---|
| Shape | Does the Lean4 port keep the same structure as the C#? | **PASS** (Launcher: PASS, 0 failing audits) |
| Proof | How much of the port is formally proved, with no unfinished or assumed proofs? | **PASS** |
| Function shape | Do the Lean4 functions and their C# counterparts agree, and the tools with each other? | **PASS** |

## Proof, the Launcher

| Measure | Value |
|---|---|
| Pure functions with a proof | 12 of 14 |
| Theorems that hold for all inputs (all tools' libraries it uses) | 2330 |
| Unfinished or assumed proofs (sorry, admit, axiom) | 0 |
| Trivial theorems | 0 |
| Effect functions (files, network, processes) with a proof | 4 of 14 |

## Function shape, the Launcher

| Measure | Value |
|---|---|
| Lean4 functions with a C# counterpart of the same name | 21 of 43 (the rest are library substitutes or C) |
| C# methods with no Lean4 function (host code) | 1475 of 1496 |

## Open improvements, all tools

| Id | What | Open |
|---|---|---|
| I1 | Pure defs no universal theorem uses (not an asset or constant) | 2 |
| I2 | Proved pure defs no differential test pins to the csharp | 26 |
| I3 | Complex effect defs that call no pure def of the port (logic inside effect code) | 4 |
| I4 | Effect defs of a risky kind (network, file system, process) that no test pins | 10 |
| I6 | Effect defs with a decision on pure values still inline (a connective, an if or match used as a value, a comparison of two values gating an effect, an if inside a string interpolation; on a line with no effect bind), not already in I3 | 2 |
| L5 | csharp methods whose parameters differ from their lean4 def (count, names or order) | 289 |
