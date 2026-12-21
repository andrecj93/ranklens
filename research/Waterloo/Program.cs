using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using B = System.Numerics.BigInteger;

if (args is not [_] and not [_, "--test"] || args[0] is "--help" or "-h")
{
    Console.Error.WriteLine("Usage: Waterloo ten_point_lower_bound.tsv.gz [--test]");
    return args.Length == 1 ? 0 : 2;
}

try
{
    var report = Census.Evaluate(args[0], args.Length == 2);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or FormatException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"No conclusion. {error.Message}");
    return 1;
}

// A certificate for one particular row. The rank ceiling is quoted from Waterloo.
static class Census
{
    private const string Digest = "74884405de14aa70daea108a6f36454712293d953337edb677126ba5f39cb91d";
    private const int Size = 7_871_521;
    private const int Dimension = 16;
    private const int SmallBadProduct = 2 * 3 * 7 * 19;
    private readonly record struct Point(B X, B D, B Y, B E); // (X/D, Y/E)
    private readonly record struct Model(B A, B C) // y² + xy = x³ + x² + Ax + C
    {
        public B F(B x) => 4*x*x*x + 5*x*x + 4*A*x + 4*C;
        public B DF(B x) => 12*x*x + 10*x + 4*A;
        public bool Contains(Point p)
        {
            var (x, d, y, e) = p;
            return d > 0 && e > 0 && d * B.Pow(2*y*d + x*e, 2)
                == e*e * (4*x*x*x + 5*x*x*d + 4*A*x*d*d + 4*C*d*d*d);
        }
    }

