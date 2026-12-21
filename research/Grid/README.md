# Exact searches for resonant wave pairs

Suppose a researcher has chosen a particular wave vector K and wants to find every pair of modes that can resonate with it on a finite grid. This project solves that discrete problem for the idealized periodic Charney–Hasegawa–Mima equation on a square domain, with a nonnegative rational inverse squared deformation radius F. The original commands use F = 0. It provides exact test data for enumeration code.

**The speedup comes from a polynomial and a modular sieve. Both work independently of BSD.** The result about rational rank discussed in [Waves](../Waves/README.md) concerns extra independent solutions on a direction with unrestricted scale. It does not imply a solution at one specific K and grid size. No claim is made here about scientific priority, prediction accuracy, practical plasma control or savings in a deployed application.

## Try it

With the .NET 10 SDK, use this directory as the working directory. All commands print JSON. The list command needs no data files.

```sh
dotnet build -c Release -m:1
dotnet run -c Release --no-build -- test
dotnet run -c Release --no-build -- list 16 2 16
dotnet run -c Release --no-build -- list 4477 -1591 5024
dotnet run -c Release --no-build -- list 4477 -1591 5025
dotnet run -c Release --no-build -- bench 352 404 5000 5
```

The general list syntax is `list Kx Ky H`. The output gives each unordered pair U,V once, ordered lexicographically. For K = (16,2), H = 16, the result consists of (1,−8) with (15,10) and (3,−11) with (13,13). For K = (4477,−1591), H = 5025, the pair (1485,−5025) with (2992,3434) is present. It must drop out at H = 5024.

`bench Kx Ky H repetitions` compares the complete grid scan with the sieve, with at least one warm-up per method and alternating measurement order. It reports medians and raw measurements. This command can be costly because the exhaustive algorithm examines a quadratic number of candidates. Prefer `list` for large grids. The implementation uses one thread per search.

