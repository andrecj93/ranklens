using System.Text.Json;
using RankLens.Grid;
using static System.Math;

namespace RankLens.Plasma;

public sealed record Point(int T, double Field, double Triad, double Network, double Other);
public sealed record Trial(double F, double Epsilon, bool Exact, double PhaseMismatch, int ModePairs,
    double TriadErrorPp, double NetworkErrorPp, double NetworkStepChangePp, Sensitivity Sensitivity, Point[] Samples);
public sealed record External(int Numerator, int Denominator, Wave U, Wave V, double T, double Field,
    double Triad, double Network, double GridChangePp, double TriadErrorPp, double NetworkErrorPp, Sensitivity Sensitivity);
public sealed record Stress(double GridChangePp, Trial Trial);
public sealed record Report(string PhysicsKit, double MaxRefinementPp, double MaxDealiasedPp,
    double MaxFinalTriadPp, double MaxFinalNetworkPp, double MaxSampledNetworkPp,
    Trial[] Runs, External[] Additional, Stress Stress);

/// <summary>Recompute the C# results, cross-check independent field data and keep errors in percentage points.</summary>
public static class Audit
{
    static readonly Wave U = new(1, -4), V = new(1, 2);
    static readonly (int Num, int Den, double Eps)[] Expected =
        [(1, 1, .01), (101, 100, .01), (2, 1, .01), (4, 1, .01), (8, 1, .01), (1, 1, .0025), (1, 1, .005), (1, 1, .02)];

    static double Get(this JsonElement e, string key) => e.GetProperty(key).GetDouble();
    static JsonElement[] Rows(this JsonElement e, string key = "runs") => e.GetProperty(key).EnumerateArray().ToArray();
    static Wave Vector(this JsonElement e, string key)
    {
        var a = e.Rows(key);
        Require(a.Length == 2, "Vector size");
        return new(a[0].GetInt32(), a[1].GetInt32());
    }
    static void Require(bool ok, string detail)
    {
        if (!ok) throw new InvalidDataException("Failed comparison: " + detail);
    }

    static double EnergyAt(JsonElement e)
    {
        double x = e.Get("e1"), y = e.Get("e2"), z = e.Get("e3"), other = e.Get("other");
        double drift = e.Get("energyDrift");
        Require(Abs(drift) < 1e-6 && Abs(e.Get("enstrophyDrift")) < 1e-6 &&
            x >= 0 && y >= 0 && z >= 0 && other >= -1e-12 && Abs(x + y + z + other - 1 - drift) < 1e-11, "Field invariants");
        return z;
    }

    static JsonElement[] CheckRun(JsonElement row, double f, double eps, int n, double dt, int ticks, double slope)
    {
        Require(row.Get("f") == f && row.Get("epsilon") == eps && row.Get("n") == n && row.Get("dt") == dt &&
            Abs(row.Get("initialSlope") / slope - 1) < 1e-9, "Field parameters or initial forcing");
        var samples = row.Rows("samples");
        Require(samples.Length == ticks + 1 && Abs(samples[0].Get("e1") - .25) < 1e-12 &&
            Abs(samples[0].Get("e2") - .75) < 1e-12 && EnergyAt(samples[0]) < 1e-24, "Initial condition");
        for (int i = 0; i < samples.Length; i++)
        {
            Require(samples[i].Get("t") == i * 100 / ticks, "Sampling times");
            EnergyAt(samples[i]);
        }
        return samples;
    }

