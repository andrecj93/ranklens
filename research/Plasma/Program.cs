using System.Text.Json;
using RankLens.Plasma;
using RankLens.Grid;

try
{
    var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    object answer = args switch
    {
        ["predict", var x, var y, var m, var n, var num, var den, var eps, var time] =>
            Calculate(new(int.Parse(x), int.Parse(y)), new(int.Parse(m), int.Parse(n)), int.Parse(num), int.Parse(den), double.Parse(eps), double.Parse(time)),
        ["audit", var folder] => Audit.Run(folder),
        ["export", var folder, var output] => View.Export(folder, output),
        _ => throw new ArgumentException("Use audit folder | export folder output.html | predict Ux Uy Vx Vy Fnumerator Fdenominator epsilon endTime")
    };
    Console.WriteLine(JsonSerializer.Serialize(answer, options));
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

static object Calculate(Wave u, Wave v, int num, int den, double eps, double time)
{
    var reduced = DriftWaves.Predict(u, v, num, den, eps, time);
    var network = Network.Solve(u, v, reduced.F, eps, time);
    var sensitivity = Sensitivity.Measure(u, v, reduced.F, eps, time, network);
    return new { reduced, network, sensitivity };
}
