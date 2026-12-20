using System.Numerics;
using RankLens;

// No test adapter required. Return nonzero on the first failure.
int assertions = 0;
void Check(bool ok, string description)
{
    assertions++;
    if (!ok) throw new Exception($"FAILED: {description}");
}
void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { assertions++; return; }
    throw new Exception($"Expected {typeof(T).Name}");
}

static (long All, long Even) Reference(int n)
{
    // Enumerate all signs directly in the original forms, without parity pruning.
    int a = (n % 2 == 0) ? 8 : 2;
    int b = (n % 2 == 0) ? 2 : 1;
    int c = (n % 2 == 0) ? 16 : 8;
    int limit = (int)Math.Sqrt(n);
    long all = 0, even = 0;
    for (int x = -limit; x <= limit; ++x)
    for (int y = -limit; y <= limit; ++y)
    for (int z = -limit; z <= limit; ++z)
        if (a*x*x + b*y*y + c*z*z == n)
        {
            all++;
            if (z % 2 == 0) even++;
        }
    return (all, even);
}

void CheckArea(int area)
{
    var t = CongruentNumbers.Decide(area);
    Check(t.Scale > 0 && t.SquareFreeArea > 0 &&
          (long)t.Scale * t.Scale * t.SquareFreeArea == area, $"Reduction {area}");
    for (long j = 2; j*j <= t.SquareFreeArea; j++)
        Check(t.SquareFreeArea % (j*j) != 0, $"Square-free part of {area}");
    if (area <= 500)
        Check(Reference(t.SquareFreeArea) == (t.AllCount, t.EvenZCount), $"Counts for {area}");
    Check(t.IsCongruent == (t.AllCount == 2*t.EvenZCount) &&
          t.RequiresBsd == t.IsCongruent, $"BSD dependency for {area}");

    if (CongruentNumbers.FindExample(area) is not { } example) return;
    Check(t.IsCongruent && example.Length == 3, $"Contradictory witness for {area}");
    var parts = example.Select(f => f.Split('/').Select(BigInteger.Parse).ToArray()).ToArray();
    BigInteger[] den = parts.Select(p => p.Length == 1 ? BigInteger.One : p[1]).ToArray();
    BigInteger d = den[0] * den[1] * den[2];
    var a = parts.Select((p,i) => p[0]*d/den[i]).ToArray();
    Check(a.All(n => n > 0) && a[0]*a[0]+a[1]*a[1] == a[2]*a[2] &&
        a[0]*a[1] == 2*d*d*area, $"Exact sides for {area}");
}
for (int n=1; n<=500; n++) CheckArea(n);
foreach (int n in new[] { 628, 9_999_985, 10_000_000, int.MaxValue }) CheckArea(n);
foreach (int n in new[] { 0, -1, int.MinValue })
{
    Reject<ArgumentOutOfRangeException>(() => CongruentNumbers.Decide(n));
    Reject<ArgumentOutOfRangeException>(() => CongruentNumbers.FindExample(n));
}
Check(CongruentNumbers.Decide(194) is { AllCount: 40, EvenZCount: 20, IsCongruent: true }
    && CongruentNumbers.FindExample(194) is null, "Positive without bounded witness");
Check(CongruentNumbers.Decide(1) is { AllCount: 2, EvenZCount: 2, IsCongruent: false }, "Exclusion");
Check(CongruentNumbers.FindExample(157) is not null, "Large exact witness");
Check(CongruentNumbers.Decide(9_999_985) is { AllCount: 4832, EvenZCount: 2376 }, "Large area");
Console.WriteLine("PASS  All areas 1..500 vs exhaustive counting, rational witnesses and edge cases");

var rank = RankCertificate.Compute();
Check(rank.AlgebraicRankLower == 4 && rank.AnalyticRankUpper == 4 && rank.RankAssumingBsd == 4, "Rank");
Check(rank.CompletedFourthLower > 0 && rank.CompletedFourthLower < 16541 &&
    rank.CompletedFourthUpper > 16542, "Encloses independent Arb calculation");
Check(rank.IndependenceRows.SequenceEqual(["1000","0100","0010","0001"]), "Point independence");
Check(rank.FirstCoefficients.SequenceEqual([1,-1,-3,1,-4,3,-5,-1,6,4,-6,-3]), "Fourier coefficients");
Console.WriteLine("PASS  Algebraic and analytic bounds on 234446.a1");

var dir = Directory.CreateTempSubdirectory("ranklens-test-");
try
{
    const string digest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    var test = Path.Combine(dir.FullName,"test");
    File.WriteAllText(test,"abc");
    await ProofReplay.ValidateFileAsync(test,3,digest,default);
    File.WriteAllText(test,"abd");
    await ExpectBadFile(test,3,digest);
    await ExpectBadFile(test,4,digest);
    async Task ExpectBadFile(string path,long size,string hash)
    {
        try { await ProofReplay.ValidateFileAsync(path,size,hash,default); }
        catch (InvalidDataException) { assertions++; return; }
        throw new Exception("Invalid file accepted");
    }
}
finally { dir.Delete(true); }

var label = ProofReplay.Theorem;
var success = $"con-ron: accepted (457755 declarations accepted) (--verified)\ncon-ron: theorem {label} justified by the solution";
Check(ProofReplay.Interpret("con-ron",false,0,success).ExitCode == 0, "Parse success");
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-ron",false,1,success));
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-ron",false,0,success.Replace(label,"Other")));
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-ron",false,0,success.Replace("--verified","--trusted")));
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-ron",false,0,""));
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-leche",true,0,$"sorryAx {label}"));
Reject<InvalidDataException>(() => ProofReplay.Interpret("con-leche",true,2,"unrelated failure"));
Check(ProofReplay.Interpret("con-leche",true,2,$"sorryAx {label}").ExitCode == 2, "Control");
Console.WriteLine("PASS  Modified files, verifier output and negative control");
Console.WriteLine($"Passed {assertions} assertions. Full Lean replay is a separate command.");
