using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// TEMPORARY development car locator (Ishaan 2026-12-25, "there is no car"). It marks his parked starter car (ITEM-005)
/// with a small CAR tag and its distance in metres, pinned to the screen edge with an arrow when the car is off screen.
/// The key (Kesar's copy of the controls: F5) shows or hides it. A second key (F6) puts him safely beside the car: the
/// car is never moved, and nothing is written to the save by the jump. The next autosave records where he stands, as
/// for any walk.
///
/// It also writes the car's state to the player log (startup, after every placement such as returning home, an origin
/// shift, the car's tile loading or unloading, a quality change, a jump, and every 60 s): local and true position,
/// the player, the distance, active and renderer states, LOD and culling, the origin, the ground under the car, and
/// whether the car is buried, floating or outside the loaded tiles.
///
/// It runs only with -kesarDevTools on the command line, or in a development build (the review tools' own rule).
/// It is added by <see cref="KesarPlayer"/> at runtime, so no scene rebuild is needed. Remove it with lane D's map.
/// </summary>
[DefaultExecutionOrder(40)]
public sealed class KesarCarLocator : MonoBehaviour
{
    [Tooltip("Shows or hides the locator (Kesar sets F5).")] public KeyCode toggleKey = KeyCode.F5;
    [Tooltip("Puts the player safely beside the car (Kesar sets F6). Development only.")] public KeyCode jumpKey = KeyCode.F6;
    [Tooltip("Seconds between the regular log lines.")] public float logEvery = 60f;

    public static bool Enabled => Debug.isDebugBuild || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kesarDevTools") >= 0;
    public DrivableCar Car { get; private set; }
    /// <summary>The last state line written (the checks read it).</summary>
    public string LastState { get; private set; } = "";

    KesarPlayer _player; Canvas _canvas; RectTransform _tag; TextMeshProUGUI _text; bool _shown = true, _wasPlacing, _tileLoaded; Vector3 _origin; int _quality = -1; float _nextLog;

    void Awake() { if (!Enabled) { Destroy(this); return; } _player = GetComponent<KesarPlayer>(); }

    void Start() { _nextLog = Time.unscaledTime + 3f; }   // the first line once the start-up placement has had a moment

    DrivableCar FindCar()
    {
        var starter = KesarVehicle.ClaimStarter(); if (starter && starter.TryGetComponent<DrivableCar>(out var own)) return own;   // the player's vehicle record
        DrivableCar best = null;
        foreach (var c in FindObjectsByType<DrivableCar>(FindObjectsSortMode.None)) if (best == null) best = c;
        return best;
    }

    void Update()
    {
        if (!Car) { Car = FindCar(); if (!Car) return; Log("found"); }
        if (GameInput.KeyPressed(toggleKey)) { _shown = !_shown; if (_player) _player.Toast(_shown ? "Car locator on (F5)" : "Car locator off (F5)"); }
        if (GameInput.KeyPressed(jumpKey) && DrivableCar.Driving == null && !KesarSave.Placing) Jump();

        // the moments the brief names: after a placement (start, continue, return home), a shift, the car's tile, a quality change
        bool placing = KesarSave.Placing; if (_wasPlacing && !placing) Log("after a placement"); _wasPlacing = placing;
        var st = WorldStreamer.Instance;
        if (st && (st.Origin - _origin).sqrMagnitude > 1f) { if (_origin != Vector3.zero) Log("after an origin shift"); _origin = st.Origin; }
        bool loaded = TileLoaded(out _); if (loaded != _tileLoaded) { _tileLoaded = loaded; Log(loaded ? "its tile loaded" : "its tile unloaded"); }
        int q = QualitySettings.GetQualityLevel(); if (q != _quality) { if (_quality >= 0) Log("after a quality change"); _quality = q; }
        if (Time.unscaledTime >= _nextLog) { _nextLog = Time.unscaledTime + logEvery; Log("regular"); }

        Draw();
    }

    // ------------------------------------------------------------------ the screen

