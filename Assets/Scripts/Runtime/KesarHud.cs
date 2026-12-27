using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What is on the picture while playing: the tracked job, the day and the money, the speed while driving, the centre mark, the prompt, the
/// destination marker, and the tips. It reads the owners (jobs, clock, credits, car, the interaction resolver) and writes a text only when it
/// changed. What the game cannot do yet (health, stamina, weapons, wanted) is not drawn at all until its owner is in the game.
/// </summary>
public sealed class KesarHud : MonoBehaviour
{
    KesarPlayer _player; RectTransform _canvas; Canvas _c; KesarJobs _jobs; bool _dirty = true, _welcome;
    RectTransform _card, _cardBody, _clockChip, _moneyChip, _speed, _hint, _prompt, _marker, _arrow, _cross, _legal; TextMeshProUGUI _title, _line, _far, _clock, _money, _fps, _kmh, _gear, _place, _metres, _promptText, _promptWhy, _kindText; FlatRect _promptBox; Image _promptIcon, _arrowIcon; RectTransform _promptKey;
    InputScheme _scheme;
    float _next, _nextWalk, _fpsNext; int _frames; string _promptSaid; long _minute = -1, _coins = long.MinValue; int _kmhSaid = -1, _gearSaid = -99, _walk = -1; string _placeSaid;
    public bool Tracking { get; set; } = true;
    /// <summary>The prompt as shown (tests).</summary>
    public string PromptShown => _prompt && _prompt.gameObject.activeSelf ? _promptText.text : "";
    public bool SpeedShown => _speed && _speed.gameObject.activeInHierarchy;
    public bool Visible => _c && _c.enabled;
    public RectTransform Canvas => _canvas;

    public void Attach(KesarPlayer p) { _player = p; _jobs = null; Rebuild(); KesarCredits.Changed += Dirty; }
    public void Detach()
    {
        KesarCredits.Changed -= Dirty; if (_jobs) { _jobs.Updated -= Dirty; _jobs.Confirmed -= Confirmed; _jobs.EndingChanged -= Ending; } _jobs = null; _player = null; if (_canvas) Destroy(_canvas.gameObject); _canvas = null; _c = null;
    }
    void OnDestroy() => Detach();
    void Dirty() => _dirty = true;
    void Confirmed(string line) => KesarScreens.Say(line.StartsWith("Delivered") ? KesarNotice.Kind.Money : KesarNotice.Kind.Job, "", line, 5f, null, 5);
    void Ending(bool on) { if (on) KesarScreens.Instance.Open(new KesarEndingScreen()); }

    /// <summary>Just arrived in the world.</summary>
    public void Welcome() { _welcome = true; }

    public void Refresh() { if (_canvas) Rebuild(); }

    public void Rebuild()
    {
        if (!_player) return; if (_canvas) { _canvas.gameObject.SetActive(false); Destroy(_canvas.gameObject); } var d = KesarSettings.D;
        _canvas = KesarUI.Canvas(transform, "Kesar HUD", 35); _c = _canvas.GetComponent<Canvas>(); _canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080) / Mathf.Clamp(d.uiScale * d.hudScale, 0.6f, 1.6f); _canvas.GetComponent<GraphicRaycaster>().enabled = false;
        var ui = KesarScreens.Instance; _c.enabled = KesarScreens.Shown && !ui.Busy && !ui.Stack.Any(s => s.Covers) && ui.Stack.Count == 0; _minute = -1; _coins = long.MinValue; _kmhSaid = -1; _gearSaid = -99; _walk = -1; _promptSaid = null; _placeSaid = null; _dirty = true;
        var fill = KesarUI.Panel; fill.a = d.hudOpacity;

