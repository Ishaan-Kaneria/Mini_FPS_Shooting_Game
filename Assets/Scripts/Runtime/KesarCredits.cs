using System;
using UnityEngine;

/// <summary>
/// ECON-004, demo credits: the one owner of Kesar's money. Whole numbers; a purchase is refused first if the credits are short, then charged, then
/// granted; never below zero. Every payment is a ledger transaction with its own id (the delivery's), so it happens once, even across quitting,
/// continuing or a crash: the ledger refuses an id it already has, and the ledger, the job and the place are written in one save. They live only in
/// Kesar's save (<see cref="KesarSave"/>) and never touch the main game's coins (<see cref="Wallet"/>). Without a save (the editor) they live in memory.
/// </summary>
public static class KesarCredits
{
    public const string Account = "credits:" + SaveV2Migration.LocalCharacter;

    static SaveV2.Ledger _spare;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _spare = null; Changed = null; }

    /// <summary>Raised on the main thread after any change.</summary>
    public static event Action Changed;

    static SaveV2.Ledger L
    {
        get
        {
            var s = KesarSave.Instance; var l = s ? s.Jobs.money ??= new SaveV2.Ledger() : _spare ??= new SaveV2.Ledger();
            // ECON-004 start_credits, once, as a transaction of its own
            if (!l.transactions.Exists(t => t.id == "start")) l.Apply(new SaveV2.Transaction { id = "start", to = Account, amount = Math.Max(0, (long)RuleParams.Number("ECON-004", "start_credits")), reason = "start" });
            return l;
        }
    }

    public static long Balance => L.AccountFor(Account, SaveV2Migration.LocalPlayer).balance;

    /// <summary>Whether a payment with this id has been made.</summary>
    public static bool Has(string id) => L.transactions.Exists(t => t.id == id);

    /// <summary>Pays credits in, once per id. False if this id was paid before or the amount is not positive.</summary>
    public static bool Earn(string id, long amount, string reason)
    {
        if (amount <= 0 || string.IsNullOrEmpty(id) || !L.Apply(new SaveV2.Transaction { id = id, to = Account, amount = amount, reason = reason })) return false;
        Done(); return true;
    }

    /// <summary>Refuse if short, then charge (the caller grants after a true). Once per id.</summary>
    public static bool TrySpend(string id, long amount, string reason)
    {
        if (amount <= 0 || string.IsNullOrEmpty(id) || Has(id) || Balance < amount) return false;
        if (!L.Apply(new SaveV2.Transaction { id = id, from = Account, amount = amount, reason = reason })) return false;
        Done(); return true;
    }

    static void Done() { if (KesarSave.Instance) { KesarSave.Instance.MoneyChanged++; KesarSave.Instance.Soon(); } Changed?.Invoke(); }
}
