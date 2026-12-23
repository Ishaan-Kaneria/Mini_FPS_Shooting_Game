using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Kesar's sound (M0, his decision 6): four ambience beds crossfaded by where the player is (bazaar, street, indoors, the river),
/// footsteps by surface, doors, the job and payment cues, the interface clicks and an optional music loop. The clips are the 37 demo
/// sounds (`Docs/demo/audio`, CC0) in `Resources/KesarAudio/`; that folder is local only (LFS is full), so a missing clip is listed
/// in <see cref="Missing"/> and in the player log, and `VerifyKesarAudio` refuses a build without them.
/// Levels are the player's: master, effects, ambience, music, kept in the Kesar save folder (`kesar_sound.json`).
/// A bed is one looping source each, never two copies of one loop; only their volumes move.
/// </summary>
[DefaultExecutionOrder(30)]
public sealed class KesarAudio : MonoBehaviour
{
    public const string Folder = "KesarAudio";
    public static readonly string[] Beds = { "amb_bazaar", "amb_street", "amb_indoor", "amb_ghat" };
    /// <summary>Every clip the build must carry (the demo set, 37 files).</summary>
    public static readonly string[] Required =
    {
        "amb_bazaar", "amb_street", "amb_indoor", "amb_ghat", "music_demo",
        "door_open", "door_open_02", "door_open_03", "door_close", "door_close_02", "door_close_03", "door_knock",
        "job_new", "job_complete", "parcel_pickup", "parcel_deliver", "pay_coins", "chai_buy",
        "menu_move", "menu_select", "menu_back",
        "step_dirt_01", "step_dirt_02", "step_dirt_03", "step_dirt_04", "step_dirt_05", "step_dirt_06",
        "step_stone_01", "step_stone_02", "step_stone_03", "step_stone_04", "step_stone_05", "step_stone_06",
        "step_wood_01", "step_wood_02", "step_wood_03", "step_wood_04",
    };

    [Serializable] public class Levels { public float master = 1f, effects = 0.9f, ambience = 0.75f, music = 0.35f; public bool musicOn = true; }

    [Header("Where the beds come in (metres)")]
    [Tooltip("Within this of a bazaar street the bazaar bed is full; it fades out to bazaarFadeM.")] public float bazaarFullM = 12f;
    public float bazaarFadeM = 45f;
    [Tooltip("Within this of the river's edge the ghat bed is full; it fades out to riverFadeM.")] public float riverFullM = 25f;
    public float riverFadeM = 90f;
    [Tooltip("Seconds for a bed to follow a change of place.")] public float bedSeconds = 1.6f;
    [Tooltip("Bed loudness at full weight, before the player's ambience level (the beds are already levelled in the files).")] public float bedGain = 0.8f;
    [Tooltip("Footstep loudness before the player's effects level.")] public float stepGain = 0.55f;

    public static KesarAudio Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    public Levels L { get; private set; } = new Levels();
    /// <summary>Required clips this build does not have (empty when the build is whole).</summary>
    public List<string> Missing { get; } = new List<string>();
    /// <summary>The weight of each bed now (0..1), in <see cref="Beds"/> order (tests and the diagnostic line).</summary>
    public float[] Weight { get; } = new float[4];
    public int Played { get; private set; }
    public string LastCue { get; private set; } = "";
    public string Surface { get; private set; } = "";

    readonly Dictionary<string, AudioClip> _clip = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
    AudioSource[] _bed; AudioSource _music, _ui; readonly List<AudioSource> _pool = new List<AudioSource>();
    Vector3[] _river = Array.Empty<Vector3>(); Transform _riverAt;
    PlayerMotor _motor; KesarWorld _world; float _nextPlace; float[] _goal = new float[4];
    static string File_ => Path.Combine(KesarWorld.SaveFolder, "kesar_sound.json");

