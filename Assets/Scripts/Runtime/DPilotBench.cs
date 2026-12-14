using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// The D Shop-House pilot's test environment driver (his brief 2026-12-14, item 7). The scene holds one bazaar arrangement
/// several times over, one root per configuration (A original, B optimised, later C-E with atmospheric visibility). Each
/// configuration flies the same camera routes (exterior walk, interior visit, distance stops for LOD transitions) at a
/// fixed step, capped at 30 fps (his rule), and records frame times plus the render counters the player provides
/// (development builds: draw calls, batches, SetPass, triangles, vertices) and memory, into one JSON file in
/// persistentDataPath (or -fpskitPilotOut). On a phone it starts by itself when the app opens and shows one line when done.
/// Headless (-batchmode -nographics, the Studio): -fpskitPilotHeadless measures scene load time, memory and collision
/// correctness (fixed down-rays onto known surfaces) without rendering. No laptop or phone run happens without his approval.
/// </summary>
public sealed class DPilotBench : MonoBehaviour
{
    [Serializable]
    public class Config
    {
        public string name; public GameObject root; public float visibilityM = -1f;
        [Tooltip("Other roots switched on with this configuration (the far ring of copies).")] public GameObject[] alsoOn = new GameObject[0];
        [Tooltip("Atmospheric visibility (WORLD-009 prototype): haze on, culling at the radius on, preset index.")] public bool haze, cull; public int preset = 1;
        [Tooltip("Only these routes (empty = all).")] public string[] onlyRoutes = new string[0];
        [Tooltip("Part of the short bench (Firebase Test Lab scenario 2).")] public bool inShort;
    }
    [Serializable] public class Route { public string name; public Vector3[] points = new Vector3[0]; public float speedMps = 1.4f; }

    [Header("Configurations and routes")]
    [Tooltip("One root per configuration; only one is active while it is measured.")]
    public List<Config> configs = new List<Config>();
    [Tooltip("Camera routes flown identically for every configuration.")]
    public List<Route> routes = new List<Route>();
    [Tooltip("Down-ray probes (world points above known surfaces) for the collision correctness check.")]
    public Vector3[] probes = new Vector3[0];
    [Tooltip("Expected surface height under each probe (metres).")]
    public float[] probeExpectY = new float[0];
    [Header("Run")]
    [Tooltip("Frame-rate cap while measuring (his rule: 30 by default, never above 60).")]
    public int cap = 30;
    [Tooltip("Seconds of settling after a configuration is switched on, not measured.")]
    public float settleS = 2f;
    [Tooltip("Camera height above each route point is already included in the points.")]
    public float eyeM = 1.6f;

    [Serializable] class Stat { public string counter; public bool available; public double mean; public long p50, p95, max; }
    [Serializable] class RouteResult { public string config, route; public int frames; public double msMean, msP50, msP95, msP99, msMax; public List<Stat> render = new List<Stat>(); public long allocMB, reservedMB; }
    [Serializable] class Probe { public int index; public bool hit; public double y, expect; }
    [Serializable] class Report
    {
        public string utc, device, gpu, os, mode, launch; public int memoryMB, cap, scenario; public bool development;
        public double sceneLoadMs; public long allocMB, reservedMB, monoMB;
        public List<RouteResult> results = new List<RouteResult>(); public List<Probe> probes = new List<Probe>(); public int probesOk;
    }

    static readonly string[] Counters = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count" };
    public static double SceneLoadMs = -1;   // set by the loader when it can measure the load

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => SceneLoadMs = -1;

    string _out; Report _rep; bool _done; string _line = "";

    /// <summary>The Firebase Test Lab "Game Loop" start (his request 2026-12-14): the launching intent's action is TEST_LOOP,
    /// its int extra "scenario" picks the bench (1 full, 2 short) and its data URI is the results file Test Lab collects.</summary>
    public const string TestLoopAction = "com.google.intent.action.TEST_LOOP";
    /// <summary>The logcat tag the results are printed under, in numbered chunks (Tools/dpilot-from-logcat.py rebuilds them).</summary>
    public const string LogTag = "DPILOT_JSON";
    const int ChunkChars = 900;   // well under logcat's ~4 KB line limit
    bool _testLoop; int _scenario = 1;
#if UNITY_ANDROID && !UNITY_EDITOR
    AndroidJavaObject _intent;
#endif

    void ReadLaunch()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            var act = player.GetStatic<AndroidJavaObject>("currentActivity");
            _intent = act?.Call<AndroidJavaObject>("getIntent");
            _testLoop = _intent != null && _intent.Call<string>("getAction") == TestLoopAction;
            if (_testLoop) _scenario = _intent.Call<int>("getIntExtra", "scenario", 1);
        }
        catch (Exception e) { Debug.LogWarning("[DPilotBench] launch intent not read: " + e.Message); }
