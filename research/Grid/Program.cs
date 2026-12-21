using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using RankLens.Grid;

try
{
    var model = args switch
    {
        ["test"] => Checks.Run(),
        ["catalog", var file] => Checks.Catalog(file),
        ["catalog-bench", var file] => Checks.Catalog(file,1),
        ["catalog-bench", var file, var n] => Checks.Catalog(file,int.Parse(n)>0 ? int.Parse(n) : throw new ArgumentOutOfRangeException(nameof(n))),
        ["list", var x, var y, var h] => Resonance.Find(new(int.Parse(x), int.Parse(y)), int.Parse(h)),
        ["finite", var x, var y, var h, var n, var d] => Finite(new(int.Parse(x),int.Parse(y)),int.Parse(h),int.Parse(n),int.Parse(d),null),
        ["finite", var x, var y, var h, var n, var d, var times] => Finite(new(int.Parse(x),int.Parse(y)),int.Parse(h),int.Parse(n),int.Parse(d),int.Parse(times)),
        ["finite-box", var h, var n, var d] => Box(int.Parse(h),int.Parse(n),int.Parse(d)),
        ["bench"] => Benchmark(new(352,404), 5000, 5),
        ["bench", var x, var y, var h] => Benchmark(new(int.Parse(x), int.Parse(y)), int.Parse(h), 5),
        ["bench", var x, var y, var h, var n] => Benchmark(new(int.Parse(x), int.Parse(y)), int.Parse(h), int.Parse(n)),
        _ => throw new ArgumentException("Use test | list Kx Ky H | finite Kx Ky H N D [repetitions] | finite-box H N D | bench [Kx Ky H [repetitions]] | catalog appendix.txt | catalog-bench appendix.txt [repetitions]")
    };
    Console.WriteLine(JsonSerializer.Serialize(model, new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    }));
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static object Box(int h, int numerator, int denominator)
{
    var triads=Resonance.PositiveBox(h,numerator,denominator).ToArray();
    return new {numerator,denominator,h,count=triads.Length,triads};
}

static object Finite(Wave k, int h, int numerator, int denominator, int? repetitions)
{
    object result = repetitions.HasValue ? Benchmark(k,h,repetitions.Value,numerator,denominator)
        : Resonance.FindFinite(k,h,numerator,denominator);
    return new { numerator, denominator, result };
}

static object Benchmark(Wave k, int h, int repetitions, int numerator = 0, int denominator = 1)
{
    if (repetitions is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(repetitions), "Choose 1 to 100 repeats.");
    var expected = Resonance.FindFinite(k, h, numerator, denominator);
    if (expected.DomainSize == 0) throw new ArgumentException("Empty benchmark domain. Choose a larger H.");
    var full = new List<double>();
    var fast = new List<double>();
    void Run(bool exhaustive, bool warm = false)
    {
        long start = Stopwatch.GetTimestamp();
        var result = Resonance.FindFinite(k, h, numerator, denominator, exhaustive);
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Checks.Compare(expected, result);
        if (!warm) (exhaustive ? full : fast).Add(ms);
    }
    Run(true, true);
    Run(false, true);
    for (int i = 0; i < repetitions; i++)
    {
        Run(i % 2 == 0);
        Run(i % 2 != 0);
    }
    double Median(List<double> values)
    {
        var sorted = values.Order().ToArray();
        return (sorted[(values.Count - 1)/2] + sorted[values.Count/2]) / 2;
    }
    double m1 = Median(full), m2 = Median(fast);
    return new
    {
        runtime = RuntimeInformation.FrameworkDescription,
        system = RuntimeInformation.OSDescription,
        architecture = RuntimeInformation.ProcessArchitecture.ToString(),
        repetitions, samePairs = true, count = expected.Pairs.Length,
        grid = expected, exhaustiveCandidates = expected.DomainSize,
        sieveCandidates = expected.CandidatesChecked,
        medianExhaustiveMs = m1, medianSieveMs = m2,
        ratioOfMedians = m2 > 0 ? (double?)Math.Round(m1/m2,2) : null,
        exhaustiveMs = full, sieveMs = fast
    };
}
