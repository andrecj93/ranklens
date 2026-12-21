# A real two-value interval from Waterloo

Michael Rubinstein’s [University of Waterloo tables, section 5](https://www.math.uwaterloo.ca/~mrubinst/elliptic_curves/index.html#conditional) include 15,003 elliptic curves with partially determined ranks in the ten-point list of 9 December 2026. **Only one row has a numerical upper bound**. On line 248, counting the header, the reported rank lies between 16 and 17.

This C# program reads the original file. It checks all 16 points and proves their independence by the argument below. It then computes the sign of the functional equation to be −1. Applying the published rank equality for elliptic curves over the rationals rules out an even rank. Therefore

- The rank is **at least 17** from the verified points, the computed sign and the rank equality. The listed points can be extended by another independent rational point. The program does not find its coordinates.
- The rank is **exactly 17** if one also accepts the upper bound published by Waterloo. The program does not recompute that upper bound.
- The other 15,002 rows have no numerical upper bound in this table and are skipped.

This is a deduction relative to a dated table. It establishes no claim of priority. It gives a researcher a reason to look for one more independent point on this model, with the assurance that there is one if the rank equality holds.

## Run

Install the .NET 10 SDK. From this directory, download the [original gzip archive at its source commit](https://github.com/mrubinst/elliptic-curves-by-rank/blob/da1494a65f6c06430e17190b2f4ee09fcc5c9815/conditional/ten_point_lower_bound.tsv.gz) and keep it compressed. The program has no external package dependencies.

```sh
curl -fL https://raw.githubusercontent.com/mrubinst/elliptic-curves-by-rank/da1494a65f6c06430e17190b2f4ee09fcc5c9815/conditional/ten_point_lower_bound.tsv.gz -o ten_point_lower_bound.tsv.gz
dotnet build -c Release -m:1
dotnet run -c Release --no-build -- ten_point_lower_bound.tsv.gz --test
```

On Windows use `curl.exe` for the download. The program prints a JSON report to standard output. The optional `--test` argument also checks the regression result and negative cases with a duplicated point and a point off the curve. The [example report](example.json) is from a real run. No report is imported by the program.

The compressed file has 7,871,521 bytes and SHA-256 `74884405de14aa70daea108a6f36454712293d953337edb677126ba5f39cb91d`. The Waterloo download and the pinned GitHub download agreed byte for byte. Any altered input, including a recompressed version, is rejected before decompression. No source data file is bundled.

## What the calculation checks

Let the chosen row specify the curve

$$
y^2+xy=x^3+x^2+Ax+C, \qquad f(X)=4X^3+5X^2+4AX+4C.
$$

All arithmetic is integral. Each rational point is checked by clearing denominators in $(2y+x)^2=f(x)$.

### Independence of the 16 points

The cubic has no root modulo 29, hence it is irreducible over the rationals. This rules out nonzero rational 2-torsion. Write $K=\mathbb Q(\theta)$ with $f(\theta)=0$. Map a point to the class of $x-\theta$ modulo squares in $K$, and the identity to the class of 1. This is a homomorphism. Indeed the three intersections, with multiplicities, of $Y=mx+b$ with $Y^2=f(X)/4$ have

$$
(x_1-\theta)(x_2-\theta)(x_3-\theta)=(m\theta+b)^2,
$$

by substitution into the monic cubic $f(X)/4-(mX+b)^2$. Vertical lines pair equal abscissas. These are precisely the chord and tangent relations.

A simple root $r$ modulo an odd good prime $p$ gives, by Hensel’s lemma, an embedding of $K$ into $\mathbb Q_p$ with $\theta$ reducing to $r$. For $x=X/D$ with $D$ a unit and $x-r$ a unit, the square character of $x-\theta$ can be read from $(X-rD)D$ modulo $p$. The code rejects unusable rows. The bit 1 means nonsquare. In the report, the **rightmost bit corresponds to the first point**. The resulting 16 rows have rank 16 over $\mathbb F_2$ by elimination.

Any integral relation now has even coefficients. Divide by two, using the absence of rational 2-torsion, and repeat. The coefficients must all be zero. This argument proves independence without a floating-point regulator computation.

### Sign and parity

The code computes $c_4$, $c_6$ and $\Delta$ from the model. It checks $\gcd(c_4,\Delta)=1$ and $\Delta=798N$, where $N=2\cdot3\cdot7\cdot19\cdot P$ is the reported conductor. The large prime $P$ is certified with Pocklington’s criterion, by checking a short chain of witnesses ending in trial division. These checks identify all bad primes and show multiplicative reduction at each. A model with unit $c_4$ at a bad prime is minimal there.

At 2 the singular point is the origin and the tangent cone $y^2+xy+x^2$ has no line over $\mathbb F_2$. At each odd bad prime the code finds the double root $r$ of $f$ and tests the tangent slopes in the coordinates $(x,2y+x)$. Their squares equal $12r+5$, which is a nonsquare each time. Thus each reduction is nonsplit multiplicative. Each finite local sign is +1, including at the good primes. The real sign is −1. The global sign is therefore −1.

For an elliptic curve over $\mathbb Q$, modularity gives the functional equation for its completed L-function, here $\Lambda(1+t)=-\Lambda(1-t)$. The order of vanishing is odd. The completion factor is nonzero and regular at 1. The [rank theorem](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md) equates this order with the rational rank. This last step is the only use of BSD in this example. The full leading-coefficient formula and any additional Riemann hypothesis are unnecessary.

The program uses the theorem as a mathematical input. It does not replay the Lean proof. Verification of the general theorem and review of this C# calculation are separate tasks.

### Checks and references

- [Cowland Kellock and Dokchitser, *Root numbers and parity phenomena*](https://doi.org/10.1112/blms.12931), introduction and section 2, for local signs and the implication from rank BSD to parity.
- [Breuil, Conrad, Diamond and Taylor, *On the modularity of elliptic curves over Q*](https://math.stanford.edu/~conrad/papers/tswfinal.pdf).
- [PARI/GP elliptic curve functions](https://pari.math.u-bordeaux.fr/dochtml/ref/Elliptic_curves.html). As a cross-check, in PARI/GP 2.17.2, setting `E=ellinit(a_invs)` for the selected row gave the same conductor via `ellglobalred(E)[1]`, global sign −1 via `ellrootno(E)`, and `ellap(E,p)=-1` at each of the five bad primes.
