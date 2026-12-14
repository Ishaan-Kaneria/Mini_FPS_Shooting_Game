using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The G2 graphical benchmark (prepared, not yet run on the laptop: Ishaan approves each laptop run).
/// Does nothing unless the player was started with <c>-fpskitBench</c>. Then it flies the main camera along a fixed,
/// repeatable route over the 3 x 3 Kesar tiles (1.7 m above the ground, 6 m/s, terrain from a raycast), counts the
/// frames that were actually rendered (URP's end-of-context callback, not Update), and writes a JSON report.
/// <list type="bullet">
/// <item>Capped at 30 fps by default (his rule 2026-12-14; <c>-fpskitBenchCap 60</c> for 60, never higher; vSync off). The G1 walk ran an uncapped CPU loop at 2,458 fps and
/// overheated the laptop: uncapped needs <c>-fpskitBenchUncapped</c> AND the environment variable
/// <c>FPSKIT_BENCH_UNCAPPED_APPROVED=yes</c>, which is set only after Ishaan approves that run.</item>
/// <item>A run with no rendered frames (batch mode, -nographics) is reported INVALID and exits 3, so a CPU-only loop can
/// never again be mistaken for a graphics result. <c>-fpskitBenchSmoke</c> accepts that, for a headless boot test.</item>
/// <item>This is a camera-only workload (no player, enemies or physics). Streaming is reported only when a
/// <see cref="WorldStreamer"/> is active in the scene; the G2 scenes have none, so it says "not active".</item>
/// <item>Draw calls, batches, SetPass calls, triangles and vertices per rendered frame come from the Render profiler
/// counters (<see cref="Unity.Profiling.ProfilerRecorder"/>); a counter this player does not provide is reported as
/// unavailable, never as zero.</item>
/// <item><c>-fpskitBenchStage G3a</c> flies the G3a scenes (G2 ground plus the street tiles) instead of the G2 ones.</item>
/// <item>Frame times are logged with wall-clock stamps so that the runner (Tools/g2-bench.sh) can cut out the windows
/// in which the heat guard froze the process; the analysis reports those separately.</item>
/// </list>
/// </summary>
public sealed class G2Benchmark : MonoBehaviour
{
    [Header("Route")]
    [Tooltip("Camera speed along the route, metres per second (a brisk drive; a walk is 1.4).")]
    public float speed = 6f;
    [Tooltip("Eye height above the ground under the camera, metres.")]
    public float eye = 1.7f;
    [Tooltip("Seconds of warm-up before measuring (shader compilation and first uploads are excluded).")]
    public float warmup = 5f;
    [Tooltip("Seconds measured after the warm-up.")]
    public float duration = 120f;

    /// <summary>The route, in scene metres (the 768 m block starts at 0,0): a loop through all nine tiles, along the
    /// river, up a ghat, past the station road, and back. Fixed so that runs are repeatable.</summary>
    public static readonly Vector2[] Route =
    {
        new Vector2(60, 60), new Vector2(700, 60), new Vector2(700, 300), new Vector2(420, 380), new Vector2(120, 380),
        new Vector2(120, 700), new Vector2(700, 700), new Vector2(560, 520), new Vector2(300, 560), new Vector2(60, 60),
    };

