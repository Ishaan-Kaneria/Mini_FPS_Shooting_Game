using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>
/// ECON-007: exchange rates by the offline simulation. One step per simulation interval of the world clock (TIME-001:
/// interval = floor(gameDay / rateIntervalGameDays)), never per frame. Each step is a bounded, mean-reverting walk in integers:
///   noise = (Draw(worldSeed, currency, k) mod (2 vol + 1)) - vol                        [bp]
///   pull  = -(((rate - base) x 10000 / base) x reversion / 10000)                         [bp]
///   rate' = clamp(rate + rate x (noise + pull) / 10000, low, high)
/// Reproducible: the same world seed gives the same rates on every machine, after every reload, and however the steps are
/// split between calls. The clock never runs backwards and stands still while the game is closed (TIME-004), so nothing here
/// moves then; this class only follows the interval it is given and never goes back. Only the authority advances it.
/// Pure C#; its state lives in KesarMoneyState (rateInterval, rates, history).
/// </summary>
public sealed class KesarRateBook
{
    readonly KesarCurrencyTable _table;
    readonly KesarMoneyState _s;
    Dictionary<string, KesarRateFix> _current;

    public KesarRateBook(KesarCurrencyTable table, KesarMoneyState state)
    {
        _table = table; _s = state;
        if (_s.rateInterval < 0) _s.rateInterval = 0;
    }

    Dictionary<string, KesarRateFix> Current
    {
        get
        {
            if (_current != null) return _current;
            _current = new Dictionary<string, KesarRateFix>(StringComparer.Ordinal);
            foreach (var f in _s.rates) if (f != null) _current[f.currency] = f;
            // a currency added to the data later starts at its base rate (the data adds it without changing existing ones)
            foreach (var c in _table.All)
                if (!_current.ContainsKey(c.id)) { var f = new KesarRateFix { currency = c.id, interval = _s.rateInterval, rate = c.baseRate }; _s.rates.Add(f); _current[c.id] = f; }
            return _current;
        }
    }

    /// <summary>The interval the current rates belong to.</summary>
    public long Interval => _s.rateInterval;

    /// <summary>ECON-007 / TIME-001: the simulation interval of a world-clock time. Time, not money.</summary>
    public long IntervalAt(double gameDay) => gameDay <= 0 ? 0 : (long)Math.Floor(gameDay / _table.Doc.rateIntervalGameDays);

    /// <summary>The current rate of one currency in reference micro-units per minor unit (0 if unknown).</summary>
    public long Rate(string currency) => currency != null && Current.TryGetValue(currency, out var f) ? f.rate : 0;

    public IEnumerable<KesarRateFix> History(string currency)
    {
        foreach (var f in _s.history) if (f.currency == currency) yield return f;
    }

    /// <summary>Steps every currency up to the target interval, at most maxStepsPerAdvance steps in this call (the rest on
    /// the next call; the sequence is identical). Never goes backwards. Returns the steps taken.</summary>
    public int AdvanceTo(long target)
    {
        int steps = 0, cap = Math.Max(1, _table.Doc.maxStepsPerAdvance);
        var cur = Current;
        while (_s.rateInterval < target && steps < cap)
        {
            long k = _s.rateInterval + 1;
            foreach (var c in _table.All)
            {
                var f = cur[c.id];
                f.rate = Step(c, f.rate, _s.worldSeed, k); f.interval = k;
                _s.history.Add(new KesarRateFix { currency = c.id, interval = k, rate = f.rate });
            }
            _s.rateInterval = k; steps++;
        }
        if (steps > 0) TrimHistory();
        return steps;
    }

    void TrimHistory()
    {
        int keep = Math.Max(1, _table.Doc.historyLength) * Math.Max(1, _table.All.Count);
        if (_s.history.Count > keep) _s.history.RemoveRange(0, _s.history.Count - keep);
    }

    /// <summary>One step of one currency (pure; public for the checks).</summary>
    public static long Step(KesarCurrencyDef c, long rate, long worldSeed, long k)
    {
        long vol = c.volatilityBp, span = 2 * vol + 1;
        long noise = (long)(KesarMoneyMath.Draw(worldSeed, c.id, k) % (ulong)span) - vol;
        var devBp = (BigInteger.Subtract(rate, c.baseRate) * KesarMoneyMath.BpOne) / c.baseRate;   // truncates toward zero
        var pull = -(devBp * c.reversionBp / KesarMoneyMath.BpOne);
        var delta = (BigInteger)rate * (noise + pull) / KesarMoneyMath.BpOne;
        var next = (BigInteger)rate + delta;
        long lo = KesarCurrencyTable.LowRate(c), hi = KesarCurrencyTable.HighRate(c);
        if (next < lo) next = lo;
        if (next > hi) next = hi;
        return (long)next;
    }
}
