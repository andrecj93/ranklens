using System.Numerics;

namespace RankLens.Grid;

public readonly record struct Wave(int X, int Y)
{
    internal long Norm => (long)X * X + (long)Y * Y;
}

public readonly record struct Pair(Wave U, Wave V)
{
    public bool Primitive => Gcd(Gcd(U.X, U.Y), Gcd(V.X, V.Y)) == 1;

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return Math.Abs(a);
    }
}

public sealed record SearchResult(Wave K, int H, long Columns, long DomainSize,
    long CandidatesChecked, int[] FilterPrimes, Pair[] Pairs);

public readonly record struct Triad(Wave U, Wave V, Wave K);

/// <summary>Fixed-output, nonzonal, exact resonances in a symmetric integer square.</summary>
public static class Resonance
{
    // At most 12*H^5 in the cleared equation. Int128 is sufficient for H <= 20 million.
    public const int Limit = 20_000_000;
    private static readonly int[] Primes =
        [5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71];

    private static int Mod(long n, int p)
    {
        var r = (int)(n % p);
        return r >= 0 ? r : r + p;
    }

    private sealed record Filter(int Prime, long Step, int Inverse, int[][] Roots);

    // At F=N/D the cleared polynomial is D*(a*r*t-s*(x*t+z*r))+N*(x*(r-s)+z*(t-s)).
    // Its leading coefficient as a quartic in y is D*a. Do not divide by any norm mod p.
    private static Filter[] Prepare(Wave k, int width, int numerator, int denominator)
    {
        var stages = new List<Filter>();
        long step = 1;
        foreach (int p in Primes)
        {
            if (step >= width) break;
            int a = Mod(k.X, p), b = Mod(k.Y, p), s = a*a + b*b;
            int n = numerator%p, d = denominator%p;
            if (a == 0 || d == 0) continue;
            var roots = new int[p][];
            for (int x = 0; x < p; x++)
            {
                var ys = new List<int>(4);
                for (int y = 0; y < p; y++)
                {
                    long r = x*x + y*y;
                    long t = (a-x)*(a-x) + (b-y)*(b-y);
                    long value = d*(a*r*t - s*(x*t + (a-x)*r)) + n*(x*(r-s)+(a-x)*(t-s));
                    if (value % p == 0) ys.Add(y);
                }
                roots[x] = ys.ToArray();
            }
            int inverse = 1;
            while (step * inverse % p != 1) inverse++;
            stages.Add(new Filter(p, step, inverse, roots));
            step *= p;
        }
        if (step < width) throw new InvalidOperationException("Insufficient residue range.");
        return stages.ToArray();
    }

    // Both algorithms share this predicate. A nonzero remainder mod 2^64 proves inequality.
    // The rare remaining cases are always checked in full precision.
    private static bool Exact(Wave k, long s, int x, int y)
    {
        int z = k.X-x, w = k.Y-y;
        long r = (long)x*x + (long)y*y, t = (long)z*z + (long)w*w;
        if (unchecked(k.X*r*t - s*(x*t + z*r)) != 0) return false;
        return r != t && r != s && t != s && (long)x*w != (long)y*z &&
               (Int128)k.X*r*t == (Int128)s*((Int128)x*t + (Int128)z*r);
    }

    // Separate value types allow the JIT to specialize the original F=0 inner loop.
    interface IDispersion
    {
        int Numerator { get; }
        int Denominator { get; }
        bool Accept(Wave k, long s, int x, int y);
    }

    readonly struct InfiniteRadius : IDispersion
    {
        public int Numerator => 0;
        public int Denominator => 1;
        public bool Accept(Wave k, long s, int x, int y) => Exact(k,s,x,y);
    }

    readonly record struct FiniteRadius(int Numerator, int Denominator) : IDispersion
    {
        public bool Accept(Wave k, long s, int x, int y)
        {
            int z=k.X-x, w=k.Y-y;
            long r=(long)x*x+(long)y*y, t=(long)z*z+(long)w*w;
            // Only a rejection test modulo 2^64. All surviving products use BigInteger.
            if (unchecked(Denominator*(k.X*r*t - s*(x*t + z*r)) +
                Numerator*(x*(r-s)+z*(t-s))) != 0) return false;
            if (r==t || r==s || t==s || (long)x*w==(long)y*z) return false;
            BigInteger d=Denominator;
            BigInteger u=d*r+Numerator, v=d*t+Numerator, output=d*s+Numerator;
            return (x*v+z*u)*output == k.X*u*v;
        }
    }

