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
    [Tooltip("Metres the body stands above its walking point so the planted shoe's sole meets the ground (measured by the builder over the walk; the clips put the feet a little below the root).")] public float soleLift;

    /// <summary>Foot IK on (set by the walkers for people near the player): each foot goes onto the surface under it, a kerb, a slope or a
    /// zebra's paint, keeping the clip's lift for the swinging foot. Off far away, where nobody sees the feet.</summary>
    [NonSerialized] public bool footIK;
    /// <summary>The lower of the two surfaces under the feet (last IK pass), and the planted (lower) sole's height over its surface after
    /// IK: the feet's grounding as drawn, for the walkers (body height) and the checks.</summary>
    [NonSerialized] public float groundLow = float.NaN, soleError = float.NaN;
    /// <summary>Where the walker stands (its walking point), given by the walkers each frame: the clip's sole heights are measured from it.</summary>
    [NonSerialized] public float walkY;
    /// <summary>Running (fleeing): the feet keep the clip's flight, the body is not pulled down to a foot. Set by the walkers.</summary>
    [NonSerialized] public bool running;
    /// <summary>Colliders the feet ignore (the walkers' own capsules and wound links, the player): set by the walkers.</summary>
    [NonSerialized] public static HashSet<Collider> Ignore;
    static readonly RaycastHit[] _footHits = new RaycastHit[8];

    public static readonly int SpeedId = Animator.StringToHash("Speed"), FearId = Animator.StringToHash("Fear"), WayId = Animator.StringToHash("Way");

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
        if (animator) animator.cullingMode = level < 0 ? AnimatorCullingMode.CullCompletely : footIK ? AnimatorCullingMode.AlwaysAnimate : AnimatorCullingMode.CullUpdateTransforms;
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
    public void Clear() { footIK = false; Seed = 0; Shirt = Trousers = 0; Show(-1); Blink(0f); if (animator) { animator.SetFloat(SpeedId, 0f); animator.SetFloat(FearId, 0f); } _swayDeg = _look = 0f; _looking = false; }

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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Ignore = null; IkTicks = 0; }

    /// <summary>For the benchmark (FPSKitKesarPeopleCost): Stopwatch ticks spent in every citizen's foot IK and sole check (OnAnimatorIK and
    /// LateUpdate) since it was last set to 0. Script time only; the engine's own animation is measured by its profiler markers.</summary>
    public static long IkTicks;

    void OnAnimatorIK(int layer) { long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); FeetIK(); IkTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; }

    void FeetIK()
    {
        if (!animator) return;
        if (!footIK) { _pelvisSet = false; animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f); animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f); animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f); animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f); groundLow = soleError = float.NaN; return; }
        // The clips are another skeleton's, and their foot goals rise and fall 7 cm over a step even with Foot IK (FP1.4 step 3), so a
        // fixed height can never plant them. Each frame the body moves by the planted foot's gap to its own surface (the foot nearer its
        // ground; smoothed, at most 12 cm), and each foot then goes where the clip holds it, never under its own surface: the planted sole
        // meets a pavement, a kerb, a slope or a zebra's paint, the swinging one clears them. Running keeps the clip's own flight.
        var gl = animator.GetIKPosition(AvatarIKGoal.LeftFoot); var gr = animator.GetIKPosition(AvatarIKGoal.RightFoot);
        float bl = animator.leftFeetBottomHeight, br = animator.rightFeetBottomHeight;
        bool hl = Surface(gl, out var sl), hr = Surface(gr, out var sr);
        if (!hl && !hr) { groundLow = float.NaN; animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f); animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f); return; }
        float gapL = hl ? (gl.y - bl) - sl.point.y : float.MaxValue, gapR = hr ? (gr.y - br) - sr.point.y : float.MaxValue;
        float target = running ? 0f : -Mathf.Clamp(Mathf.Min(gapL, gapR), -0.12f, 0.12f);
        float dt = Mathf.Max(Time.deltaTime, 1e-4f); _pelvis = _pelvisSet ? Mathf.MoveTowards(_pelvis, target, 0.9f * dt) : target; _pelvisSet = true;
        animator.bodyPosition += Vector3.up * _pelvis;
        // a push: the body leans with it and comes back (the feet stay where they stand); a look at who did it
        if (_swayDeg > 0f) { float k = (Time.time - _swayAt) / 0.7f; if (k >= 1f) _swayDeg = 0f; else animator.bodyRotation = Quaternion.AngleAxis(_swayDeg * Mathf.Sin(Mathf.PI * Mathf.Sqrt(k)), Vector3.Cross(Vector3.up, _swayDir)) * animator.bodyRotation; }
        _look = Mathf.MoveTowards(_look, _looking ? 1f : 0f, 4f * dt); animator.SetLookAtWeight(_look, 0.15f, 0.8f, 0f, 0.6f); if (_look > 0f) animator.SetLookAtPosition(_lookAt);
        void Foot(AvatarIKGoal goal, Vector3 g, float bottom, bool has, RaycastHit hit)
        {
            if (!has) { animator.SetIKPositionWeight(goal, 0f); animator.SetIKRotationWeight(goal, 0f); return; }
            float y = Mathf.Max(g.y + _pelvis, hit.point.y + bottom); float lift = y - bottom - hit.point.y;
            animator.SetIKPosition(goal, new Vector3(g.x, y, g.z)); animator.SetIKPositionWeight(goal, 1f);
            animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hit.normal) * animator.GetIKRotation(goal)); animator.SetIKRotationWeight(goal, lift < 0.03f ? 0.7f : 0f);
        }
        Foot(AvatarIKGoal.LeftFoot, gl, bl, hl, sl); Foot(AvatarIKGoal.RightFoot, gr, br, hr, sr);
        groundLow = Mathf.Min(hl ? sl.point.y : float.MaxValue, hr ? sr.point.y : float.MaxValue);
    }
    float _pelvis; bool _pelvisSet;
    float _swayDeg, _swayAt, _look; Vector3 _swayDir, _lookAt; bool _looking;
    /// <summary>A push from a contact: the body leans this way by this much and comes back within 0.7 s (FP1.4b).</summary>
    public void Sway(Vector3 direction, float degrees) { _swayDir = direction; _swayDeg = degrees; _swayAt = Time.time; }
    /// <summary>The head turns to a point while on (someone who came close or bumped into them).</summary>
    public void LookAt(Vector3 at, bool on) { _lookAt = at; _looking = on; }

    /// <summary>After the animation and its IK: the lower sole (foot bone minus its bottom height) over the surface under it.</summary>
    void LateUpdate()
    {
        if (!footIK || !animator) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Soles(); IkTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
    }

    void Soles()
    {
        float best = float.MaxValue, err = float.NaN;
        foreach (var (bone, bottom) in new[] { (HumanBodyBones.LeftFoot, animator.leftFeetBottomHeight), (HumanBodyBones.RightFoot, animator.rightFeetBottomHeight) })
        {
            var b = animator.GetBoneTransform(bone); if (!b) continue; float sole = b.position.y - bottom;
            if (!Surface(b.position, out var hit)) continue; float e = sole - hit.point.y; if (e < best) { best = e; err = e; }
        }
        soleError = err;
    }

    bool Surface(Vector3 above, out RaycastHit best)
    {
        best = default; int n = Physics.RaycastNonAlloc(above + Vector3.up * 0.6f, Vector3.down, _footHits, 1.4f, ~0, QueryTriggerInteraction.Ignore); float top = float.MinValue; bool found = false;
        for (int i = 0; i < n; i++) { var c = _footHits[i].collider; if (Ignore != null ? Ignore.Contains(c) : c.GetComponentInParent<KesarCitizen>()) continue; if (_footHits[i].point.y > top) { top = _footHits[i].point.y; best = _footHits[i]; found = true; } }
        return found;
    }

    void Blink(float w)
    {
        if (_blinkKey >= 0 && faces.Length > 0 && faces[0]) faces[0].SetBlendShapeWeight(_blinkKey, w);
        if (_blinkBrow >= 0 && faces.Length > 1 && faces[1]) faces[1].SetBlendShapeWeight(_blinkBrow, w);
    }
}
