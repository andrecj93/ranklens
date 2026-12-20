using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.Json;
using RankLens;

var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
void Print<T>(T result) => Console.WriteLine(JsonSerializer.Serialize(result, json));

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
try
{
    switch (args)
    {
        case [] or ["--help"] or ["help"] or ["-h"]:
            Console.WriteLine("""
                RankLens | .NET 10
                area N              Count representations for a positive 32-bit area
                curve               Compute both bounds for 234446.a1
                export FILE.html    Save a standalone classroom demo with precomputed results
                audit DIR           Check pinned data and binary digests only
                replay DIR          Audit + negative control + both Lean comparisons
                lab                 Open the local classroom server on port 5187
                lab --proof DIR     Replay first, then serve with live evidence
                See docs/replay.md before running the Linux x64 proof tools.
                """);
            break;
        case ["area", var number] when int.TryParse(number, NumberStyles.None,
            CultureInfo.InvariantCulture, out int area) && area > 0:
            Print(Evidence(area));
            break;
        case ["curve"]:
            Print(RankCertificate.Compute());
            break;
        case ["export", var path] when path.EndsWith(".html", StringComparison.OrdinalIgnoreCase):
            await ExportLab(path);
            break;
        case ["audit", var dir]:
            await ProofReplay.AuditAsync(dir, Console.Error, stop.Token);
            Print(new { hashesMatch = true, proofChecked = false });
            break;
        case ["replay", var directory]:
            Print(await ProofReplay.VerifyAsync(directory, Console.Error, stop.Token));
            break;
        case ["lab"] or ["lab", "--proof", _]:
            ReplayReport? proof = args.Length == 1 ? null :
                await ProofReplay.VerifyAsync(args[2], Console.Error, stop.Token);
            await Serve(proof, stop.Token);
            break;
        default:
            Console.Error.WriteLine("Invalid command or area. Use --help. Area must be 1..2147483647.");
            return 2;
    }
    return 0;
}
catch (OperationCanceledException) when (stop.IsCancellationRequested)
{
    Console.Error.WriteLine("Cancelled.");
    return 130;
}
catch (Exception error)
{
    Console.Error.WriteLine($"RankLens stopped: {error.Message}");
    return 1;
}

static object Evidence(int area)
{
    var t = CongruentNumbers.Decide(area);
    var example = CongruentNumbers.FindExample(area);
    if (example != null && !t.IsCongruent)
        throw new InvalidDataException("The witness contradicts the representation counts.");
    return new
    {
        t.Area, t.SquareFreeArea, t.Scale, t.AllCount, t.EvenZCount,
        t.IsCongruent, t.RequiresBsd, example,
        evidence = example != null ? "rational-witness" :
            t.IsCongruent ? "tunnell-with-rank-bsd" : "tunnell-exclusion"
    };
}

static async Task Serve(ReplayReport? replay, CancellationToken token)
{
    // Do not accept external binding options from command line arguments.
    var builder = WebApplication.CreateSlimBuilder(Array.Empty<string>());
    builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 5187));
    builder.Logging.ClearProviders();
    var app = builder.Build();
    string html = await ReadLab();
    var curve = new Lazy<RankResult>(RankCertificate.Compute);
    app.Use(async (context, next) =>
    {
        if (context.Request.Host.Host is not ("127.0.0.1" or "localhost"))
        {
            context.Response.StatusCode = 400;
            return;
        }
        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; " +
            "img-src data:; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
        headers.CacheControl = "no-store";
        headers.XContentTypeOptions = "nosniff";
        await next();
    });
    app.MapGet("/", () => Results.Content(html, "text/html; charset=utf-8"));
    app.MapGet("/api/curve", () => curve.Value);
    app.MapGet("/api/area/{n:int}", (int n) => n is >=1 and <=1_000_000
        ? Results.Ok(Evidence(n)) : Results.BadRequest("Area must be 1..1000000."));
    app.MapGet("/api/proof", () => ProofStatus(replay));
    await app.StartAsync(token);
    Console.WriteLine("RankLens lab: http://127.0.0.1:5187/  |  Ctrl+C to stop");
    await app.WaitForShutdownAsync(token);
}

static object ProofStatus(ReplayReport? replay) => new
{
    verified = replay is not null,
    theorem = ProofReplay.Theorem, commit = ProofReplay.Commit,
    checks = replay?.Checks.Where(x => x.ExitCode == 0).Select(x => x.Tool).ToArray() ?? [],
    completedUtc = replay?.FinishedUtc
};

static async Task<string> ReadLab()
{
    using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("RankLens.Index.html")
        ?? throw new InvalidOperationException("The lab resource is missing.");
    using var reader = new StreamReader(resource);
    return await reader.ReadToEndAsync();
}

static async Task ExportLab(string path)
{
    var data = new Dictionary<string, object>
    {
        ["curve"] = RankCertificate.Compute(),
        ["proof"] = ProofStatus(null)
    };
    for (int area = 1; area <= 200; area++)
        data["area/" + area.ToString(CultureInfo.InvariantCulture)] = Evidence(area);
    const string marker = "null /* offline data */";
    string html = await ReadLab();
    if (!html.Contains(marker)) throw new InvalidDataException("Offline data marker is missing.");
    html = html.Replace(marker, JsonSerializer.Serialize(data, JsonSerializerOptions.Web));
    await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
    await using var writer = new StreamWriter(file);
    await writer.WriteAsync(html);
}
