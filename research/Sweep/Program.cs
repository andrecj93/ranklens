using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using B = System.Numerics.BigInteger;

if (args is not [_, _, _] and not [_, _, _, "--prefix"])
{
    Console.Error.WriteLine("Usage: Sweep ten_point_lower_bound.tsv.gz signs.tsv priority.csv [--prefix]");
    return 2;
}
try
{
    var report = Sweep.Run(args[0], args[1], args[2], args.Length == 4);
    Console.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or FormatException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"No report. {error.Message}");
    return 1;
}

static class Sweep
{
    const string Digest = "74884405de14aa70daea108a6f36454712293d953337edb677126ba5f39cb91d";
    const int Total = 15003, Size = 7871521;
    static readonly int[] Primes = Enumerable.Range(3, 1997)
        .Where(p => Enumerable.Range(2, (int)Math.Sqrt(p)-1).All(d => p%d != 0)).ToArray();

    static void Check(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException(error);
    }

    // (2y+a1*x+a3)^2 = 4*x^3 + b2*x^2 + 2*b4*x + b6.
    readonly record struct Model(B A1, B A3, B B2, B B4, B B6)
    {
        public static Model Parse(string field)
        {
            var a = field[1..^1].Split(',').Select(s => B.Parse(s)).ToArray();
            return new(a[0],a[2],a[0]*a[0]+4*a[1],2*a[3]+a[0]*a[2],a[2]*a[2]+4*a[4]);
        }

        public (B x, B d, B y, B e) Verify(string pair, int line)
        {
            static (B, B) ParseQ(string s)
            {
                var parts = s.Split('/');
                return (B.Parse(parts[0]), parts.Length == 1 ? B.One : B.Parse(parts[1]));
            }
            string[] xy = pair.Split(',');
            var (x,d) = ParseQ(xy[0]);
            var (y,e) = ParseQ(xy[1]);
            B numerator = 2*y*d + A1*x*e + A3*d*e;
            B rhs = ((4*x+B2*d)*x + 2*B4*d*d)*x + B6*d*d*d;
            Check(d>0 && e>0 && d*numerator*numerator == e*e*rhs, $"Point off curve on line {line}.");
            return (x,d,y,e);
        }
    }

    static int Residue(B n, int p) => ((int)(n%p)+p)%p;

    // Sufficient certificate only. Failure leaves independence dependent on Waterloo.
    static bool Independent(Model m, (B x,B d,B y,B e)[] points)
    {
        int n = points.Length, rank = 0;
        int[] basis = new int[n], xs = new int[n], ds = new int[n];
        bool irreducible = false;
        foreach (int p in Primes)
        {
            int b = Residue(m.B2,p), c = Residue(2*m.B4,p), d = Residue(m.B6,p);
            bool hasRoot = false, usable = true;
            for (int i = 0; i < n; i++)
            {
                xs[i] = Residue(points[i].x,p);
                ds[i] = Residue(points[i].d,p);
                usable &= ds[i] != 0;
            }
            for (int r = 0; r < p; r++)
            {
                if ((((4L*r+b)*r+c)*r+d)%p != 0) continue;
                hasRoot = true;
                if (!usable || (12*r*r + 2*b*r + c)%p == 0) continue;
                var squares = new bool[p];
                for (int j = 1; j <= p/2; j++) squares[j*j%p] = true;
                int mask = 0;
                for (int i=0; i<n; i++)
                {
                    int u = (int)(((long)xs[i]-r*ds[i])*ds[i]%p);
                    if (u == 0) { mask = 0; break; }
                    if (!squares[(u+p)%p]) mask |= 1 << i;
                }
                for (int i=0; i<n; i++)
                {
                    if ((mask & (1<<i)) == 0) continue;
                    if (basis[i] != 0) { mask ^= basis[i]; continue; }
                    basis[i] = mask;
                    rank++;
                    break;
                }
            }
            irreducible |= !hasRoot;
            if (irreducible && rank == n) return true;
        }
        return false;
    }

