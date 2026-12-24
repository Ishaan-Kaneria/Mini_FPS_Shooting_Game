using System.Collections.Generic;

/// <summary>
/// ECON-006: a read view of one holder's money: a balance in every currency it holds, at once. Travelling between regions
/// never converts or removes a balance (nothing here can); only KesarMoney.Exchange converts. Read only: every change goes
/// through KesarMoney. Isolated from the demo's KesarCredits and the main game's Wallet until M5. Pure C#.
/// </summary>
public sealed class KesarWalletV2
{
    readonly KesarMoney _m;
    public string Holder { get; }
    public KesarWalletV2(KesarMoney money, string holder) { _m = money; Holder = holder; }

    /// <summary>The holder id of a character's personal money.</summary>
    public static string HolderFor(string characterId) => "char:" + characterId;

    public long Balance(string currency) => _m.Balance(Holder, currency);
    public KesarPrice BalanceAsPrice(string currency) => new KesarPrice(currency, Balance(currency));
    public bool CanAfford(KesarPrice p) => p.minor >= 0 && Balance(p.currency) >= p.minor;

    /// <summary>Every currency with a balance row (zero included once touched), in the data's order; inactive ones too, so a
    /// balance carried in from another region stays visible (ECON-006).</summary>
    public List<KesarPrice> Balances()
    {
        var held = new Dictionary<string, long>();
        foreach (var b in _m.Ledger.BalancesOf(Holder)) held[b.currency] = b.balance;
        var list = new List<KesarPrice>();
        foreach (var c in _m.Currencies.All) if (held.TryGetValue(c.id, out var v)) list.Add(new KesarPrice(c.id, v));
        return list;
    }

    /// <summary>The balance in the local currency where the holder stands (ECON-005); zero when the region has none active.</summary>
    public KesarPrice Local(string region)
    {
        var c = _m.Currencies.LocalCurrency(region);
        return c == null ? default : BalanceAsPrice(c);
    }
}