#endif
        if (_scenario != 2) _scenario = 1;
    }

    /// <summary>A configuration runs in this scenario: all of them in 1 (and when opened by hand), the short set in 2.</summary>
    public static bool Runs(Config c, int scenario) => scenario != 2 || c.inShort;

    /// <summary>Splits text into numbered chunks "run i/n text" (one logcat line each). Public for the round-trip test.</summary>
    public static List<string> Chunks(string text, string run)
    {
        var list = new List<string>(); int n = Math.Max(1, (text.Length + ChunkChars - 1) / ChunkChars);
        for (int i = 0; i < n; i++) list.Add($"{run} {i + 1}/{n} {text.Substring(i * ChunkChars, Math.Min(ChunkChars, text.Length - i * ChunkChars))}");
        return list;
    }

    void Publish(string json)
    {
        string compact = JsonUtility.ToJson(_rep, false);
        string run = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var log = new AndroidJavaClass("android.util.Log");
            foreach (var c in Chunks(compact, run)) log.CallStatic<int>("i", LogTag, c);
        }
        catch (Exception e) { Debug.LogWarning("[DPilotBench] logcat chunks failed: " + e.Message); }
        if (_testLoop && _intent != null)
        {
            try
            {
                var uri = _intent.Call<AndroidJavaObject>("getData");
                if (uri != null)
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var pfd = act.Call<AndroidJavaObject>("getContentResolver").Call<AndroidJavaObject>("openFileDescriptor", uri, "w");
                    using var fos = new AndroidJavaObject("java.io.FileOutputStream", pfd.Call<AndroidJavaObject>("getFileDescriptor"));
                    var bytes = System.Text.Encoding.UTF8.GetBytes(json);
                    fos.Call("write", Array.ConvertAll(bytes, b => unchecked((sbyte)b)));
                    fos.Call("flush"); fos.Call("close"); pfd.Call("close");
                }
            }
            catch (Exception e) { Debug.LogWarning("[DPilotBench] Test Lab results file not written: " + e.Message); }
        }
#else
        foreach (var c in Chunks(compact, run)) Debug.Log($"{LogTag}: {c}");
