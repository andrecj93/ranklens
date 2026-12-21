"""Reproduce reference/stress-frames.json with python3 -B stress_frames.py.

Run the finest case in stress.json. The 64 by 64 pixels show low-pass
filtered potential phi. All diagnostics use the full 240 by 240 grid.
"""

import base64
import json
from pathlib import Path

import numpy as np

from dealias import K, T, U, V, Solver, check

HERE = Path(__file__).resolve().parent
N, DT, F, EPSILON = 240, .0625, 1., .04
SIZE, INTERVAL = 64, 5


def display_field(solver, q):
    # q and phi use normalized rFFT coefficients. Copy signed rows and
    # nonnegative columns, leaving both Nyquist lines of the new grid zero.
    half = SIZE // 2
    rows = np.arange(1 - half, half)
    phi = np.zeros((SIZE, half + 1), dtype=complex)
    phi[rows, :half] = -q[rows, :half] / solver.d[rows, :half]
    return np.fft.irfft2(phi, norm="forward").T


def main():
    reference = json.loads((HERE / "stress.json").read_text())
    check(reference["T"] == T and all(tuple(reference[name]) == k
          for name, k in zip(("U", "V", "K"), (U, V, K))), "Reference modes or time")
    expected, = (r for r in reference["runs"] if
                 (r["n"], r["dt"], r["f"], r["epsilon"]) == (N, DT, F, EPSILON))
    solver = Solver(N, F)
    q = solver.initial(EPSILON)
    solver.test(q, EPSILON)
    e0, z0 = solver.totals(q)
    steps = round(INTERVAL / DT)
    check(steps * DT == INTERVAL and T % INTERVAL == 0, "Time grid")
    samples, fields = [], []
    for t in range(0, int(T) + 1, INTERVAL):
        if t:
            for _ in range(steps):
                q = solver.step(q, DT)
        energy, enstrophy = solver.totals(q)
        ed, zd = energy/e0 - 1, enstrophy/z0 - 1
        check(abs(ed) < 1e-6 and abs(zd) < 1e-6, "Excessive invariant drift")
        check(np.count_nonzero(q[~solver.keep]) == 0, "Unfiltered modes")
        e1, e2, e3 = [float(abs(q[k])**2 / solver.d[k] / e0) for k in (U, V, K)]
        samples.append(dict(t=t, e1=e1, e2=e2, e3=e3, other=energy/e0-e1-e2-e3,
                            energyDrift=ed, enstrophyDrift=zd))
        fields.append(display_field(solver, q))
    for name, value in samples[-1].items():
        if name != "t":
            check(abs(value - expected[name]) < 1e-10, f"Endpoint mismatch for {name}")

    scale = float(np.max(np.abs(fields)))
    check(np.isfinite(scale) and scale > 0, "Invalid field scale")
    frames = [base64.b64encode(np.rint(127 * field / scale + 128)
              .astype("uint8").tobytes()).decode("ascii") for field in fields]
    output = dict(n=SIZE, scale=scale, frames=frames, samples=samples)
    path = HERE / "reference" / "stress-frames.json"
    path.write_text(json.dumps(output, separators=(",", ":"), allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
