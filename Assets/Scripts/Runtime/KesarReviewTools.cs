using System;
using System.IO;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Review tools for Ishaan's play-tests: jumps, haze on and off and its radius, frame rate and draw calls, and a picture that
/// also writes down where it was taken and the nearest placement id. Off for the finished game with one setting
/// (WorldSettings.json, kesar.review_tools); then this component removes itself.
/// </summary>
[DefaultExecutionOrder(30)]
public sealed class KesarReviewTools : MonoBehaviour
{
    public KesarWorld world; public KesarPlayer player; public AtmosphericVisibility haze;
    [Tooltip("Haze radii the V key goes through, metres.")] public float[] radii = { 156f, 200f, 250f };

    [Serializable] public class Shot { public string picture, utc, tile, nearestId, nearest; public float nearestM, x, y, z, yaw, pitch, hazeRadiusM; public bool haze; public string quality; }

    static readonly string[] Keys = { "1 home   2 bazaar   3 stepwell   4 police station", "H haze on or off   V haze 156, 200, 250 m   L landmark outline", "F3 frame rate and draw calls   P picture with its place   F1 this help" };
    TextMeshProUGUI _text; RectTransform _plate; bool _stats = true, _help; float _next, _ms, _worst; int _frames;
    ProfilerRecorder[] _kinds; ProfilerRecorder _draws, _tris, _setPass, _mem;

    /// <summary>Unity's total where the player has one, else the sum of the kinds it does count (the Linux player leaves the total at 0).</summary>
    public int DrawCalls { get { if (_draws.Valid && _draws.LastValue > 0) return (int)_draws.LastValue; long n = 0; if (_kinds != null) foreach (var k in _kinds) if (k.Valid) n += k.LastValue; return n > 0 ? (int)n : -1; } }
    public int SetPass => _setPass.Valid ? (int)_setPass.LastValue : -1;
    public long MemoryMB => _mem.Valid ? _mem.LastValue / 1048576 : -1;
    public long Triangles => _tris.Valid ? _tris.LastValue : -1;