    public static Report Run(string folder)
    {
        string reference = Path.Combine(folder, "reference", "field.json");
        string dealiased = Path.Combine(folder, "dealiased.json"), holdout = Path.Combine(folder, "holdout.json");
        using var field = JsonDocument.Parse(File.ReadAllBytes(reference));
        var data = field.RootElement;
        var runs = data.Rows();
        var checks = data.Rows("checks");
        var vectors = data.Rows("modes");
        Require(data.GetProperty("physicskit").GetString() == "0.4.1" &&
            data.GetProperty("moduleSha256").GetString() == "a51336ff1dc0d244b907dc903cd0f3580732cb69de7342645ff084e2c5c45a68" &&
            data.GetProperty("wheelSha256").GetString() == "397bab8e786d939fe602b05fb7544add3aeaabd5a10c85a6dcc1895ce99d5ee3" &&
            data.Get("nu") == 0 && data.Get("finalTime") == 100 && runs.Length == Expected.Length &&
            checks.Length == 3 * runs.Length && vectors.Length == 3 &&
            vectors.All(a => a.GetArrayLength() == 2) &&
            vectors.SelectMany(a => a.EnumerateArray().Select(e => e.GetInt32())).SequenceEqual(new[] { 4, 1, -2, 1, 2, 2 }),
            "PhysicsKit reference configuration");
        Trial[] results = new Trial[runs.Length];
        double refinement = 0;
        for (int i = 0; i < runs.Length; i++)
        {
            var (num, den, eps) = Expected[i];
            var triad = DriftWaves.Predict(U, V, num, den, eps);
            double f = triad.F;
            var network = Network.Solve(U, V, f, eps, 100);
            var fine = Network.Solve(U, V, f, eps, 100, maxStep: .03125);
            Require(triad.Exact == (f == 1) && network.ModePairs == 20, "Resonance or mode count");
            double slope = triad.Coupling * Sqrt(.25 * .75) * eps / Sqrt(1 + 8 / f);
            var samples = CheckRun(runs[i], f, eps, 64, .125, 20, slope);
            int j = i;
            foreach (var (n, dt) in new[] { (64, .0625), (96, .125), (96, .0625) })
            {
                var check = CheckRun(checks[j], f, eps, n, dt, 1, slope);
                refinement = Max(refinement, Abs(EnergyAt(check[^1]) - EnergyAt(samples[^1])));
                j += runs.Length;
            }
            double sensitivity = 0;
            var points = new Point[samples.Length];
            for (int t = 0; t < samples.Length; t++)
            {
                var p = network.Samples[t];
                sensitivity = Max(sensitivity, Abs(p.E3 - fine.Samples[t].E3));
                Require(p.Time == t * 5 && triad.Samples[t].Time == p.Time, "C# sample times");
                points[t] = new(t * 5, EnergyAt(samples[t]), triad.Samples[t].E3, p.E3, Max(0, samples[t].Get("other")));
            }
            var last = points[^1];
            results[i] = new(f, eps, triad.Exact, triad.PhaseMismatch, network.ModePairs,
                100 * Abs(last.Field - last.Triad), 100 * Abs(last.Field - last.Network), 100 * sensitivity,
                Sensitivity.Measure(U, V, f, eps, 100, network), points);
            Require(sensitivity < 1e-7, "Time-step sensitivity of the network");
        }
        Require(refinement < 1e-7 && Abs(refinement - data.Get("maxFinalE3Difference")) < 1e-12, "Field refinement");
        double independent = CheckDealiased(dealiased, results);
        var extra = Additional(holdout);
        double triadWorst = results.Max(t => t.TriadErrorPp), networkWorst = results.Max(t => t.NetworkErrorPp);
        double sampled = results.SelectMany(t => t.Samples).Max(p => 100 * Abs(p.Field - p.Network));
        Require(triadWorst is > 16.87 and < 16.89 && networkWorst is > .009 and < .01 &&
            sampled is > .024 and < .025 && results[1].Samples[^1].Field is > .5559 and < .556, $"Reference regression {triadWorst} {networkWorst} {sampled}");
        return new("0.4.1", 100 * refinement, 100 * independent, triadWorst, networkWorst, sampled, results, extra, HighAmplitude(folder));
    }

