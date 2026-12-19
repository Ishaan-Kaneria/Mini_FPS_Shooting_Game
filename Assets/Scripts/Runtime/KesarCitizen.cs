using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One of Kesar's four citizens' bodies (NPC-001: Male A, Male B, Female A, Female B; FP1.4). Made by FPSKitKesarPeople from the approved
/// MakeHuman models: four detail levels (full: eight pieces with a moving face; then three merged pieces), a Humanoid animator, and the
/// clothes' colours a walker gets from its seed (NPC-002). Nobody can be hurt in FP1.4 (Ishaan 2026-12-18): a shot meets the body capsule
/// and leaves only an impact; the sixteen wound regions are made and kept switched off (<see cref="woundLinks"/>).
/// Who walks where, how many and at which detail is <c>KesarPeople</c>'s (the host's) business; this only shows what it is told.
/// </summary>
public sealed class KesarCitizen : MonoBehaviour
{
    [Serializable] public class Level { public SkinnedMeshRenderer[] renderers = new SkinnedMeshRenderer[0]; [Tooltip("Triangles drawn at this level (one pass).")] public int triangles; [Tooltip("Draws at this level (one pass).")] public int draws; }

    [Tooltip("MaleA, MaleB, FemaleA or FemaleB: the approved body this is.")] public string body;
    public bool male;
    [Tooltip("Full detail, merged, simple, cheapest.")] public Level[] levels = new Level[4];
    [Tooltip("Full detail's head and brows: the face's blend shapes (Blink, Talk, Fear...).")] public SkinnedMeshRenderer[] faces = new SkinnedMeshRenderer[0];
    public Animator animator;
    [Tooltip("What a shot meets: an impact, never a wound (FP1.4).")] public CapsuleCollider capsule;
    [Tooltip("The sixteen wound regions from the model's own data, made and switched off until people can be hurt.")] public Collider[] woundLinks = new Collider[0];
    [Tooltip("The body part of each wound link (Head, Neck, Torso...), in the same order.")] public string[] woundParts = new string[0];
    [Tooltip("Sole to scalp, metres.")] public float height = 1.7f;
    [Tooltip("Metres a second the walk clip carries the body over the ground (measured by the builder from the planted foot).")] public float walkClipSpeed = 1.4f;
    [Tooltip("The same for the run clip (fleeing plays it faster).")] public float runClipSpeed = 4.8f;

    public static readonly int SpeedId = Animator.StringToHash("Speed"), FearId = Animator.StringToHash("Fear");

    /// <summary>The level now shown, -1 for none.</summary>
    public int Shown { get; private set; } = -1;
    /// <summary>This walker's seed (its clothes and everything else drawn by chance come from it).</summary>
    public uint Seed { get; private set; }
    public int Shirt { get; private set; }
    public int Trousers { get; private set; }

    int _blinkKey = -1, _blinkBrow = -1; float _nextBlink, _blinkAt = -1f;

    /// <summary>Shows one level (-1 hides the body). A face moves only in full detail.</summary>
    public void Show(int level)
    {
        if (level == Shown) return;
        for (int l = 0; l < levels.Length; l++) foreach (var r in levels[l].renderers) if (r) r.enabled = l == level;
        Shown = level;
        if (animator) animator.cullingMode = level < 0 ? AnimatorCullingMode.CullCompletely : AnimatorCullingMode.CullUpdateTransforms;
        if (level != 0) Blink(0f);
    }

    /// <summary>
    /// The clothes' colours from a seed (NPC-002: two walkers of one body differ by colour). The palettes are WorldSettings people.shirts and
    /// trousers, given to the shader once by <see cref="SetPalettes"/>; the first colours come up more often. Seed 0 keeps the map's own colours.
    /// </summary>
    public void Dress(uint seed, int shirts, int trousers)
    {
        Seed = seed; uint h = Hash(seed);
        Shirt = Pick(h, shirts); Trousers = Pick(Hash(h ^ 0x9E3779B9u), trousers);
        uint u = seed == 0 ? 0u : 1u | (uint)Shirt << 1 | (uint)Trousers << 6;
        foreach (var lv in levels) foreach (var r in lv.renderers) if (r) r.SetShaderUserValue(u);
        _nextBlink = Time.time + 1f + (h >> 8 & 255) / 64f;
    }

