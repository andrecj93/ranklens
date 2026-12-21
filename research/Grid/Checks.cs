using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RankLens.Grid;

static class Checks
{
    static void Require(bool ok, string error)
    {
        if (!ok) throw new InvalidDataException(error);
    }

    public static void Compare(SearchResult a, SearchResult b)
    {
        Require(a.K == b.K && a.H == b.H && a.Columns == b.Columns && a.DomainSize == b.DomainSize &&
            a.Pairs.SequenceEqual(b.Pairs), $"Different sets or domains for K={a.K}, H={a.H}.");
    }

    // Independent full square, no half-plane limits, no finite-width modular arithmetic.
    static HashSet<Pair> Oracle(Wave k, int h)
    {
        var found = new HashSet<Pair>();
        BigInteger s = k.Norm;
        for (int x = -h; x <= h; x++)
        for (int y = -h; y <= h; y++)
        {
            int z = k.X-x, w = k.Y-y;
            if (Math.Abs(z)>h || Math.Abs(w)>h || x == 0 || z == 0 || x*w == y*z) continue;
            BigInteger r = x*x+y*y, t = z*z+w*w;
            if (r==s || t==s || r==t || x*t*s + z*r*s != k.X*r*t) continue;
            var u = new Wave(x,y);
            var v = new Wave(z,w);
            found.Add(x<z || (x==z && y<w) ? new(u,v) : new(v,u));
        }
        return found;
    }

    public static object Run()
    {
        int small = 0, random = 0;
        for (int h = 1; h <= 12; h++)
        for (int a = -h; a <= h; a++)
        for (int b = -h; b <= h; b++)
        {
            if (a == 0) continue;
            var k = new Wave(a,b);
            var found = Resonance.Find(k,h);
            var baseline = Resonance.Find(k,h,true);
            Compare(found, baseline);
            var oracle = Oracle(k,h);
            Require(baseline.CandidatesChecked == baseline.DomainSize && found.CandidatesChecked <= found.DomainSize &&
                oracle.Count == found.Pairs.Length && oracle.SetEquals(found.Pairs), $"Oracle failed at {k} H={h}.");
            small++;
        }
        var rng = new Random(1937);
        for (int i = 0; i < 2048; i++)
        {
            int h = rng.Next(1,182);
            var k = new Wave(rng.Next(1,h+1)*(i%2 == 0 ? 1 : -1), rng.Next(-h,h+1));
            Compare(Resonance.Find(k,h),Resonance.Find(k,h,true));
            random++;
        }
        (int x, int y, int a, int b, int h)[] rows =
        [
            (1485,-5025,4477,-1591,5025),
            (559,-2626,1375,3460,6086),
            (976,-5429,6144,-1468,6144),
            (200,-5275,8192,-2056,8192)
        ];
        foreach (var (x,y,a,b,h) in rows)
        {
            var k = new Wave(a,b);
            var p = new Pair(new(x,y),new(a-x,b-y));
            Require(!Resonance.Find(k,h-1).Pairs.Contains(p) && Resonance.Find(k,h).Pairs.Contains(p),
                $"Threshold failed at H={h}.");
        }
        var two = Resonance.Find(new(16,2),16);
        Require(two.Pairs.SequenceEqual(new Pair[] {new(new(1,-8),new(15,10)), new(new(3,-11),new(13,13))}),
            "Known two-pair example failed.");
        // Cross the 64-bit overflow boundary with a scaled, nonprimitive solution.
        var large = Resonance.Find(new(16*512,2*512),16*512);
        Require(large.Pairs.Contains(new Pair(new(512,-4096),new(7680,5120))) &&
            large.Pairs.All(p=>!p.Primitive || p.U.X!=512 || p.U.Y!=-4096), "Scaled triad failed.");
        Compare(Resonance.Find(new(385,-35),415),Resonance.Find(new(385,-35),415,true));
        return new { passed = true, oracleGrids = small, randomGrids = random, thresholdCases = rows.Length,
                     knownPairs = two.Pairs.Length, largeScale = 512 };
    }

