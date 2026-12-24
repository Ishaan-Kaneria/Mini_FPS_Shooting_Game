using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Kesar's full-screen city map (lane D, M2; Ishaan's brief 2026-12-24), opened with M (bound by lane A through GameInput, which
/// calls <see cref="Toggle"/>). North up by default, turning with the player as an option. Zoom (buttons, wheel, <see cref="ZoomBy"/>),
/// pan (drag, <see cref="Pan"/> for keys and sticks), centre on the player; a click or tap sets a waypoint, or picks a marked place
/// within pick_px of it; the route line, the player, the personal car (ITEM-005), the destination, the shops the player can use and
/// the important places, and the street names. The same vector drawing as the minimap, built the first time the map opens.
/// Layout: <see cref="KesarMapLayout.City"/> (a handset gets its own, in millimetres).
/// It never pauses the world, locks the cursor or reads keys: lane A does (see <see cref="IsOpen"/>).
/// </summary>
public sealed class KesarCityMap : MonoBehaviour
{
    public static KesarCityMap Instance { get; private set; }
    /// <summary>True while the city map is up: lane A frees the cursor, stops mouse look and treats Escape/B as closing it.</summary>
    public static bool IsOpen => Instance != null && Instance._open;
    /// <summary>True: the city map turns with the player. The configured default (north up) until switched (this session only).</summary>
    public static bool HeadingUp { get => _headingUp ?? !KesarMapData.Settings.full.north_up_default; set => _headingUp = value; }
    static bool? _headingUp;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; _headingUp = null; }

    bool _open, _built; RectTransform _canvas, _viewport, _content, _marks, _labels; KesarMapGraphic _route, _player, _car, _dest;
    TextMeshProUGUI _info, _legend; readonly Dictionary<KesarMapLayout.Control, Button> _buttons = new Dictionary<KesarMapLayout.Control, Button>();
    readonly List<(KesarMapData.Place place, RectTransform mark)> _places = new List<(KesarMapData.Place, RectTransform)>();
    readonly List<(Vector2 at, RectTransform label)> _streets = new List<(Vector2, RectTransform)>();
    Vector2 _min, _centre, _screen; float _ppm, _minPpm; KesarRoute _routeDrawn; float _routePpm;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; if (_canvas) Destroy(_canvas.gameObject); }

    // ------------------------------------------------------------------ for lane A's input and for the buttons

    public void Toggle() { if (_open) Close(); else Open(); }
    public void Open()
    {
        var nav = KesarNavigator.Instance; if (nav == null || KesarMapData.Data == null) return;
        if (!_built) Build(); if (!_built) return;
        _open = true; _canvas.gameObject.SetActive(true); _screen = Vector2.zero; Layout();
        _centre = nav.PlayerTrue; _ppm = Mathf.Clamp(KesarMapData.Settings.full.open_px_per_m, _minPpm, KesarMapData.Settings.full.max_px_per_m);
        Refresh(true);
    }
    public void Close() { _open = false; if (_canvas) _canvas.gameObject.SetActive(false); }
    /// <summary>Zoom in (positive) or out (negative) by whole steps of zoom_step, about the view's centre.</summary>
    public void ZoomBy(float steps) { if (!_open) return; var f = KesarMapData.Settings.full; _ppm = Mathf.Clamp(_ppm * Mathf.Pow(f.zoom_step, steps), _minPpm, f.max_px_per_m); Refresh(false); }
    /// <summary>Pan by a direction (keys or a stick, -1..1 each way, screen up = up) for <paramref name="dt"/> seconds.</summary>
    public void Pan(Vector2 dir, float dt) { if (!_open || dir.sqrMagnitude < 1e-4f) return; PanPixels(dir * KesarMapData.Settings.full.pan_px_s * dt); }
    public void CentreOnPlayer() { var nav = KesarNavigator.Instance; if (nav != null) { _centre = nav.PlayerTrue; Refresh(false); } }

    internal void PanPixels(Vector2 px) { _centre -= KesarMapView.Rotate(px, -Turn()) / Mathf.Max(1e-4f, _ppm); ClampCentre(); Refresh(false); }

    internal void ClickAt(Vector2 viewPx)
    {
        var nav = KesarNavigator.Instance; if (nav == null) return; float pick = KesarMapData.Settings.full.pick_px;
        foreach (var (p, mark) in _places) if (mark.gameObject.activeSelf && Vector2.Distance(mark.anchoredPosition, viewPx) <= pick) { nav.SetPlace(p); Refresh(true); return; }
        nav.SetWaypoint(KesarMapView.FromView(viewPx, _centre, _ppm, Turn())); Refresh(true);
    }

    float Turn() { var nav = KesarNavigator.Instance; return KesarMapView.MapTurn(HeadingUp, nav != null ? nav.heading : 0f); }

    void ClampCentre() { var map = KesarMapData.Data; if (map == null) return; _centre = Vector2.Max(_min, Vector2.Min(_min + Vector2.one * map.size, _centre)); }

    // ------------------------------------------------------------------ building

    void Build()
    {
        var map = KesarMapData.Data; var cfg = KesarMapData.Settings; if (map == null) return;
        _built = true; _min = map.Min; var st = cfg.style;
        _canvas = KesarUI.Canvas(null, "Kesar City Map", 60);
        var back = KesarUI.Box(_canvas, "Backdrop", KesarUI.Ink, KesarUI.Ink); UIKit.Fill(back.rectTransform);
        var heading = KesarUI.Heading(_canvas, "CITY", "MAP"); heading.name = "Heading"; Abs(heading.rectTransform);
        var frame = KesarUI.Box(_canvas, "Viewport", st.Get("panel", KesarUI.Panel), st.Get("frame", KesarUI.Line)); _viewport = frame.rectTransform; Abs(_viewport);
        frame.raycastTarget = true; frame.gameObject.AddComponent<RectMask2D>(); frame.gameObject.AddComponent<KesarCityMapPointer>().map = this;
        _content = UIKit.Rect(_viewport, "City"); _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f); _content.pivot = Vector2.zero; _content.sizeDelta = Vector2.zero;
        KesarMapDrawing.Build(_content, map, cfg);
        _route = KesarMapGraphic.Make(_content, "Route"); _route.AtOrigin(Vector2.zero);
        _labels = UIKit.Rect(_viewport, "Street names"); _labels.anchorMin = _labels.anchorMax = new Vector2(0.5f, 0.5f); _labels.sizeDelta = Vector2.zero;
        _marks = UIKit.Rect(_viewport, "Marks"); _marks.anchorMin = _marks.anchorMax = new Vector2(0.5f, 0.5f); _marks.sizeDelta = Vector2.zero;
        foreach (var s in map.streets)
        {
            if (s.pts.Length < 4) continue; int k = (s.pts.Length / 2) / 2 * 2; var at = new Vector2(s.pts[Mathf.Min(k, s.pts.Length - 2)], s.pts[Mathf.Min(k, s.pts.Length - 2) + 1]);
            var t = KesarMapView.Label(_labels, s.name, s.name.ToUpperInvariant(), st.street_label_size, st.Get("muted", KesarUI.Muted)); _streets.Add((at, t.rectTransform));
        }
        foreach (var p in KesarMapData.Places())
        {
            var icon = cfg.IconFor(string.IsNullOrEmpty(p.kindName) ? p.kind.ToString().ToLowerInvariant() : p.kindName);
            var col = st.Get(icon.colour, KesarUI.Ivory);
            var g = KesarMapView.Pin(_marks, "Place " + p.slot, icon.size, col, KesarUI.Ink);
            var gl = KesarMapView.Label(g.rectTransform, "Glyph", icon.glyph, Mathf.Max(10f, icon.size * 0.8f), KesarUI.Ink, true); gl.rectTransform.sizeDelta = Vector2.one * icon.size;
            var t = KesarMapView.Label(g.rectTransform, "Name", p.label, st.small_label_size, st.Get("text", KesarUI.Ivory));
            t.rectTransform.anchoredPosition = new Vector2(0f, 18f); t.rectTransform.sizeDelta = new Vector2(320f, 24f);
            _places.Add((p, g.rectTransform));
        }
        _dest = KesarMapView.Pin(_marks, "Destination", 20f, st.Get("destination", KesarUI.Amber), KesarUI.Ink);
        _car = KesarMapView.Car(_marks, "Personal car (ITEM-005)", 26f, st.Get(cfg.IconFor("owned_vehicle").colour, st.Get("car", KesarUI.Mint)), KesarUI.Ink);
        _player = KesarMapView.Arrow(_marks, "Player", 24f, st.Get("player", KesarUI.Ivory), KesarUI.Ink);
        var panel = KesarUI.Box(_canvas, "Panel", st.Get("panel", KesarUI.Panel), st.Get("frame", KesarUI.Line)); Abs(panel.rectTransform);
        _info = KesarMapView.Label(_canvas, "Info", "", st.label_size, st.Get("text", KesarUI.Ivory)); _info.alignment = TextAlignmentOptions.TopLeft; _info.textWrappingMode = TextWrappingModes.Normal; Abs(_info.rectTransform);
        _legend = KesarMapView.Label(_canvas, "Legend", Legend(st), st.small_label_size, st.Get("muted", KesarUI.Muted)); _legend.alignment = TextAlignmentOptions.BottomLeft; _legend.textWrappingMode = TextWrappingModes.Normal; Abs(_legend.rectTransform);
        void B(KesarMapLayout.Control id, string caption, System.Action on) { var b = KesarUI.Button(_canvas, id.ToString(), caption, "", on); Abs((RectTransform)b.transform); _buttons[id] = b; }
        B(KesarMapLayout.Control.ZoomOut, "ZOOM -", () => ZoomBy(-1)); B(KesarMapLayout.Control.ZoomIn, "ZOOM +", () => ZoomBy(1));
        B(KesarMapLayout.Control.Centre, "CENTRE", CentreOnPlayer); B(KesarMapLayout.Control.Waypoint, "WAYPOINT", WaypointButton);
        B(KesarMapLayout.Control.MinimapTurn, "", () => { KesarMinimap.HeadingUp = !KesarMinimap.HeadingUp; Refresh(true); });
        B(KesarMapLayout.Control.FullTurn, "", () => { HeadingUp = !HeadingUp; Refresh(true); });
        B(KesarMapLayout.Control.Close, "CLOSE", Close);
        _canvas.gameObject.SetActive(false);
    }

    static string Legend(KesarMapData.Style st)
    {
        string Dot(string name, Color fb) => $"<color={KesarUI.Hex(st.Get(name, fb))}>[#]</color>";
        return $"{Dot("place_home", KesarUI.Mint)} Home   {Dot("place_shop", KesarUI.Ivory)} Shop   {Dot("place_police", KesarUI.Line)} Police\n" +
               $"{Dot("place_landmark", KesarUI.Muted)} Landmark   {Dot("car", KesarUI.Mint)} Your car   {Dot("destination", KesarUI.Amber)} Destination\n" +
               $"{Dot("road_pedestrian_only", KesarUI.Muted)} Walking only (no driving routes)\n" +
               $"{Dot("plot_accessible", KesarUI.Line)} Open to you   {Dot("plot_closed", KesarUI.Muted)} Closed   {Dot("plot_coming_soon", KesarUI.Muted)} Coming soon";
    }

    void WaypointButton() { var nav = KesarNavigator.Instance; if (nav == null) return; if (nav.HasWaypoint) nav.ClearWaypoint(); else nav.SetWaypoint(_centre); Refresh(true); }

    static void Abs(RectTransform r) { r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; var le = r.GetComponent<LayoutElement>(); if (le) le.ignoreLayout = true; }
    static void Put(Component c, Rect r) { var t = (RectTransform)c.transform; t.anchoredPosition = r.position; t.sizeDelta = r.size; }

    void Layout()
    {
        var screen = new Vector2(Screen.width, Screen.height); if (screen == _screen) return; _screen = screen;
        float scale = KesarMapLayout.CanvasScale(screen); var canvas = KesarMapLayout.CanvasSize(screen);
        var l = KesarMapLayout.City(canvas, scale, Screen.dpi > 1f ? Screen.dpi : 160f, KesarUI.Touch, KesarMapData.Settings.full);
        Put(_canvas.Find("Heading"), l.heading); Put(_viewport, l.viewport); Put(_canvas.Find("Panel"), l.panel);
        Put(_info, new Rect(l.info.x + 16f, l.info.y + 8f, l.info.width - 32f, l.info.height - 16f));
        Put(_legend, new Rect(l.legend.x + 16f, l.legend.y + 12f, l.legend.width - 32f, l.legend.height - 24f));
        foreach (var (id, r) in l.controls) if (_buttons.TryGetValue(id, out var b)) Put(b, r);
        var map = KesarMapData.Data; _minPpm = Mathf.Min(l.viewport.width, l.viewport.height) / Mathf.Max(1f, map.size);
        _ppm = Mathf.Max(_ppm, _minPpm);
    }

    // ------------------------------------------------------------------ every frame while open

    void LateUpdate() { if (!_open) return; if (KesarNavigator.Instance == null) { Close(); return; } Layout(); Refresh(false); }

    void Refresh(bool texts)
    {
        var nav = KesarNavigator.Instance; if (nav == null || !_built) return; var cfg = KesarMapData.Settings; float turn = Turn();
        _content.localScale = new Vector3(_ppm, _ppm, 1f); _content.localRotation = Quaternion.Euler(0f, 0f, turn);
        _content.anchoredPosition = KesarMapView.Rotate(-(_centre - _min) * _ppm, turn);
        var tr = nav.tracker; var r = tr.HasDestination ? tr.Route : null;
        if (r != _routeDrawn || Mathf.Abs(_ppm - _routePpm) > _routePpm * 0.1f || texts)
        { KesarMapView.DrawRoute(_route, r, _min, cfg.route.line_px_full * 0.5f / _ppm, cfg.style.Get("route", KesarUI.Amber), tr.AlongM); _routeDrawn = r; _routePpm = _ppm; }
        var half = _viewport.rect.size * 0.5f;
        bool In(Vector2 v, float pad) => Mathf.Abs(v.x) <= half.x + pad && Mathf.Abs(v.y) <= half.y + pad;
        void Set(RectTransform m, bool on, Vector2 at, float rot) { var v = KesarMapView.ToView(at, _centre, _ppm, turn); on &= In(v, 20f); if (m.gameObject.activeSelf != on) m.gameObject.SetActive(on); if (on) { m.anchoredPosition = v; m.localRotation = Quaternion.Euler(0f, 0f, rot); } }
        Set(_player.rectTransform, true, nav.PlayerTrue, KesarMapView.MarkerRotation(nav.heading, turn));
        bool car = nav.PersonalVehicleAt(out var carAt, out float yaw) && !nav.InPersonalVehicle; Set(_car.rectTransform, car, carAt, KesarMapView.MarkerRotation(yaw, turn));
        Set(_dest.rectTransform, tr.HasDestination && !tr.Arrived, tr.ViaParking && !tr.AtParking ? tr.ParkingAt : tr.Destination, 0f);
        foreach (var (p, m) in _places) Set(m, true, p.at, 0f);
        bool names = _ppm >= _minPpm * 1.4f; foreach (var (at, l) in _streets) Set(l, names, at, 0f);
        if (!texts && Time.frameCount % 10 != 0) return;
        string mode = nav.Mode == KesarRouteGraph.Mode.Drive ? "Driving" : "Walking";
        _info.text = !tr.HasDestination ? $"{mode}. Click or tap the map to set a waypoint." :
            tr.Arrived ? $"{nav.DestinationName}: you are here." :
            r == null ? $"{nav.DestinationName}\nNo {mode.ToLowerInvariant()} route found." :
            tr.ViaParking ? $"{nav.DestinationName}\nDrive to {tr.ParkingLabel}, park, then walk. {KesarMapView.Distance(tr.RemainingM)}" :
            $"{nav.DestinationName}\n{KesarMapView.Distance(tr.RemainingM)}, {mode.ToLowerInvariant()}";
        Caption(KesarMapLayout.Control.Waypoint, nav.HasWaypoint ? "CLEAR WAYPOINT" : "WAYPOINT HERE");
        Caption(KesarMapLayout.Control.MinimapTurn, KesarMinimap.HeadingUp ? "MINIMAP: TURNS" : "MINIMAP: NORTH");
        Caption(KesarMapLayout.Control.FullTurn, HeadingUp ? "MAP: TURNS" : "MAP: NORTH UP");
    }

    void Caption(KesarMapLayout.Control id, string text) { if (_buttons.TryGetValue(id, out var b)) { var t = b.GetComponentInChildren<TextMeshProUGUI>(); if (t && t.text != text) t.text = text; } }
}

/// <summary>Drag to pan, wheel to zoom, click or tap (without dragging) to set a waypoint, on the city map's viewport.</summary>
public sealed class KesarCityMapPointer : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
{
    public KesarCityMap map; bool _dragged;
    RectTransform Rt => (RectTransform)transform;
    public void OnBeginDrag(PointerEventData e) => _dragged = true;
    public void OnDrag(PointerEventData e) { if (map) map.PanPixels(e.delta / Mathf.Max(1e-4f, Scale())); }
    public void OnEndDrag(PointerEventData e) { }
    public void OnScroll(PointerEventData e) { if (map) map.ZoomBy(Mathf.Sign(e.scrollDelta.y)); }
    public void OnPointerClick(PointerEventData e)
    {
        if (_dragged) { _dragged = false; return; }
        if (map && RectTransformUtility.ScreenPointToLocalPointInRectangle(Rt, e.position, e.pressEventCamera, out var local)) map.ClickAt(local - Rt.rect.center);
    }
    float Scale() { var c = GetComponentInParent<Canvas>(); return c ? c.scaleFactor : 1f; }
}
