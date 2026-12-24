using System;
using System.Collections.Generic;
using System.Text;

public enum KesarMoneyCode
{
    Ok, Repeated, NotAuthority, BadId, BadAmount, UnknownCurrency, InactiveCurrency, WrongRegionCurrency, UnknownAccount,
    SameAccount, Insufficient, OverBalanceLimit, OverTransactionLimit, IdConflict, RateChanged, ZeroOutput, SameCurrency,
    NotRefundable, RefundTooLarge, Overflow, Unbalanced,
}

/// <summary>The answer to every money operation. A repeated id gets the stored transaction back (Repeated, Ok true) and
/// changes nothing.</summary>
public readonly struct KesarMoneyResult
{
    public readonly KesarMoneyCode Code;
    public readonly KesarMoneyTx Tx;
    public readonly string Message;
    public KesarMoneyResult(KesarMoneyCode code, KesarMoneyTx tx, string message) { Code = code; Tx = tx; Message = message ?? ""; }
    public bool Ok => Code == KesarMoneyCode.Ok || Code == KesarMoneyCode.Repeated;
    public bool Repeated => Code == KesarMoneyCode.Repeated;
    public override string ToString() => Tx != null ? $"{Code} ({Tx.id})" : $"{Code}{(Message.Length > 0 ? ": " + Message : "")}";
}

/// <summary>An exchange quote: valid only in the rate interval it was made in (else RateChanged and a new quote).</summary>
public readonly struct KesarExchangeQuote
{
    public readonly string holder, region, fromCurrency, toCurrency;
    public readonly long amountIn, amountOut, interval, rateFrom, rateTo;
    public readonly bool forTarget;
    public readonly KesarMoneyCode code;
    public KesarExchangeQuote(KesarMoneyCode code, string holder, string region, string from, string to, long amountIn, long amountOut, long interval, long rateFrom, long rateTo, bool forTarget)
    {
        this.code = code; this.holder = holder; this.region = region; fromCurrency = from; toCurrency = to;
        this.amountIn = amountIn; this.amountOut = amountOut; this.interval = interval; this.rateFrom = rateFrom; this.rateTo = rateTo; this.forTarget = forTarget;
    }
    public bool Ok => code == KesarMoneyCode.Ok;
}

/// <summary>
/// ECON-005..008, the one owner of the regional economy's money (lane E2, experimental, isolated until M5: nothing in the game
/// calls it yet, and it never reads or writes Wallet or KesarCredits). Only this moves the new money.
/// Every operation: the authority decides (NetSession.IsAuthority through the injected check; single player is the host), a
/// repeated id returns the stored result and changes nothing, then validate, then apply all or nothing, then raise Applied.
/// ECON-005: currencies are data; an inactive currency is refused everywhere. ECON-006: a holder keeps balances in several
/// currencies; nothing converts except Exchange; shops, wages and fines use the region's local currency. ECON-007: rates
/// from KesarRateBook on the world clock, quotes valid for one interval, rounding toward the house. ECON-008: holders open at
/// zero; opening creates no money. ECON-004's order is kept: refuse if short, then charge, then grant.
/// Pure C#: the engine adapter is KesarMoneyRuntime.
/// </summary>
public sealed class KesarMoney
{
    public KesarCurrencyTable Currencies { get; }
    public KesarMoneyLedger Ledger { get; }
    public KesarRateBook Rates { get; }
    public KesarMoneyState State => Ledger.State;

    readonly Func<bool> _isAuthority;
    readonly Func<double> _gameDay;

    /// <summary>Raised on the authority after each applied transaction (not for repeats or refusals).</summary>
    public event Action<KesarMoneyTx> Applied;

    public KesarMoney(KesarCurrencyTable table, KesarMoneyState state, Func<bool> isAuthority, Func<double> gameDay)
    {
        Currencies = table ?? throw new ArgumentNullException(nameof(table));
        Ledger = new KesarMoneyLedger(state);
        Rates = new KesarRateBook(table, Ledger.State);
        _isAuthority = isAuthority ?? (() => true);
        _gameDay = gameDay ?? (() => 0);
        // the economy's own issuer and exchange desk per region (issuers may go negative: where money enters and leaves)
        foreach (var c in table.All) { Ledger.AddHolder(EconomyOf(c.region), c.region, KesarAccountKind.Issuer); Ledger.AddHolder(DeskOf(c.region), c.region, KesarAccountKind.Issuer); }
    }

    // ---- ids and holders ----

    public static string EconomyOf(string region) => "economy:" + region;
    public static string DeskOf(string region) => "exchange:" + region;
    /// <summary>Co-op: the host applies a client's intent under this id, so a resent intent is applied once.</summary>
    public static string ClientTxId(ulong clientId, string requestId) => "c" + clientId + ":" + requestId;

