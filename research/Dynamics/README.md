# Can rounding hide an energy transfer in an isolated resonant triad?

A controlled test for software that first selects **exact** resonances, then evolves only the selected interactions. A single triad and its negative-frequency partners are kept on a periodic square. This is a reduced, unforced, undamped Charney–Hasegawa–Mima (CHM) model in the infinite deformation-radius limit $F=0$. All amplitudes and times below are normalized. No measured atmospheric or plasma data enter the experiment.

## Run

The .NET 10 SDK suffices. From this directory use

```sh
dotnet build -c Release -m:1
dotnet run -c Release --no-build > dynamics.json
dotnet run -c Release --no-build -- --test > checked.json
dotnet run -c Release --no-build -- 2 -49 190 155 > custom.json
```

The default cases are entries 14 and 209 of the [Hayat et al. appendix](https://arxiv.org/pdf/1804.03092) in the order used by [Waves](../Waves/README.md), followed by the H = 6144 case from [regression.csv](../Waves/reference/regression.csv). These are deliberately selected examples that fail a direct floating-point comparison on .NET 10 Linux x64. No estimate of the prevalence of this error in existing simulation software follows from this selection.

| Case | U + V = K | Fraction of energy in K at τ = 2 | With direct floating-point equality as a gate | With a roundoff tolerance as a gate |
|---|---|---:|---:|---:|
| #14 | (2, −49) + (190, 155) = (192, 106) | 0.44999971 | 0 | 0.44999971 |
| #209 | (99, −335) + (253, 739) = (352, 404) | 0.54474159 | 0 | 0.54474159 |
| H6144 | (976, −5429) + (5168, 3961) = (6144, −1468) | 0.44999971 | 0 | 0.44999971 |

For custom cases, pass four integers `Ux Uy Vx Vy`. The components of U, V and U+V must each have magnitude at most 1,000,000. The program rejects zonal modes, collinear vectors, equal norms and inputs off exact resonance. Since the field is real, a wave and its negative are conjugates. The program reverses whole vectors as needed to make their horizontal components positive and puts the largest horizontal component on the right. This preserves the physical set of modes, but can change which one is called K. All comparisons use the resulting orientation. Common scale factors are allowed.

## Three tests on the same resonance

Let $r=|U|^2$, $q=|V|^2$, $s=|K|^2$, $x=U_x$, $y=V_x$. The frequency is $-\beta k_x/(|k|^2+F)$ for nonzero β. At $F=0$, omitting the common factor $-\beta$, define $f_1=x/r$, $f_2=y/q$, $f_3=(x+y)/s$.

1. The exact test checks $N_0=xq(s-r)+yr(s-q)=0$ with `BigInteger`. All earlier bounded vector and norm calculations fit in `long`.
2. The direct control compares $f_1+f_2$ with $f_3$ using `double` equality.
3. The tolerance control accepts an absolute residual at most $8\cdot 2^{-52}(f_1+f_2+f_3)$. This is a numerical roundoff heuristic. It is not a physical threshold on near-resonance. The benchmark supplies exact resonances, so it only tests false negatives. The success of this tolerance on these inputs does not establish how it treats small nonzero residuals.

If a gate rejects the only coupling, all three slow amplitudes remain fixed and the third mode keeps its zero initial energy. This is the consequence of a modeling choice in this deliberately simple solver. General Fourier simulations need not implement such a gate. The experiment requires no BSD result to select or evolve a supplied triad.

## Derivation and independent check

Use the Fourier equation and interaction coefficient in [Nazarenko and Quinn, equations (2)–(6)](https://arxiv.org/pdf/0905.1314#page=4). The kernel is

$$
T(k,p,h)=-(p\times h)_z(|p|^2-|h|^2)/|k|^2 .
$$

Write the streamfunction Fourier coefficients after removal of linear phases as $A_U,A_V,A_K$. Use real initial phases for this exact resonance, so the resulting amplitudes stay real. Retain the three modes and their conjugates only. In each equation the two ordered input pairs cancel the factor 1/2 in the sum. With $C=(U\times V)_z$, the nonlinear terms become

$$
\dot A_U=\frac{C(s-q)}{r}A_V A_K,\qquad
\dot A_V=\frac{C(r-s)}{q}A_U A_K,\qquad
\dot A_K=\frac{C(q-r)}{s}A_U A_V .
$$

The energy and enstrophy, up to common normalization factors, are $\sum |k|^2 |A_k|^2$ and $\sum |k|^4 |A_k|^2$. Normalize by the square root $L$ of initial energy. Write

$$
X=\sqrt r A_U/L,\quad Y=\sqrt q A_V/L,\quad
Z=\operatorname{sgn}(C(q-r))\sqrt s A_K/L,\quad
\tau=t_{\rm physical}\, L\, |C(q-r)|/\sqrt{rqs}.
$$

With positive horizontal components $1/s$ is a strict weighted average of $1/r$ and $1/q$. Thus $a=(q-s)/(q-r)$ and $b=(s-r)/(q-r)$ are positive and sum to one. In either norm ordering the normalized system is

$$
X'=-aYZ,\quad Y'=-bXZ,\quad Z'=XY.
$$

Choose the special initial condition $(\sqrt a,\sqrt b,0)$. This makes it possible to independently check a fourth-order Runge–Kutta integrator against the analytic trajectory. Substitution gives

$$
X=\sqrt a\,\mathrm{sech}(\sqrt{ab}\,\tau),\qquad
Y=\sqrt b\,\mathrm{sech}(\sqrt{ab}\,\tau),\qquad
Z=\tanh(\sqrt{ab}\,\tau).
$$

The invariants are $X^2+Y^2+Z^2=1$ and $rX^2+qY^2+sZ^2=s$. Both are checked together with the analytic amplitudes after every integration step. The integration step is 1/400, over $0\le \tau\le4$. The admissible absolute errors in normalized energy, relative enstrophy and each amplitude are below $10^{-10}$. The normalized initial energies depend on the input. Equal τ values need not correspond to equal physical times across triads. Other initial states need not transfer the same fractions of energy.

## Limits of extrapolation

[Bustamante and Hayat, sections 2 and 7](https://arxiv.org/pdf/1210.2036) describe the periodic setting, weak interaction limit and deformation-radius dependence. The numerator of the dispersion mismatch at general F after clearing denominators is

$$
N(F)=N_0+F[x(s-r)+y(s-q)] .
$$

If $N_0=0$ the linear coefficient is $x(s-r)(r-q)/r$, nonzero for the inputs accepted here. Consequently **none of these fixed triads remains exactly resonant at any positive F**. Other exact triads at positive F are possible. Even a small detuning can leave appreciable interactions. The three-mode test does not model these, nearby modes, forcing, dissipation or the full nonlinear evolution of a plasma or atmosphere. Its use is as a regression test for reduced numerical solvers.

## A falsification test with finite deformation radius

```sh
dotnet run -c Release --no-build -- --radius-test
```

This separate command enumerates the [box in Bustamante and Hayat, section 7, equations (50) and (51)](https://arxiv.org/pdf/1210.2036#page=16) using integer arithmetic. It tests whether the zero-F catalogue can simply be reused for exact classification after a change in $F=1/R^2$, with R the deformation radius. The Fourier domain is a periodic square. Every participating wave $(k,l)$ satisfies $0<k\le60$ and $-60\le l\le60$. Require $U+V=K$ and nonzero interaction coefficients by excluding collinear pairs and equal squared norms.

We keep one representative of an unordered input pair by requiring $k_1\le k_2$ and breaking ties with $l_1<l_2$. Common integer multiples and reflected waves are included whenever they give distinct triples under that convention. In particular, this differs from the primitive, reflection-reduced catalogue used in the Waves study at H = 5000. For each of the 9,690,470 candidate pairs the solver checks the direct denominator-cleared equation against $N_0+F[x(s-r)+y(s-q)]$ at four parameter values. It enumerates each parameter independently of the results for the others.

| F | Exact triples in the paper | Exact triples recomputed | Also exact at F = 0 |
|---:|---:|---:|---:|
| 0 | 28 | 28 | 28 |
| 10 | 22 | 22 | 0 |
| 175 | 26 | 26 | 0 |
| 875 | 18 | 18 | 0 |

Two triples belong to the same connected component if they are linked by a chain of shared wave vectors. At F = 875 we also reproduce the component structure in Figure 7, with eight singletons, one pair and one group of eight. These are counts of triples, not counts of modes. The study checks the four per-parameter counts and that connectivity. We do not reproduce the article's aggregate search count of 10,614,734 candidates. Under our explicit ordering and box constraints, even before removing degeneracies there are at most $900\times 10\,981=9\,882\,900$ candidates. The difference in aggregate counting is unresolved.

The command returns a JSON object with `boxLimit`, `distinctCandidatePairs` and `results`. Each result includes `f`, `measured`, `published`, `sharedWithF0` and `clusterSizes`. The test stops with an error on a discrepancy in the dispersion identity, selected counts, overlap or the F = 875 component sizes. It does not evolve amplitudes for finite F.

## JSON contract for the dynamics runs

Standard output is always an array on success, including for a single custom input. Each case includes `id`, `u`, `v`, `k`, `a`, `b`, `doubleResidual`, `roundoffTolerance`, `directAccepted`, `toleranceAccepted`, `exactAccepted`, `detunedForAnyPositiveF`, `maxEnergyDrift`, `maxRelativeEnstrophyDrift`, `maxAmplitudeError` and `samples`. The 41 samples give dimensionless `t` (τ in steps of 0.1), energy fractions `e1`, `e2`, `e3`, independent `analyticE3`, omitted-coupling `droppedE3`, and the two selection controls `directE3` and `toleranceE3`.

The `--test` option checks the reference values at τ = 2, a positive control for direct equality, sign reversal, input order, a large rescaling and invalid inputs. It reports status on standard error and produces the default JSON on standard output. Invalid inputs return a nonzero process status.

## Reconciling the published counts

For each retained combination the cleared frequency equation is linear in F. We compute its candidate F as a reduced fraction, reject a zero slope and count distinct positive values. We reproduce **308,544 distinct positive values** from section 7 of [Bustamante and Hayat](https://arxiv.org/pdf/1210.2036). The [report](radius.json) gives two counting conventions.

| Convention | Candidates | F strictly positive | Positive integer F |
|---|---:|---:|---:|
| Each unordered input pair once | 9,690,470 | 624,876 | 21,780 |
| Keep both vertical orders when the horizontal components tie | 9,852,264 | 633,332 | 22,432 |

Adding the 28 triples at F = 0 to the second row gives 633,360 and 22,460. These coincide with the two subtotals the article describes as positive. This arithmetic explains how to reproduce the figures under a different convention. It does not establish how the original implementation counted them. Neither convention reproduces the published 10,614,734 raw candidates. Multi-parameter counts use positive horizontal components and include both vertical reflections and all scales, as documented above.