    void Build()
    {
        var go = new GameObject("Car locator screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false); _canvas = go.GetComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.sortingOrder = 44;
        var sc = go.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var p = UIKit.Panel(go.transform, "Car tag", UIKit.PanelTone.Hud); _tag = p.rectTransform; _tag.anchorMin = _tag.anchorMax = Vector2.zero; _tag.pivot = new Vector2(0.5f, 0.5f);
        UIKit.Row(p, 0f, new RectOffset(10, 10, 4, 4), TextAnchor.MiddleCenter); var f = p.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _text = UIKit.Text(_tag, "Text", "", UIKit.TextRole.Caption, null, true); _text.color = Color.white; _text.textWrappingMode = TextWrappingModes.NoWrap; _text.alignment = TextAlignmentOptions.Center;
    }

    void Draw()
    {
        if (!_canvas) Build();
        var cam = _player && _player.eye ? _player.eye : Camera.main;
        bool show = _shown && cam && DrivableCar.Driving != Car && !(_player && _player.Paused);
        _tag.gameObject.SetActive(show); if (!show) return;
        var top = Car.transform.position + Vector3.up * 2.2f; float m = Vector3.Distance(transform.position, Car.transform.position);
        var s = cam.WorldToScreenPoint(top); float scale = _canvas.scaleFactor > 0 ? _canvas.scaleFactor : 1f;
        bool behind = s.z < 0f; var screen = new Vector2(Screen.width, Screen.height); var p = new Vector2(s.x, s.y); if (behind) p = screen - p;
        float pad = 60f * scale; bool off = behind || p.x < pad || p.x > screen.x - pad || p.y < pad || p.y > screen.y - pad;
        string arrow = "";
        if (off)
        {
            var c = screen * 0.5f; var d = p - c; if (d.sqrMagnitude < 1f) d = Vector2.down;
            float k = Mathf.Min((c.x - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.x)), (c.y - pad) / Mathf.Max(1e-3f, Mathf.Abs(d.y))); p = c + d * k;
            arrow = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0 ? "  >" : "<  ") : (d.y > 0 ? "^ " : "v ");
        }
        _text.text = off ? (arrow.StartsWith("<") ? $"{arrow}CAR {m:0} m" : arrow.StartsWith("^") || arrow.StartsWith("v") ? $"{arrow}CAR {m:0} m" : $"CAR {m:0} m{arrow}") : $"CAR {m:0} m";
        _tag.anchoredPosition = p / scale;
    }

    // ------------------------------------------------------------------ the jump

    /// <summary>F6: beside the car (public for the KS-PARKED check).</summary>
    public void Jump()
    {
        if (!KesarSave.Instance) { if (_player) _player.Toast("Cannot jump: no save to place you"); return; }
        var t = Car.transform; var size = KesarVehicles.SizeOf(Car);
        // the kerb side first (left of a car on the left-hand side of the road), then the other side, then behind
        var spots = new[] { t.position - t.right * (size.x + 1.0f), t.position + t.right * (size.x + 1.0f), t.position - t.forward * (size.y + 1.5f) };
        var at = WorldStreamer.ToTrue(spots[0]); float yaw = Quaternion.LookRotation(t.position - spots[0], Vector3.up).eulerAngles.y;
        foreach (var sp in spots) { if (!Physics.CheckCapsule(sp + Vector3.up * 0.4f, sp + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) { at = WorldStreamer.ToTrue(sp); yaw = Quaternion.LookRotation(t.position - sp, Vector3.up).eulerAngles.y; break; } }
        // KesarSave.Place finds the nearest safe standing spot around it (ground, not inside a wall) and writes nothing
        Log("before a jump"); KesarSave.Instance.StartCoroutine(KesarSave.Instance.Place(at, yaw, false)); if (_player) _player.Toast("Beside your car (F6, development only)");
    }

    // ------------------------------------------------------------------ the log

    bool TileLoaded(out string tile) => TileLoaded(Car, out tile);
    static bool TileLoaded(DrivableCar car, out string tile)
    {
        tile = "none (the base scene)"; var st = WorldStreamer.Instance; if (!st || !car) return true;
        var at = WorldStreamer.ToTrue(car.transform.position);
        foreach (var t in st.tiles) if (t != null && t.Contains(at)) { tile = t.scene; return st.IsLoaded(t.scene); }
        return true;
    }

    void Log(string when)
    {
        if (!Car) return; LastState = $"[Kesar] car check ({when}): " + Describe(Car, transform.position, _player && _player.eye ? _player.eye : Camera.main, out _); Debug.Log(LastState);
    }

    /// <summary>The car's state as one line, and whether it is usable: active, drawn, on the ground, its tile loaded (the checks use it too).</summary>
    public static string Describe(DrivableCar car, Vector3 player, Camera cam, out bool usable)
    {
        var t = car.transform; var st = WorldStreamer.Instance; var sb = new StringBuilder(); var hits = new RaycastHit[16];
        var local = t.position; var truePos = WorldStreamer.ToTrue(local); var meTrue = WorldStreamer.ToTrue(player);
        sb.Append($"{car.name}, local {local.ToString("F2")}, true {truePos.ToString("F2")}, facing {t.eulerAngles.y:0}, up {Vector3.Dot(t.up, Vector3.up):0.00}; ");
        sb.Append($"player local {player.ToString("F2")}, true {meTrue.ToString("F2")}, {Vector3.Distance(player, local):0.0} m from the car; ");
        sb.Append($"origin {(st ? st.Origin.ToString("F1") : "none")}; active {car.gameObject.activeInHierarchy}, ");
        int all = 0, on = 0, seen = 0; foreach (var r in car.GetComponentsInChildren<Renderer>(true)) { all++; if (r.enabled && r.gameObject.activeInHierarchy) on++; if (r.isVisible) seen++; }
        sb.Append($"renderers {on} of {all} on, {seen} seen by a camera; ");
        var lods = car.GetComponentsInChildren<LODGroup>(true); sb.Append($"LOD groups {lods.Length}{(lods.Length > 0 ? $" ({lods[0].lodCount} levels, enabled {lods[0].enabled})" : "")}; ");
        bool masked = false;
        if (cam) { int layer = car.gameObject.layer; masked = (cam.cullingMask & (1 << layer)) == 0; sb.Append($"layer {LayerMask.LayerToName(layer)} {(masked ? "CULLED by the camera mask" : "drawn")}, camera far {cam.farClipPlane:0} m; "); }
        float ground = float.NaN; int n = Physics.RaycastNonAlloc(local + Vector3.up * 30f, Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue;
        for (int i = 0; i < n; i++) { if (hits[i].collider.transform.IsChildOf(t)) continue; if (hits[i].distance < best) { best = hits[i].distance; ground = hits[i].point.y; } }
        float lowest = float.MaxValue; foreach (var c in car.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger) lowest = Mathf.Min(lowest, c.bounds.min.y); if (lowest == float.MaxValue) lowest = local.y;
        bool noGround = float.IsNaN(ground), buried = !noGround && lowest < ground - 0.3f, floating = !noGround && lowest > ground + 1.0f;
        string where = noGround ? "NO GROUND under it" : buried ? $"BURIED ({ground - lowest:0.00} m under the ground)" : floating ? $"FLOATING ({lowest - ground:0.00} m above the ground)" : "on the ground";
        bool loaded = TileLoaded(car, out string tile);
        sb.Append($"ground {(noGround ? "none" : ground.ToString("F2"))}, lowest collider {lowest:F2}: {where}; tile {tile} {(loaded ? "loaded" : "NOT LOADED")}; kinematic {car.Body && car.Body.isKinematic}");
        usable = car.gameObject.activeInHierarchy && on > 0 && on * 2 >= all && !masked && !noGround && !buried && !floating && loaded;
        return sb.ToString();
    }
}