To reproduce the catalogue checks, get pages 8–11 of the [Hayat et al. appendix](https://arxiv.org/pdf/1804.03092) with curl and Poppler. Its normalized 472 triples are pinned by SHA-256. These commands use POSIX shell syntax.

```sh
curl -fL https://arxiv.org/pdf/1804.03092 -o paper.pdf
pdftotext -raw -f 8 -l 11 paper.pdf appendix.txt
dotnet run -c Release --no-build -- catalog appendix.txt
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/Grid.dll catalog-bench appendix.txt 1
```

`catalog` uses the 466 distinct **output vectors listed in the paper** as inputs and checks that all returned primitive pairs in the paper's orientation agree with its list. It does not look at K values absent from the appendix. This task is smaller than the original all-output search.

`catalog-bench` additionally runs the full two-dimensional search for the same 466 outputs. For each K it compares both complete pair lists before imposing the article's sign and scale conventions. Times include constructing per-K residue tables, finding candidates, checking the equation and ordering results. They exclude loading the appendix, building the independent reference for comparisons, validation and serialization. One run is the default. Multiple repetitions alternate order.

## Exact model and completeness for a fixed K at F = 0

Use K = (a,b), U = (x,y), V = (a−x,b−y), r = ‖U‖², t = ‖V‖² and s = ‖K‖². The component cutoff H includes both endpoints and applies to all three vectors. Horizontal components must be nonzero. We omit collinear triads and pairs of equal squared norms as in the other wave tests. Listing includes common integer multiples and flags each pair whose four input coordinates have gcd 1 as primitive.

In this model the frequency is proportional to the horizontal component divided by the squared norm. Eliminating the denominators gives the exact equation

$$
F_x(y)=a r t-s\bigl(x t+(a-x)r\bigr)=0.
$$

1. The domain for U is the intersection of the grid and the grid translated by K. Both methods visit only the half satisfying U ≤ V lexicographically. For each x the remaining y interval is contiguous.
2. With x fixed this polynomial in y is quartic with leading coefficient a. For each small prime p not dividing a, tabulate the at most four roots modulo p for each residue of x. The test acts on the cleared polynomial even when some norms vanish modulo p.
3. Intersect the root conditions. Given a surviving progression starting at f with step M, let j be the least nonnegative residue of (root−f) times the inverse of M modulo the next p. Then the next progression starts at f+jM with step Mp. Reject only if that first member exceeds the interval. Different residues give disjoint progressions. A real integer solution must survive every stage.
4. Once the combined step is at least the number of grid rows, each progression has at most one possible y. Apply the same exact check as the baseline. A nonzero remainder modulo 2⁶⁴ proves inequality. For a zero remainder the predicate recomputes the identity in signed 128-bit arithmetic.
5. The accepted bound 1 ≤ H ≤ 20,000,000 keeps 12H⁵ below the signed 128-bit limit. The product of the original primes from 5 through 47 is 102481630431415235. The product skipped because of divisibility by a is at most |a|, so the remaining product always exceeds 2H+1.

The number called `sieveCandidates` counts calls of the final shared predicate. It excludes the work of generating and combining residues. There is no assumption of uniform or independent residues and no universal speedup guarantee.

## Tests

`test` compares both algorithms against a separate whole-square BigInteger oracle on all 2,756 choices of H ≤ 12 and K with nonzero horizontal component. It also checks 2,048 seeded random cases, the four [boundary examples](../Waves/reference/regression.csv), a known two-pair example, a nonprimitive solution beyond the range of naive 64-bit products, and an output for which several small primes must be skipped.

The model and resonance equation follow [Kopp (2017)](https://doi.org/10.1137/16M1077593). The catalogue conventions follow [Hayat et al.](https://doi.org/10.1016/j.cnsns.2019.104896). The sieve here is a separate implementation for fixed outputs.

## Measurements on the reference host

The [complete run for the 466 supplied K values](reference/catalog-bench.json) used .NET 10.0.16 on Debian 13 x64, Release, with tiered compilation disabled. Both versions found the same 504 pairs before restricting to the 472 primitive triples in the published orientation.

| Method | Candidates sent to the shared final predicate | Median wall time, 3 runs |
|---|---:|---:|
| Exhaustive, two dimensions | 17,617,375,542 | 105.580231 s |
| Polynomial sieve | 4,324,205 | 0.3291474 s |

The ratio of median times was about 321. The three observations come from two invocations, with the repetition counts 1 and 2. Run the same command with those counts in sequence to replicate the order. The sample is small and wall-clock measurements include other system activity. The two-dimensional baseline is our own implementation. It does not represent every available algorithm. This benchmark uses selected K values known to yield at least one pair, so timing it against an earlier all-output search would be misleading.

The [five separate samples](reference/samples) use seven repetitions per method per case. Run `bash benchmarks.sh my-results` after a Release build to reproduce them on another host. These cases were chosen to cover a published triple, multiple results, an empty grid result, the appearance of an additional pair at the next cutoff, and a negative horizontal output. They are illustrative, not a random sample. Timings can vary with CPU, runtime, warm-up and system load.

| K | H | Pairs found | Exhaustive median, ms | Sieve median, ms |
|---|---:|---:|---:|---:|
| (352,404) | 5000 | 1 | 292.2064 | 1.2906 |
| (16,2) | 5000 | 2 | 288.8990 | 1.7578 |
| (4477,−1591) | 5024 | 0 | 135.5105 | 0.8570 |
| (4477,−1591) | 5025 | 1 | 135.7794 | 0.8045 |
| (−1375,3460) | 6086 | 1 | 287.4667 | 0.9936 |

## Finite deformation radius

For a square domain with unit fundamental wavenumber, the normalized frequency of a mode (x,y) is proportional to $x/(x^2+y^2+F)$. For a different fundamental wavenumber $k_0$, the code needs $F=1/(R k_0)^2$ where R is the deformation radius. A simulator using the other coordinate in the numerator must swap axes consistently. This comparison assumes the standard CHM dispersion. Changes such as an anisotropic domain, zonal projections or different dispersion laws require a separate derivation. The input integers represent an **exact** rational parameter. Rounding a measured radius to a rational can change whether an exact resonance exists. The method does not enumerate near-resonances or predict energy transfer.

The new commands accept a nonnegative numerator N and a positive denominator D, each at most 2,147,483,647. They use $F=N/D$ and accept unreduced fractions. Leaving out the optional repetition count lists the pairs. Adding it benchmarks the same fixed-output problem against exhaustive enumeration.

```sh
dotnet build -c Release -m:1
dotnet run -c Release --no-build -- finite 3 -4 7 875 1
dotnet run -c Release --no-build -- finite 17 9 18 590 3
dotnet run -c Release --no-build -- finite 2 -3 5 143 5
dotnet run -c Release --no-build -- finite-box 60 875 1
DOTNET_TieredCompilation=0 dotnet bin/Release/net10.0/Grid.dll finite 3 -4 5000 875 1 7
```

With a .NET project reference to Grid, use the same search directly.

```csharp
using RankLens.Grid;

SearchResult result = Resonance.FindFinite(new Wave(3, -4), 7, 875, 1);
foreach (var pair in result.Pairs)
    Console.WriteLine($"{pair.U} + {pair.V} = {result.K}");

Triad[] all = Resonance.PositiveBox(60, 875, 1).ToArray();
```

- `finite Kx Ky H N D` uses the full signed square and a fixed output K. At F = 875, (1,−7) + (2,3) = (3,−4) appears at H = 7 and disappears at H = 6 or at F = 876 with H = 7. At F = 590/3 the pair (3,−9) + (14,18) = (17,9) appears at H = 18.
- `finite-box H N D` visits **every** output with a positive horizontal component within the box and retains only pairs with both input horizontal components positive. It retains vertical reflections and common scales. It breaks ties in equal horizontal components by vertical order. It costs H(2H+1) calls to the fixed-output search and is intended for small boxes. A single fixed-output timing does not measure this all-output task.
- At F = 0, `FindFinite` uses the original exact predicate. At F > 0, dilating a triple by L requires replacing F by $L^2F$ to preserve the same resonance. The `primitive` flag always describes the coordinate gcd and makes no assertion about resonance after dividing coordinates at fixed F.

### Exactness and range

Let $z=a-x$ and use the squared norms r, t, s defined above. Denominators are nonzero since each mode has a nonzero horizontal component. Multiplication by the three denominators and cancellation of the quadratic F term gives

$$
D[a r t-s(x t+z r)] + N[x(r-s)+z(t-s)] = 0.
$$

The modular sieve uses this polynomial without any modular division by norms. The leading quartic coefficient is Da. Primes dividing that coefficient are skipped. The product of primes from 5 to 71 exceeds $9.29\times10^{25}$. Skipped primes have product at most $D|a|$, so even with the maximum supported H and D there are enough to cover the full row width. Every intermediate progression step is below $71(2H+1)$ and fits in a signed 64-bit integer.

The final filter first computes the polynomial modulo $2^{64}$ using deliberate wraparound. It rejects only nonzero residues. For every surviving nondegenerate pair, exact `BigInteger` arithmetic tests the original fractional equality after clearing denominators

$$
(x(Dt+N)+z(Dr+N))(Ds+N)=a(Dr+N)(Dt+N).
$$

### Verification and timing

The [test report](reference/finite/checks.json) records 3,179 additional full-square `BigInteger` comparisons, including a denominator divisible by several sieve primes, an equal-horizontal pair with F = 143/5, and signed outputs. Tests also check invalid inputs, equivalent fractions and the large rescaling above. The full H = 60 scan reproduces the ten per-parameter counts quoted in [Bustamante and Hayat, section 7](https://arxiv.org/pdf/1210.2036). F = 1 is an additional software test. See the [separate analysis of aggregate counts](../Dynamics/README.md#reconciling-the-published-counts) for the unresolved raw candidate discrepancy.

| F | 0 | 1 | 10 | 50 | 175 | 590/3 | 250 | 475 | 875 | 986 | 1075 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Unordered triples | 28 | 6 | 22 | 20 | 26 | 12 | 20 | 20 | 18 | 16 | 20 |

The [18 triples at F = 875](reference/finite/box-875.json) provide a complete small-box reference for this convention. For a separate, deliberately fixed-output [benchmark](reference/finite/875.json) at K = (3,−4), H = 5,000 and F = 875, both methods found exactly the same single pair. Over seven repetitions on .NET 10.0.16, Linux x64, with tiered compilation disabled, the exhaustive search checked 49,965,006 candidates in a median of 376.714 ms. The sieve sent 6,923 candidates to the final predicate and took a median of 1.2249 ms, including filter preparation. This example measures enumeration only and gives no end-to-end simulator performance guarantee.