        // top left: the tracked job
        var c = KesarUI.Box(_canvas, "Job", fill, KesarUI.Line); _card = KesarUI.Pin(c.rectTransform, 0, 1, 28, -28, 470); UIKit.Column(c, 6f, new RectOffset(20, 20, 14, 16)); KesarUI.Fit(c, false, true);
        var head = KesarUI.Rect(_card, "Head"); UIKit.Row(head, 12f); KesarUI.Sprite(head, "Icon", KesarSprites.Get("bag"), 30); _title = KesarUI.Line1(head, "Title", "", KesarUI.Role.Body, KesarUI.Mint); UIKit.Size(_title, flexWidth: 1); if (!KesarUI.Touch) KesarUI.Chip(head, KesarKeys.Label(KesarKeys.Mission));
        _cardBody = KesarUI.Rect(_card, "Body"); UIKit.Column(_cardBody, 6f); _line = KesarUI.Text(_cardBody, "Line", "", KesarUI.Role.Body); _far = KesarUI.Text(_cardBody, "Far", "", KesarUI.Role.Small);

        // top right: the day, the money
        var tr = KesarUI.Rect(_canvas, "Top right"); KesarUI.Pin(tr, 1, 1, -28, -28); UIKit.Column(tr, 8f, null, TextAnchor.UpperRight).childForceExpandWidth = false; KesarUI.Fit(tr, true, true);
        _clockChip = Tag(tr, "clock", fill, out _clock); _moneyChip = Tag(tr, "coins", fill, out _money); if (d.fpsCounter) Tag(tr, "chart", fill, out _fps); else _fps = null; _frames = 0; _fpsNext = Time.unscaledTime + 1f;

        // bottom right: the car, or the way to the dashboard
        var br = KesarUI.Rect(_canvas, "Bottom right"); KesarUI.Pin(br, 1, 0, -28, 28); UIKit.Column(br, 10f, null, TextAnchor.LowerRight).childForceExpandWidth = false; KesarUI.Fit(br, true, true);
        var sp = KesarUI.Box(br, "Speed", fill, KesarUI.Line); _speed = sp.rectTransform; UIKit.Column(sp, 2f, new RectOffset(26, 26, 14, 16)); UIKit.Size(sp, width: 330); KesarUI.Fit(sp, false, true);
        var row = KesarUI.Rect(_speed, "Row"); UIKit.Row(row, 12f, null, TextAnchor.LowerLeft); _kmh = KesarUI.Text(row, "Kmh", "0", KesarUI.Role.Title, KesarUI.Ivory); _kmh.fontSize = 62; _kmh.enableAutoSizing = false; UIKit.Size(_kmh, width: 130); KesarUI.Text(row, "Unit", "km/h", KesarUI.Role.Body, KesarUI.Muted); UIKit.Size(KesarUI.Rect(row, "Gap"), flexWidth: 1); _gear = KesarUI.Text(row, "Gear", "", KesarUI.Role.Head, KesarUI.Mint);
        _place = KesarUI.Line1(_speed, "Road", "", KesarUI.Role.Small);
        var hint = KesarUI.Rect(br, "Hint"); _hint = hint; UIKit.Row(hint, 10f, null, TextAnchor.MiddleRight); KesarUI.Fit(hint, true, true); if (!KesarUI.Touch) KesarUI.Chip(hint, KesarKeys.Label(KesarKeys.Dashboard)); Shadowed(KesarUI.Text(hint, "Word", KesarText.T("Dashboard"), KesarUI.Role.Body, KesarUI.Ivory));

        // the centre mark
        _cross = KesarUI.Rect(_canvas, "Centre"); KesarUI.Pin(_cross, 0.5f, 0.5f, 0, 0, 40, 40); var col = d.crosshairColour switch { 1 => KesarUI.Mint, 2 => new Color(0.03f, 0.04f, 0.08f, 1f), _ => KesarUI.Ivory }; float z = d.crosshairSize;
        if (d.crosshair == 1) Mark(0, 0, 6 * z, 6 * z, col); else if (d.crosshair == 2) { Mark(-10 * z, 0, 8 * z, 3 * z, col); Mark(10 * z, 0, 8 * z, 3 * z, col); Mark(0, 10 * z, 3 * z, 8 * z, col); Mark(0, -10 * z, 3 * z, 8 * z, col); }