    void Awake()
    {
        Instance = this;
        foreach (var c in Resources.LoadAll<AudioClip>(Folder)) _clip[c.name] = c;
        foreach (var n in Required) if (!_clip.ContainsKey(n)) Missing.Add(n);
        try { if (File.Exists(File_)) L = JsonUtility.FromJson<Levels>(File.ReadAllText(File_)) ?? new Levels(); } catch (Exception) { L = new Levels(); }
        _bed = Beds.Select(n => Source("bed " + n, Clip(n), true)).ToArray();
        _music = Source("music", Clip("music_demo"), true); _ui = Source("interface", null, false); _ui.ignoreListenerPause = true;
        UISfx.Override = Ui;
        Apply();
    }

    void OnDestroy() { if (Instance == this) Instance = null; if (UISfx.Override == Ui) UISfx.Override = null; }

    void Start()
    {
        _world = KesarWorld.Instance; _motor = FindAnyObjectByType<KesarPlayer>()?.GetComponent<PlayerMotor>();
        var r = GameObject.Find("river edge (deep water)"); var mc = r ? r.GetComponent<MeshCollider>() : null;
        if (mc && mc.sharedMesh && mc.sharedMesh.isReadable) { _riverAt = r.transform; var v = mc.sharedMesh.vertices; int step = Mathf.Max(1, v.Length / 400); _river = Enumerable.Range(0, v.Length / step).Select(i => v[i * step]).ToArray(); }
        // a random place in each loop, so two sessions never start the same bar
        foreach (var s in _bed.Append(_music)) if (s.clip) { s.timeSamples = UnityEngine.Random.Range(0, s.clip.samples); s.Play(); }
        var cfg = AudioSettings.GetConfiguration();
        Debug.Log($"[KesarAudio] output {AudioSettings.outputSampleRate} Hz, {cfg.speakerMode}, buffer {cfg.dspBufferSize}, driver {AudioSettings.driverCapabilities}; " +
                  $"clips {Required.Length - Missing.Count}/{Required.Length}{(Missing.Count > 0 ? " MISSING " + string.Join(",", Missing) : "")}; listener volume {AudioListener.volume:0.00}; " +
                  $"river points {_river.Length}; levels master {L.master:0.00} effects {L.effects:0.00} ambience {L.ambience:0.00} music {(L.musicOn ? L.music : 0f):0.00}");
    }

    void Update()
    {
        if (Time.unscaledTime >= _nextPlace) { _nextPlace = Time.unscaledTime + 0.25f; Place(); }
        float a = Time.unscaledDeltaTime / Mathf.Max(0.05f, bedSeconds);
        for (int i = 0; i < 4; i++) { Weight[i] = Mathf.MoveTowards(Weight[i], _goal[i], a); _bed[i].volume = Weight[i] * bedGain * L.ambience; }
        _music.volume = L.musicOn ? L.music * 0.6f : 0f;
    }

    /// <summary>Where the player is decides the beds: indoors takes over; outside, the bazaar and the river by nearness, the street as the rest.</summary>
    void Place()
    {
        if (!_motor) return; var at = _motor.transform.position;
        float indoor = _world ? _world.Indoor : 0f;
        float baz = Near(BazaarDistance(at), bazaarFullM, bazaarFadeM), riv = Near(RiverDistance(at), riverFullM, riverFadeM);
        float outside = 1f - indoor; float street = Mathf.Clamp01(1f - Mathf.Max(baz, riv));
        _goal[0] = outside * baz; _goal[1] = outside * Mathf.Max(street, 0.25f * (1f - baz)); _goal[2] = indoor; _goal[3] = outside * riv;
        // footsteps by what is underfoot: floors inside are wood, the streets stone, bare land dirt
        string s = indoor > 0.5f ? "wood" : UnderIsStreet(at) ? "stone" : "dirt";
        if (s != Surface) { Surface = s; _motor.footstepClips = Required.Where(n => n.StartsWith("step_" + s + "_")).Select(Clip).Where(c => c).ToArray(); }
        _motor.footstepVolume = stepGain * L.effects;
    }

    static float Near(float d, float full, float fade) => d <= full ? 1f : d >= fade ? 0f : 1f - (d - full) / (fade - full);

