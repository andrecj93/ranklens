# RankLens

**Can you tell an exact zero from a very small number?**

The [LMFDB reliability note](https://www.lmfdb.org/L/2/13888/1.1/c1/0/8/Reliability)
records two possibilities for the analytic rank of one elliptic curve, **2 or 4**.
RankLens computes two bounds in C#. Switch on Birch and Swinnerton-Dyer (BSD)
rank equality to see why only **4** remains possible.

[Português](docs/pt-PT.md) · [Curve calculation](docs/curve.md) · [Proof replay](docs/replay.md) · [Congruent numbers](docs/congruent.md)

## Experimental wave and catalogue tools

The [research directory](research/README.md) contains a separate .NET 10 solution. Compare [two C# wave models with a plasma simulator](research/Plasma/README.md), explore energy transfer in an isolated triad, reproduce a fixed-output enumeration benchmark, and cross-check dated Waterloo and ICARM records. The enumeration filter and dynamic simulation work independently of the rank equality. Both offline interfaces are in Portuguese.

```sh
cd research
dotnet run -c Release --project Plasma -- export Plasma RankLensPlasma.html
dotnet run -c Release --project Explorer -- Sweep/signs.tsv Sweep/report.json Waves/reference/regression.csv RankLensLab.html
```

Open the generated files locally. The original RankLens commands below run from the repository root.

## Try it locally

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
Run this command from the project root on Windows, macOS or Linux.

```sh
dotnet run -c Release --project src/RankLens -- lab
```

Open [127.0.0.1:5187](http://127.0.0.1:5187/). The lab runs locally and detects Portuguese or English. No sign-in, API key, external packages or proof download is needed for the examples. Stop with Ctrl+C.

For a workshop, generate one portable HTML file. The recipient only needs a browser with JavaScript. The file embeds calculations for the curve and areas 1 through 200. It always reports that no proof was replayed in the browser.

```sh
dotnet run -c Release --project src/RankLens -- export RankLens.html
```

## What the proof changes

For the fixed curve [234446.a1](https://www.lmfdb.org/EllipticCurve/Q/234446/a/1), try turning off **Apply the BSD rank equality**. The C# results stay the same.

| Computation | Result |
| --- | --- |
| Check independence of four rational points by descent | Algebraic rank ≥ 4 |
| Enclose the completed fourth derivative using 10,240 Fourier coefficients, 320 intervals and an error bound | Analytic rank ≤ 4 |
| Apply rank equality to the two bounds | Both ranks equal 4, hence L″(E, 1) = 0 exactly |

The program never reads the rank from the website. Review the [argument and rounding bounds](docs/curve.md) beside the [C# implementation](src/RankLens/RankCertificate.cs). This is a worked case, with no claim of priority or general rank calculator.

A second example makes the distinction between **existence** and **finding a solution** tangible. Try areas 1, 157 and 194. For 194, a bounded search finds no sides. Tunnell’s counts give 40 and 20. The equality 40 = 2 × 20, together with rank BSD, establishes existence. See the [mathematical details](docs/congruent.md).

```sh
dotnet run -c Release --project src/RankLens -- curve
dotnet run -c Release --project src/RankLens -- area 194
```

Both commands print JSON. To reuse the calculations, reference `src/RankLens/RankLens.csproj` from a .NET 10 project.

```csharp
using RankLens;

var curve = RankCertificate.Compute();
Console.WriteLine(curve.RankAssumingBsd);       // 4
var result = CongruentNumbers.Decide(194);
Console.WriteLine(result.IsCongruent);         // True, using rank BSD
Console.WriteLine(result.RequiresBsd);         // True for this counting argument
```

## Recheck the formal proof

The examples use the [published rank equality over the rationals](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md)
as a mathematical input. A separate Linux x64 path runs two external Lean checkers on the exports hosted by [Andrew Sutherland at MIT](https://math.mit.edu/~drew/openai-bsd/).
Read the [setup, resource estimates and trust assumptions](docs/replay.md) first.

```sh
bash scripts/prepare-proof.sh
dotnet run -c Release --project src/RankLens -- replay proof-data
```

The [recorded run](docs/replay.md#recorded-run) includes the raw checker output and JSON reports. Both checkers accepted the target and the incomplete challenge failed as expected.

The C# runner checks file sizes and SHA-256 digests, requires the incomplete challenge to fail for the expected reason, then requires both checkers to accept the exact target. Use `lab --proof proof-data` in place of `replay proof-data` to launch a lab with that process's own verification status.

The result concerns the Lean theorem `WeierstrassCurve.Affine.Rat.weakBSD`. The refined leading-coefficient formula over the rationals is outside its scope. The C# calculations have separate tests and mathematical arguments. This independent educational project is unaffiliated with OpenAI, MIT and the LMFDB.

## Test and contribute

```sh
dotnet build -c Release -m:1
dotnet run --no-build -c Release --project tests/RankLens.Tests
```

The test executable compares counts with exhaustive enumeration for areas 1–500, checks exact witnesses and rank bounds, and rejects altered files and malformed verifier output. The large proof replay is opt-in. No jobs run on a schedule.

Contributions with additional worked curves, independent checks of the error bounds, accessibility improvements and classroom exercises are welcome. Include a reproducible test and identify which mathematical assumptions your result needs.

[MIT license](LICENSE) for RankLens. The external proof, checkers and data retain their respective terms.
