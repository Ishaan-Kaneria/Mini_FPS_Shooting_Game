using System;
using System.IO;
using UnityEngine;

/// <summary>
/// The main Kesar scene's keeper: where you start, the named places, the edge of the area, the sun and sky, the PC settings,
/// the save folder of its own, and putting you back on firm ground if anything ever drops you. It never reads or writes
/// the game's existing save, coins or settings.
/// </summary>
[DefaultExecutionOrder(-800)]
public sealed class KesarWorld : MonoBehaviour
{
    [Serializable] public struct Place { public string name; [Tooltip("True world coordinates, feet.")] public Vector3 at; public float yaw; }

    [Tooltip("The first place is the start: the family home.")] public Place[] places = new Place[0];
    [Tooltip("The area's south-west and north-east corners, true x and z.")] public Vector2 areaMin, areaMax;
    [Header("Light (no baked light)")]
    public Light sun;
    public Color sky = new Color(0.76f, 0.75f, 0.73f), horizon = new Color(0.75f, 0.68f, 0.57f), ground = new Color(0.49f, 0.42f, 0.34f);
    [Tooltip("Under a roof the soft light is raised by this much, so rooms can be seen in.")] [Range(1f, 3f)] public float indoorLift = 1.25f;
    [Tooltip("Seconds for the eye to follow from outdoors to indoors.")] public float indoorSeconds = 0.8f;

    [Tooltip("The name of the folder this scene keeps its own files in.")] public string saveName = "Kesar";

    public static KesarWorld Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; _folder = null; }

    static string _folder;
    /// <summary>Where this scene keeps anything it writes: a folder of its own, apart from every other save.</summary>
    public static string SaveFolder
    {
        get
        {
            if (_folder != null) return _folder;
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kesarSave");
            _folder = i >= 0 && i + 1 < a.Length ? a[i + 1] : Path.Combine(Application.persistentDataPath, Instance ? Instance.saveName : "Kesar");
            Directory.CreateDirectory(_folder); return _folder;
        }
    }

    PlayerMotor _player; CharacterController _cc;
    Vector3 _safe; bool _hasSafe; float _safeYaw, _nextCheck, _indoor, _indoorGoal, _shown = -1f;
    /// <summary>Times the player had to be put back on firm ground (should stay 0).</summary>
    public int Rescues { get; private set; }
    /// <summary>0 outdoors to 1 under a roof.</summary>
    public float Indoor => _indoor;

    void Awake()
    {
        Instance = this;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        Light(0f);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        _player = FindAnyObjectByType<PlayerMotor>(); if (_player) _cc = _player.GetComponent<CharacterController>();
        if (_player) gameObject.AddComponent<KesarClock>();   // the world clock (M0; TIME-001, TIME-004): before the save, which resumes it
        if (_player) gameObject.AddComponent<KesarAudio>();   // the sound (M0): beds, footsteps, doors, cues; clips from Resources/KesarAudio
        if (_player && KesarSave.Wanted) gameObject.AddComponent<KesarSave>();   // continues where the player left off (FP1.5)
        if (_player && KesarJobs.Load(out _) != null) _player.gameObject.AddComponent<KesarJobs>();   // the delivery jobs, only when a design is shipped (LIFE-008)
        if (Application.isEditor || Application.isMobilePlatform) return;
        // his laptop (integrated graphics): a 30 fps cap and a window; nothing is written to the settings
        var k = WorldSettings.Kesar;
        // the first start of the player is on Medium (his choice for an integrated GPU, 2026-12-15); later his own choice stays. Never in the editor: the settings there are the project's
        if (!Application.isEditor && PlayerPrefs.GetInt("Kesar.FirstStart", 0) == 0) { PlayerPrefs.SetInt("Kesar.FirstStart", 1); GameSettings.QualityTier = (int)GameSettings.Quality.Medium; PlayerPrefs.Save(); }
        Debug.developerConsoleEnabled = false;   // a development build only for its counters: no console over the picture
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = k.pc_fps;
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-screen-width") < 0 && Array.IndexOf(args, "-batchmode") < 0) Screen.SetResolution(k.pc_width, k.pc_height, FullScreenMode.Windowed);
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) { urp.shadowDistance = Mathf.Max(urp.shadowDistance, 60f); }
    }

    /// <summary>Stands the player at a named place; the ground under it loads first.</summary>
    public void GoTo(int place)
    {
        if (!_player || place < 0 || place >= places.Length) return;
        var p = places[place]; _player.Teleport(WorldStreamer.ToLocal(p.at) + Vector3.up * 0.05f, p.yaw); _player.AutoForward = false; _hasSafe = false;
        if (WorldStreamer.Instance) WorldStreamer.Instance.HoldHere();
    }

    /// <summary>Stands the player at exactly this true place (their feet) and forgets where they stood before.</summary>
    public void Stand(Vector3 at, float yaw)
    {
        _player.Teleport(WorldStreamer.ToLocal(at), yaw); _hasSafe = false; if (WorldStreamer.Instance) WorldStreamer.Instance.HoldHere();
    }

    void Update()
    {
        _indoor = Mathf.MoveTowards(_indoor, _indoorGoal, Time.deltaTime / Mathf.Max(0.05f, indoorSeconds));
        if (Mathf.Abs(_indoor - _shown) > 0.01f) Light(_indoor);
        if (!_player || Time.time < _nextCheck) return;
        _nextCheck = Time.time + 0.2f;
        var s = WorldStreamer.Instance;
        // tiles must be there before the haze stops hiding them: nothing may pop in
        if (s) { var h = AtmosphericVisibility.Active; float r = h && h.hazeOn ? h.EffectiveRadius : 2000f; s.loadRadius = r + 24f; s.unloadRadius = r + 56f; }
        if (s && s.Holding || KesarSave.Placing) return;
        if (DrivableCar.Driving != null) return;   // in a car: the streamer holds the car at unloaded ground (M1); a seated player is never teleported
        var at = _player.transform.position; var t = WorldStreamer.ToTrue(at);
        _indoorGoal = Physics.Raycast(at + Vector3.up * 1.9f, Vector3.up, 9f, ~0, QueryTriggerInteraction.Ignore) ? 1f : 0f;
        bool inside = t.x > areaMin.x + 0.5f && t.x < areaMax.x - 0.5f && t.z > areaMin.y + 0.5f && t.z < areaMax.y - 0.5f;
        if (inside && _player.IsGrounded) { _safe = t; _safeYaw = _player.transform.eulerAngles.y; _hasSafe = true; }
        else if (_hasSafe && (!inside || t.y < _safe.y - 15f))
        {
            Rescues++; Debug.LogWarning($"[Kesar] put back on firm ground from {t.ToString("F1")}");
            _player.Teleport(WorldStreamer.ToLocal(_safe) + Vector3.up * 0.1f, _safeYaw); if (s) s.HoldHere();
        }
    }

    void Light(float indoor)
    {
        _shown = indoor; float k = Mathf.Lerp(1f, indoorLift, indoor);
        RenderSettings.ambientSkyColor = sky * k; RenderSettings.ambientEquatorColor = horizon * k; RenderSettings.ambientGroundColor = ground * Mathf.Lerp(1f, indoorLift * 1.25f, indoor);
    }
}
