"""Reproduce the two-grid Hasegawa–Mima control with NumPy only.

Run python3 dealias.py > my-results.json (or add --jobs 3). The default
uses one worker. This diagnostic is independent of the PhysicsKit code.
Modes use (x,y) Fourier indices on a periodic square of side 2*pi*sqrt(f).
We advance normalized Fourier coefficients of q = Laplacian(phi) - phi by
classical RK4, without forcing or viscosity. At every stage retain |i|,|j|
strictly below n/3. Then a product of two retained modes cannot alias onto
a retained mode. This removes quadratic aliasing, not truncation error.

Energies include the conjugate mode and are divided by initial energy.
Drifts are signed final changes divided by the corresponding initial total.
Only the endpoint is compared. The two grids also use different time steps
so their difference measures combined sensitivity to both refinements.
"""

import argparse
from concurrent.futures import ProcessPoolExecutor
import json
import math
import numpy as np

U, V, K = (4, 1), (-2, 1), (2, 2)
T = 100.0
CONFIGS = ((1., .01), (1.01, .01), (2., .01), (4., .01), (8., .01), (1., .02))
GRIDS = ((96, .125), (144, .0625))


def check(ok, message):
    if not ok:
        raise ArithmeticError(message)


class Solver:
    def __init__(self, n, f):
        self.n = n
        self.f = f
        i = np.rint(np.fft.fftfreq(n) * n)[:, None]
        j = np.arange(n // 2 + 1)[None, :]
        self.keep = (3 * np.abs(i) < n) & (3 * j < n)
        self.d = 1 + (i*i + j*j) / f
        dx = 1j * i / math.sqrt(f)
        dy = 1j * j / math.sqrt(f)
        # One inverse transform batch gives phi_x, phi_y, q_x, q_y.
        self.derivatives = np.stack((-dx / self.d, -dy / self.d,
                                     np.broadcast_to(dx, self.d.shape),
                                     np.broadcast_to(dy, self.d.shape)))
        self.linear = dy / self.d
        self.weight = np.ones(n // 2 + 1)
        self.weight[0] = self.weight[-1] = 0.5

    def initial(self, epsilon):
        q = np.zeros_like(self.d, dtype=complex)
        # Positive ky stores a cosine and its conjugate in one rFFT entry.
        q[U] = -epsilon * math.sqrt(.25 * self.d[U])
        q[V] = -epsilon * math.sqrt(.75 * self.d[V])
        return q

    def rhs(self, q):
        px, py, qx, qy = np.fft.irfft2(self.derivatives * q, norm="forward")
        nonlinear = np.fft.rfft2(py*qx - px*qy, norm="forward")
        return (nonlinear + self.linear*q) * self.keep

    def step(self, q, dt):
        a = self.rhs(q)
        b = self.rhs(q + .5*dt*a)
        c = self.rhs(q + .5*dt*b)
        d = self.rhs(q + dt*c)
        return q + (dt/6)*(a + 2*b + 2*c + d)

    def totals(self, q):
        power = self.weight * np.abs(q)**2
        return float(np.sum(power/self.d)), float(np.sum(power))

    def test(self, q0, eps):
        energy, enstrophy = self.totals(q0)
        check(abs(energy/eps**2 - 1) < 1e-14, "Initial energy")
        check(abs(enstrophy/(eps**2*self.d[K]) - 1) < 1e-14, "Initial enstrophy")
        # A pure plane wave has zero self-advection.
        plane = q0.copy()
        plane[V] = 0
        expected = 1j * plane / (math.sqrt(self.f) * self.d[U])
        check(np.max(np.abs(self.rhs(plane)-expected)) < 1e-14, "Linear frequency")
        # At time zero only the ordered pairs (U,V) and (V,U) drive K.
        rate = 72 / self.f**2 * q0[U] * q0[V] / (self.d[U] * self.d[V])
        check(abs(self.rhs(q0)[K]/rate - 1) < 1e-12, "Initial transfer")
        # Sum of two retained modes can wrap around at the grid edge.
        # The aliased high sum must be removed, the low difference retained.
        h = (self.n-1)//3
        pair = np.zeros_like(q0)
        pair[(h, 1)] = pair[(h-1, 2)] = 1
        response = self.rhs(pair)
        check(abs(response[(2*h-1, 3)]) == 0 and abs(response[(-1, 1)]) > 1e-10,
              "Quadratic alias removal")


def solve(job):
    n, dt, f, epsilon = job
    solver = Solver(n, f)
    q = solver.initial(epsilon)
    solver.test(q, epsilon)
    e0, z0 = solver.totals(q)
    count = round(T/dt)
    check(count*dt == T, "Endpoint")
    for _ in range(count):
        q = solver.step(q, dt)
    energy, enstrophy = solver.totals(q)
    ed = energy/e0 - 1
    zd = enstrophy/z0 - 1
    check(abs(ed) < 1e-6 and abs(zd) < 1e-6, "Excessive invariant drift")
    check(np.count_nonzero(q[~solver.keep]) == 0, "Unfiltered modes")
    e1, e2, e3 = [float(abs(q[k])**2 / solver.d[k] / e0) for k in (U, V, K)]
    return dict(n=n, dt=dt, f=f, epsilon=epsilon, e1=e1, e2=e2, e3=e3,
                other=energy/e0-e1-e2-e3, energyDrift=ed, enstrophyDrift=zd)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--jobs", type=int, default=1, choices=range(1, 13))
    parser.add_argument("--stress", action="store_true", help="Repeat the high-amplitude check")
    args = parser.parse_args()
    jobs = args.jobs
    inputs = ([(n, .125 if n == 96 else .0625, 1., .04) for n in (96,144,192,240)]
              if args.stress else [grid + case for grid in GRIDS for case in CONFIGS])
    if jobs == 1:
        runs = list(map(solve, inputs))
    else:
        with ProcessPoolExecutor(jobs) as pool:
            runs = list(pool.map(solve, inputs))
    if args.stress:
        check(abs(runs[-2]["e3"] - runs[-1]["e3"]) < 2e-6, "Grid refinement")
        print(json.dumps(dict(T=T,U=U,V=V,K=K,numpy=np.__version__,runs=runs), indent=2, allow_nan=False))
        raise SystemExit(0)
    for coarse, fine in zip(runs[:len(CONFIGS)], runs[len(CONFIGS):], strict=True):
        check(abs(coarse["e3"] - fine["e3"]) < 1e-6, "Grid/time refinement")
    print(json.dumps(dict(model="Dealiased Hasegawa-Mima, strict two-thirds rule",
                          T=T, numpy=np.__version__, runs=runs), indent=2, allow_nan=False))
