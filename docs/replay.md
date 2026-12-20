# Replaying the Lean verification

## Inputs

The [OpenAI revision](https://github.com/openai/math/tree/25d68c071b4859f800ddbe07a3d51f37830104d2) provides the [challenge statement](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/ComparatorChallenges/BSD.lean) and [proof](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/OAI/NumberTheory/BSD/WeakBSD.lean). This project targets only `WeierstrassCurve.Affine.Rat.weakBSD`.

RankLens uses two already-built exports supplied by [Andrew Sutherland at MIT](https://math.mit.edu/~drew/openai-bsd/) and the Linux x64 checkers from [Lean v4.37.0-rc2](https://github.com/leanprover/lean4/releases/tag/v4.37.0-rc2). Review the [pinned hashes](../scripts/SHA256SUMS) and [upstream export hashes](https://math.mit.edu/~drew/openai-bsd/exports/SHA256SUMS). The upstream commit identifies the source used by the exporter. This workflow starts from the exported terms and skips building the source.

## Requirements

Use a private working directory on Linux x86-64, including a suitable WSL2 distribution. Install the .NET 10 SDK, Bash, curl, GNU tar, zstd, awk and sha256sum. Allow about 1.85 GB of downloads, 15 GB of free storage and preferably 16 GB of RAM. Keep the data in a Linux filesystem with permission to execute the two binaries.

```sh
bash scripts/prepare-proof.sh
dotnet build -c Release -m:1
dotnet run -c Release --no-build --project src/RankLens -- audit proof-data
dotnet run -c Release --no-build --project src/RankLens -- replay proof-data > result.json 2> checks.log
```

The script accepts an optional directory instead of `proof-data`. It reuses files that pass their checks. Rerun after an interrupted transfer to resume a partial download when the server supports ranges. If a digest fails, inspect the source and local file before removing an invalid partial file or retrying. Keep the pins unchanged unless reviewing a new revision.

`audit` runs only the four size and SHA-256 checks and returns `proofChecked: false`. The `replay` command repeats these checks and then starts the checkers sequentially, with up to five workers per comparison. Each tool's output is collected when it finishes. Expect periods of several minutes without new output. A nonzero process exit means verification did not complete successfully. Exit 137 from a checker may indicate insufficient memory. Close other memory-heavy programs or raise the VM memory limit before retrying.

## Acceptance conditions

| Stage | Required outcome |
| --- | --- |
| Negative control | `con-leche --verified` on the challenge by itself exits 2 and reports `sorryAx` at the intended theorem. |
| First comparison | `con-leche --verified --compare` accepts the solution for the target. |
| Second comparison | `con-ron --verified --compare` independently checks the exported terms and accepts the same target. |

Both comparisons must exit 0, report 457,755 accepted solution declarations in verified mode and print the exact theorem verdict. The control ensures a missing proof is detected. SHA-256 on its own only identifies the inputs. The C# process emits JSON on success. A regular `lab` session always starts without a local verification result. A `lab --proof proof-data` session runs the full procedure before starting the server. It never trusts a previous report.

## What remains trusted

A replay depends on the statement expressing the intended mathematics, the correspondence between source and exports, the underlying logic, checker implementations and host system. The checkers share inputs and assumptions. Use a trusted machine and prevent changes to the directory during verification. Hash checks cannot protect against a hostile host or a file replaced after checking. Review external code before execution and avoid running as root.

The [C# runner](../src/RankLens/ProofReplay.cs) orchestrates the tools. It does not implement a Lean kernel. The independent [curve example](curve.md) relies on modularity, elementary descent, arithmetic estimates and the correctness of its C# implementation. These calculations are outside the Lean theorem being checked.

## Recorded run

On 20 December 2026 the C# runner completed the negative control and both comparisons on Linux x64 in about 4 minutes 34 seconds after the inputs were prepared. Each checker reported 41,487 challenge declarations and 457,755 solution declarations. The runner captures standard output before standard error for each process, so the final verdict may appear above progress messages.

Inspect the [JSON result](evidence/replay.json), [checker log](evidence/checks.log) and [separate curve calculation](evidence/curve.json). These are records of one run. The program never imports them to set verification status.
