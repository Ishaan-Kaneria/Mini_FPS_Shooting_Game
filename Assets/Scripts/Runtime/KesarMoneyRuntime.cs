using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The engine side of the regional economy (lane E2, experimental): loads the currency data (Resources/KesarCurrencies.json),
/// reads ECON-005's active currencies from the approved rule parameters, takes outcomes from NetSession.IsAuthority and time
/// from KesarClock (TIME-001). Isolated until M5: nothing in the game calls it, the instance lives in memory only and is not
/// saved, and it never reads or writes Wallet or KesarCredits. M5 replaces <see cref="Service"/>'s state with the save's block.
/// </summary>
public static class KesarMoneyRuntime
{
    public const string DataResource = "KesarCurrencies";

    static KesarMoney _service;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _service = null; }

    /// <summary>The currency data file, or null if it is missing.</summary>
    public static KesarCurrencyDoc LoadDoc()
    {
        var ta = Resources.Load<TextAsset>(DataResource);
        return ta ? JsonUtility.FromJson<KesarCurrencyDoc>(ta.text) : null;
    }

    /// <summary>ECON-005 active_currencies from the approved rule parameters (RuleParams has no list-of-text reader, so the
    /// generated file is read here; see the lane E2 rule requests).</summary>
    public static List<string> ActiveIds()
    {
        var ta = Resources.Load<TextAsset>(RuleParams.ResourceName);
        if (!ta) throw new InvalidOperationException("RuleParameters.json is missing");
        var doc = JsonUtility.FromJson<RuleParams.Doc>(ta.text);
        foreach (var r in doc.rules)
            if (r.id == "ECON-005")
                foreach (var p in r.parameters)
                    if (p.name == "active_currencies") return KesarCurrencyTable.ParseIdList(p.value);
        throw new InvalidOperationException("RuleParams: ECON-005.active_currencies is not an approved rule parameter");
    }

    /// <summary>The validated table from the data and the rule; throws with every problem listed.</summary>
    public static KesarCurrencyTable LoadTable()
    {
        var problems = new List<string>();
        var t = KesarCurrencyTable.TryBuild(LoadDoc(), ActiveIds(), problems);
        if (t == null) throw new InvalidOperationException("KesarCurrencies: " + string.Join("; ", problems));
        return t;
    }

    /// <summary>A world's money service over the given state (M5: the save's block). World seed from the save's meta.</summary>
    public static KesarMoney Create(KesarMoneyState state, long worldSeed)
    {
        state ??= new KesarMoneyState();
        if (state.transactions.Count == 0 && state.rateInterval < 0) state.worldSeed = worldSeed;
        return new KesarMoney(LoadTable(), state, () => NetSession.IsAuthority, () => KesarClock.Instance ? KesarClock.Instance.GameDay : 0);
    }

    /// <summary>Until M5: one in-memory instance per play session (never saved, never shown).</summary>
    public static KesarMoney Service => _service ??= Create(new KesarMoneyState(), new SaveV2.Meta().seed);

    /// <summary>ECON-007: follow the world clock (the authority only; nothing while the clock stands still, TIME-004).
    /// M5 calls this from the owner of the clock tick, not per frame logic of its own.</summary>
    public static int SyncClock() => KesarClock.Instance ? Service.AdvanceRates(KesarClock.Instance.GameDay) : 0;
}
