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
    static HashSet<Pair> Oracle(Wave k, int h, int numerator=0, int denominator=1)
    {
        var found = new HashSet<Pair>();
        BigInteger D = denominator;
        BigInteger s = D*((BigInteger)k.X*k.X+(BigInteger)k.Y*k.Y)+numerator;
        for (int x = -h; x <= h; x++)
        for (int y = -h; y <= h; y++)
        {
            int z = k.X-x, w = k.Y-y;
            if (Math.Abs(z)>h || Math.Abs(w)>h || x == 0 || z == 0 || (long)x*w == (long)y*z) continue;
            BigInteger r = D*((BigInteger)x*x+(BigInteger)y*y)+numerator;
            BigInteger t = D*((BigInteger)z*z+(BigInteger)w*w)+numerator;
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
                     knownPairs = two.Pairs.Length, largeScale = 512, finite=FiniteChecks() };
    }

    static object FiniteChecks()
    {
        int oracleCount=0;
        void Crosscheck(Wave k,int h,int n,int d)
        {
            var actual=Resonance.FindFinite(k,h,n,d);
            var full=Resonance.FindFinite(k,h,n,d,true);
            Compare(actual,full);
            var expected=Oracle(k,h,n,d);
            Require(expected.Count==actual.Pairs.Length && expected.SetEquals(actual.Pairs),
                $"Finite oracle failed at {k}, H={h}, F={n}/{d}");
            oracleCount++;
        }

        for(int h=1;h<=8;h++)
        for(int a=-h;a<=h;a++)
        for(int b=-h;b<=h;b++)
        {
            if(a==0)continue;
            var k=new Wave(a,b);
            Compare(Resonance.Find(k,h),Resonance.FindFinite(k,h,0,13));
            Crosscheck(k,h,1,1);
            Crosscheck(k,h,875,1);
            Crosscheck(k,h,590,3);
        }
        var rng=new Random(875);
        for(int i=0;i<512;i++)
        {
            int h=rng.Next(1,32);
            Wave k=new((i%2==0?1:-1)*rng.Next(1,h+1),rng.Next(-h,h+1));
            Crosscheck(k,h,rng.Next(1,int.MaxValue),rng.Next(1,int.MaxValue));
        }
        // Include reduced fractions with denominators divisible by several of the first primes.
        Crosscheck(new(13,0),17,1,5*7*11*13*17*19*23);
        Crosscheck(new(17,9),18,590,3);
        Crosscheck(new(2,-3),5,143,5);
        var skipped=Resonance.FindFinite(new(2,-3),5,143,5);
        Require(!skipped.FilterPrimes.Contains(5) && skipped.Pairs.Contains(new(new(1,-5),new(1,2))),
            "Skipped divisor or equal horizontal tie failed");
        Wave output=new(3,-4);
        Pair known=new(new(1,-7),new(2,3));
        Require(Resonance.FindFinite(output,7,875,1).Pairs.SequenceEqual(new[]{known}) &&
            !Resonance.FindFinite(output,6,875,1).Pairs.Contains(known) &&
            !Resonance.FindFinite(output,7,876,1).Pairs.Contains(known) &&
            Resonance.FindFinite(new(17,9),18,590,3).Pairs.Contains(new(new(3,-9),new(14,18))),
            "Finite examples failed");
        Compare(Resonance.FindFinite(output,60,875,1),Resonance.FindFinite(output,60,875*2310,2310));
        // A dilation by L multiplies F by L². Here L = 1500 and F still fits in int.
        Require(Resonance.FindFinite(new(4500,-6000),10500,1_968_750_000,1).Pairs
            .Contains(new(new(1500,-10500),new(3000,4500))),"Finite scaling failed");
        foreach(var (n,d) in new[]{(-1,1),(1,0),(1,-1),(0,0)})
        {
            try { Resonance.FindFinite(output,7,n,d); }
            catch(ArgumentOutOfRangeException) { continue; }
            throw new InvalidDataException("Invalid F accepted");
        }
        // All positive-horizontal, unordered, nondegenerate triples, including both reflections and scales.
        var counts=new List<object>();
        foreach(var (n,d,target) in new[]{(0,1,28),(1,1,6),(10,1,22),(50,1,20),(175,1,26),(590,3,12),
            (250,1,20),(475,1,20),(875,1,18),(986,1,16),(1075,1,20)})
        {
            var all=Resonance.PositiveBox(60,n,d).ToArray();
            int hits=all.Length;
            Require(hits==target && all.Distinct().Count()==hits,$"F={n}/{d} count was {hits}, expected {target}.");
            counts.Add(new{numerator=n,denominator=d,hits});
        }
        return new {oracleGrids=oracleCount,boxLimit=60,countByF=counts};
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
