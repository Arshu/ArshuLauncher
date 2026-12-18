# How the software is verified

Every Arshu tool and skill is written with an AI coding assistant and checked in two ways. The disclaimer of each repository links here.

## Behaviour Verification

Checks what the software does.

- **Visual Verification.** A screen recording of each feature, made with the C# Launcher (in Claude Desktop and Codex Desktop, and in the terminal) and listed in the repository's Verification Index (`Verification/README.md`) with what it shows, its result and its date. The recordings are being re-made; the index says where that stands.
- **Tests,** where they apply: the unit and scenario tests that run the software and compare what it does with what is expected.

## Structure Verification

Checks how the software is built, against a backing Lean4 implementation of the same program.

- **Shape Verification.** The shape of the C# code is compared with the Lean4 code it is checked against.
- **Proof Verification.** Theorems about the Lean4 code are checked by Lean4. The count of proofs, and of any unfinished or assumed ones, is in the code check report (`Verification/code-checks.md`) once the checks pass.
- **Function Shape Verification.** Each Lean4 function is paired with the C# method of the same name and the pairs are compared.

Other structure checks may be added later; each will be described here.
