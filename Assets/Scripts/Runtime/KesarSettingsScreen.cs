using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The one settings screen, opened from the menu and from the pause. It is made from <see cref="KesarSettings.All"/> and knows no setting by name.
/// A change is seen at once; it is kept when the player says Keep, and undone when they say Undo. The window's mode and size wait for Keep, and
/// go back by themselves after 15 s if nobody confirms the new picture.
/// </summary>
public sealed class KesarSettingsScreen : KesarScreen
{
    string _cat = KesarSettings.Categories[0], _search = ""; RectTransform _list, _side; KesarSetting _on; readonly Dictionary<string, float> _waiting = new Dictionary<string, float>(); Dictionary<string, float> _before;
    readonly List<KesarValueRow> _rows = new List<KesarValueRow>(); KesarValueRow _listening; int _listenFrom; TextMeshProUGUI _state; TMP_InputField _field;

    static IEnumerable<KesarSetting> Stored => KesarSettings.All.Where(s => s.kind != KesarSetting.Kind.Action && s.get != null);
    static Dictionary<string, float> Now() => Stored.ToDictionary(s => s.id, s => s.get());
    float Value(KesarSetting s) => _waiting.TryGetValue(s.id, out var v) ? v : s.get();
    /// <summary>Whether something is different from when the screen was opened, or waits for Keep.</summary>
    public bool Dirty => _waiting.Count > 0 || Stored.Any(s => _before.TryGetValue(s.id, out var v) && Mathf.Abs(v - s.get()) > 0.0005f);