    public static SearchResult Find(Wave k, int h, bool exhaustive = false)
        => FindCore(k,h,exhaustive,new InfiniteRadius());

    /// <summary>Exact CHM pairs at F = numerator / denominator in the same units as |K|².</summary>
    public static SearchResult FindFinite(Wave k, int h, int numerator, int denominator, bool exhaustive = false)
    {
        if (numerator < 0) throw new ArgumentOutOfRangeException(nameof(numerator), "F must be nonnegative.");
        if (denominator <= 0) throw new ArgumentOutOfRangeException(nameof(denominator), "Expected a positive denominator.");
        if (numerator==0) return Find(k,h,exhaustive);
        int a=numerator,b=denominator;
        while (b!=0) (a,b)=(b,a%b);
        return FindCore(k,h,exhaustive,new FiniteRadius(numerator/a,denominator/a));
    }

    /// <summary>All unordered triples with positive horizontal components. Includes reflections and scales.</summary>
    public static IEnumerable<Triad> PositiveBox(int h, int numerator, int denominator)
    {
        if (h is < 1 or > Limit) throw new ArgumentOutOfRangeException(nameof(h), $"Expected 1..{Limit}.");
        for(int a=1;a<=h;a++)
        for(int b=-h;b<=h;b++)
        {
            Wave k=new(a,b);
            foreach(var p in FindFinite(k,h,numerator,denominator).Pairs)
                if(p.U.X>0 && p.V.X>0) yield return new(p.U,p.V,k);
        }
    }

    private static SearchResult FindCore<T>(Wave k, int h, bool exhaustive, T formula) where T : struct, IDispersion
    {
        if (h is < 1 or > Limit) throw new ArgumentOutOfRangeException(nameof(h), $"Expected 1..{Limit}.");
        if (k.X == 0) throw new ArgumentException("Kx must be nonzero.");
        int a = k.X, b = k.Y;
        if (a < -h || a > h || b < -h || b > h)
            return new SearchResult(k, h, 0, 0, 0, [], []);
        int minY = Math.Max(-h, b-h), maxY = Math.Min(h, b+h);
        Filter[] filters = exhaustive ? [] : Prepare(k, maxY - minY + 1, formula.Numerator, formula.Denominator);
        var results = new List<Pair>();
        long columns = 0, domain = 0, checks = 0, s = k.Norm;

        void Visit(int x, int y)
        {
            checks++;
            if (formula.Accept(k, s, x, y)) results.Add(new Pair(new(x, y), new(a-x, b-y)));
        }

        // first is the least y >= minY matching the previous congruences.
        void Sieve(int x, int first, int last, int depth)
        {
            if (depth == filters.Length)
            {
                Visit(x, first);
                return;
            }
            var f = filters[depth];
            foreach (int root in f.Roots[Mod(x, f.Prime)])
            {
                int offset = Mod((long)(root - first) * f.Inverse, f.Prime);
                long next = first + f.Step * offset;
                if (next <= last) Sieve(x, (int)next, last, depth+1);
            }
        }

        // Only U <= V lexicographically. Signed right shift gives floor(a/2) for a < 0 too.
        for (int x = Math.Max(-h, a-h); x <= (a >> 1); x++)
        {
            if (x == 0 || x == a) continue;
            int last = x == a-x ? b >> 1 : maxY;
            columns++;
            domain += last - minY + 1;
            if (exhaustive)
            {
                for (int y = minY; y <= last; y++) Visit(x, y);
            }
            else Sieve(x, minY, last, 0);
        }
        return new SearchResult(k, h, columns, domain, checks, filters.Select(f=>f.Prime).ToArray(),
            results.OrderBy(p=>p.U.X).ThenBy(p=>p.U.Y).ToArray());
    }
}