    /// <summary>ECON-008: opens a holder with zero in every currency (no money is created). Idempotent.</summary>
    public KesarMoneyResult OpenHolder(string id, string owner, KesarAccountKind kind)
    {
        if (!_isAuthority()) return Refuse(KesarMoneyCode.NotAuthority);
        if (string.IsNullOrEmpty(id)) return Refuse(KesarMoneyCode.BadId);
        var h = Ledger.Holder(id);
        if (h != null) return h.kind == kind ? new KesarMoneyResult(KesarMoneyCode.Repeated, null, "") : Refuse(KesarMoneyCode.IdConflict, "holder exists with another kind");
        Ledger.AddHolder(id, owner, kind);
        return new KesarMoneyResult(KesarMoneyCode.Ok, null, "");
    }

    public long Balance(string holder, string currency) => Ledger.Balance(holder, currency);
    public bool Has(string txId) => Ledger.Find(txId) != null;
    public KesarMoneyTx Find(string txId) => Ledger.Find(txId);

    // ---- operations ----

    /// <summary>A shop sale in the region's local currency. Refuse if short, then charge, then grant (grant runs only on a new
    /// applied purchase, never on a repeat or a refusal).</summary>
    public KesarMoneyResult Purchase(string id, string buyer, string seller, string region, KesarPrice price, string reason, Action grant = null)
    {
        var fp = Fingerprint("purchase", buyer, seller, region, price.currency, price.minor);
        if (Pre(id, fp, out var early)) return early;
        var c = CheckLocal(region, price.currency); if (c != KesarMoneyCode.Ok) return Refuse(c);
        var r = TwoLeg(id, fp, KesarTxKind.Purchase, buyer, seller, price.currency, price.minor, region, reason);
        if (r.Code == KesarMoneyCode.Ok) grant?.Invoke();
        return r;
    }

    /// <summary>Wages, mission payments, fines and bills: in the region's local currency (ECON-006). From and to may be the
    /// region's economy (EconomyOf(region)). Job pay ids stay "pay:&lt;job&gt;".</summary>
    public KesarMoneyResult Pay(string id, string from, string to, string region, long amount, string reason)
    {
        var cur = Currencies.RegionCurrency(region);
        var fp = Fingerprint("pay", from, to, region, cur, amount);
        if (Pre(id, fp, out var early)) return early;
        var c = CheckLocal(region, cur); if (c != KesarMoneyCode.Ok) return Refuse(c);
        return TwoLeg(id, fp, KesarTxKind.Payment, from, to, cur, amount, region, reason);
    }

    /// <summary>Between two holders in one currency (any active currency they hold; not bound to a region).</summary>
    public KesarMoneyResult Transfer(string id, string from, string to, string currency, long amount, string reason)
    {
        var fp = Fingerprint("transfer", from, to, "", currency, amount);
        if (Pre(id, fp, out var early)) return early;
        var c = CheckCurrency(currency); if (c != KesarMoneyCode.Ok) return Refuse(c);
        return TwoLeg(id, fp, KesarTxKind.Transfer, from, to, currency, amount, "", reason);
    }

    /// <summary>ECON-007: what amountIn of one currency buys of another at this interval's rates, rounded down.</summary>
    public KesarExchangeQuote Quote(string holder, string region, string from, string to, long amountIn) => MakeQuote(holder, region, from, to, amountIn, false);

    /// <summary>ECON-007: the source amount needed to receive exactly amountOut (rounded up), at this interval's rates.</summary>
    public KesarExchangeQuote QuoteForTarget(string holder, string region, string from, string to, long amountOut) => MakeQuote(holder, region, from, to, amountOut, true);

    KesarExchangeQuote MakeQuote(string holder, string region, string from, string to, long amount, bool forTarget)
    {
        KesarExchangeQuote Bad(KesarMoneyCode c) => new KesarExchangeQuote(c, holder, region, from, to, 0, 0, Rates.Interval, 0, 0, forTarget);
        if (amount <= 0) return Bad(KesarMoneyCode.BadAmount);
        if (from == to) return Bad(KesarMoneyCode.SameCurrency);
        var c1 = CheckCurrency(from); if (c1 != KesarMoneyCode.Ok) return Bad(c1);
        var c2 = CheckCurrency(to); if (c2 != KesarMoneyCode.Ok) return Bad(c2);
        var a = Currencies.Get(from); var b = Currencies.Get(to);
        long ra = Rates.Rate(from), rb = Rates.Rate(to), amountIn, amountOut;
        if (forTarget)
        {
            amountOut = amount;
            if (!KesarMoneyMath.TryConvertUpForTarget(amountOut, ra, a.spreadBp, rb, b.spreadBp, out amountIn)) return Bad(KesarMoneyCode.Overflow);
        }
        else
        {
            amountIn = amount;
            if (!KesarMoneyMath.TryConvertDown(amountIn, ra, a.spreadBp, rb, b.spreadBp, out amountOut)) return Bad(KesarMoneyCode.Overflow);
        }
        if (amountOut <= 0) return Bad(KesarMoneyCode.ZeroOutput);
        if (amountIn > a.maxTransaction || amountOut > b.maxTransaction) return Bad(KesarMoneyCode.OverTransactionLimit);
        return new KesarExchangeQuote(KesarMoneyCode.Ok, holder, region, from, to, amountIn, amountOut, Rates.Interval, ra, rb, forTarget);
    }