        // the prompt: what is there, what the key does, or why it does not
        var pf = KesarUI.Panel; pf.a = 0.94f; _promptBox = KesarUI.Box(_canvas, "Prompt", pf, KesarUI.Mint); _prompt = KesarUI.Pin(_promptBox.rectTransform, 0.5f, 0f, 0, 190); _prompt.localScale = Vector3.one * d.promptSize; UIKit.Row(_promptBox, 18f, new RectOffset(20, 26, 12, 12)); KesarUI.Fit(_promptBox, true, true); KesarUI.Corners(_prompt, KesarUI.Mint, 14, 4);
        _promptIcon = KesarUI.Sprite(_prompt, "Icon", KesarSprites.Get("house"), 40); var w = KesarUI.Rect(_prompt, "Words"); UIKit.Column(w, 0f); _kindText = KesarUI.Text(w, "Kind", "", KesarUI.Role.Small); _promptText = KesarUI.Text(w, "Do", "", KesarUI.Role.Body, KesarUI.Ivory); _promptWhy = KesarUI.Text(w, "Why", "", KesarUI.Role.Small, KesarUI.Amber); foreach (var t in new[] { _kindText, _promptText, _promptWhy }) t.textWrappingMode = TextWrappingModes.NoWrap;
        _promptKey = (RectTransform)KesarUI.Chip(_prompt, KesarUI.KeyOf(GameAction.Interact)).transform; _promptKey.SetSiblingIndex(0); _prompt.gameObject.SetActive(false);