#endif
    }

    static string Arg(string[] a, string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    IEnumerator Start()
    {
        var args = Environment.GetCommandLineArgs();
        _out = Arg(args, "-fpskitPilotOut") ?? Path.Combine(Application.persistentDataPath, "d-pilot-bench.json");
        bool headless = args.Contains("-fpskitPilotHeadless") || Application.isBatchMode;
        ReadLaunch();
        _rep = new Report
        {
            utc = DateTime.UtcNow.ToString("o"), device = SystemInfo.deviceModel, gpu = SystemInfo.graphicsDeviceName, os = SystemInfo.operatingSystem,
            memoryMB = SystemInfo.systemMemorySize, cap = Mathf.Clamp(cap, 1, 60), development = Debug.isDebugBuild, mode = headless ? "headless (CPU only, nothing rendered)" : "rendered",
            launch = _testLoop ? "Firebase Test Lab game loop" : "opened by hand", scenario = _scenario,
            sceneLoadMs = SceneLoadMs >= 0 ? SceneLoadMs : Time.realtimeSinceStartupAsDouble * 1000.0,   // process start to the scene's first Start
        };
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = _rep.cap;
        foreach (var c in configs) if (c.root) c.root.SetActive(false);
        yield return null;
        // collision correctness: the same probes in every configuration (colliders do not change with the optimisation)
        foreach (var c in configs.Take(2))
        {
            if (!c.root) continue;
            c.root.SetActive(true); Physics.SyncTransforms();
            for (int i = 0; i < probes.Length; i++)
            {
                bool hit = Physics.Raycast(probes[i], Vector3.down, out var h, 20f);
                var p = new Probe { index = i, hit = hit, y = hit ? h.point.y : double.NaN, expect = i < probeExpectY.Length ? probeExpectY[i] : double.NaN };
                _rep.probes.Add(p);
                if (hit && Math.Abs(p.y - p.expect) < 0.05) _rep.probesOk++;
            }
            c.root.SetActive(false);
        }
        Mem();
        if (!headless)
        {
            var cam = Camera.main;
            foreach (var c in configs)
            {
                if (!c.root || !Runs(c, _scenario)) continue;
                c.root.SetActive(true); foreach (var o in c.alsoOn) if (o) o.SetActive(true);
                Atmosphere(c);
                float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < settleS) yield return null;
                foreach (var r in routes)
                {
                    if (c.onlyRoutes.Length > 0 && Array.IndexOf(c.onlyRoutes, r.name) < 0) continue;
                    _line = $"{c.name}: {r.name}"; yield return Fly(c, r, cam);
                }
                c.root.SetActive(false); foreach (var o in c.alsoOn) if (o) o.SetActive(false);
            }
        }
        Mem();
        Directory.CreateDirectory(Path.GetDirectoryName(_out));
        var json = JsonUtility.ToJson(_rep, true);
        File.WriteAllText(_out, json);
        Publish(json);
        _done = true; _line = "Pilot measurement finished. Results saved.";
        Debug.Log("[DPilotBench] wrote " + _out);
        if (headless || _testLoop) { yield return new WaitForSecondsRealtime(1f); Application.Quit(0); }   // Test Lab: the loop ends, the test passes
    }

    /// <summary>Atmospheric settings for a configuration: off unless it has a radius (the baselines A, B and B' have none).</summary>
    void Atmosphere(Config c)
    {
        var atm = FindAnyObjectByType<AtmosphericVisibility>(FindObjectsInactive.Include);
        if (!atm) return;
        if (c.visibilityM <= 0) { atm.enabled = false; return; }
        atm.radiusM = c.visibilityM; atm.hazeOn = c.haze; atm.cullOn = c.cull; atm.preset = c.preset;
        atm.enabled = true; atm.Apply();
    }

    void Mem()
    {
        _rep.allocMB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20;
        _rep.reservedMB = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20;
        _rep.monoMB = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() >> 20;
    }

    IEnumerator Fly(Config c, Route r, Camera cam)
    {
        var rec = Counters.Select(n => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n)).ToArray();
        var samples = Counters.Select(_ => new List<long>()).ToArray();
        var ms = new List<double>();
        float len = 0; for (int i = 1; i < r.points.Length; i++) len += Vector3.Distance(r.points[i - 1], r.points[i]);
        float dur = Mathf.Max(1f, len / Mathf.Max(0.1f, r.speedMps)), t = 0;
        while (t <= dur)
        {
            float d = t / dur * len; int k = 1; float acc = 0;
            while (k < r.points.Length - 1 && acc + Vector3.Distance(r.points[k - 1], r.points[k]) < d) { acc += Vector3.Distance(r.points[k - 1], r.points[k]); k++; }
            var a = r.points[Mathf.Max(0, k - 1)]; var b = r.points[Mathf.Min(k, r.points.Length - 1)];
            float seg = Mathf.Max(0.001f, Vector3.Distance(a, b));
            var pos = Vector3.Lerp(a, b, Mathf.Clamp01((d - acc) / seg));
            if (cam) { cam.transform.position = pos; var dir = b - a; dir.y = 0; if (dir.sqrMagnitude > 1e-4f) cam.transform.rotation = Quaternion.LookRotation(dir); }
            yield return null;
            ms.Add(Time.unscaledDeltaTime * 1000.0);
            for (int i = 0; i < rec.Length; i++) if (rec[i].Valid) samples[i].Add(rec[i].LastValue);
            t += Time.unscaledDeltaTime;
        }
        var res = new RouteResult { config = c.name, route = r.name, frames = ms.Count };
        if (ms.Count > 0)
        {
            var s = ms.OrderBy(x => x).ToList();
            res.msMean = s.Average(); res.msP50 = s[s.Count / 2]; res.msP95 = s[(int)(s.Count * 0.95)]; res.msP99 = s[Math.Min(s.Count - 1, (int)(s.Count * 0.99))]; res.msMax = s[s.Count - 1];
        }
        for (int i = 0; i < rec.Length; i++)
        {
            var l = samples[i].OrderBy(x => x).ToList();
            res.render.Add(new Stat { counter = Counters[i], available = rec[i].Valid && l.Count > 0, mean = l.Count > 0 ? l.Average() : 0, p50 = l.Count > 0 ? l[l.Count / 2] : 0, p95 = l.Count > 0 ? l[(int)(l.Count * 0.95)] : 0, max = l.Count > 0 ? l[l.Count - 1] : 0 });
            rec[i].Dispose();
        }
        res.allocMB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20; res.reservedMB = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20;
        _rep.results.Add(res);
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(_line)) return;
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(18, Screen.height / 30), alignment = TextAnchor.LowerCenter };
        GUI.Label(new Rect(0, Screen.height * 0.85f, Screen.width, Screen.height * 0.12f), _done ? _line : "Measuring - please wait", st);
    }
}
