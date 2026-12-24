using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Object definitions for the Kesar game (lane E1, 2026-12-24), read from <c>Resources/KesarObjects.json</c>. A definition is the
/// permanent description of a kind of thing (its id, category, mass, size, whether it can be lifted or thrown); an instance is one
/// such thing in the world (<see cref="KesarObjectRegistry"/>). Every definition belongs to one category, and shared behaviour
/// (what storage takes it) is decided by the category, never per item (ITEM-001). The hand's and the impact events' tunables are
/// in the same file, so no number is typed into code. Field names match the JSON (JsonUtility). Plain data.
/// </summary>
[Serializable]
public class KesarObjectFile
{
    public int version = 1;
    public KesarHandTuning hand = new KesarHandTuning();
    public KesarImpactTuning impact = new KesarImpactTuning();
    public KesarObjectCategory[] categories = new KesarObjectCategory[0];
    public KesarStorageKind[] storage_kinds = new KesarStorageKind[0];
    public KesarObjectDef[] objects = new KesarObjectDef[0];
}

[Serializable]
public class KesarObjectDef
{
    /// <summary>Permanent definition id (obj.water-bottle-1l). Never renamed once a save holds it (WORLD-006).</summary>
    public string id;
    public string name;
    /// <summary>One category (ITEM-001).</summary>
    public string category;
    public float mass_kg = 1f;
    public float[] size_m;
    public bool grabbable = true, throwable = true;
    /// <summary>Valuable: never expires when dropped (ITEM-004; weapons, money and phones are valuable by category as well).</summary>
    public bool valuable;
    /// <summary>For sounds (wood, plastic, paper, steel, fabric, ceramic, glass).</summary>
    public string material = "plastic";

    public Vector3 Size => size_m != null && size_m.Length == 3 ? new Vector3(size_m[0], size_m[1], size_m[2]) : Vector3.one * 0.1f;
}

[Serializable]
public class KesarObjectCategory
{
    public string id;
    public string family;
}

[Serializable]
public class KesarStorageKind
{
    public string kind;
    public int slots = 6;
    /// <summary>The categories it takes (ITEM-001: decided by category).</summary>
    public string[] accepts = new string[0];
}

[Serializable]
public class KesarHandTuning
{
    public float reach_m = 2f, carry_max_kg = 8f, hold_distance_m = 0.9f, hold_drop_m = 0.15f, hold_gain = 12f, hold_break_m = 1.6f;
    public float throw_speed_m_s = 7f, throw_impulse_max_ns = 12f;
    public float place_max_slope_deg = 30f, place_clearance_m = 0.01f, clear_path_tolerance_m = 0.04f;
    public float settle_speed_m_s = 0.05f, settle_seconds = 0.5f;
}

[Serializable]
public class KesarImpactTuning
{
    /// <summary>Weaker contacts raise no event at all (a bottle set down on a table).</summary>
    public float min_impulse_ns = 0.6f;
    /// <summary>A hard knock: heard, and reported as hard.</summary>
    public float hard_impulse_ns = 6f;
    /// <summary>Provisional label only: the impulse from which a thrown object's hit on a person is marked as possibly harmful. The
    /// NPC-009 force threshold is an open question; the health owner decides damage, never this file.</summary>
    public float harm_impulse_ns = 10f;
    /// <summary>A thrown object counts as thrown (its thrower named on the event) for this long or until it rests.</summary>
    public float thrown_seconds = 3f;
    /// <summary>One event per body in this time at most.</summary>
    public float repeat_seconds = 0.1f;
}

/// <summary>
/// The loaded definitions: one copy per run, read on first use and cleared on subsystem registration (domain reload is off).
/// A test can install its own file with <see cref="Use"/>.
/// </summary>
public static class KesarObjectCatalog
{
    public const string ResourceName = "KesarObjects";

    static KesarObjectFile _file;
    static Dictionary<string, KesarObjectDef> _byId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _file = null; _byId = null; }

    public static KesarObjectFile File
    {
        get
        {
            if (_file == null)
            {
                var t = Resources.Load<TextAsset>(ResourceName);
                Use(t != null ? JsonUtility.FromJson<KesarObjectFile>(t.text) : new KesarObjectFile());
            }
            return _file;
        }
    }

    /// <summary>Installs a file (a test's, or the loaded one). Duplicate ids keep the first and are reported.</summary>
    public static void Use(KesarObjectFile f)
    {
        _file = f ?? new KesarObjectFile();
        _byId = new Dictionary<string, KesarObjectDef>();
        foreach (var d in _file.objects ?? new KesarObjectDef[0])
        {
            if (d == null || string.IsNullOrEmpty(d.id)) continue;
            if (_byId.ContainsKey(d.id)) { Debug.LogWarning($"[KesarObjects] definition {d.id} appears twice; the first is kept"); continue; }
            _byId[d.id] = d;
        }
    }

    public static KesarHandTuning Hand => File.hand ?? (File.hand = new KesarHandTuning());
    public static KesarImpactTuning Impact => File.impact ?? (File.impact = new KesarImpactTuning());

    public static KesarObjectDef Def(string id)
    {
        var f = File;
        return id != null && _byId.TryGetValue(id, out var d) ? d : null;
    }

    public static KesarStorageKind StorageKind(string kind)
    {
        foreach (var k in File.storage_kinds ?? new KesarStorageKind[0]) if (k != null && k.kind == kind) return k;
        return null;
    }

    public static bool HasCategory(string id)
    {
        foreach (var c in File.categories ?? new KesarObjectCategory[0]) if (c != null && c.id == id) return true;
        return false;
    }

    /// <summary>Problems in the data: a definition without a known category, a storage kind taking an unknown one.</summary>
    public static List<string> Problems()
    {
        var r = new List<string>();
        foreach (var d in File.objects ?? new KesarObjectDef[0])
        {
            if (d == null || string.IsNullOrEmpty(d.id)) { r.Add("a definition without an id"); continue; }
            if (!HasCategory(d.category)) r.Add($"{d.id}: unknown category '{d.category}' (ITEM-001: every item type has one)");
            if (d.mass_kg <= 0f) r.Add($"{d.id}: mass must be above zero");
        }
        foreach (var k in File.storage_kinds ?? new KesarStorageKind[0])
            foreach (var a in k.accepts ?? new string[0]) if (!HasCategory(a)) r.Add($"storage kind {k.kind}: unknown category '{a}'");
        return r;
    }
}
