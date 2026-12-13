using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Per-element seeds for world generation (WORLD_ARCHITECTURE.md "Determinism"). Every element draws its variation from
/// its own stable key, never from a shared generator, so an edit changes only what it touches and the worker count or
/// order cannot change any output.
///
/// <see cref="Seed"/> is the exact C# twin of <c>key_seed</c> in <c>Tools/worldmap/wm_common.py</c>:
/// <c>(int(sha1(f"{base}:{key}").hexdigest()[:8], 16) + base) % 2**31</c>. The G1 check compares both on the shared
/// vectors in <c>WorldPlan/fixtures/g1_vectors.json</c>. <see cref="Rng"/> is a small counter-based generator for C#
/// stages; it does not reproduce numpy's streams (no stage needs that: Python plans, C# builds).
///
/// Thread-safe: no shared state.
/// </summary>
public static class WorldKeySeed
{
    const long Mod = 1L << 31;

    public static int Seed(string key, long @base = 0)
    {
        byte[] hash;
        using (var sha = SHA1.Create())
            hash = sha.ComputeHash(Encoding.UTF8.GetBytes(@base.ToString(CultureInfo.InvariantCulture) + ":" + (key ?? "")));
        long h = ((long)hash[0] << 24) | ((long)hash[1] << 16) | ((long)hash[2] << 8) | hash[3];
        long v = (h + @base) % Mod;
        if (v < 0) v += Mod;
        return (int)v;
    }

    /// <summary>A deterministic generator for one element and one stage (SplitMix64 over the key's seed).</summary>
    public static Rng For(string key, long stageBase) => new Rng((ulong)Seed(key, stageBase) * 0x9E3779B97F4A7C15UL + (ulong)stageBase);

    /// <summary>SplitMix64: tiny, fast, good enough for layout variation, identical on every platform.</summary>
    public struct Rng
    {
        ulong _s;

        public Rng(ulong seed) { _s = seed; }

        public ulong NextU64()
        {
            ulong z = (_s += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Uniform in [0, 1).</summary>
        public double Next01() => (NextU64() >> 11) * (1.0 / (1UL << 53));

        public double Range(double a, double b) => a + (b - a) * Next01();

        public int Below(int n) => n <= 0 ? 0 : (int)(NextU64() % (ulong)n);
    }
}
