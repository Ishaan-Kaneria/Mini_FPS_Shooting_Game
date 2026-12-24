using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>ECON-005: one currency, as data (Resources/KesarCurrencies.json). Names, symbols and every number are
/// placeholders until Ishaan approves them; `provisional` says so. Plain fields so JsonUtility reads and writes it.</summary>
[Serializable]
public class KesarCurrencyDef
{
    /// <summary>Permanent id, never reused.</summary>
    public string id = "";
    /// <summary>Display only (provisional until approved).</summary>
    public string name = "", symbol = "";
    public bool symbolAfter;
    /// <summary>Decimal precision: 2 means 100 minor units in a major unit (0..4).</summary>
    public int minorDigits = 2;
    /// <summary>The economic region where it is the local currency.</summary>
    public string region = "";
    /// <summary>Value of one minor unit in reference micro-units (internal yardstick, never shown). The rate walk starts here.</summary>
    public long baseRate = 10000;
    /// <summary>Basis points the exchange desk takes on each side of an exchange in this currency.</summary>
    public int spreadBp;
    /// <summary>ECON-007 bounds: the rate stays within baseRate x [lowBp, highBp] / 10000.</summary>
    public int lowBp = 10000, highBp = 10000;
    /// <summary>The largest random step in one interval, in basis points of the rate.</summary>
    public int volatilityBp;
    /// <summary>The pull back toward baseRate each interval, in basis points of the deviation.</summary>
    public int reversionBp;
    /// <summary>Largest balance one holder may keep, and largest single transaction, in minor units.</summary>
    public long maxBalance = 1000000000L, maxTransaction = 100000000L;
    /// <summary>True until Ishaan approves the name, symbol and numbers.</summary>
    public bool provisional = true;
}

[Serializable] public class KesarRegionDef { public string id = "", currency = ""; }

/// <summary>The file Resources/KesarCurrencies.json.</summary>
[Serializable]
public class KesarCurrencyDoc
{
    public string note = "";
    /// <summary>ECON-007 simulation interval in game days (TIME-001 clock). Time, not money, so a double is allowed.</summary>
    public double rateIntervalGameDays = 1;
    /// <summary>Rate fixes kept per currency for the exchange board.</summary>
    public int historyLength = 30;
    /// <summary>Most rate steps computed in one call; the rest follow on the next call. The sequence is the same either way.</summary>
    public int maxStepsPerAdvance = 4096;
    public List<KesarCurrencyDef> currencies = new List<KesarCurrencyDef>();
    public List<KesarRegionDef> regions = new List<KesarRegionDef>();
}

/// <summary>
/// ECON-005: the validated table of currencies and regions, with the active set from the rule's parameter
/// (ECON-005 active_currencies, only Kesar's at first). An inactive currency is configured but refused by every operation.
/// Pure C#, built once per world; immutable after construction.
/// </summary>
public sealed class KesarCurrencyTable
{
    readonly Dictionary<string, KesarCurrencyDef> _byId = new Dictionary<string, KesarCurrencyDef>(StringComparer.Ordinal);
    readonly Dictionary<string, string> _regionCurrency = new Dictionary<string, string>(StringComparer.Ordinal);
    readonly HashSet<string> _active = new HashSet<string>(StringComparer.Ordinal);
    readonly List<KesarCurrencyDef> _all = new List<KesarCurrencyDef>();

    public KesarCurrencyDoc Doc { get; }
    public IReadOnlyList<KesarCurrencyDef> All => _all;
    public IEnumerable<string> ActiveIds => _active;

    KesarCurrencyTable(KesarCurrencyDoc doc) { Doc = doc; }

    /// <summary>Builds and validates. Problems are listed; with any problem the table is null (never a half table).</summary>
    public static KesarCurrencyTable TryBuild(KesarCurrencyDoc doc, IEnumerable<string> activeIds, List<string> problems)
    {
        int before = problems.Count;
        if (doc == null || doc.currencies == null) { problems.Add("no currency data"); return null; }
        var t = new KesarCurrencyTable(doc);
        if (!(doc.rateIntervalGameDays > 0)) problems.Add("rateIntervalGameDays must be > 0");
        if (doc.historyLength < 1) problems.Add("historyLength must be >= 1");
        if (doc.maxStepsPerAdvance < 1) problems.Add("maxStepsPerAdvance must be >= 1");
        foreach (var c in doc.currencies)
        {
            if (c == null || string.IsNullOrEmpty(c.id)) { problems.Add("a currency without an id"); continue; }
            if (t._byId.ContainsKey(c.id)) { problems.Add($"{c.id}: duplicate id"); continue; }
            Check(c, problems);
            t._byId[c.id] = c; t._all.Add(c);
        }
        foreach (var r in doc.regions ?? new List<KesarRegionDef>())
        {
            if (r == null || string.IsNullOrEmpty(r.id)) { problems.Add("a region without an id"); continue; }
            if (t._regionCurrency.ContainsKey(r.id)) problems.Add($"region {r.id}: listed twice");
            else if (!t._byId.ContainsKey(r.currency ?? "")) problems.Add($"region {r.id}: unknown currency '{r.currency}'");
            else t._regionCurrency[r.id] = r.currency;
        }
        foreach (var a in activeIds ?? Array.Empty<string>())
        {
            if (!t._byId.ContainsKey(a)) problems.Add($"active currency '{a}' (ECON-005 active_currencies) is not in the data");
            else t._active.Add(a);
        }
        return problems.Count == before ? t : null;
    }

