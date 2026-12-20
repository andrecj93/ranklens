# Why the rank of 234446.a1 is four under rank BSD

The [LMFDB reliability note](https://www.lmfdb.org/L/2/13888/1.1/c1/0/8/Reliability)
identified one entry in its original data whose analytic rank was only known to
be 2 or 4. [RankCertificate.Compute](../src/RankLens/RankCertificate.cs)
reconstructs two bounds for [that curve](https://www.lmfdb.org/EllipticCurve/Q/234446/a/1)
without reading a rank from the database.

| Calculation | Conclusion without BSD |
| --- | --- |
| Four independent rational points | Algebraic rank ≥ 4 |
| Completed fourth derivative at 1 between 14,285 and 18,797 | Analytic rank ≤ 4 |

The [rank equality](https://www.claymath.org/wp-content/uploads/2022/05/birchswin.pdf)
connects these inequalities. Under that theorem both ranks are exactly four.
In particular **the second derivative of the L-function at 1 is exactly zero**.
This conclusion uses the theorem. No floating-point threshold decides whether a value is zero.

This is a fixed example. The Lean replay checks the general rank theorem. The
example itself is a separate calculation in C# with the mathematical justification below.
It does not establish the refined formula for the leading coefficient.

## Four independent points

Use the minimal equation

$$
y^2+xy=x^3-x^2-79x+289,\qquad
(2y+x)^2=f(x)=4x^3-3x^2-316x+1156.
$$

The four points are $(6,-1),(4,3),(5,-2),(8,7)$. The code checks each point.
The cubic has no root modulo 3 and its leading coefficient is prime to 3.
It is irreducible over the rationals. In particular there is no nonzero
rational point of order two.

Let $K=\mathbb Q(\theta)$ where $f(\theta)=0$. Map a point to the class of
$x-\theta$ in $K^\times/(K^\times)^2$, and the point at infinity to 1.
For the three intersections of $Y=mx+b$ with $Y^2=f(x)/4$, counting
multiplicity, evaluate the monic cubic $f(X)/4-(mX+b)^2$ at $\theta$ to get

$$
(x_1-\theta)(x_2-\theta)(x_3-\theta)=(m\theta+b)^2.
$$

A vertical line pairs points of identical abscissa. The chord and tangent
group law therefore makes this a homomorphism, as in
[descent by two](https://swc-math.github.io/aws/2006/06CohenExtract.pdf).

Each row below uses a prime $p$ and a simple root $r$ of $f$ modulo $p$.
Hensel's lemma gives an embedding of $K$ into $\mathbb Q_p$ with $\theta$
reducing to $r$. Each $x-r$ is nonzero modulo $p$. A square unit must have
square residue. The code checks the displayed matrix, where 1 denotes a
nonsquare.

| p | r | x = 6 | x = 4 | x = 5 | x = 8 |
| --- | --- | --- | --- | --- | --- |
| 23 | 19 | 1 | 0 | 0 | 0 |
| 29 | 1 | 0 | 1 | 0 | 0 |
| 13 | 7 | 0 | 0 | 1 | 0 |
| 59 | 36 | 0 | 0 | 0 | 1 |

A relation between the four points would give a square in every row.
The identity matrix forces every coefficient to be even. Dividing by two
gives another relation because there is no rational 2-torsion. Iteration
forces every coefficient to be zero.

## The fourth derivative is positive

The model has $\Delta=468892=2^2\cdot117223$ and $c_4=3801$, coprime to
$\Delta$. Both bad primes have multiplicative reduction. At 2, the node
$(0,1)$ has tangent cone $Y^2+xY+x^2$ after translation, so the reduction
is nonsplit. At 117223 the double root 7592 gives split tangents since
$12\cdot7592-3\equiv33175^2$ modulo that prime. Thus the conductor is
$N=234446$, the coefficient $a_2=-1$ and the global sign is $+1$ including
the infinite place. These are also the [LMFDB local data](https://www.lmfdb.org/EllipticCurve/Q/234446/a/1).

Put $c=2\pi/\sqrt N$, $F(t)=\sum_{n\ge1}a_n e^{-cnt}$, and
$\Lambda(s)=c^{-s}\Gamma(s)L(E,s)$.
By [modularity](https://math.stanford.edu/~conrad/papers/tswfinal.pdf)
and the weight-two transformation law, splitting the Mellin integral at
1 and changing variables on the lower half gives

$$
\Lambda(s)=\int_1^\infty F(t)(t^{s-1}+t^{1-s})\,dt,\qquad
\Lambda^{(4)}(1)=2\int_1^\infty F(t)(\log t)^4\,dt.
$$

Exponential decay justifies differentiation. The completion factor is
regular and nonzero at 1. A strictly positive fourth derivative gives the
required upper bound on the order of vanishing.

### Finite sum with outward rounding

Set $M=10240$. For good odd primes up to $M$, the code obtains
$a_p=-\sum_{x\bmod p}\chi_p(f(x))$ by counting squares, where the quadratic
character is zero at zero. The Euler factor recurrence is
$a_{pm}=a_pa_m-p a_{m/p}$, with the last term omitted if $p$ does not divide
$m$ or $p=2$. Processing primes in increasing order fills the array up to $M$.

With $h=\log(33/32)$, split the integral at $t_j=(33/32)^j$ for $0\le j\le320$.
For each sign, sum the absolute values of its terms separately,

$$
P_\pm(t)=\sum_{1\le n\le M,\;\pm a_n>0}\frac{|a_n|}{n}e^{-cnt}.
$$

The mass for each sign over interval $j$ is
$(P_\pm(t_{j-1})-P_\pm(t_j))/c$. Bound $(\log t)^4$ between
$(j-1)^4h^4$ and $j^4h^4$. For a lower bound weight the positive mass by
the smaller factor and the negative mass by the larger one. Reverse the
choice for an upper bound.

The program uses checked integer arithmetic in units of $2^{-55}$ for the
endpoints, exponential powers and sums. A nonnegative quotient is rounded
down by integer division or up by adding the divisor minus one before division.
For $x=ct_j$ and $m=2^{26}$ the elementary inequality

$$
(1-x/m)^m \le e^{-x} \le (1+x/m)^{-m}
$$

applies since $0\le x<m$. Start with directed bounds on the bases and square
26 times. Rational bounds suffice for both constants.

- $333/106<\pi<355/113$ and $484.196<\sqrt N<484.197$ give
  $12976/10^6<c<12977/10^6$.
- The fourth and third partial sums for $\log(1+1/32)$ give
  $387197/12582912<h<3025/98304$. Taking fourth powers gives
  $896/10^9<h^4<897/10^9$.

### Error outside the finite sum

By Hasse's bound on the local roots and multiplicativity,
$|a_n|\le d(n)\sqrt n\le 2n$, where $d(n)$ counts divisors.
Each omitted pair has $nt\ge M$, since $(33/32)^{320}>10240$.
Thus $nt\ge M/2+n/4+t/4$. Use $(\log t)^4\le t^4$, put
$q=e^{-c/4}$, sum the geometric derivative and integrate over $t\ge0$.
The total absolute error is bounded by

$$
2e^{-cM/2}\frac{2q}{(1-q)^2}\frac{24}{(c/4)^5}
<2(2/5)^{64}\cdot 2\cdot320\cdot321\cdot24\cdot320^5<1.
$$

Here $c>1/80$, $e>5/2$, and $q<320/321$. Rounding outwards to integers
and adding one unit on each side gives the interval in the table.