    public override void Build(RectTransform r)
    {
        _before ??= Now(); _rows.Clear(); _listening = null; var ink = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(ink.rectTransform, 0, 0, 1, 1); ink.raycastTarget = true; KesarUI.Grid(ink.rectTransform, 48);
        var h = KesarUI.Heading(r, KesarText.T("SETTINGS"), ""); KesarUI.At(h.rectTransform, 0, 1, 0.5f, 1, 60, -100, 0, 28);
        _field = Field(r); KesarUI.At((RectTransform)_field.transform, 1, 1, 1, 1, -560, -92, 60, 32);
        var nav = KesarUI.Card(r, "Categories", null, null, 2); KesarUI.At(nav, 0, 0, 0, 1, 60, 96, -400, 120); nav.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 8, 10, 10);
        foreach (var c in KesarSettings.Categories) { string cat = c; var b = KesarUI.NavRow(nav, c, Icon(c), KesarText.T(c), "", () => { _cat = cat; _search = ""; _on = null; Rebuild(); }, c == _cat && _search == "", 60); if (c == _cat) first = b.gameObject; }
        var mid = KesarUI.Card(r, "List", null, null); KesarUI.At(mid, 0, 0, 1, 1, 424, 96, 540, 120); var pad = mid.GetComponent<VerticalLayoutGroup>(); pad.padding = new RectOffset(14, 10, 12, 12); _list = KesarUI.Scroll(mid, "Scroll", 4); UIKit.Size(_list.parent.GetComponent<RectTransform>(), flexWidth: 1, flexHeight: 1);
        _side = KesarUI.Card(r, "About", null, null, 14); KesarUI.At(_side, 1, 0, 1, 1, -516, 96, 60, 120); Fill(); Side(_on);
        var foot = KesarUI.Rect(r, "Foot"); KesarUI.At(foot, 0, 0, 1, 0, 60, 24, 60, -80); UIKit.Row(foot, 14f); var hints = KesarUI.Hints(foot, ("Arrows", KesarText.T("Move and change")), (InputPrompts.Back, KesarText.T("Back"))); UIKit.Size(hints, flexWidth: 1); _state = KesarUI.Text(foot, "State", "", KesarUI.Role.Small); _state.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.Size(KesarUI.Button(foot, "Undo", KesarText.T("Undo changes"), Undo), width: 250); UIKit.Size(KesarUI.Button(foot, "Keep", KesarText.T("Keep changes"), Keep, true), width: 250); Mark();
    }

    static string Icon(string c) => c switch { "Display" => "screen", "Graphics" => "building", "Sound" => "speaker", "Keyboard & mouse" => "key", "Camera" => "eye", "Gameplay" => "ball", "HUD" => "list", "Accessibility" => "person", _ => "page" };

    TMP_InputField Field(RectTransform r)
    {
        var b = KesarUI.Box(r, "Search", KesarUI.Raised, KesarUI.Line); b.raycastTarget = true; var area = KesarUI.Rect(b.rectTransform, "Area"); area.gameObject.AddComponent<RectMask2D>(); KesarUI.At(area, 0, 0, 1, 1, 18, 4, 18, 4);
        var t = KesarUI.Line1(area, "Text", "", KesarUI.Role.Body); KesarUI.At(t.rectTransform, 0, 0, 1, 1); t.overflowMode = TextOverflowModes.Overflow; t.alignment = TextAlignmentOptions.Left; var p = KesarUI.Line1(area, "Hint", KesarText.T("Search settings"), KesarUI.Role.Body, KesarUI.Muted); KesarUI.At(p.rectTransform, 0, 0, 1, 1); p.alignment = TextAlignmentOptions.Left;
        var f = b.gameObject.AddComponent<TMP_InputField>(); f.textViewport = area; f.textComponent = t; f.placeholder = p; f.fontAsset = t.font; f.pointSize = t.fontSize; f.targetGraphic = b; f.transition = Selectable.Transition.None; b.gameObject.AddComponent<KesarSelect>(); f.SetTextWithoutNotify(_search); f.onValueChanged.AddListener(s => { _search = s.Trim(); Fill(); }); return f;
    }

    void Fill()
    {
        KesarUI.Clear(_list); _rows.Clear(); _listening = null; string group = null; int n = 0;
        foreach (var s in KesarSettings.All)
        {
            if (_search == "" ? s.category != _cat : KesarText.T(s.label).IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0 && KesarText.T(s.help).IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) continue; n++;
            string g = _search != "" ? s.category : s.group; if (g != group && !string.IsNullOrEmpty(g)) { var t = KesarUI.Text(_list, "Group", KesarText.T(g).ToUpperInvariant(), KesarUI.Role.Head, KesarUI.Mint); t.fontSize = 22; } group = g;
            var row = KesarValueRow.Make(_list, s, () => Value(s), v => Change(s, v), Press); row.chosen = () => { if (_on != s) { _on = s; Side(s); } }; _rows.Add(row);
        }
        if (n == 0) KesarUI.Text(_list, "None", KesarText.T("No setting matches \"{0}\".", _search), KesarUI.Role.Body, KesarUI.Muted);
        if (_search == "") { KesarUI.Gap(_list, 10); KesarUI.Button(_list, "Reset", KesarText.T("Defaults for {0}", KesarText.T(_cat)), () => Reset(false)); KesarUI.Button(_list, "Reset all", KesarText.T("Defaults for everything"), () => Reset(true)); }
    }

    void Side(KesarSetting s)
    {
        KesarUI.Clear(_side); if (s == null) { KesarUI.Section(_side, "Head", "info", KesarText.T(_cat)); KesarUI.Text(_side, "Help", KesarText.T("Choose a setting to read about it. Left and right change it."), KesarUI.Role.Body, KesarUI.Muted); return; }
        KesarUI.Section(_side, "Head", Icon(s.category), KesarText.T(s.label)); if (s.help != "") KesarUI.Text(_side, "Help", KesarText.T(s.help), KesarUI.Role.Body);
        if (s.kind != KesarSetting.Kind.Action) { KesarUI.Pair(_side, KesarText.T("Now"), s.Shown(Value(s))); KesarUI.Pair(_side, KesarText.T("Default"), s.Shown(s.def)); }
        if (s.cost != "") KesarUI.Pair(_side, KesarText.T("Effect on speed"), KesarText.T(s.cost), s.cost == "high" ? KesarUI.Amber : KesarUI.Ivory); string why = s.unavailable(); if (why != "") KesarUI.Text(_side, "Why", why, KesarUI.Role.Body, KesarUI.Amber);
        if (s.kind == KesarSetting.Kind.Key) KesarUI.Text(_side, "How", KesarText.T("Press Enter, then the new key. Esc leaves it as it is."), KesarUI.Role.Small);
        KesarUI.Gap(_side); if (s.kind != KesarSetting.Kind.Action && why == "") KesarUI.Button(_side, "Default", KesarText.T("Back to default"), () => { if (s.kind != KesarSetting.Kind.Key || Free(s, s.def)) Change(s, s.def); });
    }

    void Change(KesarSetting s, float v)
    {
        if (s.unavailable() != "") return; v = s.Clean(v); if (s.deferred) { if (Mathf.Approximately(v, s.get())) _waiting.Remove(s.id); else _waiting[s.id] = v; } else { KesarSettings.Put(s, v); if (s.restyle) { Ui.Restyle(); return; } }
        foreach (var r in _rows) r.Draw(); if (_on != null) Side(_on); Mark();
    }

    void Mark() { if (_state) _state.text = Dirty ? KesarText.T("Not kept yet") : ""; }

    void Press(KesarValueRow row)
    {
        var s = row.setting; if (s.unavailable() != "") return; if (s.kind == KesarSetting.Kind.Action) { s.act(); KesarSettings.Put(s, 0); foreach (var r in _rows) r.Draw(); return; }
        if (s.kind == KesarSetting.Kind.Key) { _listening = row; _listenFrom = Time.frameCount; row.Say(KesarText.T("Press a key")); return; }
        if (s.kind == KesarSetting.Kind.Toggle) Change(s, Value(s) > 0.5f ? 0 : 1); else if (s.kind == KesarSetting.Kind.Choice) Change(s, (Mathf.RoundToInt(Value(s)) + 1) % s.options().Length);
    }

    static readonly KeyCode[] Keys = ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Where(k => k > KeyCode.None && k < KeyCode.Mouse0).Distinct().ToArray();
    /// <summary>True if the key can be given; else says why not.</summary>
    bool Free(KesarSetting s, float key)
    {
        var k = (KeyCode)Mathf.RoundToInt(key); string f = s.id.Substring(4); if (KesarKeys.Reserved(k)) { KesarScreens.Say(KesarNotice.Kind.Warning, "", KesarText.T("{0} is kept for the menus.", InputPrompts.KeyText(k)), 3f, "key"); return false; }
        var c = KesarKeys.Clash(f, k); if (c == null) return true; KesarScreens.Say(KesarNotice.Kind.Warning, "", KesarText.T("{0} is already used for \"{1}\". Change that one first.", InputPrompts.KeyText(k), KesarText.T(c.label)), 4f, "key"); return false;
    }

    public override void Tick()
    {
        if (_listening == null || Time.frameCount <= _listenFrom + 1) return;
        foreach (var k in Keys) { if (!GameInput.KeyPressed(k)) continue; var row = _listening; _listening = null; if (k != KeyCode.Escape && Free(row.setting, (int)k)) Change(row.setting, (int)k); row.Draw(); return; }
    }

    void Reset(bool all) => Ui.Ask(all ? KesarText.T("Every setting back to its default?") : KesarText.T("Defaults for {0}?", KesarText.T(_cat)), KesarText.T("You can still undo this before you leave the settings."), KesarText.T("Use defaults"), () =>
    {
        bool style = false; foreach (var s in Stored.ToList()) { if (!all && s.category != _cat || s.unavailable() != "" || Mathf.Approximately(s.get(), s.def)) continue; if (s.deferred) _waiting[s.id] = s.def; else { KesarSettings.Put(s, s.def); style |= s.restyle; } } if (style) Ui.Restyle(); else Rebuild();
    }, KesarText.T("Leave as it is"));

    void Undo()
    {
        _waiting.Clear(); bool style = false; foreach (var s in Stored.ToList()) if (_before.TryGetValue(s.id, out var v) && Mathf.Abs(v - s.get()) > 0.0005f) { KesarSettings.Put(s, v); style |= s.restyle; } if (style) Ui.Restyle(); else Rebuild();
    }

    void Keep()
    {
        if (_waiting.Count == 0) { Kept(); return; }
        // the picture first, with a way back that needs no eyes; a KesarSettings.Data copy, so "never chosen" goes back to never chosen
        string was = JsonUtility.ToJson(KesarSettings.D); int w = Screen.width, h = Screen.height; var m = Screen.fullScreenMode; foreach (var kv in _waiting.ToList()) KesarSettings.Put(KesarSettings.Find(kv.Key), kv.Value); _waiting.Clear();
        Ui.Ask(KesarText.T("Keep this picture?"), KesarText.T("If you can read this, the new window or size works."), KesarText.T("Keep it"), () => { Kept(); Rebuild(); }, KesarText.T("Go back"), () => { JsonUtility.FromJsonOverwrite(was, KesarSettings.D); Screen.SetResolution(w, h, m); Rebuild(); }, false, 15f);
    }

    void Kept() { bool ok = KesarSettings.Save(); _before = Now(); Mark(); KesarScreens.Say(ok ? KesarNotice.Kind.Save : KesarNotice.Kind.Warning, "", ok ? KesarText.T("Settings kept") : KesarText.T("The settings could not be written to the disk"), 2.5f, "settings"); }

    public override bool Back()
    {
        if (_listening != null) { var r = _listening; _listening = null; r.Draw(); return true; } if (!Dirty) return false;
        Ui.Ask(KesarText.T("Keep your changes?"), KesarText.T("You changed settings and did not keep them."), KesarText.T("Undo them and leave"), () => { Undo(); Close(); }, KesarText.T("Keep them and leave"), () => { bool picture = _waiting.Count > 0; Keep(); if (!picture) Close(); }); return true;
    }
}