    /// <summary>Everything a walker carried is cleared (a recycled walker is a new person; PROTOTYPE-002).</summary>
    public void Clear() { Seed = 0; Shirt = Trousers = 0; Show(-1); Blink(0f); if (animator) { animator.SetFloat(SpeedId, 0f); animator.SetFloat(FearId, 0f); } }

    /// <summary>A shot met this body: an impact only (nobody can be harmed in FP1.4); its walker runs from where it came.</summary>
    public void Shot(Vector3 from) { if (KesarPeople.Instance) KesarPeople.Instance.Struck(this, from); }

    static int Pick(uint h, int n) { if (n <= 1) return 0; float r = (h & 0xFFFFFF) / 16777216f; return Mathf.Min(n - 1, (int)(n * r * r)); }
    static uint Hash(uint x) { x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15; x *= 0x846CA68Bu; x ^= x >> 16; return x; }

    /// <summary>
    /// Which level a walker this far from the camera shows on a quality tier (0 Low, 1 Medium, 2 High), from WorldSettings people: full detail
    /// only within full_within_m and while a full-detail place is free (at most people.full at once, Ishaan 2026-12-18), the detailed merged
    /// piece within merged_within_m, the middle one within simple_within_m, the cheapest beyond; -1 (removed) gone_before_haze_m inside the
    /// haze edge.
    /// </summary>
    public static int LevelAt(float metres, int tier, bool fullFree)
    {
        var p = WorldSettings.People; float haze = tier == 0 ? WorldSettings.Data.visibility.low_m : tier == 1 ? WorldSettings.Data.visibility.medium_m : WorldSettings.Data.visibility.high_m;
        if (metres > haze - p.gone_before_haze_m) return -1;
        if (fullFree && p.full[tier] > 0 && metres <= p.full_within_m[tier]) return 0;
        return metres <= p.merged_within_m[tier] ? 1 : metres <= p.simple_within_m[tier] ? 2 : 3;
    }

    /// <summary>The clothes' colours for every walker (sRGB hex from WorldSettings), as the shader reads them.</summary>
    public static void SetPalettes(string[] shirts, string[] trousers)
    {
        Shader.SetGlobalVectorArray("_KesarShirts", Linear(shirts)); Shader.SetGlobalVectorArray("_KesarTrousers", Linear(trousers));
    }
    static List<Vector4> Linear(string[] hex)
    {
        var o = new List<Vector4>(32);
        for (int i = 0; i < 32; i++) { ColorUtility.TryParseHtmlString(hex[Mathf.Min(i, hex.Length - 1)], out var c); var l = c.linear; o.Add(new Vector4(l.r, l.g, l.b, 1)); }
        return o;
    }

    void Awake()
    {
        foreach (var w in woundLinks) if (w) w.enabled = false;
        if (faces.Length > 0 && faces[0] && faces[0].sharedMesh) _blinkKey = faces[0].sharedMesh.GetBlendShapeIndex("Blink");
        if (faces.Length > 1 && faces[1] && faces[1].sharedMesh) _blinkBrow = faces[1].sharedMesh.GetBlendShapeIndex("Blink");
    }

    void Update()
    {
        if (Shown != 0 || _blinkKey < 0) return;
        float t = Time.time;
        if (_blinkAt < 0f && t >= _nextBlink) { _blinkAt = t; _nextBlink = t + 2f + (Hash((uint)(t * 1000f) ^ Seed) & 1023) / 256f; }
        if (_blinkAt >= 0f) { float k = (t - _blinkAt) / 0.16f; Blink(k >= 1f ? 0f : 100f * Mathf.Sin(k * Mathf.PI)); if (k >= 1f) _blinkAt = -1f; }
    }

    void Blink(float w)
    {
        if (_blinkKey >= 0 && faces.Length > 0 && faces[0]) faces[0].SetBlendShapeWeight(_blinkKey, w);
        if (_blinkBrow >= 0 && faces.Length > 1 && faces[1]) faces[1].SetBlendShapeWeight(_blinkBrow, w);
    }
}