    static bool _armed;
    readonly List<float> _frameMs = new List<float>(16384);
    readonly List<double> _frameEnd = new List<double>(16384);
    int _rendered, _renderedInWindow;
    double _t0, _t0Wall, _lastEnd;
    float _routeLen, _dist;
    bool _measuring, _smoke, _uncapped;
    int _cap = 30;
    string _out;
    Camera _cam;
    long _peakAlloc, _peakReserved, _peakGfx;
    static readonly string[] RenderCounters = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count" };
    Unity.Profiling.ProfilerRecorder[] _rec;
    List<long>[] _recVals;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _armed = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        if (_armed || !args.Contains("-fpskitBench")) return;
        _armed = true;
        // -fpskitBenchScene A|B picks the terrain approach (the player holds both G2 scenes)
        string want = (Arg(args, "-fpskitBenchStage") == "G3a" ? "WorldG3a_" : "WorldG2_") + (Arg(args, "-fpskitBenchScene") == "A" ? "A_UnityTerrain" : "B_MeshChunks");
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != want)
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded;
            UnityEngine.SceneManagement.SceneManager.LoadScene(want);
            return;
        }
        Create(args);
    }

    static void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded;
        Create(Environment.GetCommandLineArgs());
    }

    static void Create(string[] args)
    {
        var go = new GameObject("G2Benchmark");
        DontDestroyOnLoad(go);
        var b = go.AddComponent<G2Benchmark>();
        b._smoke = args.Contains("-fpskitBenchSmoke");
        b._uncapped = args.Contains("-fpskitBenchUncapped") && Environment.GetEnvironmentVariable("FPSKIT_BENCH_UNCAPPED_APPROVED") == "yes";
        if (int.TryParse(Arg(args, "-fpskitBenchCap"), out var cap) && cap > 0) b._cap = Math.Min(cap, 60);
        b._out = Arg(args, "-fpskitBenchOut") ?? Path.Combine(Application.persistentDataPath, "g2-bench.json");
        if (float.TryParse(Arg(args, "-fpskitBenchSeconds"), out var s) && s > 0) b.duration = s;
    }

    static string Arg(string[] a, string name) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    void Start()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = _uncapped ? -1 : _cap;
        _cam = Camera.main;
        if (_cam == null) { _cam = new GameObject("BenchCamera").AddComponent<Camera>(); _cam.tag = "MainCamera"; }
        _cam.farClipPlane = 30000f;
        for (int k = 1; k < Route.Length; k++) _routeLen += Vector2.Distance(Route[k - 1], Route[k]);
        RenderPipelineManager.endContextRendering += OnRendered;
        _rec = RenderCounters.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n)).ToArray();
        _recVals = RenderCounters.Select(_ => new List<long>(16384)).ToArray();
        _t0 = Time.realtimeSinceStartupAsDouble;
        _t0Wall = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        Debug.Log($"[G2Benchmark] start: cap {(_uncapped ? "NONE (approved)" : _cap + " fps")}, warm-up {warmup} s, {duration} s, route {_routeLen:F0} m, out {_out}");
    }

    void OnDestroy()
    {
        RenderPipelineManager.endContextRendering -= OnRendered;
        if (_rec != null) foreach (var r in _rec) r.Dispose();
    }

    void OnRendered(ScriptableRenderContext ctx, List<Camera> cams) { _rendered++; if (_measuring) _renderedInWindow++; }

    void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble, t = now - _t0;
        // the camera: position along the loop by distance, height from the ground
        _dist = (_dist + speed * Time.unscaledDeltaTime) % _routeLen;
        var (p, dir) = Along(_dist);
        float ground = Physics.Raycast(new Vector3(p.x, 3000, p.y), Vector3.down, out var hit, 6000) ? hit.point.y : 140f;
        _cam.transform.SetPositionAndRotation(new Vector3(p.x, ground + eye, p.y), Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)));

        if (!_measuring && t >= warmup) { _measuring = true; _lastEnd = now; return; }
        if (!_measuring) return;
        _frameMs.Add((float)((now - _lastEnd) * 1000)); _frameEnd.Add(now); _lastEnd = now;
        _peakAlloc = Math.Max(_peakAlloc, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
        _peakReserved = Math.Max(_peakReserved, UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong());
        _peakGfx = Math.Max(_peakGfx, UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver());
        for (int k = 0; k < _rec.Length; k++) if (_rec[k].Valid) _recVals[k].Add(_rec[k].LastValue);   // the previous frame's counts
        if (t >= warmup + duration) Finish();
    }

    (Vector2 p, Vector2 dir) Along(float d)
    {
        for (int k = 1; k < Route.Length; k++)
        {
            float l = Vector2.Distance(Route[k - 1], Route[k]);
            if (d <= l) { var dir = (Route[k] - Route[k - 1]).normalized; return (Route[k - 1] + dir * d, dir); }
            d -= l;
        }
        return (Route[0], Vector2.right);
    }

    [Serializable] class Report
    {
        public string status, cap, workload, streaming, device, gpu, api, scene, utc;
        public int framesLogged, framesRendered, screenW, screenH;
        public float seconds, distanceM, meanMs, medianMs, p95Ms, p99Ms, maxMs, fps;
        public int spikesOver33Ms, spikesOver100Ms;
        public long peakAllocatedBytes, peakReservedBytes, peakGraphicsDriverBytes;
        public double startRealtime, startWallUnixS;   // wall clock of startRealtime: frame k ended at startWallUnixS + frameEnd[k] - startRealtime
        public float[] frameMs; public double[] frameEnd;   // for the runner's freeze-window cut
        public RenderStat[] render;
    }
    [Serializable] class RenderStat { public string counter; public bool available; public int frames; public double mean; public long median, p95, max; }

    void Finish()
    {
        enabled = false;
        var s = _frameMs.OrderBy(v => v).ToArray();
        float P(float q) => s.Length == 0 ? 0 : s[Math.Min(s.Length - 1, (int)Math.Floor(q * (s.Length - 1)))];
        var streamer = FindAnyObjectByType<WorldStreamer>();
        bool rendered = _renderedInWindow > 0 && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
        var r = new Report
        {
            status = rendered ? "OK" : (_smoke ? "SMOKE (no rendering: boot and route only)" : "INVALID: no frames were rendered"),
            cap = _uncapped ? "uncapped (approved)" : _cap + " fps",
            workload = "camera-only (no player, AI, physics or gameplay)",
            streaming = streamer != null && streamer.isActiveAndEnabled ? "active" : "not active",
            device = SystemInfo.deviceModel + ", " + SystemInfo.processorType + ", " + SystemInfo.systemMemorySize + " MB",
            gpu = SystemInfo.graphicsDeviceName, api = SystemInfo.graphicsDeviceType.ToString(),
            scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, utc = DateTime.UtcNow.ToString("o"),
            framesLogged = s.Length, framesRendered = _renderedInWindow, screenW = Screen.width, screenH = Screen.height,
            seconds = duration, distanceM = speed * duration,
            meanMs = s.Length == 0 ? 0 : s.Average(), medianMs = P(0.5f), p95Ms = P(0.95f), p99Ms = P(0.99f), maxMs = s.Length == 0 ? 0 : s[s.Length - 1],
            fps = s.Length == 0 ? 0 : 1000f / s.Average(),
            spikesOver33Ms = s.Count(v => v > 33.4f), spikesOver100Ms = s.Count(v => v > 100f),
            peakAllocatedBytes = _peakAlloc, peakReservedBytes = _peakReserved, peakGraphicsDriverBytes = _peakGfx,
            startRealtime = _t0, startWallUnixS = _t0Wall, frameMs = _frameMs.ToArray(), frameEnd = _frameEnd.ToArray(),
            render = RenderCounters.Select((n, k) =>
            {
                var v = _recVals[k].OrderBy(x => x).ToArray();
                long Q(double q) => v.Length == 0 ? 0 : v[Math.Min(v.Length - 1, (int)Math.Floor(q * (v.Length - 1)))];
                return new RenderStat { counter = n, available = _rec[k].Valid && v.Length > 0, frames = v.Length, mean = v.Length == 0 ? 0 : v.Average(), median = Q(0.5), p95 = Q(0.95), max = v.Length == 0 ? 0 : v[v.Length - 1] };
            }).ToArray(),
        };
        try { Directory.CreateDirectory(Path.GetDirectoryName(_out)); File.WriteAllText(_out, JsonUtility.ToJson(r)); }
        catch (Exception e) { Debug.LogError("[G2Benchmark] could not write " + _out + ": " + e.Message); }
        Debug.Log($"[G2Benchmark] {r.status}: {r.framesRendered} rendered of {r.framesLogged} logged; mean {r.meanMs:F2} ms, median {r.medianMs:F2}, " +
                  $"P95 {r.p95Ms:F2}, P99 {r.p99Ms:F2}, max {r.maxMs:F1} ms; streaming {r.streaming}; " +
                  string.Join(", ", r.render.Select(x => x.available ? $"{x.counter} median {x.median} (P95 {x.p95}, max {x.max})" : $"{x.counter} unavailable")) + $"; -> {_out}");
        Application.Quit(rendered || _smoke ? 0 : 3);
    }
}
