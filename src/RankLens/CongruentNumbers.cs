using System;
using System.Globalization;
using System.Numerics;

namespace RankLens;

/// <summary>Area = Scale² × SquareFreeArea. Both counts include all signs.</summary>
public sealed record CongruentResult(int Area, int SquareFreeArea, int Scale,
    long AllCount, long EvenZCount)
{
    /// <summary>A positive decision by counts invokes rank BSD for the congruent-number curve.</summary>
    public bool IsCongruent => AllCount == 2 * EvenZCount;

    /// <summary>Dependency of the counting argument, even if a separate witness is known.</summary>
    public bool RequiresBsd => IsCongruent;
}

public static class CongruentNumbers
{
    /// <summary>
    /// Tunnell's criterion for the area of a right triangle with positive rational sides.
    /// Decides existence without searching for fractions. See docs/congruent.md.
    /// </summary>
    public static CongruentResult Decide(int area)
    {
        var (n, scale) = Reduce(area);
        // For even n, divide the entire equation by two. The target m is always odd.
        int m = n % 2 == 0 ? n / 2 : n;
        int a = n % 2 == 0 ? 4 : 2;
        long all = 0, evenZ = 0;

        // m = a*x² + y² + 8*z². Odd y implies y² = 1 mod 8.
        // An even x contributes 0 mod 8, an odd x contributes a mod 8.
        int residue = m % 8;
        if (residue == 1 || residue == 1 + a)
        {
            long firstX = residue == 1 ? 0 : 1;
            long maxY = 1;
            while ((maxY + 2) * (maxY + 2) <= m)
                maxY += 2;

            for (long z = 0; 8 * z * z < m; z++)
            {
                long rest = m - 8 * z * z;
                long y = maxY;
                for (long x = firstX; a * x * x < rest; x += 2)
                {
                    long ySquared = rest - a * x * x;
                    // As x grows the largest possible y only decreases.
                    while (y * y > ySquared)
                        y -= 2;
                    if (y * y != ySquared)
                        continue;

                    int signs = 2 * (x == 0 ? 1 : 2) * (z == 0 ? 1 : 2);
                    all += signs;
                    if (z % 2 == 0)
                        evenZ += signs;
                }
            }
        }

        return new(area, n, scale, all, evenZ);
    }

    private static (int SquareFreeArea, int Scale) Reduce(int area)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(area);
        int n = area, scale = 1;
        for (int d = 2; d <= n / d; d++)
        {
            while (n % (d * d) == 0)
            {
                n /= d * d;
                scale *= d;
            }
        }
        return (n, scale);
    }

    /// <summary>
    /// Returns exact legs and hypotenuse when a bounded search or the published 157
    /// example succeeds. A null result says nothing about existence.
    /// </summary>
    public static string[]? FindExample(int area)
    {
        var (n, scale) = Reduce(area);

        // Zagier's example in a common denominator. The reference is in docs/congruent.md.
        if (n == 157)
        {
            BigInteger p = BigInteger.Parse("411340519227716149383203", CultureInfo.InvariantCulture);
            BigInteger q = BigInteger.Parse("21666555693714761309610", CultureInfo.InvariantCulture);
            BigInteger h = BigInteger.Parse("224403517704336969924557513090674863160948472041",
                CultureInfo.InvariantCulture);
            return CheckedSides(area, scale * p * p, scale * 314 * q * q, scale * h, p * q);
        }

        for (long u = 2; u <= 64; u++)
        {
            for (long v = 1; v < u; v++)
            {
                long x = u * u - v * v, y = 2 * u * v, z = u * u + v * v;
                long baseArea = x * y / 2;
                long product = baseArea * area;
                // The floating-point estimate can only suggest a candidate.
                // All equalities are checked with integers before returning.
                long factor = (long)Math.Sqrt(product);
                if (factor * factor == product)
                    return CheckedSides(area, factor * x, factor * y, factor * z, baseArea);
            }
        }
        return null;
    }

    private static string[] CheckedSides(int area, BigInteger a, BigInteger b,
        BigInteger c, BigInteger denominator)
    {
        if (a <= 0 || b <= 0 || c <= 0 || denominator <= 0 ||
            a * a + b * b != c * c || a * b != 2 * (BigInteger)area * denominator * denominator)
            throw new InvalidOperationException("The candidate failed exact triangle verification.");

        string Fraction(BigInteger numerator)
        {
            var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
            var top = numerator / divisor;
            var bottom = denominator / divisor;
            return bottom.IsOne ? top.ToString(CultureInfo.InvariantCulture)
                : FormattableString.Invariant($"{top}/{bottom}");
        }

        return [Fraction(a), Fraction(b), Fraction(c)];
    }
}
