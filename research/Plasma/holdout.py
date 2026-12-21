"""Additional exactly resonant inputs selected by Grid, integrated by dealias.

From the research directory, first build Grid in Release mode. Then run
python3 Plasma/holdout.py --jobs 4 > my-holdout.json
Only the integer input vectors come from the C# enumeration. The selection
rule uses no simulated energies. The Python solver advances all retained modes.
"""

import argparse
from concurrent.futures import ProcessPoolExecutor
from fractions import Fraction
import json
import math
from pathlib import Path
import subprocess
import numpy as np
from dealias import Solver, check, GRIDS

PARAMETERS = ((10, 1), (175, 1), (875, 1), (590, 3))
EPS = .01
DLL = Path(__file__).resolve().parents[1] / "Grid/bin/Release/net10.0/Grid.dll"


def select(numerator, denominator):
    data = json.loads(subprocess.check_output(
        ["dotnet", str(DLL), "finite-box", "60", str(numerator), str(denominator)]))
    choices = []
    for line in data["triads"]:
        u, v, k = [tuple(line[name][axis] for axis in ("x", "y")) for name in "uvk"]
        if math.gcd(*u, *v) != 1:
            continue
        u, v = sorted((u, v))
        check(0 < u[0] <= v[0] and tuple(map(sum, zip(u, v))) == k, "Vector sum")
        h = max(map(abs, u + v + k))
        choices.append((h, u, v, k))
    h, u, v, k = min(choices)
    r, q, s = [x*x + y*y for x, y in (u, v, k)]
    f = Fraction(numerator, denominator)
    check(u[0]/(r+f) + v[0]/(q+f) == k[0]/(s+f), "Frequency")
    a = (q-s)/(q-r)
    cross = u[0]*v[1] - u[1]*v[0]
    check(0 < a < 1 and cross and h <= 18, "Coupling or resolution")
    f = float(f)
    g = EPS * (cross/f) * ((q-r)/f) / math.sqrt((1+r/f)*(1+q/f)*(1+s/f))
    end = min(.5/(abs(g)*math.sqrt(a*(1-a))), 300.)
    return numerator, denominator, u, v, k, a, end


def solve(job):
    (numerator, denominator, u, v, k, a, end), (n, max_dt) = job
    solver = Solver(n, numerator/denominator)
    # Rotate RankLens indices (x,m) to physical FFT indices (-m,x).
    i, j, l = [(-m, x) for x, m in (u, v, k)]
    q = np.zeros_like(solver.d, dtype=complex)
    q[i] = -EPS * math.sqrt(a * solver.d[i])
    q[j] = -EPS * math.sqrt((1-a) * solver.d[j])
    e0, z0 = solver.totals(q)
    check(abs(e0/EPS**2-1) < 1e-14 and abs(z0/(EPS**2*solver.d[l])-1) < 1e-14,
          "Initial invariants")
    steps = math.ceil(end / max_dt)
    dt = end / steps
    for _ in range(steps):
        q = solver.step(q, dt)
    energy, enstrophy = solver.totals(q)
    ed = energy/e0 - 1
    zd = enstrophy/z0 - 1
    check(abs(ed) < 2e-5 and abs(zd) < 2e-5, "Excessive invariant drift")
    e1, e2, e3 = [float(abs(q[w])**2 / solver.d[w] / e0) for w in (i, j, l)]
    return dict(numerator=numerator, denominator=denominator, u=u, v=v, k=k,
                epsilon=EPS, T=end, n=n, dt=dt, e1=e1, e2=e2, e3=e3,
                other=energy/e0-e1-e2-e3, energyDrift=ed, enstrophyDrift=zd)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--jobs", type=int, default=1, choices=range(1, 9))
    jobs = parser.parse_args().jobs
    inputs = [(case, grid) for case in map(lambda p: select(*p), PARAMETERS) for grid in GRIDS]
    if jobs == 1:
        runs = list(map(solve, inputs))
    else:
        with ProcessPoolExecutor(jobs) as pool:
            runs = list(pool.map(solve, inputs))
    print(json.dumps(dict(runs=runs), indent=2, allow_nan=False))