    // Complement the square-class test using good reductions of cardinality 3m, with 3 not dividing m.
    // A row records the m-multiples in the cyclic group of order 3. No basis over Q is assumed.
    static bool IndependentMod3(Model m, (B x,B d,B y,B e)[] points)
    {
        int n = points.Length, rank = 0;
        var basis = new int[n][];
        bool noThreeTorsion = false;
        foreach (int p in Primes)
        {
            if (p < 5) continue;
            // t = 4x, w = 4(2y+a1*x+a3). Then w² = t³ + b*t² + c*t + d.
            int b = Residue(m.B2,p), c = Residue(8*m.B4,p), d = Residue(16*m.B6,p);
            int Mod(long k) => (int)((k%p+p)%p);
            int Inv(int k) => (int)B.ModPow(k,p-2,p);
            var squares = new int[p];
            for (int j=0; j<p; j++) squares[j*j%p]++;
            int order = 1;
            for (int t=0; t<p; t++)
            {
                int f = Mod(((long)(t+b)*t+c)*t+d);
                if (f == 0 && (3*t*t+2*b*t+c)%p == 0) { order = 0; break; }
                order += squares[f];
            }
            if (order%3 != 0) { noThreeTorsion = true; if (rank == n) return true; continue; }
            if (order%9 == 0) continue;
            (int x,int y) Add((int x,int y) a, (int x,int y) z)
            {
                if (a.x<0) return z;
                if (z.x<0) return a;
                if (a.x==z.x && (a.y+z.y)%p==0) return (-1,0);
                int slope = a.x==z.x
                    ? Mod((3L*a.x*a.x + 2*b*a.x+c)*Inv(2*a.y))
                    : Mod((z.y-a.y)*Inv(Mod(z.x-a.x)));
                int x = Mod(slope*slope-b-a.x-z.x);
                return (x,Mod(slope*(a.x-x)-a.y));
            }
            var row = new int[n];
            (int x,int y) generator = (-1,0);
            bool usable = true;
            for (int i=0; i<n; i++)
            {
                var point = points[i];
                if (point.d%p==0 || point.e%p==0) { usable=false; break; }
                int x = Residue(point.x*Inv(Residue(point.d,p)),p);
                int y = Residue(point.y*Inv(Residue(point.e,p)),p);
                (int x,int y) a = (Mod(4*x),Residue(4*(2*y+m.A1*x+m.A3),p));
                Check(Mod(((long)(a.x+b)*a.x+c)*a.x+d-a.y*a.y)==0, "Reduction failed.");
                (int x,int y) sum = (-1,0);
                for (int k=order/3; k>0; k/=2)
                {
                    if (k%2==1) sum = Add(sum,a);
                    a = Add(a,a);
                }
                if (sum.x<0) continue;
                if (generator.x<0) generator=sum;
                Check(Add(Add(sum,sum),sum).x<0 && sum.y!=0 && sum.x==generator.x, "Invalid 3-torsion.");
                row[i]=sum.y==generator.y ? 1 : 2;
            }
            if (!usable) continue;
            for (int i=0; i<n; i++)
            {
                if (row[i]==0) continue;
                if (basis[i]==null)
                {
                    int inv=row[i];
                    for (int j=i;j<n;j++) row[j]=row[j]*inv%3;
                    basis[i]=row;
                    rank++;
                    break;
                }
                int a=row[i];
                for (int j=i;j<n;j++) row[j]=(row[j]+(3-a)*basis[i][j])%3;
            }
            if (rank==n && noThreeTorsion) return true;
        }
        return false;
    }

    public static object Run(string input, string signsPath, string destination, bool prefix)
    {
        using var file = File.OpenRead(input);
        Check(file.Length == Size, "Expected the original December 2026 gzip archive.");
        byte[] data = new byte[Size];
        file.ReadExactly(data);
        Check(Convert.ToHexStringLower(SHA256.HashData(data)) == Digest, "Archive SHA-256 mismatch.");
        using var reader = new StreamReader(new GZipStream(new MemoryStream(data), CompressionMode.Decompress));
        byte[] signsBytes = File.ReadAllBytes(signsPath);
        using var signs = new StreamReader(new MemoryStream(signsBytes));
        Check(reader.ReadLine() == "rank_low\trank_upper\tconductor\tlog_N\tnaive_h\ta_invs\tgenerators", "Wrong archive schema.");
        Check(signs.ReadLine() == "line\trank_low\troot_number", "Wrong signs schema.");
        int seen=0, verifiedPoints=0, improved=0, independent=0, via3=0, exact=0;
        var csv = new StringBuilder("source_line,old_lower_bound,new_lower_bound,root_number,exact_with_published_upper_bound,independence_source,conductor,a_invs\n");
        while (signs.ReadLine() is { } signRecord)
        {
            int line = seen+2;
            var fields = reader.ReadLine()?.Split('\t') ?? throw new InvalidDataException("Too many signs.");
            var sw = signRecord.Split('\t');
            Check(sw.Length == 3 && sw[0] == line.ToString() && sw[1] == fields[0] &&
                sw[2] is "1" or "-1", $"Unexpected sign or row key at line {line}.");
            int low = int.Parse(fields[0]), sign = int.Parse(sw[2]);
            Check(line == 248 ? fields[1] == "17" && low == 16 && sign == -1 : fields[1] == "NA",
                $"Inconsistent upper bound or reference sign at line {line}.");
            var m = Model.Parse(fields[5]);
            var points = fields[6][2..^2].Split("],[").Select(pair => m.Verify(pair,line)).ToArray();
            Check(points.Length == low && low is >=13 and <=21, $"Point count on line {line}.");
            seen++;
            verifiedPoints += points.Length;
            if ((low%2 == 0 ? 1 : -1) == sign) continue;
            bool viaTwo = Independent(m,points);
            bool certified = viaTwo || IndependentMod3(m,points);
            if (certified && !viaTwo) via3++;
            improved++;
            if (certified) independent++;
            string rank = line == 248 ? fields[1] : "";
            if (rank.Length > 0) exact++;
            csv.Append($"{line},{low},{low+1},{sign},{rank},{(viaTwo ? "local_mod2" : certified ? "local_mod3" : "Waterloo")},{fields[2]},\"{fields[5]}\"\n");
        }
        Check(seen > 0 && (prefix || seen == Total), "Missing signs. Use --prefix only for an explicitly partial scan.");
        if (seen == Total) Check(reader.ReadLine() == null && verifiedPoints == 277544, "Archive size discrepancy.");
        using (var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(csv);
        return new {
            complete = seen == Total, rowsChecked = seen, totalRows = Total, pointsChecked = verifiedPoints,
            improvedLowerBoundsUsingBsd = improved, unchangedLowerBounds = seen-improved,
            independenceChecksAttempted = improved, independenceCertifiedLocally = independent,
            certifiedViaMod2 = independent-via3, certifiedViaMod3 = via3,
            independenceFromWaterlooOnImprovedRows = improved-independent,
            exactUsingPublishedUpperBound = exact, sourceSha256=Digest,
            inputSignsSha256=Convert.ToHexStringLower(SHA256.HashData(signsBytes)),
            rootNumbersAreExternal=true, proofReplayedHere=false, additionalPointsConstructed=0
        };
    }
}
