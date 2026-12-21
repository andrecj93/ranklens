# Does the rank prediction identify easy searches?

We tested two disjoint boxes of primitive directions. Both coordinates a and b are in the indicated interval. We restricted the first coordinate to multiples of 8 to use the local sign calculation in [Waves](../Waves/README.md). Excluding all directions already occurring in the published 472-triad catalogue leaves a different experiment from the previous 127-case demonstration. We also exclude cases where the reference point P did not pass the independence test. See the [complete accounting](results/summary.json).

For each remaining direction, P gives a lower bound of 1. The positive global sign predicts an even rank and hence at least 2 under the claimed rank equality. A negative sign allows rank 1, 3 or higher odd ranks. **The second group is inconclusive, not a set of proven failures.** The prediction concerns unrestricted rational points, while the actual search below is bounded.

| Box | Positive sign, extra point guaranteed under rank BSD | Negative sign, no such guarantee |
|---|---:|---:|
| 1 through 256 | 439 / 1,589 (27.6%) | 310 / 1,590 (19.5%) |
| 257 through 512 | 190 / 1,631 (11.6%) | 206 / 1,673 (12.3%) |
| Combined | 629 / 3,220 (19.5%) | 516 / 3,263 (15.8%) |

For the first box the counts per million tested candidates are approximately 56.1 versus 40.1. In the second they are 20.4 versus 21.6. There is no consistent advantage in these two groups. We would not discard the negative-sign directions. The sign rule was available as a heuristic before the manuscript. A proof would justify the existence inference. It would not change the execution speed.

## Run locally

From the research directory with .NET 10, choose a new output directory.

```sh
dotnet run -c Release --project Search -- test
dotnet run -c Release --project Search -- Waves/reference/directions.csv new-search
diff -r Search/results new-search
```

Optionally run `python3 Search/check.py` with Python 3.10+ and PARI/GP installed. This separate implementation checks the 6,483 root numbers with `ellrootno`, verifies the base and additional independence certificates using a direct binary combination test, and checks all 1,145 reported examples by comparing exact rational frequencies. The Python script checks successful witnesses, not the completeness of negative searches.

## Search definition

For $S=a^2+b^2$ and $A=a^2-2b^2$, consider $W^2=Z^3+AZ^2+S^2Z$. The same deterministic search runs on every selected curve. It never uses the sign or an earlier witness to select candidate points. For each squarefree positive divisor d of S, try $Z=du^2/v^2$ for $1\le u\le128$, $1\le v\le16$, $\gcd(du,v)=1$. This gives the integer square test

$$m^2=d u^4+A u^2v^2+(S^2/d)v^4,\qquad W=\pm d u m/v^3.$$

The floating square root provides a starting integer only. The code corrects that integer and verifies equality using checked arithmetic. The declared bounds imply that all products in the quartic fit in signed 64 bits. Projection uses arbitrary precision fractions. An independent point must pass the square-class test in [Waves](../Waves/README.md) with T, P, and the candidate. The inverse map from [Kopp, section 3](https://doi.org/10.1137/16M1077593) and an exact test of the wave equation provide integer triples. Both signs of W are attempted and the minimum height among the passing candidates is retained, with first hit breaking ties.

The two boxes contain 6,712 primitive directions under the multiple-of-eight condition. We exclude 196 catalogue directions and 33 inconclusive base certificates. The 34,404,074 candidates are distributed unevenly because d depends on the curve. All candidates are processed even after finding a solution. A hit means at least one independently certified solution with a valid triad. An empty result can reflect a large point, a failed sufficient certificate or the absence of another point. It is not a disproof of the prediction.

[trials.csv](results/trials.csv) lists every retained direction, the sign, the number of tested candidates and squares and, where available, the triad, Z and certificate. The number of hit directions should not be read as a count of physically distinct interactions. A single triad may occur under more than one choice of output. Among the supplied examples, 49 have height at most 10,000. The rest can be considerably larger. The smallest certified positive-sign example here is (64,97) at height 5,044. Changing the sign of one input and swapping its role with the output gives the orientation in the interactive demo.

The study is deterministic, exploratory, and limited to these boxes, one search procedure and one cutoff. It is not a randomized trial or a benchmark of forecast quality.