    static double CheckDealiased(string path, Trial[] trials)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(path));
        var rows = file.RootElement.Rows();
        Require(rows.Length == 12 && file.RootElement.Get("T") == 100, "Independent solver inputs");
        double worst = 0;
        foreach (var run in trials.Where(t => t.Epsilon >= .01))
            foreach (var (n, dt) in new[] { (96, .125), (144, .0625) })
            {
                var row = rows.Single(e => e.Get("n") == n && e.Get("dt") == dt &&
                    e.Get("f") == run.F && e.Get("epsilon") == run.Epsilon);
                worst = Max(worst, Abs(EnergyAt(row) - run.Samples[^1].Field));
            }
        Require(worst < 1e-7, "Independent solver difference");
        return worst;
    }

    static External[] Additional(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(path));
        var rows = file.RootElement.Rows();
        Require(rows.Length == 8, "Additional inputs");
        var results = new List<External>();
        (int Num, int Den, Wave U, Wave V)[] cases = [
            (10,1,new(1,-7),new(1,3)),(175,1,new(1,-2),new(4,7)),
            (875,1,new(1,-7),new(2,3)),(590,3,new(3,-9),new(14,18))];
        foreach (var (num, den, u, v) in cases)
        {
            JsonElement Read(int n) => rows.Single(e => e.Get("numerator") == num &&
                e.Get("denominator") == den && e.Get("epsilon") == .01 && e.Get("n") == n &&
                e.Vector("u") == u && e.Vector("v") == v && e.Vector("k") == new Wave(u.X + v.X, u.Y + v.Y));
            var coarse = Read(96);
            var fine = Read(144);
            double end = fine.Get("T"), field = EnergyAt(fine), change = Abs(field - EnergyAt(coarse));
            var triad = DriftWaves.Predict(u, v, num, den, .01, end);
            var network = Network.Solve(u, v, triad.F, .01, end);
            double speed = Abs(triad.Coupling) * Sqrt(triad.Samples[0].E1 * triad.Samples[0].E2);
            Require(triad.Exact && Abs(end - Min(.5 / speed, 300)) < 1e-9 && end == coarse.Get("T") &&
                Abs(fine.Get("dt") - end / Ceiling(end / .0625)) < 1e-12 &&
                Abs(coarse.Get("dt") - end / Ceiling(end / .125)) < 1e-12 && change < .0001, "Additional grid or time");
            double a = triad.Samples[^1].E3, b = network.Samples[^1].E3;
            results.Add(new(num, den, u, v, end, field, a, b, 100 * change, 100 * Abs(field - a), 100 * Abs(field - b),
                Sensitivity.Measure(u, v, triad.F, .01, end, network)));
        }
        return results.ToArray();
    }

    static Stress HighAmplitude(string folder)
    {
        using var file = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "stress.json")));
        var data = file.RootElement;
        var rows = data.Rows();
        Require(rows.Length == 4 && data.Get("T") == 100 && data.Vector("U") == new Wave(4, 1) &&
            data.Vector("V") == new Wave(-2, 1) && data.Vector("K") == new Wave(2, 2), "Stress inputs");
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i];
            Require(r.Get("n") == 96 + i * 48 && r.Get("dt") == (i == 0 ? .125 : .0625) && r.Get("f") == 1 &&
                r.Get("epsilon") == .04 && EnergyAt(r) is > .056 and < .057, "Stress reference");
        }
        var field = EnergyAt(rows[^1]);
        var delta = Abs(field - EnergyAt(rows[^2]));
        var triad = DriftWaves.Predict(U, V, 1, 1, .04);
        var network = Network.Solve(U, V, 1, .04, 100);
        var check = Sensitivity.Measure(U, V, 1, .04, 100, network);
        var error = Abs(network.Samples[^1].E3 - field);
        Require(delta < 2e-6 && error is > .0083 and < .0085 && check.ReviewField, "Stress check");
        using var trajectory = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "reference", "stress-frames.json")));
        var samples = trajectory.RootElement.Rows("samples");
        Require(samples.Length == 21 && EnergyAt(samples[0]) < 1e-24 && Abs(samples[0].Get("e1") - .25) < 1e-12 &&
            Abs(samples[0].Get("e2") - .75) < 1e-12 && Abs(EnergyAt(samples[^1]) - field) < 1e-12, "Stress trajectory");
        var fine = Network.Solve(U, V, 1, .04, 100, maxStep: .03125);
        var points = new Point[21];
        double step = 0;
        for (int i = 0; i < points.Length; i++)
        {
            Require(samples[i].Get("t") == i * 5, "Stress sample time");
            step = Max(step, Abs(fine.Samples[i].E3 - network.Samples[i].E3));
            points[i] = new(5 * i, EnergyAt(samples[i]), triad.Samples[i].E3, network.Samples[i].E3, Max(0, samples[i].Get("other")));
        }
        Require(step < 1e-6, "Stress step refinement");
        return new(100 * delta, new(1, .04, true, 0, network.ModePairs, 100 * Abs(triad.Samples[^1].E3 - field),
            100 * error, 100 * step, check, points));
    }
}