/// <summary>One setting as a line: its name, its value, and the way to change it with the keys (left, right, Enter), the pointer or a drag.</summary>
public sealed class KesarValueRow : Selectable, ISubmitHandler, IPointerClickHandler, IDragHandler, IInitializePotentialDragHandler
{
    public KesarSetting setting; public Action chosen; Func<float> _get; Action<float> _set; Action<KesarValueRow> _press; TextMeshProUGUI _value; KesarBar _bar; RectTransform _track;

    public static KesarValueRow Make(RectTransform parent, KesarSetting s, Func<float> get, Action<float> set, Action<KesarValueRow> press)
    {
        bool can = s.unavailable() == ""; var f = KesarUI.Box(parent, s.id, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)); f.raycastTarget = true; UIKit.Row(f, 12f, new RectOffset(16, 16, 4, 4)); UIKit.Size(f).minHeight = 54;
        var r = f.gameObject.AddComponent<KesarValueRow>(); r.transition = Transition.None; r.targetGraphic = f; r.setting = s; r._get = get; r._set = set; r._press = press; var sel = f.gameObject.AddComponent<KesarSelect>(); sel.quiet = true; sel.chosen = () => r.chosen?.Invoke();
        UIKit.Size(KesarUI.Text(f.rectTransform, "Name", KesarText.T(s.label), KesarUI.Role.Body, can ? KesarUI.Ivory : KesarUI.Muted), width: 60, flexWidth: 1);   // a long name takes a second line
        if (s.kind == KesarSetting.Kind.Slider) { r._bar = KesarUI.Bar(f.rectTransform, "Bar", can ? KesarUI.Mint : KesarUI.Quiet); UIKit.Size(r._bar, width: 260, flexWidth: 0); r._track = (RectTransform)r._bar.transform; }
        else if (s.kind == KesarSetting.Kind.Toggle || s.kind == KesarSetting.Kind.Choice) r.Step(f.rectTransform, "<", -1);
        r._value = KesarUI.Line1(f.rectTransform, "Value", "", KesarUI.Role.Body, can ? KesarUI.Mint : KesarUI.Muted); r._value.alignment = TextAlignmentOptions.Center; UIKit.Size(r._value, width: s.kind == KesarSetting.Kind.Slider ? 120 : 250);
        if (s.kind == KesarSetting.Kind.Toggle || s.kind == KesarSetting.Kind.Choice) r.Step(f.rectTransform, ">", 1); r.Draw(); return r;
    }

    void Step(RectTransform p, string s, int by) { var b = KesarUI.Button(p, s, s, () => Move(by)); UIKit.Size(b, width: 46, height: 42); var n = b.navigation; n.mode = Navigation.Mode.None; b.navigation = n; b.interactable = setting.unavailable() == ""; }

    public void Draw() { if (!_value) return; float v = _get != null && setting.get != null ? _get() : 0f; _value.text = setting.kind == KesarSetting.Kind.Action ? setting.show != null ? setting.show(0) : KesarText.T("Press") : setting.Shown(v); if (_bar) _bar.Set((v - setting.min) / (setting.max - setting.min)); }
    public void Say(string s) => _value.text = s;

    void Move(int by)
    {
        if (setting.get == null || setting.unavailable() != "") return; float v = _get();
        if (setting.kind == KesarSetting.Kind.Toggle) _set(v > 0.5f ? 0 : 1); else if (setting.kind == KesarSetting.Kind.Slider) _set(v + by * setting.step); else if (setting.kind == KesarSetting.Kind.Choice) { int n = setting.options().Length; _set((Mathf.RoundToInt(v) + by + n) % n); } else return;
        KesarScreens.Sfx(UISfx.Sound.Toggle);
    }

    public override void OnMove(AxisEventData e) { if (e.moveDir == MoveDirection.Left && setting.kind != KesarSetting.Kind.Key && setting.kind != KesarSetting.Kind.Action) Move(-1); else if (e.moveDir == MoveDirection.Right && setting.kind != KesarSetting.Kind.Key && setting.kind != KesarSetting.Kind.Action) Move(1); else base.OnMove(e); }
    public void OnSubmit(BaseEventData e) => _press(this);
    public void OnPointerClick(PointerEventData e) { if (e.dragging) return; if (_bar) Point(e); else if (setting.kind == KesarSetting.Kind.Key || setting.kind == KesarSetting.Kind.Action) _press(this); }
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnDrag(PointerEventData e) { if (_bar) Point(e); }
    void Point(PointerEventData e)
    {
        if (setting.unavailable() != "" || !RectTransformUtility.ScreenPointToLocalPointInRectangle(_track, e.position, null, out var p)) return; var r = _track.rect; if (p.x < r.xMin - 30 || p.x > r.xMax + 30) return; _set(Mathf.Lerp(setting.min, setting.max, Mathf.InverseLerp(r.xMin, r.xMax, p.x)));
    }
}