        // where to go
        _marker = KesarUI.Rect(_canvas, "Marker"); KesarUI.Pin(_marker, 0.5f, 0.5f, 0, 0, 110, 80); var pin = KesarUI.Sprite(_marker, "Pin", KesarSprites.Get("pin"), 40); KesarUI.Pin(pin.rectTransform, 0.5f, 0.5f, 0, 14, 40, 40); _metres = KesarUI.Text(_marker, "Metres", "", KesarUI.Role.Small, KesarUI.Ivory); Shadowed(_metres); _metres.alignment = TextAlignmentOptions.Center; KesarUI.Pin(_metres.rectTransform, 0.5f, 0.5f, 0, -22, 110, 30);
        _arrowIcon = KesarUI.Sprite(_marker, "Arrow", KesarSprites.Get("play"), 24); _arrow = KesarUI.Pin(_arrowIcon.rectTransform, 0.5f, 0.5f, 0, 52, 24, 24); _marker.gameObject.SetActive(false);
        _scheme = GameInput.Scheme; LateUpdate();
    }

    RectTransform Tag(RectTransform parent, string icon, Color fill, out TextMeshProUGUI t)
    {
        var b = KesarUI.Box(parent, "Tag " + icon, fill, KesarUI.Line); UIKit.Row(b, 12f, new RectOffset(16, 18, 7, 7)); KesarUI.Fit(b, true, true); KesarUI.Sprite(b.rectTransform, "Icon", KesarSprites.Get(icon), 28); t = KesarUI.Text(b.rectTransform, "Text", "", KesarUI.Role.Body, KesarUI.Ivory); t.textWrappingMode = TextWrappingModes.NoWrap; return b.rectTransform;
    }
    void Mark(float x, float y, float w, float h, Color c) { var b = KesarUI.Box(_cross, "Mark", c, KesarUI.Ink); b.borderPixels = 1f; KesarUI.Pin(b.rectTransform, 0.5f, 0.5f, x, y, w + 2, h + 2); }
    static TextMeshProUGUI Shadowed(TextMeshProUGUI t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.85f); s.effectDistance = new Vector2(2, -2); t.textWrappingMode = TextWrappingModes.NoWrap; return t; }
    static void On(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }

    void LateUpdate()
    {
        if (!_player || !_c) return;
        if (!_jobs && KesarJobs.Instance) { _jobs = KesarJobs.Instance; _jobs.Updated += Dirty; _jobs.Confirmed += Confirmed; _jobs.EndingChanged += Ending; _dirty = true; }
        var d = KesarSettings.D; if (!_c.enabled) return;
        if (_scheme != GameInput.Scheme) { _scheme = GameInput.Scheme; Rebuild(); return; }     // the key pictures follow what is in the hands
        if (GameInput.KeyPressed(KesarKeys.Get(KesarKeys.Mission)) && KesarScreens.Instance.Stack.Count == 0) { d.missionOpen = !d.missionOpen; KesarScreens.Sfx(UISfx.Sound.Toggle); _dirty = true; }
        if (_dirty) { _dirty = false; Job(d); }
        Prompt(); Marker(d);
        if (_fps) { _frames++; if (Time.unscaledTime >= _fpsNext) { _fps.SetText("{0} fps", Mathf.Round(_frames / (Time.unscaledTime - _fpsNext + 1f))); _frames = 0; _fpsNext = Time.unscaledTime + 1f; } }
        if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.1f;

        var ck = KesarClock.Instance; On(_clockChip, d.hud && d.clock && ck); if (ck && d.clock) { long m = (long)(ck.GameDay * 1440.0); if (m != _minute) { _minute = m; _clock.text = KesarText.DayAndTime(ck.GameDay); } }
        On(_moneyChip, d.hud && d.money); if (d.money) { long b = KesarCredits.Balance; if (b != _coins) { _coins = b; _money.text = KesarText.Money(b); } }
        var car = DrivableCar.Driving; bool drives = car && car.Seated; On(_speed, d.hud && d.speed && drives); On(_hint, d.hud && d.dashHint && !drives); On(_cross, !drives);
        if (drives && d.speed)
        {
            int k = Mathf.RoundToInt(car.Kmh); if (k != _kmhSaid) { _kmhSaid = k; _kmh.SetText("{0}", k); } int g = car.Gear; if (g != _gearSaid) { _gearSaid = g; _gear.text = g == 0 ? "R" : g.ToString(); }
            if (Time.frameCount % 5 == 0 || _placeSaid == null) { var at = WorldStreamer.ToTrue(car.transform.position); var f = car.transform.forward; var r = KesarRoads.At(new Vector2(at.x, at.z), new Vector2(f.x, f.z)); string s = r == null ? KesarText.T("Off the road") : KesarRoads.LimitsKnown && KesarRoads.LimitKmh(r.road) > 0f ? KesarText.T("{0} · limit {1}", r.name, KesarRoads.LimitKmh(r.road)) : r.name; if (s != _placeSaid) { _placeSaid = s; _place.text = s; } }
        }
        Tips(d, drives);
    }

    void Job(KesarSettings.Data d)
    {
        string t = "", l = ""; if (_jobs) _jobs.Objective(out t, out l); bool on = d.hud && d.mission && Tracking && t != "";
        On(_card, on); if (!on) return; _title.text = KesarText.T(t); _line.text = KesarText.T(l); On(_cardBody, d.missionOpen); _walk = -1;
    }

    void Prompt()
    {
        string s = _player.PromptText; if (s == _promptSaid) return; _promptSaid = s; bool on = !string.IsNullOrEmpty(s); On(_prompt, on); if (!on) return;
        // what the resolver chose, or the thing in reach that says why it cannot be used
        var best = _player.Interact.Best; if (best == null) foreach (var x in _player.Interact.All) if (x.showWhenUnavailable && x.visible && x.inReach && !string.IsNullOrEmpty(x.prompt)) { best = x; break; }
        var k = best?.kind ?? KesarInteract.Kind.Hint; bool can = best?.Available ?? false; string why = best?.reason ?? "", say = best?.prompt ?? s;
        _promptIcon.sprite = KesarSprites.Get(k switch { KesarInteract.Kind.Door => "house", KesarInteract.Kind.Car => "car", KesarInteract.Kind.Buy => "tiffin", KesarInteract.Kind.Finish => "house", KesarInteract.Kind.Hint => "info", _ => "bag" });
        _kindText.text = KesarText.T(k switch { KesarInteract.Kind.Door => "Door", KesarInteract.Kind.Car => "Vehicle", KesarInteract.Kind.Collect => "Pick up", KesarInteract.Kind.Deliver => "Delivery", KesarInteract.Kind.Buy => "Buy", KesarInteract.Kind.Finish => "Home", _ => "Note" });
        _promptText.text = KesarText.T(say); On(_promptKey, can && !KesarUI.Touch); _promptWhy.gameObject.SetActive(!can && why.Length > 0 && !say.Contains(why)); _promptWhy.text = why; _promptBox.borderColor = can ? KesarUI.Mint : KesarUI.Amber;
    }

    void Marker(KesarSettings.Data d)
    {
        var p = _jobs && Tracking && d.marker && d.hud ? _jobs.Target() : null; var eye = _player.eye; bool on = p?.at != null && eye; On(_marker, on); if (!on) return;
        var at = KesarJobs.Local(p) + Vector3.up * 1.2f; var s = eye.WorldToScreenPoint(at); bool behind = s.z < 0f; if (behind) { s.x = Screen.width - s.x; s.y = Screen.height - s.y; }
        float px = Screen.height * 0.07f; var v = new Vector2(s.x, s.y); bool edge = behind || v.x < px || v.x > Screen.width - px || v.y < px || v.y > Screen.height - px;
        var c = new Vector2(Screen.width, Screen.height) * 0.5f; var dir = v - c; if (behind && dir.sqrMagnitude < 1f) dir = Vector2.down;
        // kept on screen: a target behind or to the side sits at the edge, on its own side, with an arrow that way
        if (edge) { float k = Mathf.Min((c.x - px) / Mathf.Max(1e-3f, Mathf.Abs(dir.x)), (c.y - px) / Mathf.Max(1e-3f, Mathf.Abs(dir.y))); v = c + dir * k; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, v, null, out var local); _marker.anchoredPosition = local; On(_arrow, edge);
        if (edge) { var n = dir.normalized; _arrow.anchoredPosition = new Vector2(n.x * 52f, 14f + n.y * 46f); _arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg); }
        if (Time.unscaledTime < _nextWalk) return; _nextWalk = Time.unscaledTime + 0.25f; int m = Mathf.RoundToInt(_jobs.WalkingMetres); if (m == _walk) return; _walk = m; _metres.text = KesarText.Metres(m); _far.text = KesarText.T("{0} on foot", KesarText.Metres(m));
    }

    // ---------------------------------------------------------------- tips: each once, only when it can be used

    void Tips(KesarSettings.Data d, bool drives)
    {
        if (!d.tips || KesarSave.Placing) return; string K(string f) => KesarKeys.Label(f);
        if (_welcome) { _welcome = false; if (Tip("walk", KesarText.T("{0} {1} {2} {3} to walk, {4} to run. {5} opens the dashboard, Esc pauses.", K("altForward"), K("altLeft"), K("altBack"), K("altRight"), K("sprintKey"), K(KesarKeys.Dashboard)), 9f)) return; }
        var b = _player.Interact.Best;
        if (b is { } x && x.Available) { if (x.kind == KesarInteract.Kind.Door && Tip("door", KesarText.T("{0} opens and closes doors.", K("interact")), 5f)) return; if (x.kind == KesarInteract.Kind.Collect && Tip("collect", KesarText.T("Collect the parcel, then follow the marker to its house."), 6f)) return; }
        if (drives) Tip("drive", KesarText.T("{0} and {1} drive and brake, {2} is the handbrake, {3} sounds the horn, {4} changes the view, {5} gets out.", K("altForward"), K("altBack"), K("jump"), K("horn"), K("carView"), K("interact")), 9f);
    }

    static bool Tip(string id, string text, float s) { var seen = KesarSettings.D.tipsSeen; if (seen.Contains(id)) return false; seen.Add(id); KesarSettings.Save(); KesarScreens.Say(KesarNotice.Kind.Info, KesarText.T("Tip"), text, s, "tip." + id, 1); return true; }
}
