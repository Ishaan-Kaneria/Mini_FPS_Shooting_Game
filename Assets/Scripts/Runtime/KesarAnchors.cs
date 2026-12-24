using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lane H (indoor citizens, M7 foundations): where people sit, sleep, cook, keep shop and wait for a delivery, per building DESIGN
/// (WORLD-002: every copy of a type shares its anchors; a copy differs only by overrides on its placement id, WORLD-003).
/// Two files: <c>Resources/KesarAnchors.json</c> (the SEEDS, from the approved plans: which piece, roughly where; never a pose) and
/// <c>Resources/KesarAnchors_Measured.json</c> (written on the Studio by FPSKitKesarAnchors.Extract from the game's own geometry). Only a
/// measured anchor that passed every check is <see cref="Usable"/>: no guessed positions. Design-local Unity metres; yaw 0 = +Z (the street).
/// Data only: nothing here moves anyone (no household simulation; no language model).
/// </summary>
public static class KesarAnchors
{
    [Serializable] public class Kind { public string kind = "", posture = "", facing = "", clip = ""; public float low, high, area, approach; }
    [Serializable] public class Seed { public string id = "", part = "", kind = "", unit = "", room = "", roomKind = "", level = "", lookAt = "", partNamed = ""; public int seats; public float levelY, rotHint, mount; public float[] seed = new float[0], planMin = new float[0], planMax = new float[0], sizeHint = new float[0]; }
    [Serializable] public class Dwelling { public string unit = "", label = "", entryLevel = "", entry = ""; public float[] doorAt = new float[0]; public string[] rooms = new string[0]; }
    [Serializable] public class Design { public string design = "", asset = "", plan = "", planSha = "", note = ""; public Dwelling[] dwellings = new Dwelling[0]; public Seed[] anchors = new Seed[0]; }
    [Serializable] public class Point { public string job = "", use = ""; public float[] point = new float[0]; }
    [Serializable] public class Placement { public string placement = "", key = "", design = "", name = ""; public Point[] points = new Point[0]; }
    [Serializable] public class Override { public string placement = "", anchor = "", action = ""; public float[] at = new float[0]; public float yaw; }
    [Serializable] public class Agent { public float radius = 0.3f, height = 1.8f, climb = 0.3f; }
    [Serializable] public class SeedDoc { public int version; public string frame = ""; public Agent agent = new Agent(); public Kind[] kinds = new Kind[0]; public Design[] designs = new Design[0]; public Placement[] placements = new Placement[0]; public Override[] overrides = new Override[0]; }

    /// <summary>A measured anchor: the pose, the stand point to walk to, and what the checks found.</summary>
    [Serializable] public class Measured { public string design = "", id = "", kind = "", posture = "", clip = ""; public bool passed; public string[] problems = new string[0]; public float[] at = new float[0], stand = new float[0]; public float yaw, area, offsetM; public int seats; }
    [Serializable] public class MeasuredDoc { public int version; public string madeOn = "", seedSha = "", unity = ""; public Measured[] anchors = new Measured[0]; }

    static SeedDoc _seeds; static MeasuredDoc _measured; static bool _noMeasured;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _seeds = null; _measured = null; _noMeasured = false; }

    public static SeedDoc Seeds { get { if (_seeds == null) { var t = Resources.Load<TextAsset>("KesarAnchors"); _seeds = t ? JsonUtility.FromJson<SeedDoc>(t.text) : new SeedDoc(); } return _seeds; } }
    /// <summary>The measured anchors, or null before the Studio has measured them (then nothing is usable).</summary>
    public static MeasuredDoc MeasuredAnchors { get { if (_measured == null && !_noMeasured) { var t = Resources.Load<TextAsset>("KesarAnchors_Measured"); if (t) _measured = JsonUtility.FromJson<MeasuredDoc>(t.text); else _noMeasured = true; } return _measured; } }
    /// <summary>Tests: use these texts (null leaves the file).</summary>
    public static void Use(string seeds, string measured) { if (seeds != null) _seeds = JsonUtility.FromJson<SeedDoc>(seeds); if (measured != null) { _measured = JsonUtility.FromJson<MeasuredDoc>(measured); _noMeasured = false; } }

    public static Design DesignOf(string design) { foreach (var d in Seeds.designs) if (d.design == design) return d; return null; }
    public static Kind KindOf(string kind) { foreach (var k in Seeds.kinds) if (k.kind == kind) return k; return null; }

    /// <summary>The measured anchors of a design that passed, optionally of some kinds only. Empty before measurement: never a guess.</summary>
    public static List<Measured> Usable(string design, ICollection<string> kinds = null)
    {
        var o = new List<Measured>(); var m = MeasuredAnchors; if (m == null) return o;
        foreach (var a in m.anchors) if (a.passed && a.design == design && (kinds == null || kinds.Contains(a.kind))) o.Add(a);
        return o;
    }

    /// <summary>A design-local point at a placement: its origin (true metres) and its yaw (degrees).</summary>
    public static Vector3 ToWorld(Vector3 local, Vector3 placementOrigin, float placementYaw) => placementOrigin + Quaternion.Euler(0f, placementYaw, 0f) * local;

    public static Vector3 V(float[] f) => f != null && f.Length >= 3 ? new Vector3(f[0], f[1], f[2]) : Vector3.zero;
}

