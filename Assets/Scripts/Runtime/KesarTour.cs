using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Checks of the built Kesar scene without anyone at the keyboard: started with <c>-kesarTour &lt;folder&gt;</c> it stands at each listed
/// spot, waits until the ground and the buildings round it are there, takes a picture with its place and the draw calls and
/// triangles of that view, and quits. Does nothing in a normal game.
/// </summary>
[DefaultExecutionOrder(10000)]   // after the player has placed the camera, or a view from elsewhere is undone
public sealed class KesarTour : MonoBehaviour
{
    [Serializable] public class Spot { public string name; [Tooltip("True world coordinates, feet.")] public Vector3 at; public float yaw, pitch; [Tooltip("Open the doors within this many metres first (0 = none).")] public float openDoors;
        [Tooltip("For the comparison pictures: the camera's own place (true coordinates) and lens, one building alone, and which version of it (-1 = by distance).")] public bool fromEye; public Vector3 eye; public float fov; public string only = ""; public int version = -1; [Tooltip("Held this far into the change to that version (0 = not).")] public float fade; }
    [Serializable] class SpotFile { public Spot[] spots = new Spot[0]; }
    public Spot[] spots = new Spot[0];
    public KesarWorld world; public KesarPlayer player; public KesarReviewTools tools;

    [Serializable] public class Seen { public string name, nearest, counters; public int setPass, drawCalls, full, street, near, beyond, blocks; public long triangles, memoryMB; public float ms; }
    [Serializable] public class Report { public string device, quality; public int width, height, rescues, errors; public List<Seen> spots = new List<Seen>(); public List<string> messages = new List<string>(); }

    void Start()
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kesarTour"); if (i < 0 || i + 1 >= a.Length) { Destroy(this); return; }
        // the Studio's software Vulkan crashes in the GPU Resident Drawer; without it every draw call is counted, so the counts are the upper bound
        if (!Application.isEditor && Array.IndexOf(a, "-kesarNoDrawer") >= 0) for (int q = 0; q < QualitySettings.names.Length; q++) if (QualitySettings.GetRenderPipelineAssetAt(q) is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u) u.gpuResidentDrawerMode = UnityEngine.Rendering.GPUResidentDrawerMode.Disabled;
        int f = Array.IndexOf(a, "-kesarSpots"); if (f >= 0 && f + 1 < a.Length) spots = JsonUtility.FromJson<SpotFile>(File.ReadAllText(a[f + 1])).spots;
        int w = Array.IndexOf(a, "-kesarWithin"); if (w >= 0 && w + 1 < a.Length) KesarBuildings.Trying = Array.ConvertAll(a[w + 1].Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        KesarBuildings.ShadowTrial = Array.IndexOf(a, "-kesarFullShadowNear") >= 0 ? 1 : Array.IndexOf(a, "-kesarFullShadowOwn") >= 0 ? -1 : 0;
        int o = Array.IndexOf(a, "-kesarPick"); if (o >= 0 && o + 1 < a.Length) { var names = a[o + 1].Split(','); spots = Array.FindAll(spots, s => Array.IndexOf(names, s.name) >= 0); }
        StartCoroutine(Run(a[i + 1]));
    }

