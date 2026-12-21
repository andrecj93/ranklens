# Can an exact resonance search miss an independent family?

The test bed is the idealized, periodic Charney–Hasegawa–Mima equation in the infinite deformation-radius limit. For a wave vector `v=(k,l)` put `F(v)=k/(k²+l²)`. An exact resonant triad satisfies `U+V=K` and `F(U)+F(V)=F(K)`. We eliminate denominators with integers, reject zero horizontal components, collinear triples, equal squared norms and common scale factors. The height H is the largest absolute component of all three vectors. It is a grid cutoff, not a physical unit.

## Try it with the .NET 10 SDK

```sh
dotnet run -c Release -- demo
```

Starting with entry 209 in the appendix of [Hayat et al.](https://arxiv.org/pdf/1804.03092), the demo constructs an additional case at H = 5025, verifies the resonance and checks independence. Fix K and replace U by tU and V by K−tU. Write r = ‖U‖², s = ‖K‖², c = U·K. Clearing the resonance equation and removing the known root t = 1 gives

$$
K_x r^2 t^2 + K_x r(r-2c)t+U_x s^2=0.
$$

The code checks the discriminant exactly, clears denominators and verifies each admissible result. This construction may fail on other inputs. It does not need BSD. The two extensions are each independent of the original points. We make no claim that they are independent of one another.

## Reproduce the full audit

Install curl and Poppler with `pdftotext`. From this directory use a fresh destination.

```sh
curl -fL https://arxiv.org/pdf/1804.03092 -o paper.pdf
pdftotext -raw -f 8 -l 11 paper.pdf appendix.txt
dotnet run -c Release -- audit appendix.txt witnesses.tsv new-results
```

PDF SHA-256 `90bbd8d0b79cd581907bbac86677b52d3f1027ca12f377f31a9a69a54b57451c`. The parser pins the normalized ordered triples using SHA-256. It checks all 472 published triples, not the completeness of the paper's enumeration. The test checking `double` equality is deliberately naïve. On .NET 10 for Linux x64 it misses 105 of 472 exact triples in their original orientations. This is a counterexample to that implementation choice, not a measurement of a deployed simulator. A tolerance can help with roundoff but generally changes the criterion. Near-resonances are also scientifically relevant and require their own physical model.

- [directions.csv](reference/directions.csv) gives local sign information. The code counts 1,194 distinct primitive unsigned directions across the three roles. Of the 334 supported directions, 296 occur once. Of those, 131 have negative sign. In 127 cases the original pair of points passes our independence test.
- [evidence.csv](reference/evidence.csv) reports those 127 cases. Each row includes a certificate using the original points and a second certificate including one extra point. One direction is a reduced absolute ratio of vector components. It is not a forecast location, a count of physical effects or a new type of wave.
- [witnesses.tsv](witnesses.tsv) supplies one extra integer triad per predicted direction. All 127 pass the arithmetic and independence checks without BSD. The study is exploratory and the data were used in development. It is not a blind prediction test.
- [regression.csv](reference/regression.csv) gives the four supplied examples at H ≤ 10000, in the appendix convention, with the two adjacent cutoffs to test in an enumerator. Each must be absent at H−1 and present at H. The others can be extremely large. These four are not an exhaustive list for this box.
- No new record or error in the original catalogue is claimed. Kopp's earlier rational parametrization already permits generating the four small examples. See equations (2.6)–(2.7) and the symmetries in [Kopp](https://arxiv.org/pdf/1605.04637). With w = s−2u the input triples (s,t,w) are (34,33,8), (13,10,43), (61,64,5), (125,192,13), respectively, in increasing height order.

## Connection to the rank theorem

For any of the three wave vectors made the output K by moving the others across the equality, normalize K by common scaling and reflections to a primitive positive pair (a,b). Set S = a²+b², A = a²−2b², D = a²+4b². We use the elliptic curve in [Kopp, SIAM J. Appl. Algebra Geom. 1 (2017), section 3](https://epubs.siam.org/doi/pdf/10.1137/16M1077593).

$$
E:\quad W^2=Z^3+A Z^2+S^2 Z.
$$

Equation (3.8) in the journal version simplifies by resonance to $Z=S\|V\|^2/\|U\|^2$. The code verifies the existence of rational W by an exact square test. Its sign is irrelevant for independence. Swapping the inputs replaces Z by $S^2/Z$, the abscissa after translation by T = (0,0). Reflections and scale preserve the norm ratio. The quadratic factor has discriminant $-3a^2 D<0$, so T is the only rational point of order 2. We use the fixed reference point

$$
P=\left(\frac{S^2}{4b^2},\frac{S^2(a^2+3b^2)}{8b^3}\right)
$$

and the point Q of the published triad. If P and Q are independent, the rank is at least two. The sign −1 forces an odd order of vanishing by the functional equation. Applying the [rank equality over the rationals](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md) gives rank at least three. This guarantees a rational point independent of P and Q. The birational correspondence produces triads outside a finite exceptional set. Multiples of an independent point avoid any fixed finite exclusions and clearing denominators gives primitive integer representatives. There is no bound here on the required grid size, nor an algorithmic speed guarantee.

The arithmetic witness search used PARI/GP 2.17.2 with `ellrank(E,effort,[P,Q])` and increasing efforts for difficult cases. Candidate points were mapped back to triads by rational arithmetic and tested for independence. Only the resulting witnesses are distributed. The audit rechecks them from scratch, without installing PARI. It does not rerun this auxiliary search. The C# demo independently constructs its own examples. The earlier theorem on [Selmer parity](https://arxiv.org/pdf/math/0604149) by itself leaves open the contribution of the divisible part of the Tate–Shafarevich group. The result used here concerns the actual rational rank.

### Independence certificates

Let θ be a root of $Z^2+AZ+S^2$. Mapping a finite point to the class of $Z-\theta$ modulo squares in $\mathbb Q(\theta)$, and the identity to 1, gives a homomorphism. Evaluating the monic cubic minus the square of a line at θ shows that the product of the three classes at its intersections is trivial. Vertical lines give the same conclusion by equal abscissas.

For a good odd prime p and a nonzero simple root t of the quadratic modulo p, Hensel lifting gives an embedding into $\mathbb Q_p$. For $Z=n/d$ with unit denominator and $n-td$ a unit, the nonsquare bit is determined by $(n-td)d\bmod p$. Each certificate lists `p:t:bits`. The bits correspond from left to right to T,P,Q and optionally the extra point R. Gaussian elimination over the field of two elements checks full column rank. Torsion contributes one dimension to $E(\mathbb Q)/2E(\mathbb Q)$, occupied by T in a successful test. The remaining columns are therefore independent modulo torsion. Failure to find a certificate with these primes below 500 is inconclusive.

### Sign computation for the selected directions

For coprime a,b with 8 dividing a the discriminant is $-48a^2 S^4D$. The substitution $Z=4x+b^2$, $W=8y+4x$ gives

$$
y^2+xy=x^3+\frac{S-1}{4}x^2+\frac{a^2D}{16}x+\frac{a^2b^2(a^2+3b^2)}{64}.
$$

The new discriminant has valuation $2v_2(a)-6$ at 2. Reduction is good for $v_2(a)=3$ and split multiplicative otherwise, since the node then has tangent cone $y(y+x)$. At 3 the cubic is $Z(Z-1)^2$ if 3 divides ab and $Z(Z+1)^2$ otherwise. Only the first gives a split node.

For p ≥ 5 dividing a, the node is at $b^2$ and is split. For such p dividing S or D the respective nodes are at 0 and $3b^2$, with squared slopes $-3b^2$ and $3b^2$. Both cases have p congruent to 1 modulo 4, so the node is split exactly for p congruent to 1 modulo 12. The real place and split nodes each contribute −1, all others +1. See [Cowland Kellock and Dokchitser, section 2](https://arxiv.org/pdf/2303.07883). The 334 computed signs agreed with PARI/GP `ellrootno(ellinit([0,a^2-2*b^2,0,(a^2+b^2)^2,0]))`.

The study tests a specific mathematical model. It has not measured changes in practical weather prediction, fusion devices or people's safety.
