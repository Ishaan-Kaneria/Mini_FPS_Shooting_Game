using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kesar's corner minimap (lane D, M2; Ishaan's brief 2026-12-24): the static city drawn once from vector data
/// (<see cref="KesarMapDrawing"/>, no second camera), moved, turned and scaled each frame; the player's arrow in the middle; the
/// route line from where the player has got to; the destination and the personal car (ITEM-005) held at the frame's edge when
/// they are off it; a line of text under it (where to, how far). It turns with the player by default (heading up), north up as
/// an option (<see cref="HeadingUp"/>, switched on the city map). It reads only <see cref="KesarNavigator"/>; it decides nothing.
/// </summary>
public sealed class KesarMinimap : MonoBehaviour
{
    public static KesarMinimap Instance { get; private set; }
    /// <summary>True: the minimap turns with the player. The configured default until the player switches it (this session only).</summary>
    public static bool HeadingUp { get => _headingUp ?? KesarMapData.Settings.minimap.heading_up_default; set => _headingUp = value; }
    static bool? _headingUp;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; _headingUp = null; }

    RectTransform _canvas, _frame, _view, _content, _marks; KesarMapGraphic _route, _player, _car, _dest; TextMeshProUGUI _line, _north;
    FlatRect _box; Vector2 _min; float _routePpm = -1f, _routeAlong = -1f; KesarRoute _routeDrawn; Vector2 _screen; bool _built;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; if (_canvas) Destroy(_canvas.gameObject); }

    void Build()
    {
        var map = KesarMapData.Data; var cfg = KesarMapData.Settings; if (map == null) return;
        _built = true; _min = map.Min;
        _canvas = KesarUI.Canvas(null, "Kesar Minimap", 30); _canvas.GetComponent<GraphicRaycaster>().enabled = false;
        _box = KesarUI.Box(_canvas, "Frame", cfg.style.Get("panel", KesarUI.Panel), cfg.style.Get("frame", KesarUI.Line)); _frame = _box.rectTransform;
        _frame.anchorMin = _frame.anchorMax = _frame.pivot = Vector2.zero;
        _view = UIKit.Rect(_frame, "View"); UIKit.Fill(_view, KesarUI.Border, KesarUI.Border, KesarUI.Border, KesarUI.Border); _view.gameObject.AddComponent<RectMask2D>();
        _content = UIKit.Rect(_view, "City"); _content.anchorMin = _content.anchorMax = new Vector2(0.5f, 0.5f); _content.pivot = Vector2.zero; _content.sizeDelta = Vector2.zero;
        KesarMapDrawing.Build(_content, map, cfg);
        _route = KesarMapGraphic.Make(_content, "Route"); _route.AtOrigin(Vector2.zero);
        _marks = UIKit.Rect(_view, "Marks"); _marks.anchorMin = _marks.anchorMax = new Vector2(0.5f, 0.5f); _marks.sizeDelta = Vector2.zero;
        _dest = KesarMapView.Pin(_marks, "Destination", 16f, cfg.style.Get("destination", KesarUI.Amber), KesarUI.Ink);
        _car = KesarMapView.Car(_marks, "Personal car (ITEM-005)", 22f, cfg.style.Get("car", KesarUI.Mint), KesarUI.Ink);
        _player = KesarMapView.Arrow(_marks, "Player", 20f, cfg.style.Get("player", KesarUI.Ivory), KesarUI.Ink);
        _north = KesarMapView.Label(_marks, "North", "N", cfg.style.small_label_size, cfg.style.Get("text", KesarUI.Ivory), true);
        _line = KesarMapView.Label(_canvas, "Where to", "", cfg.style.label_size, cfg.style.Get("text", KesarUI.Ivory));
        _line.rectTransform.anchorMin = _line.rectTransform.anchorMax = _line.rectTransform.pivot = Vector2.zero; _line.alignment = TextAlignmentOptions.Right;
        _screen = Vector2.zero;
    }

    void Layout()
    {
        var screen = new Vector2(Screen.width, Screen.height); if (screen == _screen) return; _screen = screen;
        float scale = KesarMapLayout.CanvasScale(screen); var canvas = KesarMapLayout.CanvasSize(screen);
        var m = KesarMapLayout.Minimap(canvas, scale, Screen.dpi > 1f ? Screen.dpi : 160f, KesarUI.Touch, KesarMapData.Settings.minimap);
        _frame.anchoredPosition = m.frame.position; _frame.sizeDelta = m.frame.size;
        _line.rectTransform.anchoredPosition = m.line.position; _line.rectTransform.sizeDelta = m.line.size;
    }

    void LateUpdate()
    {
        var nav = KesarNavigator.Instance;
        if (!_built) { if (nav == null) return; Build(); if (!_built) { enabled = false; return; } }
        bool show = nav != null && !KesarCityMap.IsOpen; if (_canvas.gameObject.activeSelf != show) _canvas.gameObject.SetActive(show); if (!show) return;
        Layout();
        var cfg = KesarMapData.Settings; float half = _view.rect.width * 0.5f; if (half < 1f) return;
        float radius = KesarMapView.MiniRadius(cfg.minimap, nav.Mode == KesarRouteGraph.Mode.Drive, nav.SpeedKmh);
        float ppm = half / Mathf.Max(10f, radius); float turn = KesarMapView.MapTurn(HeadingUp, nav.heading);
        _content.localScale = new Vector3(ppm, ppm, 1f); _content.localRotation = Quaternion.Euler(0f, 0f, turn);
        _content.anchoredPosition = KesarMapView.Rotate(-(nav.PlayerTrue - _min) * ppm, turn);
        _player.rectTransform.localRotation = Quaternion.Euler(0f, 0f, KesarMapView.MarkerRotation(nav.heading, turn));
        _north.rectTransform.anchoredPosition = KesarMapView.HoldInFrame(KesarMapView.Rotate(Vector2.up * half * 2f, turn), half, 12f, out _);
        _north.gameObject.SetActive(HeadingUp);
        var tr = nav.tracker; var r = tr.HasDestination ? tr.Route : null;
        if (r != _routeDrawn || Mathf.Abs(ppm - _routePpm) > _routePpm * 0.15f || tr.AlongM - _routeAlong > 4f / ppm + 2f || r == null && _routeDrawn != null)
        {
            KesarMapView.DrawRoute(_route, r, _min, cfg.route.line_px * 0.5f / ppm, cfg.style.Get("route", KesarUI.Amber), tr.AlongM);
            _routeDrawn = r; _routePpm = ppm; _routeAlong = tr.AlongM;
        }
        Place(_dest, tr.HasDestination && !tr.Arrived, tr.ViaParking && !tr.AtParking ? tr.ParkingAt : tr.Destination, nav.PlayerTrue, ppm, turn, half, 0f);
        bool car = nav.PersonalVehicleAt(out var carAt, out float carYaw) && !nav.InPersonalVehicle;
        Place(_car, car, carAt, nav.PlayerTrue, ppm, turn, half, KesarMapView.MarkerRotation(carYaw, turn));
        _line.text = !tr.HasDestination ? "" : tr.Arrived ? $"{nav.DestinationName}: here" :
            tr.AtParking ? $"Park here, then walk to {nav.DestinationName}" :
            tr.ViaParking ? $"Park at {tr.ParkingLabel}, then walk  {KesarMapView.Distance(tr.RemainingM)}" :
            $"{nav.DestinationName}  {KesarMapView.Distance(tr.RemainingM)}{(r == null ? "  (no route)" : "")}";
    }

    static void Place(KesarMapGraphic g, bool on, Vector2 at, Vector2 centre, float ppm, float turn, float half, float rot)
    {
        if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on); if (!on) return;
        g.rectTransform.anchoredPosition = KesarMapView.HoldInFrame(KesarMapView.ToView(at, centre, ppm, turn), half, 12f, out _);
        g.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
    }
}