    float BazaarDistance(Vector3 local)
    {
        var g = KesarPeople.Instance ? KesarPeople.Instance.Graph : null; if (g == null) return float.MaxValue;
        var t = WorldStreamer.ToTrue(local); float best = float.MaxValue;
        for (int l = 0; l < g.links.Length; l++)
        {
            if (!g.links[l].bazaar) continue; var a = g.nodes[g.links[l].a]; var b = g.nodes[g.links[l].b];
            var p = new Vector2((float)(t.x - a.x), (float)(t.z - a.z)); var ab = new Vector2((float)(b.x - a.x), (float)(b.z - a.z));
            float k = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude) : 0f; best = Mathf.Min(best, (p - ab * k).magnitude);
        }
        return best;
    }

    float RiverDistance(Vector3 local)
    {
        if (_river.Length == 0 || !_riverAt) return float.MaxValue; float best = float.MaxValue;
        foreach (var v in _river) { var w = _riverAt.TransformPoint(v); float d = new Vector2(w.x - local.x, w.z - local.z).sqrMagnitude; if (d < best) best = d; }
        return Mathf.Sqrt(best);
    }

    static readonly RaycastHit[] _down = new RaycastHit[4];
    bool UnderIsStreet(Vector3 at)
    {
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 0.5f, Vector3.down, _down, 2f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) { var c = _down[i].collider; if (c.transform.IsChildOf(_motor.transform)) continue; var p = c.transform; while (p) { if (p.name == "streets") return true; if (p.name == "land") return false; p = p.parent; } return true; }
        return true;
    }

    // ---------------------------------------------------------------- cues

    AudioClip Clip(string n) => n != null && _clip.TryGetValue(n, out var c) ? c : null;

    /// <summary>A cue heard as the player's own (jobs, money, the interface).</summary>
    public void Cue(string name, float gain = 1f) { var c = Clip(name); LastCue = name; if (!c) return; _ui.PlayOneShot(c, gain * L.effects); Played++; }

    /// <summary>A sound at a place in the world (a door), on a pooled 3D source.</summary>
    public void At(string name, Vector3 where, float gain = 1f)
    {
        var c = Clip(name); LastCue = name; if (!c) return;
        var s = _pool.FirstOrDefault(p => !p.isPlaying) ?? (_pool.Count < 8 ? Pooled() : _pool[0]);
        s.transform.position = where; s.clip = c; s.volume = gain * L.effects; s.pitch = UnityEngine.Random.Range(0.96f, 1.04f); s.Play(); Played++;
    }

    public void Door(InspectionDoor d, bool opening)
    {
        string n = (opening ? "door_open" : "door_close") + new[] { "", "_02", "_03" }[UnityEngine.Random.Range(0, 3)];
        At(n, d ? d.transform.position : transform.position, d && (d.kind == InspectionDoor.Kind.Roll || d.kind == InspectionDoor.Kind.Slide) ? 0.8f : 1f);
    }

    AudioClip Ui(UISfx.Sound s) => s switch { UISfx.Sound.Hover => Clip("menu_move"), UISfx.Sound.Back => Clip("menu_back"), UISfx.Sound.Click or UISfx.Sound.Toggle or UISfx.Sound.Open => Clip("menu_select"), _ => null };

    AudioSource Source(string n, AudioClip c, bool loop)
    {
        var go = new GameObject("sound " + n); go.transform.SetParent(transform, false); var s = go.AddComponent<AudioSource>();
        s.clip = c; s.loop = loop; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; return s;
    }

    AudioSource Pooled()
    {
        var s = Source("at " + _pool.Count, null, false); s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1.5f; s.maxDistance = 30f; s.dopplerLevel = 0f;
        _pool.Add(s); return s;
    }

    // ---------------------------------------------------------------- the player's levels

    public void Set(Levels l) { L = l; Apply(); }
    void Apply() { AudioListener.volume = Mathf.Clamp01(L.master); }
    public void Keep() { try { File.WriteAllText(File_, JsonUtility.ToJson(L)); } catch (IOException e) { Debug.LogWarning("[KesarAudio] levels not kept: " + e.Message); } }
}