    /// <summary>ECON-006/007: the only conversion there is. One transaction with four legs (holder -in, desk +in, desk -out,
    /// holder +out), applied whole or not at all. Refused with RateChanged if the rates moved since the quote.</summary>
    public KesarMoneyResult Exchange(string id, KesarExchangeQuote q, string reason)
    {
        var fp = Fingerprint("exchange", q.holder, DeskOf(q.region), q.region, q.fromCurrency + ">" + q.toCurrency + (q.forTarget ? ":target" : ""), q.forTarget ? q.amountOut : q.amountIn);
        if (Pre(id, fp, out var early)) return early;
        if (!q.Ok) return Refuse(q.code);
        if (Ledger.Holder(DeskOf(q.region)) == null) return Refuse(KesarMoneyCode.UnknownAccount, "no exchange desk in region " + q.region);
        var c1 = CheckCurrency(q.fromCurrency); if (c1 != KesarMoneyCode.Ok) return Refuse(c1);
        var c2 = CheckCurrency(q.toCurrency); if (c2 != KesarMoneyCode.Ok) return Refuse(c2);
        if (q.interval != Rates.Interval || q.rateFrom != Rates.Rate(q.fromCurrency) || q.rateTo != Rates.Rate(q.toCurrency)) return Refuse(KesarMoneyCode.RateChanged);
        string desk = DeskOf(q.region);
        var tx = NewTx(id, fp, KesarTxKind.Exchange, q.region, reason);
        tx.quoteInterval = q.interval; tx.quoteRateFrom = q.rateFrom; tx.quoteRateTo = q.rateTo;
        tx.legs.Add(new KesarMoneyLeg { holder = q.holder, currency = q.fromCurrency, amount = -q.amountIn });
        tx.legs.Add(new KesarMoneyLeg { holder = desk, currency = q.fromCurrency, amount = q.amountIn });
        tx.legs.Add(new KesarMoneyLeg { holder = desk, currency = q.toCurrency, amount = -q.amountOut });
        tx.legs.Add(new KesarMoneyLeg { holder = q.holder, currency = q.toCurrency, amount = q.amountOut });
        return Commit(tx);
    }

    /// <summary>Back to the original payer, in the original currency (never re-exchanged), from the original payee. All the
    /// refunds of one transaction never total more than it moved.</summary>
    public KesarMoneyResult Refund(string id, string originalId, long amount, string reason)
    {
        var fp = Fingerprint("refund", originalId, "", "", "", amount);
        if (Pre(id, fp, out var early)) return early;
        var o = Ledger.Find(originalId);
        if (o == null || (o.kind != KesarTxKind.Purchase && o.kind != KesarTxKind.Payment) || o.legs.Count != 2) return Refuse(KesarMoneyCode.NotRefundable);
        if (amount <= 0) return Refuse(KesarMoneyCode.BadAmount);
        var payer = o.legs[0].amount < 0 ? o.legs[0] : o.legs[1];
        var payee = o.legs[0].amount < 0 ? o.legs[1] : o.legs[0];
        var c = CheckCurrency(payer.currency); if (c != KesarMoneyCode.Ok) return Refuse(c);
        if (!KesarMoneyMath.TryAdd(Ledger.RefundedOf(originalId), amount, out var total) || total > payee.amount) return Refuse(KesarMoneyCode.RefundTooLarge);
        var tx = NewTx(id, fp, KesarTxKind.Refund, o.region, reason); tx.refundOf = originalId;
        tx.legs.Add(new KesarMoneyLeg { holder = payee.holder, currency = payee.currency, amount = -amount });
        tx.legs.Add(new KesarMoneyLeg { holder = payer.holder, currency = payer.currency, amount = amount });
        return Commit(tx);
    }

