using System;
using UnityEngine;

/// <summary>
/// World settings tuned as data (Assets/Resources/WorldSettings.json): the pedestrian radius (approved 2026-12-14; the
/// navmesh bake, NPC bodies and their spacing all read it) and the atmospheric radius per quality tier (provisional;
/// WORLD-009 stays proposed). A missing or unusable value is an error, never a silent default. Approved game-rule numbers
/// live in <see cref="RuleParams"/>; these are the settings no catalogue rule owns yet.
/// </summary>
public static class WorldSettings
{
    public const string ResourceName = "WorldSettings";

    [Serializable] public class PedestrianDoc { public float radius_m; public string status; }
    [Serializable] public class VisibilityDoc { public float low_m, medium_m, high_m; public string status; }
    [Serializable] public class Doc { public PedestrianDoc pedestrian; public VisibilityDoc visibility; }

    static Doc _doc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _doc = null;

    public static Doc Data => _doc ??= Load();

    static Doc Load()
    {
        var t = Resources.Load<TextAsset>(ResourceName);
        if (!t) throw new InvalidOperationException($"Resources/{ResourceName}.json is missing");
        return Parse(t.text);
    }

    /// <summary>Reads and checks the settings text (public for the checks).</summary>
    public static Doc Parse(string json)
    {
        var d = JsonUtility.FromJson<Doc>(json);
        if (d?.pedestrian == null || d.pedestrian.radius_m <= 0f) throw new InvalidOperationException("WorldSettings: pedestrian.radius_m is missing or not positive");
        var v = d.visibility;
        if (v == null || v.low_m <= 0f || v.medium_m < v.low_m || v.high_m < v.medium_m) throw new InvalidOperationException("WorldSettings: visibility needs 0 < low_m <= medium_m <= high_m");
        return d;
    }

    public static float PedestrianRadiusM => Data.pedestrian.radius_m;

    /// <summary>The atmospheric radius of a quality tier, metres.</summary>
    public static float VisibilityRadiusM(GameSettings.Quality tier) => tier switch
    {
        GameSettings.Quality.Low => Data.visibility.low_m,
        GameSettings.Quality.Medium => Data.visibility.medium_m,
        _ => Data.visibility.high_m,
    };
}
