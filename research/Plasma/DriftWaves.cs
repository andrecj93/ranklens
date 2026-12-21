using System.Numerics;
using RankLens.Grid;

namespace RankLens.Plasma;

public readonly record struct Energy(double Time, double E1, double E2, double E3);
public sealed record Prediction(Wave U, Wave V, Wave K, double F, double Epsilon,
    bool Exact, double PhaseMismatch, double Coupling, double MaxEnergyDrift,
    double MaxEnstrophyDrift, Energy[] Samples);

/// <summary>Three interacting harmonics, including phase mismatch. No coupling to other modes.</summary>
public static class DriftWaves
{
    readonly record struct State(Complex X, Complex Y, Complex Z)
    {
        public static State operator +(State a, State b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static State operator *(double k, State x) => new(k * x.X, k * x.Y, k * x.Z);
    }

    static long Norm(Wave p) => (long)p.X * p.X + (long)p.Y * p.Y;
    static double Square(Complex z) => z.Real * z.Real + z.Imaginary * z.Imaginary;

    public static Prediction Predict(Wave u, Wave v, int numerator, int denominator,
        double epsilon, double endTime = 100, int intervals = 20, double maxStep = .025)
    {
        if (numerator <= 0 || denominator <= 0) throw new ArgumentOutOfRangeException(nameof(numerator), "Use a positive rational F.");
        if (!(epsilon > 0 && epsilon <= 1) || !(endTime > 0 && endTime <= 10000)
            || intervals is < 1 or > 10000 || !(maxStep > 0 && maxStep <= 1))
            throw new ArgumentException("Expected 0 < amplitude <= 1, duration in (0,10000], 1..10000 intervals and step in (0,1].");
        var k = new Wave(checked(u.X + v.X), checked(u.Y + v.Y));
        int h = new[] { u.X, u.Y, v.X, v.Y, k.X, k.Y }.Max(x => Math.Abs(x));
        if (h > 5000 || u.X <= 0 || v.X <= 0 || (long)u.X * v.Y == (long)u.Y * v.X)
            throw new ArgumentException("Use non-collinear inputs with positive horizontal components and H <= 5000.");
        long r = Norm(u), q = Norm(v), s = Norm(k);
        if (s <= Math.Min(r, q) || s >= Math.Max(r, q))
            throw new ArgumentException("This initial condition requires |K| strictly between |U| and |V|.");
        var pairs = Resonance.FindFinite(k, h, numerator, denominator).Pairs;
        bool exact = pairs.Any(p => p.U == u && p.V == v || p.U == v && p.V == u);
        double f = (double)numerator / denominator;
        double d1 = 1 + r / f, d2 = 1 + q / f, d3 = 1 + s / f;
        // Exact mismatch numerator avoids cancellation for nearly resonant inputs.
        BigInteger a = (BigInteger)denominator * r + numerator, b = (BigInteger)denominator * q + numerator,
            c = (BigInteger)denominator * s + numerator;
        BigInteger gap = k.X * a * b - (u.X * b + v.X * a) * c;
        if (gap.IsZero != exact) throw new InvalidDataException("Grid and frequency tests disagree.");
        double detuning = Math.Sqrt(f) * denominator * ((double)gap / (double)(a * b * c));
        double g = epsilon * ((long)u.X * v.Y - (long)u.Y * v.X) / f * ((q - r) / f) / Math.Sqrt(d1 * d2 * d3);
        double alpha = (double)(q - s) / (q - r), beta = 1 - alpha;
        State Rhs(State x) => new(-g * alpha * Complex.Conjugate(x.Y) * x.Z,
            -g * beta * Complex.Conjugate(x.X) * x.Z, g * x.X * x.Y + Complex.ImaginaryOne * detuning * x.Z);
        State p = new(Math.Sqrt(alpha), Math.Sqrt(beta), 0);
        double stride = endTime / intervals;
        double stepBound = Math.Min(maxStep, .02 / (Math.Abs(g) + Math.Abs(detuning)));
        double required = Math.Ceiling(stride / stepBound);
        if (required * intervals > 5_000_000) throw new ArgumentException("Too many integration steps. Reduce the interval or amplitude.");
        int steps = Math.Max(1, (int)required);
        double dt = stride / steps;
        List<Energy> results = [];
        double energyDrift = 0, enstrophyDrift = 0;
        for (int i = 0; i <= intervals; i++)
        {
            if (i != 0)
                for (int j = 0; j < steps; j++)
                {
                    var k1 = Rhs(p);
                    var k2 = Rhs(p + (dt / 2) * k1);
                    var k3 = Rhs(p + (dt / 2) * k2);
                    var k4 = Rhs(p + dt * k3);
                    p = p + (dt / 6) * (k1 + 2 * k2 + 2 * k3 + k4);
                }
            double x = Square(p.X), y = Square(p.Y), z = Square(p.Z);
            results.Add(new(i * stride, x, y, z));
            energyDrift = Math.Max(energyDrift, Math.Abs(x + y + z - 1));
            enstrophyDrift = Math.Max(enstrophyDrift, Math.Abs((d1 * x + d2 * y + d3 * z) / d3 - 1));
            if (exact && Math.Abs(Math.Pow(Math.Tanh(g * Math.Sqrt(alpha * beta) * i * stride), 2) - z) > 1e-8)
                throw new InvalidDataException("Reference trajectory no longer resolved.");
        }
        if (!(energyDrift < 1e-8 && enstrophyDrift < 1e-8)) throw new InvalidDataException("Conservation error exceeds tolerance.");
        return new(u, v, k, f, epsilon, exact, detuning, g, energyDrift, enstrophyDrift, results.ToArray());
    }
}
