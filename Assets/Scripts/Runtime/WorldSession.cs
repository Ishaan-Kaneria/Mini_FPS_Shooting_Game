using UnityEngine;

/// <summary>
/// Whether the game is being played as the open world rather than as a level, and the few rules that belong to
/// the world as a whole: where money is banked, and what a death costs.
///
/// <b>The world has no level ending.</b> Nothing ends it but leaving; a death wakes the player at the district's
/// way in with a share of the cash they carried gone. Coins earned are carried (the HUD's coin count,
/// <see cref="GameDirector.CoinsEarned"/>) until a safe point banks them into the <see cref="Wallet"/>: leaving,
/// an autosave, or a death (minus <see cref="DeathCashShare"/>). The Wallet is still the only thing that moves
/// coins, and this is the only world code that calls it.
///
/// Static because it crosses scene loads, like <see cref="GameSession"/>; cleared in a SubsystemRegistration hook
/// because domain reload is off. Docs/PHASE1_DESIGN.md section 2.
/// </summary>
public static class WorldSession
{
    /// <summary>Share of the carried cash a death costs (Ishaan, 2026-12-05: "lose some cash").</summary>
    public const float DeathCashShare = 0.25f;

    /// <summary>True from entering a district until leaving to the menu.</summary>
    public static bool Active { get; private set; }

    /// <summary>The district scene being played, as it is keyed in the save.</summary>
    public static string District { get; private set; } = "";

    /// <summary>Display name of that district.</summary>
    public static string DistrictLabel { get; private set; } = "";

    /// <summary>Cash lost at the last death, for the HUD line that says so. Zero when nothing was lost.</summary>
    public static int LastDeathLoss { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active = false;
        District = "";
        DistrictLabel = "";
        LastDeathLoss = 0;
    }

    /// <summary>
    /// Marks the next scene load as the open world, in <paramref name="district"/>. The caller loads the scene.
    /// A district other than the saved one starts at its way in, not at a position saved somewhere else.
    /// </summary>
    public static void Enter(string district, string label)
    {
        Active = true;
        District = district ?? "";
        DistrictLabel = string.IsNullOrEmpty(label) ? District : label;
        LastDeathLoss = 0;

        var state = WorldSave.Current;
        if (state.district != District)
        {
            state.district = District;
            state.hasPosition = false;
        }
        WorldSave.Save();
    }

    /// <summary>Ends the world session (back to the menu). The caller banks and saves first: see <see cref="WorldDirector"/>.</summary>
    public static void Leave()
    {
        Active = false;
        LastDeathLoss = 0;
    }

    /// <summary>
    /// Banks what the player is carrying into the <see cref="Wallet"/>, keeping <paramref name="lostShare"/> of it
    /// back as lost. Returns the amount lost. Safe to call with nothing carried.
    /// </summary>
    public static int BankCarried(GameDirector director, float lostShare)
    {
        if (director == null) return 0;
        int carried = director.TakeCarriedCoins();
        if (carried <= 0) return 0;
        int lost = Mathf.Clamp(Mathf.FloorToInt(carried * Mathf.Clamp01(lostShare)), 0, carried);
        Wallet.Add(carried - lost);
        return lost;
    }

    /// <summary>Records a death's cost for the HUD.</summary>
    public static void NoteDeath(int lost)
    {
        LastDeathLoss = Mathf.Max(0, lost);
        WorldSave.Current.deaths++;
    }
}
