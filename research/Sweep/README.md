# Find curves worth searching for another independent point

The [University of Waterloo ten-point list](https://www.math.uwaterloo.ca/~mrubinst/elliptic_curves/index.html#conditional) reports lower bounds for 15,003 elliptic curves. This program selects the rows for which **at least one more independent rational point must exist** using the rank equality and externally computed signs. It does not construct those points or establish priority over earlier results.

## Run

Install the .NET 10 SDK. Use the original [December 2026 gzip archive](https://raw.githubusercontent.com/mrubinst/elliptic-curves-by-rank/da1494a65f6c06430e17190b2f4ee09fcc5c9815/conditional/ten_point_lower_bound.tsv.gz) and a table of global root numbers computed with PARI/GP. From this directory, adjust input paths and choose a new output file.

```sh
dotnet build -c Release -m:1
dotnet run --no-build -c Release -- ten_point_lower_bound.tsv.gz signs.tsv my-priority.csv
```

The signs file must contain the tab-separated columns `line`, `rank_low`, `root_number`, in that order. One row per curve, starting at line 2 of the gzip file, is required. Each root number must be 1 or −1 in ASCII. The optional fourth argument `--prefix` accepts a nonempty consecutive prefix beginning at line 2 for testing. A partial run reports `complete = false` and makes no claims about the remaining curves.

The program pins the input gzip by SHA-256. It checks row keys and reports the digest of the supplied signs file. **The signs are external inputs.** Matching keys and a digest cannot prove they are correct. The special row 248 also has its sign checked against the independently computed value from the [Waterloo example](../Waterloo/README.md).

## Read the result

Each CSV row identifies a curve by source line and the original five coefficients. Read the conductor as text or a large integer to avoid spreadsheet rounding. The previous minimum increases by one when its parity disagrees with the sign. By the functional equation and [rank BSD](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md), a positive sign requires an even rank and a negative sign an odd one. This program applies the theorem as an input. It never replays the formal proof.

Only line 248 has an upper bound in this source. Its exact result uses that published upper bound. Other selected rows get stronger lower bounds. An omitted row may still have undiscovered points.

All listed points on processed rows are checked by clearing denominators. An independent proof of independence is attempted only for selected rows. The JSON summary gives the exact counts. The CSV records which argument establishes the input minimum.

- `local_mod2` uses the square-class proof in the [single-curve example](../Waterloo/README.md), with the cubic obtained from the full model by completing the square. A prime with no cubic root rules out rational 2-torsion.
- `local_mod3` uses good reduction at primes greater than 3. A good prime with group size prime to 3 rules out rational 3-torsion by injectivity of reduction on prime-to-characteristic torsion. For a good reduction of order 3m with m prime to 3, multiplication by m lands in a cyclic group of order 3. Map its identity to 0 and the two other points to 1 and 2, using the first nonzero image for 1. This gives one linear constraint on any relation modulo 3. Full column rank forces every coefficient to be divisible by 3. Since no rational 3-torsion exists, dividing the relation by 3 and repeating proves independence.
- `Waterloo` means the finite search for a local certificate was inconclusive and the published independence assertion is used. It does not signal a dependency among the points.

Both tests search odd primes below 2,000. The finite-field calculations and integer identities use exact arithmetic. The C# implementation itself has not been formally verified.

## Recompute the root numbers

The bundled signs came from independent PARI/GP 2.17.2 computations over the pinned archive. To recreate them with Python 3.10+ and PARI/GP installed, use the commands below. The helper uses only the Python standard library. Use a new output name for every run.

```sh
python3 prepare.py ten_point_lower_bound.tsv.gz rebuilt.tsv --workers 2 --factors factors.txt
cmp signs.tsv rebuilt.tsv
```

Omit `--factors factors.txt` to repeat the slower factorization from scratch. Each row of the optional file lists the distinct prime divisors of that curve's conductor, in original order without a header. Large divisors are supplied to GP as hints. In either mode, GP checks the conductor and runs `isprime` on all prime factors returned by `ellglobalred`, then the helper checks that they exhaust the supplied conductor. `ellrootno` supplies the sign. See [PARI's reference](https://pari.math.u-bordeaux.fr/dochtml/ref/Elliptic_curves.html). These calculations are for mathematical research on rational elliptic curves.