    static void Check(KesarCurrencyDef c, List<string> p)
    {
        if (c.minorDigits < 0 || c.minorDigits > 4) p.Add($"{c.id}: minorDigits {c.minorDigits} outside 0..4");
        if (c.baseRate <= 0) p.Add($"{c.id}: baseRate must be > 0");
        if (c.spreadBp < 0 || c.spreadBp >= 5000) p.Add($"{c.id}: spreadBp {c.spreadBp} outside 0..4999");
        if (c.lowBp <= 0 || c.lowBp > KesarMoneyMath.BpOne || c.highBp < KesarMoneyMath.BpOne) p.Add($"{c.id}: bounds must satisfy 0 < lowBp <= 10000 <= highBp");
        if (c.volatilityBp < 0 || c.reversionBp < 0 || c.reversionBp > KesarMoneyMath.BpOne) p.Add($"{c.id}: volatilityBp >= 0 and reversionBp 0..10000");
        if (c.maxBalance <= 0 || c.maxTransaction <= 0 || c.maxTransaction > c.maxBalance) p.Add($"{c.id}: 0 < maxTransaction <= maxBalance");
        // headroom: a whole balance at the highest rate, times a whole basis-point scale, still fits a long, so a later
        // port without BigInteger cannot overflow either
        var top = (BigInteger)c.maxBalance * HighRate(c) * (2 * KesarMoneyMath.BpOne);
        if (top > long.MaxValue) p.Add($"{c.id}: maxBalance x highest rate x 20000 does not fit a long; lower maxBalance or the rate");
        // ECON-007: no profit from a round trip across one rate step: each currency's largest step stays within its spread
        // (proof in Docs/direction/e2/PROGRESS.md "Why no round trip gains")
        if (c.volatilityBp > 0 && MaxStepBp(c) > c.spreadBp) p.Add($"{c.id}: largest step {MaxStepBp(c)} bp exceeds the spread {c.spreadBp} bp, so a round trip across one step could gain");
    }

    public static long LowRate(KesarCurrencyDef c) => Math.Max(1, (long)KesarMoneyMath.CeilDiv((BigInteger)c.baseRate * c.lowBp, KesarMoneyMath.BpOne));
    public static long HighRate(KesarCurrencyDef c) => Math.Max(1, (long)KesarMoneyMath.FloorDiv((BigInteger)c.baseRate * c.highBp, KesarMoneyMath.BpOne));

    /// <summary>The largest relative change of the rate in one interval, in basis points: the noise plus the largest pull,
    /// plus one for truncation.</summary>
    public static long MaxStepBp(KesarCurrencyDef c)
    {
        long maxDev = Math.Max(KesarMoneyMath.BpOne - c.lowBp, c.highBp - KesarMoneyMath.BpOne) + 1;
        return c.volatilityBp + (long)KesarMoneyMath.CeilDiv((BigInteger)maxDev * c.reversionBp, KesarMoneyMath.BpOne) + 1;
    }

    /// <summary>A rule parameter that is a json list of ids, such as ECON-005 active_currencies '["kesar"]' (pure parse; ids
    /// never contain quotes or commas).</summary>
    public static List<string> ParseIdList(string json)
    {
        var list = new List<string>();
        var v = (json ?? "").Trim();
        if (!v.StartsWith("[") || !v.EndsWith("]")) throw new FormatException("not a json list: " + json);
        foreach (var part in v.Substring(1, v.Length - 2).Split(','))
        {
            var t = part.Trim();
            if (t.Length == 0) continue;
            if (t.Length < 2 || t[0] != '"' || t[t.Length - 1] != '"') throw new FormatException("not a list of strings: " + json);
            list.Add(t.Substring(1, t.Length - 2));
        }
        return list;
    }

    public KesarCurrencyDef Get(string id) => id != null && _byId.TryGetValue(id, out var c) ? c : null;
    public bool Exists(string id) => Get(id) != null;
    public bool IsActive(string id) => id != null && _active.Contains(id);

    /// <summary>The currency configured for a region (active or not), or null.</summary>
    public string RegionCurrency(string regionId) => regionId != null && _regionCurrency.TryGetValue(regionId, out var c) ? c : null;

    /// <summary>ECON-005: the active local currency where the player stands, or null when the region has none active.</summary>
    public string LocalCurrency(string regionId) { var c = RegionCurrency(regionId); return IsActive(c) ? c : null; }

    /// <summary>Display text for a price (digits and symbol from the data; placeholders until approved).</summary>
    public string Format(KesarPrice p)
    {
        var c = Get(p.currency);
        return c == null ? p.minor + " ?" : KesarMoneyMath.Format(p.minor, c.minorDigits, c.symbol, c.symbolAfter);
    }
}

/// <summary>A price or amount: a currency id and whole minor units. Never a float.</summary>
public readonly struct KesarPrice : IEquatable<KesarPrice>
{
    public readonly string currency;
    public readonly long minor;
    public KesarPrice(string currency, long minor) { this.currency = currency; this.minor = minor; }

    /// <summary>Checked sum of two prices in the same currency; different currencies never add.</summary>
    public static bool TrySum(KesarPrice a, KesarPrice b, out KesarPrice sum)
    {
        sum = default;
        if (!string.Equals(a.currency, b.currency, StringComparison.Ordinal) || !KesarMoneyMath.TryAdd(a.minor, b.minor, out var m)) return false;
        sum = new KesarPrice(a.currency, m); return true;
    }

    public bool Equals(KesarPrice o) => minor == o.minor && string.Equals(currency, o.currency, StringComparison.Ordinal);
    public override bool Equals(object o) => o is KesarPrice p && Equals(p);
    public override int GetHashCode() => (currency ?? "").GetHashCode() ^ minor.GetHashCode();
    public override string ToString() => $"{minor} {currency}";
}
