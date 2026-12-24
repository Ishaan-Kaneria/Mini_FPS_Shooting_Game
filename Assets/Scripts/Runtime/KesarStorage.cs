using System;
using System.Collections.Generic;

/// <summary>
/// One storage part in the world (a fridge, an almirah, a cupboard, a shop shelf), identified by its placement id and part id,
/// never by the design (WORLD-007: state lives on the placement; WORLD-006: ids are stable and never reused). Every fridge and
/// almirah in every design is real per-copy storage (the 2026-12-11 rule), so two copies of one design are two records. Its
/// contents are not kept here: an object's one location says it is in this storage (<see cref="KesarObjectRegistry"/>).
/// <see cref="open"/> and <see cref="locked"/> mirror the part's doors in the scene (<see cref="KesarContainer.Sync"/>) so the
/// registry can refuse a move into or out of a closed one without reading the scene. Plain data (JsonUtility).
/// </summary>
[Serializable]
public class KesarStorageRecord
{
    /// <summary><c>placement/part</c>, as the save keys doors and containers (SaveV2.Container slot + part).</summary>
    public string storageId;
    public string placement, part;
    /// <summary>fridge, almirah, cupboard, shelf (KesarObjects.json storage_kinds).</summary>
    public string kind;
    /// <summary>What the prompt calls it.</summary>
    public string name;
    public int slots;
    /// <summary>The categories it takes (ITEM-001: by category). Empty: the kind's list.</summary>
    public string[] accepts = new string[0];
    /// <summary>The owning character, or empty.</summary>
    public string owner = "";
    /// <summary>The owning household (its members may use it), or empty.</summary>
    public string household = "";
    /// <summary>Others allowed in by the owner (a guest, a flatmate).</summary>
    public List<string> permitted = new List<string>();
    /// <summary>Open to anyone who can reach it (a shop's customer-side shelf). Unowned storage is shared too.</summary>
    public bool shared;
    public bool open, locked;

    public static string IdOf(string placement, string part) => (placement ?? "") + "/" + (part ?? "");

    public string Noun => string.IsNullOrEmpty(name) ? (string.IsNullOrEmpty(kind) ? "storage" : kind) : name;

    public string[] Accepts
    {
        get
        {
            if (accepts != null && accepts.Length > 0) return accepts;
            var k = KesarObjectCatalog.StorageKind(kind);
            return k != null && k.accepts != null ? k.accepts : new string[0];
        }
    }

    public bool Takes(string category) => Array.IndexOf(Accepts, category) >= 0;
}

/// <summary>
/// Who may open and use a storage part. The owner, members of the owning household, anyone the owner permitted, and everyone
/// for shared or unowned storage. Anyone else is refused: taking from someone else's storage (theft) has no rule yet
/// (Docs/OBJECT_INTERACTION_AND_STORAGE.md question 3), so it is not possible until Ishaan rules on it. Holds no state.
/// </summary>
public static class KesarStorageAccess
{
    /// <summary>Why <paramref name="actor"/> cannot reach into the storage now; empty when they can.</summary>
    public static string WhyNot(KesarStorageRecord s, string actor, Func<string, string, bool> isMember)
    {
        if (s == null) return "Unknown storage.";
        if (s.locked) return $"The {s.Noun} is locked.";
        if (!s.open) return $"Open the {s.Noun} first.";
        return Permits(s, actor, isMember) ? "" : $"The {s.Noun} isn't yours.";
    }

    public static bool Permits(KesarStorageRecord s, string actor, Func<string, string, bool> isMember)
    {
        if (s == null) return false;
        if (s.shared || string.IsNullOrEmpty(s.owner) && string.IsNullOrEmpty(s.household)) return true;
        if (!string.IsNullOrEmpty(actor) && actor == s.owner) return true;
        if (s.permitted != null && s.permitted.Contains(actor)) return true;
        return !string.IsNullOrEmpty(s.household) && isMember != null && isMember(s.household, actor);
    }
}