    private static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException(error);
    }

    private static string[] ReadRow(string path, out int rows, out int line)
    {
        using var file = File.OpenRead(path);
        Check(file.Length == Size, "Expected the original December 2026 gzip file.");
        byte[] data = new byte[Size];
        file.ReadExactly(data);
        Check(Convert.ToHexStringLower(SHA256.HashData(data)) == Digest, "Snapshot SHA-256 mismatch.");
        using var input = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var reader = new StreamReader(input);
        Check(reader.ReadLine() == "rank_low\trank_upper\tconductor\tlog_N\tnaive_h\ta_invs\tgenerators",
            "Wrong schema.");
        string[] selected = [];
        rows = line = 0;
        while (reader.ReadLine() is { } record)
        {
            rows++;
            var fields = record.Split('\t');
            Check(fields.Length == 7, "Wrong column count.");
            if (fields[1] == "NA") continue;
            Check(line == 0, "More than one finite upper bound.");
            selected = fields;
            line = rows + 1;
        }
        Check(rows == 15003 && line > 0, "Expected exactly one finite rank interval in 15,003 rows.");
        return selected;
    }

    private static Point ParsePoint(string entry)
    {
        var xy = entry.Split(',');
        static (B, B) Parse(string text)
        {
            string[] parts = text.Split('/');
            Check(parts.Length is 1 or 2, "Invalid fraction.");
            return (B.Parse(parts[0]), parts.Length == 2 ? B.Parse(parts[1]) : B.One);
        }
        Check(xy.Length == 2, "Invalid point.");
        var (x, d) = Parse(xy[0]);
        var (y, e) = Parse(xy[1]);
        return new(x, d, y, e);
    }

    private static B Mod(B x, B p) => (x % p + p) % p;
    private static bool SmallPrime(int p)
    {
        for (int d = 2; d <= p/d; d++) if (p % d == 0) return false;
        return p >= 2;
    }

    // The supplied q's are distinct, already proved prime and have product > sqrt(n).
    private static B ProvePrime(B n, params B[] qs)
    {
        B factor = qs.Aggregate(B.One, (v, q) => v*q);
        Check(qs.Distinct().Count() == qs.Length && n > 2 && factor*factor > n && (n-1) % factor == 0,
            "Incomplete prime certificate.");
        Check(B.ModPow(2, n-1, n) == 1 && qs.All(q =>
            B.GreatestCommonDivisor(B.ModPow(2, (n-1)/q, n) - 1, n) == 1), "Prime witness failed.");
        return n;
    }

    private static B LastBadPrime(B conductor)
    {
        Check(conductor % SmallBadProduct == 0 && conductor > 19*SmallBadProduct, "Unexpected conductor.");
        Check(SmallPrime(689873) && SmallPrime(309850397), "Prime certificate base case failed.");
        var q = ProvePrime(23726112217L, 689873);
        var r = ProvePrime(B.Parse("472134344628466282843"), q);
        var s = ProvePrime(2698177257077L, 309850397);
        return ProvePrime(conductor / SmallBadProduct, r, s);
    }

    // Each row is a quadratic character of x - theta. Gaussian elimination takes place over F_2.
    private static List<object> IndependentRows(Model curve, Point[] points, B delta)
    {
        Check(points.Length == Dimension && points.All(curve.Contains), "Invalid rational points.");
        Check(Enumerable.Range(0, 29).All(x => curve.F(x) % 29 != 0), "Irreducibility test failed.");
        int[] basis = new int[Dimension];
        List<object> witnesses = [];
        for (int p = 3; p < 300 && witnesses.Count < Dimension; p += 2)
        {
            if (!SmallPrime(p) || delta % p == 0 || points.Any(t => t.D % p == 0)) continue;
            for (int r = 0; r < p; r++)
            {
                if (curve.F(r) % p != 0 || curve.DF(r) % p == 0) continue;
                int row = 0;
                for (int i = 0; i < Dimension; i++)
                {
                    var t = points[i];
                    var unit = Mod((t.X - r*t.D)*t.D, p); // Same square class as X/D - r.
                    if (unit == 0) { row = 0; break; }
                    if (B.ModPow(unit, (p-1)/2, p) == p-1) row |= 1 << i;
                }
                int reduced = row;
                for (int i = 0; i < Dimension; i++)
                {
                    if ((reduced & (1 << i)) == 0) continue;
                    if (basis[i] != 0) { reduced ^= basis[i]; continue; }
                    basis[i] = reduced;
                    witnesses.Add(new { prime = p, root = r, bits = Convert.ToString(row, 2).PadLeft(Dimension, '0') });
                    break;
                }
            }
        }
        return witnesses;
    }

    private static int LocalSign(Model curve, B p)
    {
        if (p == 2)
        {
            // At (0,0) the tangent cone is y² + xy + x². It has no line over F_2.
            Check(curve.A.IsEven && curve.C.IsEven, "Unexpected reduction at 2.");
            return +1;
        }
        // Repeated root of ax³+bx²+cx+d is (9ad-bc)/(2(b²-3ac)).
        B denominator = 2*(25-48*curve.A);
        Check(denominator % p != 0, "Expected a node.");
        B r = Mod((144*curve.C - 20*curve.A) * B.ModPow(Mod(denominator,p), p-2, p), p);
        Check(curve.F(r) % p == 0 && curve.DF(r) % p == 0, "Wrong singular point.");
        B slopeSquared = Mod(12*r+5, p);
        Check(slopeSquared != 0, "Degenerate tangent cone.");
        return B.ModPow(slopeSquared,(p-1)/2,p) == 1 ? -1 : +1;
    }

    public static object Evaluate(string path, bool test)
    {
        var fields = ReadRow(path, out int rows, out int line);
        int low = int.Parse(fields[0]), high = int.Parse(fields[1]);
        B conductor = B.Parse(fields[2]);
        var a = fields[5].Trim('[',']').Split(',').Select(s => B.Parse(s)).ToArray();
        Check(a.Length == 5 && a[0] == 1 && a[1] == 1 && a[2] == 0, "Unexpected model.");
        var curve = new Model(a[3],a[4]);
        var points = fields[6][2..^2].Split("],[").Select(ParsePoint).ToArray();
        B c4 = 25 - 48*curve.A, c6 = -125 + 360*curve.A - 864*curve.C;
        B delta = B.DivRem(B.Pow(c4,3) - c6*c6, 1728, out B remainder);
        Check(remainder == 0 && delta == SmallBadProduct*conductor &&
            B.GreatestCommonDivisor(c4,delta) == 1, "Semistable discriminant check failed.");
        B[] bad = [2,3,7,19,LastBadPrime(conductor)];
        var signs = bad.Select(p => new { prime = p.ToString(), sign = LocalSign(curve,p) }).ToArray();
        int rootNumber = signs.Aggregate(-1, (v, local) => v*local.sign); // -1 at the real place.
        var witnesses = IndependentRows(curve,points,delta);
        Check(low == Dimension && witnesses.Count == low && high == low+1, "Bounds not certified as expected.");
        bool RightParity(int n) => (n % 2 == 0 ? 1 : -1) == rootNumber;
        int improvedMinimum = RightParity(witnesses.Count) ? witnesses.Count : witnesses.Count + 1;
        var possible = Enumerable.Range(low,high-low+1).ToArray();
        int rank = possible.Single(RightParity);
        if (test)
        {
            Check(rootNumber == -1 && rank == 17 && improvedMinimum == 17, "Unexpected regression result.");
            var duplicate = points.ToArray();
            duplicate[^1] = duplicate[0];
            Check(IndependentRows(curve, duplicate, delta).Count < Dimension, "Duplicate point accepted.");
            Check(!curve.Contains(new Point(0,1,0,1)), "Off-curve point accepted.");
            Console.Error.WriteLine("PASS  Case, duplicate point, off-curve point.");
        }
        return new {
            sourceSha256 = Digest, rows, line, inputBounds = possible, conductor = conductor.ToString(),
            discriminant = delta.ToString(), pointsChecked = points.Length, independentLowerBound = witnesses.Count,
            upperBoundFromWaterloo = high, upperBoundRecomputed = false, localSigns = signs,
            realSign = -1, rootNumber, analyticParity = rootNumber == -1 ? "odd" : "even",
            lowerBoundUsingBsd = improvedMinimum, rankUsingBsdAndPublishedUpperBound = rank,
            extraIndependentPointsImplied = improvedMinimum-low,
            extraPointCoordinatesFound = false, formalProofReplayedHere = false, witnesses
        };
    }
}
