using System;
using System.Numerics;
using System.Text;

/// <summary>
/// ECON-005/007, the integer arithmetic of the regional economy (lane E2, experimental until M5). Pure C#, no engine.
/// Money is a long in whole minor units; rates are a long count of reference micro-units (an internal yardstick, never shown)
/// per minor unit; spreads and bounds are integer basis points. No float or double touches money. Products are taken in
/// BigInteger, so nothing overflows in the middle; a result that does not fit a long is refused, never wrapped.
/// ECON-007: every exchange rounds toward the house. What the player receives is rounded down; what the player pays for a
/// fixed target is rounded up. Each leg is at or below its exact value, so no chain of exchanges ends above its start.
/// </summary>
public static class KesarMoneyMath
{
    /// <summary>Basis points in one whole (100%).</summary>
    public const long BpOne = 10000;

    public static bool TryAdd(long a, long b, out long r) { var v = (BigInteger)a + b; return Fit(v, out r); }
    public static bool TrySub(long a, long b, out long r) { var v = (BigInteger)a - b; return Fit(v, out r); }
    public static bool TryMul(long a, long b, out long r) { var v = (BigInteger)a * b; return Fit(v, out r); }

    static bool Fit(BigInteger v, out long r)
    {
        if (v < long.MinValue || v > long.MaxValue) { r = 0; return false; }
        r = (long)v; return true;
    }

    /// <summary>Floor division for a positive divisor (BigInteger.Divide truncates toward zero).</summary>
    public static BigInteger FloorDiv(BigInteger n, BigInteger d)
    {
        var q = BigInteger.DivRem(n, d, out var rem);
        if (rem.Sign != 0 && (rem.Sign < 0) != (d.Sign < 0)) q -= 1;
        return q;
    }

    /// <summary>Ceiling division for a positive divisor.</summary>
    public static BigInteger CeilDiv(BigInteger n, BigInteger d)
    {
        var q = BigInteger.DivRem(n, d, out var rem);
        if (rem.Sign != 0 && (rem.Sign > 0) == (d.Sign > 0)) q += 1;
        return q;
    }

    /// <summary>ECON-007: amountIn minor units of the source sold at rateIn x (1 - spreadIn), the target bought at
    /// rateOut x (1 + spreadOut), the result rounded down (one rounding, at the end). False if an input is out of range or the
    /// result does not fit a long. A result of zero is returned as zero; the service refuses it (nothing is taken).</summary>
    public static bool TryConvertDown(long amountIn, long rateIn, int spreadInBp, long rateOut, int spreadOutBp, out long amountOut)
    {
        amountOut = 0;
        if (amountIn < 0 || rateIn <= 0 || rateOut <= 0 || spreadInBp < 0 || spreadOutBp < 0 || spreadInBp >= BpOne) return false;
        var num = (BigInteger)amountIn * rateIn * (BpOne - spreadInBp);
        var den = (BigInteger)rateOut * (BpOne + spreadOutBp);
        return Fit(FloorDiv(num, den), out amountOut);
    }

    /// <summary>ECON-007, paying a fixed target: the least source amount whose conversion (TryConvertDown) gives at least
    /// amountOut. Rounded up, so the house never pays out more than it takes in.</summary>
    public static bool TryConvertUpForTarget(long amountOut, long rateIn, int spreadInBp, long rateOut, int spreadOutBp, out long amountIn)
    {
        amountIn = 0;
        if (amountOut < 0 || rateIn <= 0 || rateOut <= 0 || spreadInBp < 0 || spreadOutBp < 0 || spreadInBp >= BpOne) return false;
        var num = (BigInteger)amountOut * rateOut * (BpOne + spreadOutBp);
        var den = (BigInteger)rateIn * (BpOne - spreadInBp);
        return Fit(CeilDiv(num, den), out amountIn);
    }

    /// <summary>The value of an amount in reference micro-units (tests and audits; never shown).</summary>
    public static BigInteger ValueInRef(long minor, long rate) => (BigInteger)minor * rate;

    /// <summary>Display only: whole minor units with the currency's digits, integer arithmetic (no float), invariant digits.</summary>
    public static string Format(long minor, int digits, string symbol, bool symbolAfter)
    {
        var neg = minor < 0; var mag = BigInteger.Abs(minor);
        var s = mag.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (digits > 0)
        {
            if (s.Length <= digits) s = new string('0', digits - s.Length + 1) + s;
            s = s.Substring(0, s.Length - digits) + "." + s.Substring(s.Length - digits);
        }
        if (neg) s = "-" + s;
        if (string.IsNullOrEmpty(symbol)) return s;
        return symbolAfter ? s + " " + symbol : symbol + " " + s;
    }

    /// <summary>SplitMix64 finaliser: a fixed, documented mixer (never string.GetHashCode, never UnityEngine.Random).</summary>
    public static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>FNV-1a 64 over the UTF-8 bytes: stable on every runtime.</summary>
    public static ulong Fnv64(string s)
    {
        ulong h = 0xCBF29CE484222325UL;
        foreach (var b in Encoding.UTF8.GetBytes(s ?? "")) { h ^= b; h *= 0x100000001B3UL; }
        return h;
    }

    /// <summary>ECON-007: the reproducible draw for one currency at one interval of one world.</summary>
    public static ulong Draw(long worldSeed, string currencyId, long interval) =>
        Mix(Mix((ulong)worldSeed ^ Fnv64(currencyId)) ^ (ulong)interval * 0xD1B54A32D192ED03UL);
}
