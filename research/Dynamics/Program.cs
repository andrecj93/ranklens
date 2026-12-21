using System.Numerics;
using System.Text.Json;
using RankLens.Dynamics;

try
{
    var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    if (args is ["--radius-test"])
    {
        Console.WriteLine(JsonSerializer.Serialize(RadiusTest.Run(), json));
        Console.Error.WriteLine("PASS  Finite-radius counts, disjointness and F = 875 cluster sizes.");
        return 0;
    }
    Scenario[] runs;
    if (args.Length == 0 || args is ["--test"])
    {
        runs = [
            Bench.Run("#14", new(2, -49), new(190, 155)),
            Bench.Run("#209", new(99, -335), new(253, 739)),
            Bench.Run("H6144", new(976, -5429), new(5168, 3961))
        ];
        if (args.Length != 0)
        {
            Bench.Test(runs);
            Console.Error.WriteLine("PASS  Dynamics, analytic solution, invariants, sign changes and negative controls.");
        }
    }
    else if (args.Length == 4 && args.All(s => int.TryParse(s, out _)))
    {
        int[] c = args.Select(int.Parse).ToArray();
        runs = [Bench.Run("custom", new(c[0], c[1]), new(c[2], c[3]))];
    }
    else
    {
        Console.Error.WriteLine("Usage: Dynamics [--test | --radius-test | Ux Uy Vx Vy]");
        return 2;
    }
    Console.WriteLine(JsonSerializer.Serialize(runs, json));
    return 0;
}
catch (Exception error) when (error is ArgumentException or InvalidDataException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

namespace RankLens.Dynamics
{
    readonly record struct Wave(long X, long Y)
    {
        public long Norm => X * X + Y * Y;
        public long[] Pair => [X, Y];
        public Wave Positive => X < 0 ? new(-X, -Y) : this;
        public static Wave operator +(Wave a, Wave b) => new(a.X + b.X, a.Y + b.Y);
        public long Cross(Wave b) => X * b.Y - Y * b.X;
    }

    readonly record struct Amplitudes(double X, double Y, double Z)
    {
        public static Amplitudes operator +(Amplitudes u, Amplitudes v)
            => new(u.X + v.X, u.Y + v.Y, u.Z + v.Z);
        public static Amplitudes operator *(double f, Amplitudes u)
            => new(f * u.X, f * u.Y, f * u.Z);
    }

    readonly record struct Sample(double T, double E1, double E2, double E3,
        double AnalyticE3, double DroppedE3, double DirectE3, double ToleranceE3);

    sealed record Scenario(string Id, long[] U, long[] V, long[] K, double A, double B,
        double DoubleResidual, double RoundoffTolerance, bool DirectAccepted, bool ToleranceAccepted,
        bool ExactAccepted, bool DetunedForAnyPositiveF, double MaxEnergyDrift,
        double MaxRelativeEnstrophyDrift, double MaxAmplitudeError, Sample[] Samples);

    static class Bench
    {
        const int Limit = 1_000_000;
        const int StepsPerSample = 40;
        const int SamplesPerTime = 10;

        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidDataException(message);
        }

        // The real field includes the negative of every wave vector. Flip whole
        // vectors, then move the largest horizontal component to the output.
        static (Wave, Wave, Wave) Orient(Wave u, Wave v)
        {
            Wave[] waves = [u, v, u + v];
            if (waves.Any(w => Math.Abs(w.X) > Limit || Math.Abs(w.Y) > Limit))
                throw new ArgumentException($"All components of U, V and U+V must be within ±{Limit}.");
            if (waves.Any(w => w.X == 0) || u.Cross(v) == 0 || waves.Select(w => w.Norm).Distinct().Count() != 3)
                throw new ArgumentException("Expected a non-zonal, non-collinear triad with three different squared norms.");
            Wave[] positive = waves.Select(w => w.Positive).ToArray();
            int i = Array.FindIndex(positive, w => w.X == positive.Max(z => z.X));
            Wave[] pair = positive.Where((_, j) => j != i).ToArray();
            Check(pair[0] + pair[1] == positive[i], "Invalid reorientation.");
            return (pair[0], pair[1], positive[i]);
        }

        // Interaction representation, one isolated resonant triad. See README for the normalization.
        static Amplitudes Step(Amplitudes state, double a, double b, double dt)
        {
            Amplitudes Derivative(Amplitudes p) => new(-a * p.Y * p.Z, -b * p.X * p.Z, p.X * p.Y);
            var k1 = Derivative(state);
            var k2 = Derivative(state + (dt / 2) * k1);
            var k3 = Derivative(state + (dt / 2) * k2);
            var k4 = Derivative(state + dt * k3);
            return state + (dt / 6) * (k1 + 2 * k2 + 2 * k3 + k4);
        }

        public static Scenario Run(string id, Wave inputU, Wave inputV)
        {
            var (u, v, k) = Orient(inputU, inputV);
            long r = u.Norm, q = v.Norm, s = k.Norm;
            BigInteger constant = (BigInteger)u.X * q * (s - r) + (BigInteger)v.X * r * (s - q);
            if (!constant.IsZero) throw new ArgumentException("This triad is not exactly resonant at F = 0.");
            BigInteger slope = (BigInteger)u.X * (s - r) + (BigInteger)v.X * (s - q);
            Check(!slope.IsZero, "Unexpected zero slope in the finite-radius dispersion relation.");

            double f1 = (double)u.X / r, f2 = (double)v.X / q, f3 = (double)k.X / s;
            double residual = f1 + f2 - f3;
            double tolerance = 8 * (Math.BitIncrement(1.0) - 1) * (f1 + f2 + f3);
            bool direct = residual == 0, near = Math.Abs(residual) <= tolerance;
            double a = (double)(q - s) / (q - r), b = (double)(s - r) / (q - r);
            Check(a is > 0 and < 1 && b is > 0 and < 1, "Output norm must be intermediate.");
            double x0 = Math.Sqrt(a), y0 = Math.Sqrt(b), rate = Math.Sqrt(a * b);
            var state = new Amplitudes(x0, y0, 0);
            double maxEnergy = 0, maxEnstrophy = 0, maxError = 0;
            var samples = new List<Sample>();
            const int perTime = StepsPerSample * SamplesPerTime;
            for (int step = 0; step <= 4 * perTime; step++)
            {
                if (step > 0) state = Step(state, a, b, 1.0 / perTime);
                double t = (double)step / perTime;
                var (x, y, z) = state;
                double e1 = x * x, e2 = y * y, e3 = z * z;
                maxEnergy = Math.Max(maxEnergy, Math.Abs(e1 + e2 + e3 - 1));
                maxEnstrophy = Math.Max(maxEnstrophy, Math.Abs(r * e1 + q * e2 + s * e3 - s) / s);
                double cosh = Math.Cosh(rate * t), expectedZ = Math.Tanh(rate * t);
                maxError = Math.Max(maxError, Math.Abs(x - x0 / cosh));
                maxError = Math.Max(maxError, Math.Abs(y - y0 / cosh));
                maxError = Math.Max(maxError, Math.Abs(z - expectedZ));
                if (step % StepsPerSample == 0)
                    samples.Add(new(t, e1, e2, e3, expectedZ * expectedZ, 0, direct ? e3 : 0, near ? e3 : 0));
            }
            Check(maxEnergy < 1e-10 && maxEnstrophy < 1e-10 && maxError < 1e-10, "Numerical validation failed.");
            return new(id, u.Pair, v.Pair, k.Pair, a, b, residual, tolerance, direct, near, constant.IsZero,
                !slope.IsZero, maxEnergy, maxEnstrophy, maxError, samples.ToArray());
        }

        public static void Test(Scenario[] runs)
        {
            double[] expected = [0.44999970664193767, 0.5447415925043454, 0.44999970664193767];
            for (int i = 0; i < runs.Length; i++)
            {
                var run = runs[i];
                Check(run.ExactAccepted && run.ToleranceAccepted && !run.DirectAccepted, "Control classification changed.");
                Check(run.Samples.Length == 41 && run.Samples[20].T == 2 && run.Samples[40].T == 4 &&
                    Math.Abs(run.Samples[20].E3 - expected[i]) < 1e-10, "Energy reference mismatch.");
            }
            var first = Run("positive", new(1, -8), new(15, 10));
            Check(first.DirectAccepted && first.A == 0.25, "Direct equality positive control failed.");
            var flipped = Run("flipped", new(-192, -106), new(2, -49));
            var swapped = Run("swapped", new(190, 155), new(2, -49));
            Check(new[] {flipped, swapped}.All(t => t.K.SequenceEqual(runs[0].K) &&
                Math.Abs(t.Samples[20].E3 - runs[0].Samples[20].E3) < 1e-12), "Symmetry failure.");
            var scaled = Run("large", new(10000, -245000), new(950000, 775000));
            Check(scaled.A == runs[0].A, "Large exact scale failed.");
            static void Reject(Wave u, Wave v)
            {
                try { Run("invalid", u, v); }
                catch (ArgumentException) { return; }
                throw new InvalidDataException("Invalid control accepted.");
            }
            Reject(new(2, -49), new(190, 156));
            Reject(new(0, 3), new(1, 4));
            Reject(new(1, 2), new(2, 4));
            Reject(new(1, 2), new(1, -2));
            Reject(new(1_000_000, 0), new(1, 8));
        }
    }
}
