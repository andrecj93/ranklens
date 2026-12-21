using RankLens.Grid;

namespace RankLens.Plasma;

/// <summary>Compare two finite projections. Small changes cannot certify accuracy.</summary>
public sealed record Sensitivity(int LargerModePairs, double LargerE3, double FinalChangePp,
    double MaxSampledChangePp, double TolerancePp, bool ReviewField)
{
    public static Sensitivity Measure(Wave u, Wave v, double f, double epsilon, double endTime,
        NetworkRun basic, double tolerancePp = .1)
    {
        if (!(tolerancePp > 0 && tolerancePp <= 100)) throw new ArgumentOutOfRangeException(nameof(tolerancePp));
        var larger = Network.Solve(u, v, f, epsilon, endTime, depth: 6, intervals: basic.Samples.Length - 1);
        var changes = larger.Samples.Zip(basic.Samples, (x, y) => 100 * Math.Abs(x.E3 - y.E3)).ToArray();
        return new(larger.ModePairs, larger.Samples[^1].E3, changes[^1], changes.Max(), tolerancePp,
            changes.Max() > tolerancePp);
    }
}