    /// <summary>M5 migration only: reserves an id from the old demo ledger (e.g. "pay:job.x") with no money, so a job paid in
    /// demo credits is never paid again in the new currency (ECON-004 r3: credits carry no value).</summary>
    public KesarMoneyResult ImportPaidId(string id, string reason)
    {
        if (!_isAuthority()) return Refuse(KesarMoneyCode.NotAuthority);
        if (string.IsNullOrEmpty(id)) return Refuse(KesarMoneyCode.BadId);
        var old = Ledger.Find(id); if (old != null) return new KesarMoneyResult(KesarMoneyCode.Repeated, old, "");
        var tx = NewTx(id, Fingerprint("imported", id, "", "", "", 0), KesarTxKind.Imported, "", reason);
        Ledger.AddRecord(tx); Applied?.Invoke(tx);
        return new KesarMoneyResult(KesarMoneyCode.Ok, tx, "");
    }

    /// <summary>ECON-007: the host follows the world clock; called at most when the interval changes (cheap to call each
    /// frame, it does nothing until then). Not the authority: nothing (clients receive the host's fixes).</summary>
    public int AdvanceRates(double gameDay) => _isAuthority() ? Rates.AdvanceTo(Rates.IntervalAt(gameDay)) : 0;

    public List<string> Audit() => Ledger.Audit();

    // ---- shared steps ----

    /// <summary>Authority, id, then a repeated id: the stored result (same request) or IdConflict (different request).</summary>
    bool Pre(string id, string fingerprint, out KesarMoneyResult early)
    {
        early = default;
        if (!_isAuthority()) { early = Refuse(KesarMoneyCode.NotAuthority); return true; }
        if (string.IsNullOrEmpty(id)) { early = Refuse(KesarMoneyCode.BadId); return true; }
        var old = Ledger.Find(id);
        if (old == null) return false;
        early = old.requestFingerprint == fingerprint ? new KesarMoneyResult(KesarMoneyCode.Repeated, old, "") : Refuse(KesarMoneyCode.IdConflict, "id " + id + " was used for another request");
        return true;
    }

    KesarMoneyCode CheckCurrency(string cur)
    {
        if (!Currencies.Exists(cur)) return KesarMoneyCode.UnknownCurrency;
        return Currencies.IsActive(cur) ? KesarMoneyCode.Ok : KesarMoneyCode.InactiveCurrency;
    }

    KesarMoneyCode CheckLocal(string region, string cur)
    {
        var local = Currencies.RegionCurrency(region);
        if (local == null) return KesarMoneyCode.UnknownCurrency;
        if (!Currencies.IsActive(local)) return KesarMoneyCode.InactiveCurrency;
        if (Currencies.Exists(cur) && !Currencies.IsActive(cur)) return KesarMoneyCode.InactiveCurrency;
        if (cur != local) return Currencies.Exists(cur) ? KesarMoneyCode.WrongRegionCurrency : KesarMoneyCode.UnknownCurrency;
        return KesarMoneyCode.Ok;
    }

    KesarMoneyResult TwoLeg(string id, string fp, KesarTxKind kind, string from, string to, string cur, long amount, string region, string reason)
    {
        if (amount <= 0) return Refuse(KesarMoneyCode.BadAmount);
        if (from == to) return Refuse(KesarMoneyCode.SameAccount);
        if (Ledger.Holder(from) == null || Ledger.Holder(to) == null) return Refuse(KesarMoneyCode.UnknownAccount);
        var tx = NewTx(id, fp, kind, region, reason);
        tx.legs.Add(new KesarMoneyLeg { holder = from, currency = cur, amount = -amount });
        tx.legs.Add(new KesarMoneyLeg { holder = to, currency = cur, amount = amount });
        return Commit(tx);
    }

    KesarMoneyTx NewTx(string id, string fp, KesarTxKind kind, string region, string reason) =>
        new KesarMoneyTx { id = id, requestFingerprint = fp, kind = kind, region = region ?? "", reason = reason ?? "", gameDay = _gameDay() };

    KesarMoneyResult Commit(KesarMoneyTx tx)
    {
        var code = Ledger.TryApply(tx, Currencies);
        if (code != KesarMoneyCode.Ok) return Refuse(code);
        Applied?.Invoke(tx);
        return new KesarMoneyResult(KesarMoneyCode.Ok, tx, "");
    }

    static KesarMoneyResult Refuse(KesarMoneyCode c, string msg = "") => new KesarMoneyResult(c, null, msg);

    static string Fingerprint(string kind, string a, string b, string region, string cur, long amount)
    {
        var sb = new StringBuilder();
        sb.Append(kind).Append('|').Append(a).Append('|').Append(b).Append('|').Append(region).Append('|').Append(cur).Append('|').Append(amount.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}
