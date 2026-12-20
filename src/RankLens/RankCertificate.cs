using System;

namespace RankLens;

public sealed record RankResult(
    string Curve,
    int AlgebraicRankLower,
    int AnalyticRankUpper,
    int RankAssumingBsd,
    int CompletedFourthLower,
    int CompletedFourthUpper,
    int Coefficients,
    int Intervals,
    string[] IndependenceRows,
    int[] FirstCoefficients);

/// <summary>
/// A worked application over Q for 234446.a1. Only the step joining the
/// two bounds uses the rank conjecture. See docs/curve.md for the argument.
/// </summary>
public static class RankCertificate
{
    private const int Terms = 10_240;
    private const int Steps = 320;
    private const long Scale = 1L << 55;
    private const int CLo = 12_976, CHi = 12_977; // c in millionths
    private const int H4Lo = 896, H4Hi = 897;     // log(33/32)^4 in billionths

    public static RankResult Compute()
    {
        string[] rows = CheckPoints();
        int[] a = FourierCoefficients();
        var (lo, hi) = BoundFourthDerivative(a);
        Require(lo > 0 && hi >= lo, "Could not certify a positive fourth derivative.");
        const int derivativeOrder = 4;
        Require(rows.Length == derivativeOrder, "The rank bounds did not meet.");
        return new("234446.a1", rows.Length, derivativeOrder, rows.Length,
            lo, hi, Terms, Steps, rows, a[1..13]);
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static bool IsPrime(int n)
    {
        for (int d = 2; d <= n / d; d++)
            if (n % d == 0) return false;
        return n > 1;
    }

    // (2y+x)^2 = f(x) in the minimal model.
    private static long F(long x) => checked(((4 * x - 3) * x - 316) * x + 1156);
    private static long Derivative(long x) => checked((12 * x - 6) * x - 316);

    private static string[] CheckPoints()
    {
        (int X, int Y)[] points = [(6, -1), (4, 3), (5, -2), (8, 7)];
        (int Prime, int Root)[] witnesses = [(23, 19), (29, 1), (13, 7), (59, 36)];
        foreach (var (x, y) in points)
            Require(F(x) == (2 * y + x) * (2 * y + x), "Point off the curve.");
        for (int r = 0; r < 3; r++)
            Require(F(r) % 3 != 0, "Cubic irreducibility check failed.");

        var rows = new string[witnesses.Length];
        for (int i = 0; i < witnesses.Length; i++)
        {
            var (p, r) = witnesses[i];
            Require(IsPrime(p) && F(r) % p == 0 && Derivative(r) % p != 0, "Invalid simple root.");
            var squares = new bool[p];
            for (int k = 1; k < p; k++) squares[k * k % p] = true;
            var row = new char[points.Length];
            for (int j = 0; j < points.Length; j++)
            {
                int residue = (points[j].X - r + p) % p;
                Require(residue != 0, "Expected a unit.");
                row[j] = squares[residue] ? '0' : '1';
                Require(row[j] == (i == j ? '1' : '0'), "Expected the identity matrix.");
            }
            rows[i] = new string(row);
        }
        return rows;
    }

    private static int[] FourierCoefficients()
    {
        // The only bad prime in the summation is 2. See docs/curve.md for its sign.
        const int otherBadPrime = 117_223;
        Require(IsPrime(otherBadPrime) && Terms < otherBadPrime, "Unexpected bad prime.");
        Require(F(7592) % otherBadPrime == 0 && Derivative(7592) % otherBadPrime == 0
            && (33_175L * 33_175 - (12 * 7592 - 3)) % otherBadPrime == 0, "Split reduction check failed.");

        var a = new int[Terms + 1];
        a[1] = 1;
        for (int p = 2; p <= Terms; p++)
        {
            if (!IsPrime(p)) continue;
            int ap = -1;
            if (p != 2)
            {
                var chi = new int[p];
                Array.Fill(chi, -1);
                chi[0] = 0;
                for (int k = 1; k <= p / 2; k++) chi[k * k % p] = 1;
                ap = 0;
                for (int x = 0; x < p; x++) ap -= chi[(int)((F(x) % p + p) % p)];
                Require(ap * ap <= 4 * p, "Hasse bound failed.");
            }
            // Ascending n makes a[n/p] available in the same prime pass.
            for (int n = p; n <= Terms; n += p)
            {
                int m = n / p;
                a[n] = checked(ap * a[m] - (p != 2 && m % p == 0 ? p * a[m / p] : 0));
            }
        }
        return a;
    }

    // Every division rounded by Up has a nonnegative dividend and a positive divisor.
    private static Int128 Up(Int128 x, Int128 d) => checked((x + d - 1) / d);

    private readonly record struct Sums(Int128 PosLo, Int128 PosHi, Int128 NegLo, Int128 NegHi);

    // Input: lower and upper bounds on c*t, in units of 2^-55.
    // Output: bounds on the positive and negative parts of sum (a_n/n) exp(-cnt).
    private static Sums Endpoint(int[] a, Int128 xLo, Int128 xHi)
    {
        checked
        {
            const int m = 1 << 26;
            // (1 - x/m)^m <= exp(-x) <= (1 + x/m)^(-m), for 0 <= x < m.
            Int128 zLo = Scale - Up(xHi, m);
            Int128 zHi = Up((Int128)Scale * Scale, Scale + xLo / m);
            Require(zLo >= 0 && zHi >= zLo && zHi <= Scale, "Exponential bound failed.");
            for (int i = 1; i < m; i *= 2)
            {
                zLo = zLo * zLo / Scale;
                zHi = Up(zHi * zHi, Scale);
            }

            Int128 powerLo = Scale, powerHi = Scale;
            Int128 pl = 0, ph = 0, nl = 0, nh = 0;
            for (int n = 1; n <= Terms; n++)
            {
                powerLo = powerLo * zLo / Scale;
                powerHi = Up(powerHi * zHi, Scale);
                int abs = Math.Abs(a[n]);
                Int128 lo = powerLo * abs / n;
                Int128 hi = Up(powerHi * abs, n);
                if (a[n] >= 0) { pl += lo; ph += hi; }
                else { nl += lo; nh += hi; }
            }
            return new(pl, ph, nl, nh);
        }
    }

    private static long Fourth(long x) => checked(x * x * x * x);

    private static (int Lo, int Hi) BoundFourthDerivative(int[] a)
    {
        checked
        {
            Int128 xLo = (Int128)CLo * Scale / 1_000_000;
            Int128 xHi = Up((Int128)CHi * Scale, 1_000_000);
            Sums prev = Endpoint(a, xLo, xHi);
            Int128 lo = 0, hi = 0;
            for (int j = 1; j <= Steps; j++)
            {
                xLo = xLo * 33 / 32;
                xHi = Up(xHi * 33, 32);
                Sums next = Endpoint(a, xLo, xHi);
                // Each difference is nonnegative, so a rounded lower bound can be clipped at 0.
                long left = Fourth(j - 1), right = Fourth(j);
                lo += left * Int128.Max(0, prev.PosLo - next.PosHi) - right * (prev.NegHi - next.NegLo);
                hi += right * (prev.PosHi - next.PosLo) - left * Int128.Max(0, prev.NegLo - next.NegHi);
                prev = next;
            }
            Require(lo > 0 && hi >= lo, "Integral bounds inconclusive.");
            // Multiply by 2*h^4/c. The omitted tails contribute less than one unit.
            int lower = (int)(2 * lo * H4Lo / ((Int128)Scale * 1000 * CHi)) - 1;
            int upper = (int)Up(2 * hi * H4Hi, (Int128)Scale * 1000 * CLo) + 1;
            return (lower, upper);
        }
    }
}
