using System;
using System.Linq;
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
    [Serializable] public class HeightHazeDoc { public float start_m, full_m; public bool landmark_outline; public string status; }
    [Serializable] public class KesarDoc { public bool unoptimised_on_pc, review_tools; public int full_low, full_medium, full_high; public float full_within_m, near_within_m, far_block_m, sign_within_m; public int pc_fps, pc_width, pc_height; public string status; }
    [Serializable] public class KesarNewDoc { public int[] full; public float[] full_within_m, street_within_m, near_within_m, beyond_within_m, fade_s; public bool[] full_shadow_near; public bool drop_exact_copies; public string[] walls, bands, roofs, roof_always; public string status; }
    [Serializable] public class KesarSaveDoc { public float every_s, after_door_s; public string status; }
    [Serializable] public class BusyStreetDoc { public int[] min_on, min_each_side; public int spare; public float within_m, near_m, leave_m; public string[] also; }
    [Serializable] public class ContactDoc { public float[] notice_s, sway_deg; public float sooner_when_running, strong_s, berth_m, hear_run_m, sprint_m_s, pass_gap_m, back_up_m, hurry_m_s, apart_m, apart_s, look_s, bump_m_s, shoulder_m_s, stagger_m_s, stagger_s; }
    [Serializable] public class PeopleDoc { public ContactDoc contact; public BusyStreetDoc busy_street; public float keep_within_m, keep_seen_s; public int[] count, full; public float[] full_within_m, merged_within_m, simple_within_m; public float gone_before_haze_m; public string[] shirts, trousers; public float[] walk_m_s, flee_m_s, pause_s, spawn_m, flee_s; public int[] shadow_levels; public float pause_chance, turn_chance, recycle_beyond_m, near_m, near_share, spawn_hidden_min_m, busy_bazaar, door_clear_m, kerb_m, fear_sight_m, fear_view_deg, calm_s; public string status; }
    [Serializable] public class Doc { public PedestrianDoc pedestrian; public VisibilityDoc visibility; public HeightHazeDoc height_haze; public KesarDoc kesar; public KesarNewDoc kesar_new; public KesarSaveDoc kesar_save; public PeopleDoc people; }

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
        if (d.height_haze == null || d.height_haze.start_m <= 0f || d.height_haze.full_m <= d.height_haze.start_m) throw new InvalidOperationException("WorldSettings: height_haze needs 0 < start_m < full_m");
        var k = d.kesar;
        if (k == null || k.full_low < 1 || k.full_medium < k.full_low || k.full_high < k.full_medium || k.full_within_m <= 0f || k.near_within_m <= k.full_within_m || k.far_block_m <= 0f || k.sign_within_m <= 0f || k.pc_fps <= 0)
            throw new InvalidOperationException("WorldSettings: kesar needs 1 <= full_low <= full_medium <= full_high, 0 < full_within_m < near_within_m, and positive far_block_m, sign_within_m and pc_fps");
        var n = d.kesar_new;
        if (n == null || new Array[] { n.full, n.full_within_m, n.street_within_m, n.near_within_m, n.beyond_within_m, n.fade_s, n.full_shadow_near }.Any(a => a == null || a.Length != 3) || n.walls == null || n.walls.Length < 8 || n.bands == null || n.bands.Length < 8 || n.roofs == null || n.roofs.Length < 2)
            throw new InvalidOperationException("WorldSettings: kesar_new needs three numbers (Low, Medium, High) in each distance list and its wall, band and roof colours");
        if (d.kesar_save == null || d.kesar_save.every_s < 5f || d.kesar_save.after_door_s < 0f) throw new InvalidOperationException("WorldSettings: kesar_save needs every_s of at least 5 and after_door_s");
        var p = d.people;
        if (p == null || new Array[] { p.count, p.full, p.full_within_m, p.merged_within_m, p.simple_within_m }.Any(x => x == null || x.Length != 3) || p.gone_before_haze_m < 0f || p.shirts == null || p.shirts.Length is < 2 or > 32 || p.trousers == null || p.trousers.Length is < 2 or > 32
            || Enumerable.Range(0, 3).Any(t => p.count[t] < 0 || p.full[t] < 0 || p.full[t] > p.count[t] || p.merged_within_m[t] < p.full_within_m[t] || p.simple_within_m[t] < p.merged_within_m[t]))
            throw new InvalidOperationException("WorldSettings: people needs three numbers (Low, Medium, High) in count, full and each distance, full <= count, full_within_m <= merged_within_m <= simple_within_m, and 2 to 32 shirt and trousers colours");
        var ct = p.contact; if (ct == null || ct.notice_s == null || ct.notice_s.Length != 2 || ct.notice_s[0] <= 0f || ct.notice_s[1] < ct.notice_s[0] || ct.sway_deg == null || ct.sway_deg.Length != 3 || ct.sprint_m_s <= 0f || ct.pass_gap_m <= 0f || ct.hurry_m_s <= 0f || ct.apart_m <= 0f || ct.stagger_s <= 0f)
            throw new InvalidOperationException("WorldSettings: people.contact needs notice_s (least, most), three sway_deg, and positive sprint_m_s, pass_gap_m, hurry_m_s, apart_m and stagger_s");
        return d;
    }

    /// <summary>Kesar's walkers: counts, detail distances and clothes colours per quality tier (FP1.4).</summary>
    public static PeopleDoc People => Data.people;

    public static float PedestrianRadiusM => Data.pedestrian.radius_m;

    /// <summary>Height haze starts this far above the ground at a building's own base, metres (WORLD-009, proposed; FP1.3).</summary>
    public static float HeightHazeStartM => Data.height_haze.start_m;

    /// <summary>Height haze is complete this far above the building's own base, metres.</summary>
    public static float HeightHazeFullM => Data.height_haze.full_m;

    public static KesarDoc Kesar => Data.kesar;

    /// <summary>When Kesar saves by itself (FP1.5).</summary>
    public static KesarSaveDoc KesarSave => Data.kesar_save;

    /// <summary>The 22 finished buildings in Kesar (trial): distances per quality tier and the copies' colours.</summary>
    public static KesarNewDoc KesarNew => Data.kesar_new;

    /// <summary>How many buildings may be drawn in full detail at once on a quality tier.</summary>
    public static int FullBuildings(GameSettings.Quality tier) => tier switch
    {
        GameSettings.Quality.Low => Data.kesar.full_low,
        GameSettings.Quality.Medium => Data.kesar.full_medium,
        _ => Data.kesar.full_high,
    };

    /// <summary>Whether Vara Spire and Kesar Qila keep a faint outline above the height haze (to compare on and off).</summary>
    public static bool LandmarkOutline => Data.height_haze.landmark_outline;

    /// <summary>The atmospheric radius of a quality tier, metres.</summary>
    public static float VisibilityRadiusM(GameSettings.Quality tier) => tier switch
    {
        GameSettings.Quality.Low => Data.visibility.low_m,
        GameSettings.Quality.Medium => Data.visibility.medium_m,
        _ => Data.visibility.high_m,
    };
}