    void OnEnable()
    {
        // off in a release (non-development) build whatever the setting says: the public demo has no jumps, stats panel or picture keys (licence audit)
        if (!WorldSettings.Kesar.review_tools || !Debug.isDebugBuild) { Destroy(this); return; }
        // and off in ordinary play: the jumps, the stats panel and their keys only with -kesarDevTools or an unattended run (interface brief 2026-12-27, 30L)
        var a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "-kesarDevTools") < 0 && Array.IndexOf(a, "-kesarTour") < 0 && !KesarTestHooks.Asked) { Destroy(this); return; }
        _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); _kinds = System.Array.ConvertAll(new[] { "SRP Batcher Draw Calls Count", "Standard Draw Calls Count", "Standard Instanced Draw Calls Count" }, n => ProfilerRecorder.StartNew(ProfilerCategory.Render, n)); _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); _mem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
    }
    void OnDisable() { _draws.Dispose(); if (_kinds != null) foreach (var k in _kinds) k.Dispose(); _tris.Dispose(); _setPass.Dispose(); _mem.Dispose(); }

    void Update()
    {
        if (!_plate) Build();
        _ms += Time.unscaledDeltaTime * 1000f; _worst = Mathf.Max(_worst, Time.unscaledDeltaTime * 1000f); _frames++;
        if (player && player.Paused) return;
        for (int i = 0; i < Mathf.Min(4, world.places.Length); i++) if (GameInput.KeyPressed(KeyCode.Alpha1 + i)) { world.GoTo(i); player.Toast(world.places[i].name); }
        if (DrivableCar.Driving == null && GameInput.KeyPressed(KeyCode.H)) {   // in a car H is the horn (NPC-012); the review key never takes it
             haze.hazeOn = !haze.hazeOn; haze.cullOn = haze.hazeOn; haze.Apply(); player.Toast(haze.hazeOn ? "Haze on" : "Haze off (everything drawn)"); }
        if (GameInput.KeyPressed(KeyCode.V)) { int i = 0; for (int k = 0; k < radii.Length; k++) if (Mathf.Abs(radii[k] - haze.radiusM) < 1f) i = k + 1; haze.radiusM = radii[i % radii.Length]; haze.Apply(); player.Toast($"Haze radius {haze.radiusM:0} m"); }
        if (GameInput.KeyPressed(KeyCode.L)) { haze.landmarkOutline = !haze.landmarkOutline; haze.Apply(); player.Toast(haze.landmarkOutline ? "Landmark outline on" : "Landmark outline off"); }
        if (GameInput.KeyPressed(KeyCode.F3)) _stats = !_stats;
        if (GameInput.KeyPressed(KeyCode.F1)) _help = !_help;
        if (GameInput.KeyPressed(KeyCode.P)) { var s = Picture(); player.Toast($"Picture kept: {s.nearestId} {s.nearest}", 4f); }
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.5f; _plate.gameObject.SetActive(_stats || _help); var b = KesarBuildings.Instance; string t = "";
        if (_stats) t = $"{1000f * _frames / Mathf.Max(1f, _ms):0} fps, worst {_worst:0} ms   draw calls {(DrawCalls >= 0 ? DrawCalls.ToString() : "n/a")}   triangles {(Triangles >= 0 ? (Triangles / 1000) + "k" : "n/a")}   memory {_mem.LastValue / 1048576} MB\n" +
                        (b ? $"buildings: {b.FullShown} full, {(b.StreetShown + b.BeyondShown > 0 ? b.StreetShown + " outside, " : "")}{b.NearShown} near, {(b.StreetShown + b.BeyondShown > 0 ? b.BeyondShown + " simple, " : "")}{b.BlocksShown} far blocks   haze {(haze.hazeOn ? haze.EffectiveRadius.ToString("0") + " m" : "off")}   {QualityTiers.Current}" : "");
        if (_help) t += (t.Length > 0 ? "\n" : "") + string.Join("\n", Keys);
        _text.text = t; _ms = _worst = 0; _frames = 0;
    }

    /// <summary>A picture and, beside it, where it was taken and the nearest placement id.</summary>
    public Shot Picture(string name = null)
    {
        string dir = Path.Combine(KesarWorld.SaveFolder, "pictures"); Directory.CreateDirectory(dir); name ??= "kesar_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var eye = player.eye.transform; var at = WorldStreamer.ToTrue(player.transform.position); var s = new Shot { picture = name + ".png", utc = DateTime.UtcNow.ToString("o"), x = at.x, y = at.y, z = at.z, yaw = player.transform.eulerAngles.y, pitch = Mathf.DeltaAngle(0, eye.localEulerAngles.x + eye.parent.localEulerAngles.x), hazeRadiusM = haze.EffectiveRadius, haze = haze.hazeOn, quality = QualityTiers.Current.ToString() };
        if (KesarBuildings.Instance && KesarBuildings.Instance.Nearest(player.transform.position, out var id, out var what, out float m)) { s.nearestId = id; s.nearest = what; s.nearestM = m; }
        if (WorldStreamer.Instance) foreach (var t in WorldStreamer.Instance.tiles) if (t.Contains(at)) s.tile = t.scene;
        File.WriteAllText(Path.Combine(dir, name + ".json"), JsonUtility.ToJson(s, true)); ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png")); return s;
    }

    void Build()
    {
        var go = new GameObject("Review tools screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false); var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 45;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var p = UIKit.Panel(go.transform, "Plate", UIKit.PanelTone.Hud); _plate = p.rectTransform; UIKit.Anchor(_plate, 0, 1, 0, 1); _plate.pivot = new Vector2(0, 1); _plate.anchoredPosition = new Vector2(16, -16);
        UIKit.Row(p, 0f, new RectOffset(12, 12, 6, 6), TextAnchor.UpperLeft); var f = p.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _text = UIKit.Text(_plate, "Text", "", UIKit.TextRole.Caption, null, true); _text.color = Color.white; _text.textWrappingMode = TextWrappingModes.NoWrap; _text.alignment = TextAlignmentOptions.TopLeft;
    }
}
