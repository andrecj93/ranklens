# Deciding whether a rational right triangle exists

Given a positive integer area, can three positive fractions be the sides of a right triangle of exactly that area? The **congruent number problem** asks for a decision even when a search has failed to find the sides.

```csharp
using RankLens;

var result = CongruentNumbers.Decide(194);
// AllCount = 40, EvenZCount = 20, IsCongruent = true, RequiresBsd = true

var sides = CongruentNumbers.FindExample(194);
// null means the bounded search did not produce a triangle.
```

These methods can be called separately. Both accept areas from 1 to 2,147,483,647 and throw `ArgumentOutOfRangeException` outside the positive `int` range.

## Which step uses the proof?

Write the area as $s^2 n$, with $n$ square-free. Multiplying all sides by $s$ multiplies the area by $s^2$. The decision therefore depends only on $n$. The associated elliptic curve is $E_n: y^2=x^3-n^2x$. A rational triangle exists exactly when the group of rational points on this curve has positive rank.

Tunnell's theorem links two finite counts to the vanishing of the central value $L(E_n,1)$. Count all ordered triples of signed integers satisfying the corresponding equation.

| Reduced area | Equation for `AllCount` | Further restriction for `EvenZCount` |
|---|---|---|
| Odd $n$ | $2x^2+y^2+8z^2=n$ | $z$ is even |
| Even $n$ | $8x^2+2y^2+16z^2=n$ | $z$ is even |

Writing $z=2w$ gives the equivalent forms with coefficients 32 and 64 in Tunnell's test.

- **Unequal counts** (`AllCount != 2 * EvenZCount`). Tunnell's necessary condition fails. No such triangle exists, independently of BSD.
- **Equal counts** (`AllCount == 2 * EvenZCount`). The central value vanishes. Rank BSD identifies the order of vanishing with the rank, which is therefore positive. This supplies the existence implication.

`RequiresBsd` describes this counting argument alone. It does not report whether a Lean verifier has run on this machine. The theorem about rank is the part supplied by the [OpenAI formalization](https://github.com/openai/math/blob/25d68c071b4859f800ddbe07a3d51f37830104d2/lean/docs/386.md). The Tunnell reduction and this C# implementation are separate. A verified set of sides proves a positive case directly, without invoking BSD.

## Checking the calculations

| Area | $n$ | $s$ | All | Even $z$ | Decision | Sides returned by the example finder |
|---:|---:|---:|---:|---:|---|---|
| 1 | 1 | 1 | 2 | 2 | No | — |
| 5 | 5 | 1 | 0 | 0 | Yes | 3/2, 20/3, 41/6 |
| 24 | 6 | 2 | 0 | 0 | Yes | 6, 8, 10 |
| 34 | 34 | 1 | 8 | 4 | Yes | 17/6, 24, 145/6 |
| 41 | 41 | 1 | 32 | 16 | Yes | 123/20, 40/3, 881/60 |
| 194 | 194 | 1 | 40 | 20 | Yes | None found within the search limit |
| 9,999,985 | 9,999,985 | 1 | 4,832 | 2,376 | No | — |

The decision uses integer arithmetic throughout. For even $n$ divide the equation by two. The resulting equation in either case is $ax^2+y^2+8z^2=m$ with $m$ odd and $a$ equal to 2 or 4. Thus $y$ is odd and $y^2$ leaves remainder 1 modulo 8. This fixes the parity of $x$ or rules out every triple. Zero counts on both sides satisfy the equality.

For each nonnegative $z$, increase $x$ by two and decrease the candidate $y$ as needed. Each $x,z$ pair gives at most one positive $y$. Count both signs of every nonzero coordinate and count zero once. This takes $O(n)$ time in the worst case and constant extra space. The products and counters use 64-bit integers.

## Why a witness is useful

`FindExample` tries Euclid's integer triples $(u^2-v^2, 2uv, u^2+v^2)$ with $1 \le v < u \le 64$. For base area $B$ and target area $A$, the scale factor is $\sqrt{AB}/B$. The floating-point square root only proposes an integer candidate. The code tests that candidate by exact squaring. For area 157 and its square multiples, the method instead uses Zagier's published example. It checks every returned result with `BigInteger`. For common denominator $d$ and positive numerators $a,b,c$, it requires

$$a^2+b^2=c^2,\qquad ab=2Ad^2.$$

The output contains the two legs followed by the hypotenuse as reduced fractions. A missing witness leaves the decision unchanged.

## References

- J. B. Tunnell, [A classical Diophantine problem and modular forms of weight 3/2](https://doi.org/10.1007/BF01389327), *Inventiones Mathematicae* 72 (1983), 323–334. [Scanned article](https://sites.math.rutgers.edu/~zeilberg/EM22/JT1983.pdf).
- Andrew Wiles, [The Birch and Swinnerton-Dyer conjecture](https://www.claymath.org/wp-content/uploads/2022/05/birchswin.pdf), pp. 2–3, for the rank statement and its implication for congruent numbers.
- [Congruent numbers and elliptic curves](https://math.okstate.edu/people/pyan/CongruentNumbersAndEllipticCurves.pdf#page=3), Remark 1.8, for the exact sides at area 157.
