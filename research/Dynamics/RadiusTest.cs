namespace RankLens.Dynamics;

// Bustamante & Hayat (2013), section 7, equations (50)-(51), and figure 7.
static class RadiusTest
{
    const int H = 60;

    readonly record struct Triple(Wave U, Wave V, Wave K)
    {
        public bool Contains(Wave wave) => wave == U || wave == V || wave == K;
        public bool Touches(Triple other) => Contains(other.U) || Contains(other.V) || Contains(other.K);
    }

    // Connected components use exact shared wave vectors, not just common directions.
    static int[] ClusterSizes(HashSet<Triple> all)
    {
        var unvisited = new HashSet<Triple>(all);
        var sizes = new List<int>();
        while (unvisited.Count > 0)
        {
            var queue = new Queue<Triple>();
            var first = unvisited.First();
            queue.Enqueue(first);
            unvisited.Remove(first);
            int size = 0;
            while (queue.TryDequeue(out var here))
            {
                size++;
                foreach (var next in unvisited.Where(here.Touches).ToArray())
                {
                    unvisited.Remove(next);
                    queue.Enqueue(next);
                }
            }
            sizes.Add(size);
        }
        return sizes.Order().ToArray();
    }

    public static object Run()
    {
        int[] f = [0, 10, 175, 875];
        int[] reference = [28, 22, 26, 18];
        var sets = f.Select(_ => new HashSet<Triple>()).ToArray();
        int checkedPairs = 0, withTies = 0, positive=0, integer=0, positiveBoth=0, integerBoth=0, zeroBoth=0;
        var values=new HashSet<(long,long)>();
        static long Gcd(long a,long b) { while(b!=0)(a,b)=(b,a%b);return a; }
        // All norms <= 7200, F <= 875, every product here fits comfortably in Int64.
        checked
        {
            for (int x = 1; x < H; x++)
            for (int y = x; x + y <= H; y++)
            for (int m = -H; m <= H; m++)
            for (int n = Math.Max(-H, -H - m); n <= Math.Min(H, H - m); n++)
            {
                Wave u = new(x, m), v = new(y, n), k = u + v;
                long r = u.Norm, q = v.Norm, s = k.Norm;
                if (u.Cross(v) == 0 || r == q || q == s || r == s) continue;
                long constant = x * q * (s - r) + y * r * (s - q);
                long slope = x * (s - r) + y * (s - q);
                bool positiveF = Math.Sign(constant)*Math.Sign(slope)<0;
                bool whole = positiveF && constant%slope==0;
                withTies++;
                if(positiveF) positiveBoth++;
                if(whole) integerBoth++;
                if(constant==0 && slope!=0) zeroBoth++;
                if (x == y && m >= n) continue;
                checkedPairs++;
                if(positiveF)
                {
                    long a=Math.Abs(constant), b=Math.Abs(slope), g=Gcd(a,b);
                    values.Add((a/g,b/g));
                    positive++;
                    if(whole) integer++;
                }
                for (int j = 0; j < f.Length; j++)
                {
                    long a = r + f[j], b = q + f[j], c = s + f[j];
                    long mismatch = x * b * c + y * a * c - (x + y) * a * b;
                    if (mismatch != constant + slope * f[j])
                        throw new InvalidDataException("Dispersion identity failed.");
                    if (mismatch != 0) continue;
                    if (slope == 0 || !sets[j].Add(new(u, v, k)))
                        throw new InvalidDataException("Degenerate or duplicate resonance.");
                }
            }
        }
        var summary = f.Select((value, i) => new
        {
            F = value, measured = sets[i].Count, published = reference[i],
            sharedWithF0 = sets[i].Intersect(sets[0]).Count(),
            clusterSizes = ClusterSizes(sets[i])
        }).ToArray();
        if (summary.Any(row => row.measured != row.published || row.F > 0 && row.sharedWithF0 != 0)
            || !summary[3].clusterSizes.SequenceEqual(new[] { 1,1,1,1,1,1,1,1,2,8 }))
            throw new InvalidDataException("Radius counts or connectivity changed.");
        if(values.Count!=308544 || positiveBoth+zeroBoth!=633360 || integerBoth+zeroBoth!=22460 ||
            checkedPairs!=9690470 || positive!=624876 || integer!=21780 || zeroBoth!=28)
            throw new InvalidDataException("Finite-radius aggregate check failed.");
        return new { boxLimit = H, distinctCandidatePairs = checkedPairs,
            distinctPositiveF=values.Count, uniquePairsWithPositiveF=positive, uniquePairsWithPositiveIntegerF=integer,
            bothVerticalOrdersWhenHorizontalComponentsTie=new {
                candidates=withTies, strictlyPositiveF=positiveBoth, strictlyPositiveIntegerF=integerBoth,
                zeroF=zeroBoth, nonnegativeF=positiveBoth+zeroBoth, nonnegativeIntegerF=integerBoth+zeroBoth},
            publishedCandidates=10614734, publishedCandidateCountReproduced=false, results = summary };
    }
}
