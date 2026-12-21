using System.Numerics;
using RankLens.Grid;

namespace RankLens.Plasma;

public sealed record NetworkRun(int Depth, int ModePairs, int Interactions, int Steps,
    double MaxEnergyDrift, double MaxEnstrophyDrift, Energy[] Samples);

/// <summary>Fourier projection onto m U + n V, excluding the mean and retaining |m|+|n| up to depth.</summary>
public static class Network
{
    readonly record struct Mode(int I, int J, int X, int Y, double Weight, double Drift);
    readonly record struct Term(int P, int Q, int K, double Scale);

    public static NetworkRun Solve(Wave u, Wave v, double f, double epsilon, double endTime,
        int depth = 4, int intervals = 20, double maxStep = .0625)
    {
        if (!(f >= .001 && f <= 1e6 && epsilon > 0 && epsilon <= 1 && endTime > 0 && endTime <= 10000
            && maxStep > 0 && maxStep <= .125) || depth is < 2 or > 8 || intervals is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(f), "Invalid parameter or integration limits.");
        if (u.X <= 0 || v.X <= 0 || new[] { u.X, u.Y, v.X, v.Y }.Any(z => Math.Abs((long)z) > 5000) ||
            (long)u.X * v.Y == (long)u.Y * v.X)
            throw new ArgumentException("Non-collinear inputs with positive horizontal components and H <= 5000 required.");
        var modes = new List<Mode>();
        var index = new Dictionary<(int, int), int>();
        for (int i = -depth; i <= depth; i++)
            for (int j = -depth; j <= depth; j++)
            {
                if (Math.Abs(i) + Math.Abs(j) > depth || i == 0 && j == 0) continue;
                int x = i * u.X + j * v.X, y = i * u.Y + j * v.Y;
                double d = 1 + ((long)x * x + (long)y * y) / f;
                index.Add((i, j), modes.Count);
                modes.Add(new(i, j, x, y, d, x / (Math.Sqrt(f) * d)));
            }
        int count = modes.Count, first = index[(1, 0)], second = index[(0, 1)], third = index[(1, 1)];
        double w = modes[third].Weight;
        double alpha = (modes[second].Weight - w) / (modes[second].Weight - modes[first].Weight);
        if (!(alpha > 0 && alpha < 1)) throw new ArgumentException("Output norm must be intermediate.");
        var terms = new List<Term>();
        for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
            {
                var p = modes[i]; var q = modes[j];
                if (!index.TryGetValue((p.I + q.I, p.J + q.J), out int k)) continue;
                long cross = (long)p.X * q.Y - (long)p.Y * q.X;
                if (cross == 0 || p.Weight == q.Weight) continue;
                var coefficient = epsilon * (cross / f) * (q.Weight - p.Weight) / Math.Sqrt(p.Weight * q.Weight * modes[k].Weight);
                terms.Add(new(i, j, k, coefficient));
            }
        var interactions = terms.ToArray();
        var dispersion = modes.Select(m => m.Drift).ToArray();
        void Derivative(Complex[] state, Complex[] rhs)
        {
            for (int i = 0; i < count; i++) rhs[i] = new(-dispersion[i] * state[i].Imaginary, dispersion[i] * state[i].Real);
            foreach (var t in interactions) rhs[t.K] += t.Scale * state[t.P] * state[t.Q];
        }
        var a = new Complex[count]; var tmp = new Complex[count];
        var k1 = new Complex[count]; var k2 = new Complex[count]; var k3 = new Complex[count]; var k4 = new Complex[count];
        a[first] = a[index[(-1, 0)]] = Math.Sqrt(alpha);
        a[second] = a[index[(0, -1)]] = Math.Sqrt(1 - alpha);
        var stride = endTime / intervals;
        double perInterval = Math.Ceiling(stride / maxStep);
        if (perInterval * intervals > 1_000_000) throw new ArgumentOutOfRangeException(nameof(endTime));
        int subSteps = Math.Max(1, (int)perInterval);
        double dt = stride / subSteps;
        double eDrift = 0, zDrift = 0;
        var samples = new List<Energy>();
        static double Power(Complex v) => v.Real * v.Real + v.Imaginary * v.Imaginary;
        void Stage(Complex[] slope, Complex[] next, double step)
        {
            for (int i = 0; i < count; i++) tmp[i] = a[i] + step * slope[i];
            Derivative(tmp, next);
        }
        for (int t = 0; t <= intervals; t++)
        {
            if (t > 0)
                for (int n = 0; n < subSteps; n++)
                {
                    Derivative(a, k1); Stage(k1, k2, dt / 2); Stage(k2, k3, dt / 2); Stage(k3, k4, dt);
                    for (int i = 0; i < count; i++) a[i] += (dt / 6) * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]);
                }
            double total = 0, enstrophy = 0;
            for (int i = 0; i < count; i++)
            {
                double power = Power(a[i]) * .5;
                total += power;
                enstrophy += modes[i].Weight * power;
            }
            eDrift = Math.Max(eDrift, Math.Abs(total - 1));
            zDrift = Math.Max(zDrift, Math.Abs(enstrophy / w - 1));
            if (!(eDrift < 1e-6 && zDrift < 1e-6)) throw new InvalidDataException("Projection unstable. Reduce the step.");
            samples.Add(new(t * stride, Power(a[first]), Power(a[second]), Power(a[third])));
        }
        return new(depth, count / 2, terms.Count, subSteps * intervals, eDrift, zDrift, samples.ToArray());
    }
}
