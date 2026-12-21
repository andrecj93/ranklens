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

    readonly record struct Parameter(int Numerator, int Denominator, int Published);

    public static object Run()
    {
        // The first four examples retain the original Explorer JSON contract.
        Parameter[] examples = [
            new(0, 1, 28), new(10, 1, 22), new(175, 1, 26), new(875, 1, 18),
            new(250, 1, 20), new(1075, 1, 20), new(50, 1, 20), new(475, 1, 20),
            new(986, 1, 16), new(590, 3, 12)
        ];
        var sets = examples.Select(_ => new HashSet<Triple>()).ToArray();
        int[] countsWithTies = new int[examples.Length];
        int raw = 0, rawOrdered = 0, rawUnique = 0;
        int checkedPairs = 0, withTies = 0, positive = 0, integer = 0, positiveBoth = 0, integerBoth = 0, zeroBoth = 0;
        var values = new HashSet<(long, long)>();
        var tiedValues = new HashSet<(long, long)>();
        static long Gcd(long a,long b) { while(b!=0)(a,b)=(b,a%b);return a; }
        // All norms <= 7200, F denominators <= 3. Every product fits in Int64.
        checked
        {
            for (int x = 1; x < H; x++)
            for (int y = x; x + y <= H; y++)
            for (int m = -H; m <= H; m++)
            for (int n = Math.Max(-H, -H - m); n <= Math.Min(H, H - m); n++)
            {
                bool reversedTie = x == y && m > n;
                raw++;
                rawOrdered += x == y ? 1 : 2;
                if (!reversedTie) rawUnique++;
                Wave u = new(x, m), v = new(y, n), k = u + v;
                long r = u.Norm, q = v.Norm, s = k.Norm;
                if (u.Cross(v) == 0 || r == q || q == s || r == s) continue;
                long constant = x * q * (s - r) + y * r * (s - q);
                long slope = x * (s - r) + y * (s - q);
                bool positiveF = Math.Sign(constant)*Math.Sign(slope)<0;
                bool whole = positiveF && constant%slope==0;
                withTies++;
                if (positiveF) positiveBoth++;
                if (whole) integerBoth++;
                if (constant == 0 && slope != 0) zeroBoth++;
                if (!reversedTie)
                {
                    checkedPairs++;
                    if (positiveF)
                    {
                        long a = Math.Abs(constant), b = Math.Abs(slope), g = Gcd(a, b);
                        values.Add((a/g,b/g));
                        if (x == y) tiedValues.Add((a/g,b/g));
                        positive++;
                        if (whole) integer++;
                    }
                }
                for (int j = 0; j < examples.Length; j++)
                {
                    // For F = p/d, scaling all three denominators by d multiplies
                    // the cleared mismatch by d². Check the two expressions independently.
                    var (p, d, _) = examples[j];
                    long a = r * d + p, b = q * d + p, c = s * d + p;
                    long mismatch = x * b * c + y * a * c - (x + y) * a * b;
                    if (mismatch != d * (constant * d + slope * p))
                        throw new InvalidDataException("Dispersion identity failed.");
                    if (mismatch != 0) continue;
                    countsWithTies[j]++;
                    if (reversedTie) continue;
                    if (slope == 0 || !sets[j].Add(new(u, v, k)))
                        throw new InvalidDataException("Degenerate or duplicate resonance.");
                }
            }
        }
        var summary = examples.Take(4).Select((value, i) => new
        {
            F = value.Numerator, measured = sets[i].Count, published = value.Published,
            sharedWithF0 = sets[i].Intersect(sets[0]).Count(),
            clusterSizes = ClusterSizes(sets[i])
        }).ToArray();
        var conventionStudy = examples.Select((value, i) => new
        {
            value.Numerator, value.Denominator, value.Published,
            uniquePairs = sets[i].Count, bothOrdersOnTie = countsWithTies[i],
            extraCopies = countsWithTies[i] - sets[i].Count,
            matchesWithBothOrdersOnTie = countsWithTies[i] == value.Published
        }).ToArray();
        if (conventionStudy.Any(row => row.uniquePairs != row.Published) ||
            !countsWithTies.SequenceEqual(new[] { 28,24,26,18,22,22,20,20,18,12 }) ||
            sets.Skip(1).Any(set => set.Overlaps(sets[0])) ||
            !summary[3].clusterSizes.SequenceEqual(new[] { 1,1,1,1,1,1,1,1,2,8 }))
            throw new InvalidDataException("Radius counts or connectivity changed.");

        var tied = sets[1].Where(t => t.U.X == t.V.X).OrderBy(t => t.U.Y).ToArray();
        if (!tied.SequenceEqual(new Triple[] {
            new(new(1,-7),new(1,3),new(2,-4)), new(new(1,-3),new(1,7),new(2,4)) }))
            throw new InvalidDataException("The two tied F = 10 examples changed.");

        int horizontal = Enumerable.Range(2, H - 1).Sum(k => k / 2);
        int vertical = 3 * H * (H + 1) + 1;
        const int publishedCandidates = 10614734;
        if (raw != horizontal * vertical || rawOrdered != H * (H - 1) / 2 * vertical ||
            rawUnique != (rawOrdered + (H/2) * (2*(H/2) + 1)) / 2 || raw >= publishedCandidates ||
            raw != 9882900 || rawUnique != 9719100 || withTies != 9852264 ||
            values.Count != 308544 || tiedValues.Count != 4215 ||
            positiveBoth + zeroBoth != 633360 || integerBoth + zeroBoth != 22460 ||
            checkedPairs != 9690470 || positive != 624876 || integer != 21780 || zeroBoth != 28)
            throw new InvalidDataException("Finite-radius aggregate check failed.");

        return new { boxLimit = H, distinctCandidatePairs = checkedPairs,
            distinctPositiveF=values.Count, uniquePairsWithPositiveF=positive, uniquePairsWithPositiveIntegerF=integer,
            bothVerticalOrdersWhenHorizontalComponentsTie=new {
                candidates=withTies, strictlyPositiveF=positiveBoth, strictlyPositiveIntegerF=integerBoth,
                zeroF=zeroBoth, nonnegativeF=positiveBoth+zeroBoth, nonnegativeIntegerF=integerBoth+zeroBoth},
            publishedCandidates, publishedCandidateCountReproduced=false, results = summary,
            conventionStudy, distinctPositiveFWithTies=tiedValues.Count,
            tiedExamplesAtF10=tied.Select(t => new { u=t.U.Pair,v=t.V.Pair,k=t.K.Pair }).ToArray(),
            candidateAccounting=new {
                horizontalPairsWithTies=horizontal, verticalPairs=vertical,
                unfilteredWithTies=raw, publishedExcessOverBound=publishedCandidates-raw,
                unfilteredOrdered=rawOrdered, genericOrdered=2*checkedPairs,
                unfilteredUniqueIncludingIdentical=rawUnique,
                excludedUnique=rawUnique-checkedPairs, extraGenericCopiesOnTies=withTies-checkedPairs }
        };
    }
}
