using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>Who may hold money. Personal and business balances never go below zero; an issuer (the economy that pays
/// wages and takes fines, an exchange desk) may, and is where money enters and leaves circulation.</summary>
public enum KesarAccountKind { Personal = 0, Business = 1, Issuer = 2 }

public enum KesarTxKind { Purchase = 0, Payment = 1, Transfer = 2, Exchange = 3, Refund = 4, Opening = 5, Imported = 6 }

[Serializable] public class KesarMoneyHolder { public string id = "", owner = ""; public KesarAccountKind kind; }
/// <summary>ECON-006: one balance per holder and currency; a holder keeps balances in several currencies at once.</summary>
[Serializable] public class KesarMoneyBalance { public string holder = "", currency = ""; public long balance; }
[Serializable] public class KesarMoneyLeg { public string holder = "", currency = ""; public long amount; }

/// <summary>One applied transaction: its legs sum to zero in each currency, so the ledger as a whole never creates money.
/// It is also the stored result a repeated id gets back.</summary>
[Serializable]
public class KesarMoneyTx
{
    public string id = "", requestFingerprint = "", region = "", reason = "", refundOf = "";
    public KesarTxKind kind;
    public long seq;
    public double gameDay;
    /// <summary>Exchange only: the rate interval and the two rates the quote used.</summary>
    public long quoteInterval = -1, quoteRateFrom, quoteRateTo;
    public List<KesarMoneyLeg> legs = new List<KesarMoneyLeg>();
}

[Serializable] public class KesarRateFix { public string currency = ""; public long interval, rate; }

/// <summary>Everything the new money keeps, in plain lists so JsonUtility writes it (the M5 save block, see
/// Docs/direction/e2/PROGRESS.md "Save-schema proposal"). Not saved anywhere yet: lane E2 is isolated until M5.</summary>
[Serializable]
public class KesarMoneyState
{
    public int version = 1;
    public long worldSeed;
    public long nextSeq = 1;
    /// <summary>The rate interval the current rates belong to (-1: not started).</summary>
    public long rateInterval = -1;
    public List<KesarMoneyHolder> holders = new List<KesarMoneyHolder>();
    public List<KesarMoneyBalance> balances = new List<KesarMoneyBalance>();
    public List<KesarMoneyTx> transactions = new List<KesarMoneyTx>();
    public List<KesarRateFix> rates = new List<KesarRateFix>();
    public List<KesarRateFix> history = new List<KesarRateFix>();
}

/// <summary>
/// The ledger over a KesarMoneyState: holders, balances per currency, the append-only log and its id index. Applies a set of
/// legs all or nothing. The indexes are not saved; they are built on first use (CLAUDE.md "Statics": non-serialisable data on
/// demand) and kept in step by Apply. Pure C#.
/// </summary>
public sealed class KesarMoneyLedger
{
    public KesarMoneyState State { get; }
    public KesarMoneyLedger(KesarMoneyState state) { State = state ?? new KesarMoneyState(); }

    Dictionary<string, KesarMoneyTx> _txById;
    Dictionary<string, KesarMoneyHolder> _holderById;
    Dictionary<string, KesarMoneyBalance> _balByKey;
    Dictionary<string, long> _refunded;

    static string Key(string holder, string currency) => holder + "\u001f" + currency;

    Dictionary<string, KesarMoneyTx> TxById
    {
        get
        {
            if (_txById != null) return _txById;
            _txById = new Dictionary<string, KesarMoneyTx>(StringComparer.Ordinal);
            foreach (var t in State.transactions) if (t != null && !string.IsNullOrEmpty(t.id)) _txById[t.id] = t;
            return _txById;
        }
    }
    Dictionary<string, KesarMoneyHolder> HolderById
    {
        get
        {
            if (_holderById != null) return _holderById;
            _holderById = new Dictionary<string, KesarMoneyHolder>(StringComparer.Ordinal);
            foreach (var h in State.holders) if (h != null) _holderById[h.id] = h;
            return _holderById;
        }
    }
    Dictionary<string, KesarMoneyBalance> BalByKey
    {
        get
        {
            if (_balByKey != null) return _balByKey;
            _balByKey = new Dictionary<string, KesarMoneyBalance>(StringComparer.Ordinal);
            foreach (var b in State.balances) if (b != null) _balByKey[Key(b.holder, b.currency)] = b;
            return _balByKey;
        }
    }
    Dictionary<string, long> Refunded
    {
        get
        {
            if (_refunded != null) return _refunded;
            _refunded = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var t in State.transactions) if (t != null && t.kind == KesarTxKind.Refund && !string.IsNullOrEmpty(t.refundOf)) _refunded[t.refundOf] = RefundTotalOf(t) + (_refunded.TryGetValue(t.refundOf, out var v) ? v : 0);
            return _refunded;
        }
    }

    static long RefundTotalOf(KesarMoneyTx t) { long s = 0; foreach (var l in t.legs) if (l.amount > 0) s += l.amount; return s; }

    public KesarMoneyTx Find(string id) => id != null && TxById.TryGetValue(id, out var t) ? t : null;
    public KesarMoneyHolder Holder(string id) => id != null && HolderById.TryGetValue(id, out var h) ? h : null;
    public long Balance(string holder, string currency) => BalByKey.TryGetValue(Key(holder, currency), out var b) ? b.balance : 0;
    public long RefundedOf(string id) => Refunded.TryGetValue(id, out var v) ? v : 0;

    /// <summary>Every currency this holder has a balance row in (ECON-006: travel never removes one).</summary>
    public IEnumerable<KesarMoneyBalance> BalancesOf(string holder)
    {
        foreach (var b in State.balances) if (b.holder == holder) yield return b;
    }

    public bool AddHolder(string id, string owner, KesarAccountKind kind)
    {
        if (string.IsNullOrEmpty(id) || HolderById.ContainsKey(id)) return false;
        var h = new KesarMoneyHolder { id = id, owner = owner ?? "", kind = kind };
        State.holders.Add(h); HolderById[id] = h; return true;
    }

    /// <summary>Checks the legs against the holders' kinds and the currency limits, then applies all or none.
    /// Returns Ok or the first refusal. The caller has already checked the id, the authority and the currencies.</summary>
    public KesarMoneyCode TryApply(KesarMoneyTx tx, KesarCurrencyTable table)
    {
        // aggregate per holder and currency, so two legs on one balance are judged together
        var delta = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
        var perCurrency = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
        foreach (var l in tx.legs)
        {
            var h = Holder(l.holder); if (h == null) return KesarMoneyCode.UnknownAccount;
            var c = table.Get(l.currency); if (c == null) return KesarMoneyCode.UnknownCurrency;
            if (l.amount == 0) return KesarMoneyCode.BadAmount;
            if (l.amount > c.maxTransaction || l.amount < -c.maxTransaction) return KesarMoneyCode.OverTransactionLimit;
            var k = Key(l.holder, l.currency);
            delta[k] = (delta.TryGetValue(k, out var d) ? d : 0) + l.amount;
            perCurrency[l.currency] = (perCurrency.TryGetValue(l.currency, out var s) ? s : 0) + l.amount;
        }
        foreach (var s in perCurrency.Values) if (!s.IsZero) return KesarMoneyCode.Unbalanced;   // a bug in the caller: legs must balance
        var results = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var kv in delta)
        {
            var parts = kv.Key.Split('\u001f');
            var h = Holder(parts[0]); var c = table.Get(parts[1]);
            var next = (BigInteger)Balance(parts[0], parts[1]) + kv.Value;
            if (next < long.MinValue || next > long.MaxValue) return KesarMoneyCode.Overflow;
            if (h.kind != KesarAccountKind.Issuer)
            {
                if (next < 0) return KesarMoneyCode.Insufficient;
                if (next > c.maxBalance) return KesarMoneyCode.OverBalanceLimit;
            }
            results[kv.Key] = (long)next;
        }
        // apply: nothing below can fail
        foreach (var kv in results)
        {
            if (!BalByKey.TryGetValue(kv.Key, out var b))
            {
                var parts = kv.Key.Split('\u001f');
                b = new KesarMoneyBalance { holder = parts[0], currency = parts[1] };
                State.balances.Add(b); BalByKey[kv.Key] = b;
            }
            b.balance = kv.Value;
        }
        tx.seq = State.nextSeq++;
        State.transactions.Add(tx); TxById[tx.id] = tx;
        if (tx.kind == KesarTxKind.Refund && !string.IsNullOrEmpty(tx.refundOf)) Refunded[tx.refundOf] = RefundedOf(tx.refundOf) + RefundTotalOf(tx);
        return KesarMoneyCode.Ok;
    }

    /// <summary>A record with no legs (an imported id from the old demo ledger): it only reserves the id.</summary>
    public bool AddRecord(KesarMoneyTx tx)
    {
        if (tx == null || string.IsNullOrEmpty(tx.id) || TxById.ContainsKey(tx.id) || tx.legs.Count != 0) return false;
        tx.seq = State.nextSeq++; State.transactions.Add(tx); TxById[tx.id] = tx; return true;
    }

    /// <summary>Recomputes every balance from the log and checks it against the stored balances, that each currency sums to
    /// zero over all holders (no money created), that ids are unique, and that no personal or business balance is negative.</summary>
    public List<string> Audit()
    {
        var problems = new List<string>();
        var fromLog = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in State.transactions)
        {
            if (!ids.Add(t.id)) problems.Add($"transaction id {t.id} appears twice");
            var sum = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
            foreach (var l in t.legs)
            {
                var k = Key(l.holder, l.currency);
                fromLog[k] = (fromLog.TryGetValue(k, out var v) ? v : 0) + l.amount;
                sum[l.currency] = (sum.TryGetValue(l.currency, out var s) ? s : 0) + l.amount;
            }
            foreach (var kv in sum) if (!kv.Value.IsZero) problems.Add($"{t.id}: legs in {kv.Key} sum to {kv.Value}, not zero");
        }
        var total = new Dictionary<string, BigInteger>(StringComparer.Ordinal);
        foreach (var b in State.balances)
        {
            var k = Key(b.holder, b.currency);
            var expect = fromLog.TryGetValue(k, out var v) ? v : 0;
            if (expect != b.balance) problems.Add($"{b.holder} {b.currency}: stored {b.balance}, log says {expect}");
            total[b.currency] = (total.TryGetValue(b.currency, out var s) ? s : 0) + b.balance;
            var h = Holder(b.holder);
            if (h == null) problems.Add($"{b.holder}: balance without a holder");
            else if (h.kind != KesarAccountKind.Issuer && b.balance < 0) problems.Add($"{b.holder} {b.currency}: negative balance {b.balance}");
        }
        foreach (var kv in fromLog) if (!BalByKey.ContainsKey(kv.Key) && !kv.Value.IsZero) problems.Add($"{kv.Key.Replace('\u001f', ' ')}: in the log but no balance row");
        foreach (var kv in total) if (!kv.Value.IsZero) problems.Add($"currency {kv.Key}: all balances sum to {kv.Value}, not zero (money created or lost)");
        return problems;
    }
}