    public static object Catalog(string path, int repetitions = 0)
    {
        const string pin="d71e048a7f8015aa0a03dffb436f39612cb1944afc3ad94f414d006b8b7c3a3d";
        const string xy=@"\{(-?\d+),\s*(-?\d+)\}";
        var rows=Regex.Matches(File.ReadAllText(path).Replace('−','-'),xy+@"\s*"+xy+@"\s*"+xy)
            .Select(m=>m.Groups.Cast<Group>().Skip(1).Select(c=>int.Parse(c.Value)).ToArray()).ToArray();
        string normalized=string.Concat(rows.Select(r=>string.Join(' ',r)+"\n"));
        Require(rows.Length==472 && Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)))==pin,
            "Unexpected input. Use pdftotext -raw on pages 8 through 11.");
        var groups=rows.GroupBy(r=>new Wave(r[4],r[5])).ToArray();
        if (repetitions > 0) return CatalogBenchmark(groups, repetitions);
        int outputs=0, matched=0;
        long domain=0, checkedPairs=0;
        var started=System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var group in groups)
        {
            var result=Resonance.Find(group.Key,5000);
            var expected=group.Select(r=>new Pair(new(r[0],r[1]),new(r[2],r[3]))).ToHashSet();
            // The paper retains 0 < k1 <= k2 < k3, l1 < 0 and primitive triples.
            var observed=result.Pairs.Where(p=>p.Primitive && p.U.X>0 && p.U.Y<0).ToArray();
            Require(observed.Length==group.Count() && expected.SetEquals(observed), $"Catalogue mismatch at K={group.Key}.");
            matched+=observed.Length;
            outputs++;
            domain+=result.DomainSize;
            checkedPairs+=result.CandidatesChecked;
        }
        return new { samePairs=true, matched, distinctOutputVectors=outputs, h=5000, domainSize=domain,
                     sieveCandidates=checkedPairs, elapsedMs=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds };
    }

    static object CatalogBenchmark(IGrouping<Wave,int[]>[] groups, int repetitions)
    {
        const int h = 5000;
        var full = new List<double>();
        var sieve = new List<double>();
        var keys = groups.Select(g=>g.Key).ToArray();
        var reference = keys.Select(k=>Resonance.Find(k,h)).ToArray();
        int matched = 0;
        for (int i=0; i<keys.Length; i++)
        {
            var expected=groups[i].Select(r=>new Pair(new(r[0],r[1]),new(r[2],r[3]))).ToHashSet();
            var paper=reference[i].Pairs.Where(p=>p.Primitive && p.U.X>0 && p.U.Y<0).ToArray();
            Require(paper.Length==groups[i].Count() && expected.SetEquals(paper), $"Catalogue mismatch at K={keys[i]}.");
            matched+=paper.Length;
        }
        // Warm both paths on the same small case before timing.
        Compare(Resonance.Find(new(16,2),128), Resonance.Find(new(16,2),128,true));
        void Run(bool exhaustive)
        {
            var output = new SearchResult[keys.Length];
            long started=System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i=0; i<keys.Length; i++)
                output[i]=Resonance.Find(keys[i],h,exhaustive);
            double ms=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            for (int i=0; i<keys.Length; i++)
            {
                Compare(reference[i],output[i]);
                if (exhaustive) Require(output[i].CandidatesChecked==output[i].DomainSize,"Incomplete exhaustive scan.");
            }
            (exhaustive ? full : sieve).Add(ms);
        }
        for (int i=0; i<repetitions; i++)
        {
            Run(i%2==0);
            Run(i%2!=0);
        }
        return new
        {
            runtime=System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            system=System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            architecture=System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
            repetitions, samePairs=true, matched, distinctOutputVectors=keys.Length, h,
            unrestrictedPairs=reference.Sum(r=>r.Pairs.Length),
            exhaustiveCandidates=reference.Sum(r=>r.DomainSize),
            sieveCandidates=reference.Sum(r=>r.CandidatesChecked),
            exhaustiveMs=full,sieveMs=sieve
        };
    }
}