    Spot _held;
    bool _eyeHeld; Vector3 _eyeAt; Quaternion _eyeTurn;
    /// <summary>Holds the camera at a place in the scene's own coordinates with a lens (the people stage); null lets it go.</summary>
    public void HoldEye(Vector3? at, Quaternion turn = default, float fov = 0f) { _eyeHeld = at.HasValue; if (at.HasValue) { _eyeAt = at.Value; _eyeTurn = turn; if (fov > 0) player.eye.fieldOfView = fov; } else player.eye.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); }
    void LateUpdate() { if (_eyeHeld) player.eye.transform.SetPositionAndRotation(_eyeAt, _eyeTurn); else if (_held != null) player.eye.transform.SetPositionAndRotation(WorldStreamer.ToLocal(_held.eye), Quaternion.Euler(_held.pitch, _held.yaw, 0)); }

    IEnumerator Run(string dir)
    {
        Directory.CreateDirectory(dir); var rep = new Report { device = SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType, quality = QualityTiers.Current.ToString(), width = Screen.width, height = Screen.height };
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { rep.errors++; if (rep.messages.Count < 30) rep.messages.Add(m); } };
        var motor = player.GetComponent<PlayerMotor>(); PlayerMotor.InputEnabled = false; Application.targetFrameRate = -1;
        var ca = Environment.GetCommandLineArgs(); int ti = Array.IndexOf(ca, "-kesarTier"); if (ti >= 0 && ti + 1 < ca.Length) { GameSettings.QualityTier = int.Parse(ca[ti + 1]); yield return null; tools.haze.enabled = false; tools.haze.enabled = true; rep.quality = QualityTiers.Current.ToString(); }
        if (Array.IndexOf(ca, "-kesarPoseStage") >= 0) { yield return KesarPeopleStage.Poses(this, dir); File.WriteAllText(Path.Combine(dir, "tour.json"), JsonUtility.ToJson(rep, true)); Application.Quit(); yield break; }
        if (Array.IndexOf(ca, "-kesarStreetStage") >= 0) { yield return KesarPeopleStage.Streets(this, dir); rep.rescues = world.Rescues; File.WriteAllText(Path.Combine(dir, "tour.json"), JsonUtility.ToJson(rep, true)); Application.Quit(); yield break; }
        int stage = Array.IndexOf(ca, "-kesarPeopleStage");
        if (stage >= 0) { yield return KesarPeopleStage.Run(this, dir, stage + 1 < ca.Length && !ca[stage + 1].StartsWith("-") ? ca[stage + 1] : "long_street"); rep.rescues = world.Rescues; File.WriteAllText(Path.Combine(dir, "tour.json"), JsonUtility.ToJson(rep, true)); Application.Quit(); yield break; }
        // which draw counters this player has, and what they say (a software driver leaves some at 0)
        var counters = new List<Unity.Profiling.ProfilerRecorder>(); var counterNames = new List<string>(); var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>(); Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
        foreach (var h in handles) { var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h); if ((d.Name.Contains("Draw") || d.Name.Contains("Batch") || d.Name.Contains("SetPass")) && d.Name.Contains("Count")) { counterNames.Add(d.Name); counters.Add(Unity.Profiling.ProfilerRecorder.StartNew(d.Category, d.Name)); } }
        Spot before = null; foreach (var s in spots)
        {
            // a step of a moving camera needs no settling: the street around it is already there
            bool step = before != null && s.fromEye && before.fromEye && (s.eye - before.eye).sqrMagnitude < 4f && s.version == before.version && s.fade <= 0; before = s; int settle = step ? 3 : 25, turn = step ? 2 : 20;
            motor.Teleport(WorldStreamer.ToLocal(s.at) + Vector3.up * 0.05f, s.yaw); WorldStreamer.Instance.HoldHere(); float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 60f && (WorldStreamer.Instance.Holding || !Ready(s.at))) yield return null;
            var kb = KesarBuildings.Instance; float lens = player.eye.fieldOfView; _held = s.fromEye ? s : null; if (s.fov > 0) player.eye.fieldOfView = s.fov; kb.Only = string.IsNullOrEmpty(s.only) ? Array.IndexOf(ca, "-kesarNoBuildings") >= 0 ? "none" : null : s.only;   // "none": what the rest of the frame costs
             kb.OnlyAs = s.fade > 0 ? s.version - 1 : s.version;
            for (int f = 0; f < settle; f++) yield return null; float t1 = Time.realtimeSinceStartup; while (kb.Changing && Time.realtimeSinceStartup - t1 < 20f) yield return null;
            if (s.fade > 0) { kb.HoldFade = s.fade; kb.OnlyAs = s.version; for (int f = 0; f < 10; f++) yield return null; }
            if (s.openDoors > 0) foreach (var d in FindObjectsByType<InspectionDoor>(FindObjectsSortMode.None)) if (!d.locked && d.kind != InspectionDoor.Kind.Seat && !d.name.Contains("_cab_") && (d.transform.position - motor.transform.position).magnitude < s.openDoors) d.OpenNow();
            motor.cameraHolder.localRotation = Quaternion.Euler(s.pitch, 0, 0); for (int f = 0; f < turn; f++) { motor.cameraHolder.localRotation = Quaternion.Euler(s.pitch, 0, 0); yield return null; }
            var shot = tools ? tools.Picture(Path.GetFileNameWithoutExtension(s.name)) : null; float m0 = Time.realtimeSinceStartup; for (int f = 0; f < 5; f++) yield return null;
            var b = KesarBuildings.Instance; rep.spots.Add(new Seen { name = s.name, nearest = shot?.nearestId, drawCalls = tools ? tools.DrawCalls : -1, triangles = tools ? tools.Triangles : -1, full = b.FullShown, street = b.StreetShown, near = b.NearShown, beyond = b.BeyondShown, memoryMB = tools ? tools.MemoryMB : 0, blocks = b.BlocksShown, ms = (Time.realtimeSinceStartup - m0) * 200f });
            rep.spots[rep.spots.Count - 1].setPass = tools ? tools.SetPass : -1; var line = new System.Text.StringBuilder(); for (int c = 0; c < counters.Count; c++) if (counters[c].LastValue > 0) line.Append(counterNames[c]).Append(' ').Append(counters[c].LastValue).Append("; "); rep.spots[rep.spots.Count - 1].counters = line.ToString();
            var from = Path.Combine(KesarWorld.SaveFolder, "pictures"); foreach (var e in new[] { ".png", ".json" }) { var f = Path.Combine(from, s.name + e); for (int w = 0; w < 60 && !File.Exists(f); w++) yield return null; if (File.Exists(f)) File.Copy(f, Path.Combine(dir, s.name + e), true); }
            _held = null; player.eye.fieldOfView = lens; kb.Only = null; kb.OnlyAs = -1; kb.HoldFade = -1f; player.eye.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        foreach (var c in counters) c.Dispose(); rep.rescues = world.Rescues; File.WriteAllText(Path.Combine(dir, "tour.json"), JsonUtility.ToJson(rep, true)); Debug.Log($"[Kesar] tour done: {rep.spots.Count} spots, {rep.errors} errors"); Application.Quit();
    }

    static bool Ready(Vector3 at) { var s = WorldStreamer.Instance; foreach (var t in s.tiles) if (t.DistanceTo(at) <= s.loadRadius && !s.IsLoaded(t.scene)) return false; return true; }
}