/// <summary>
/// Lane H: what a resident is doing at an hour, from the one world clock (TIME-001, <see cref="KesarClock"/>) and the data in
/// <c>Resources/KesarSchedules.json</c>. Computed afresh each time it is asked: never saved, never ticked off-screen (no household
/// simulation). The choice inside an hour block is a fixed hash of the resident, its seed, the day and the block, so every client
/// and every reload agrees (MULTIPLAYER: no shared random state needed).
/// </summary>
public static class KesarSchedules
{
    [Serializable] public class Activity { public string id = "", where = "", posture = "", note = ""; public string[] kinds = new string[0]; public bool enabled = true, counts_as_sleep, needs_look_at; }
    [Serializable] public class Choice { public string activity = ""; public float weight = 1f; }
    [Serializable] public class Block { public float from, to; public Choice[] choices = new Choice[0]; }
    [Serializable] public class Template { public string id = "", label = ""; public Block[] blocks = new Block[0]; }
    [Serializable] public class Resident { public string id = "", name = "", household = "", home = "", work = "", template = ""; public int seed; }
    [Serializable] public class Keeper { public string resident = "", shop = ""; public string[] anchors = new string[0]; }
    [Serializable] public class Recipient { public string job = "", resident = "", dwelling = "", anchor = ""; }
    [Serializable] public class Doc { public int version; public Activity[] activities = new Activity[0]; public Template[] templates = new Template[0]; public Resident[] residents = new Resident[0]; public Keeper[] keepers = new Keeper[0]; public Recipient[] recipients = new Recipient[0]; }

    static Doc _doc;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => _doc = null;
    public static Doc D { get { if (_doc == null) { var t = Resources.Load<TextAsset>("KesarSchedules"); _doc = t ? JsonUtility.FromJson<Doc>(t.text) : new Doc(); } return _doc; } }
    public static void Use(string json) => _doc = json != null ? JsonUtility.FromJson<Doc>(json) : null;

    public static Activity ActivityOf(string id) { foreach (var a in D.activities) if (a.id == id) return a; return null; }
    public static Template TemplateOf(string id) { foreach (var t in D.templates) if (t.id == id) return t; return null; }
    public static Resident ResidentOf(string id) { foreach (var r in D.residents) if (r.id == id) return r; return null; }

    /// <summary>The resident's activity on day <paramref name="day"/> at <paramref name="hour"/> (0-24); null when the template has no
    /// block there or every choice is switched off. Disabled activities (no clip yet) are never chosen.</summary>
    public static Activity At(Resident r, int day, double hour)
    {
        var t = r != null ? TemplateOf(r.template) : null; if (t == null) return null;
        double h = ((hour % 24) + 24) % 24;
        foreach (var b in t.blocks)
        {
            if (h < b.from || h >= b.to) continue;
            float sum = 0f; foreach (var c in b.choices) { var a = ActivityOf(c.activity); if (a != null && a.enabled) sum += Mathf.Max(0f, c.weight); }
            if (sum <= 0f) return null;
            double pick = Hash($"{r.id}|{r.seed}|{day}|{b.from}") * sum;
            foreach (var c in b.choices) { var a = ActivityOf(c.activity); if (a == null || !a.enabled) continue; pick -= Mathf.Max(0f, c.weight); if (pick <= 0) return a; }
            return null;
        }
        return null;
    }

    /// <summary>The resident's activity now, by the world clock (null without a clock).</summary>
    public static Activity Now(Resident r) { var k = KesarClock.Instance; return k ? At(r, k.DayNumber, k.HourOfDay) : null; }

    /// <summary>0 to 1 from the text only.</summary>
    public static double Hash(string key) { uint h = 2166136261; foreach (char ch in key) h = (h ^ ch) * 16777619; h ^= h >> 15; h *= 2246822519; h ^= h >> 13; h *= 3266489917; h ^= h >> 16; return h / 4294967296.0; }
}
