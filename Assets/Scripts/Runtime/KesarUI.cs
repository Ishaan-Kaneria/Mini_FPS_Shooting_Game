using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// The one shared Kesar UI theme and its components (approved 2026-12-11; spec in `Docs/rules/UI.md` "Kesar UI
/// style", reference `Docs/images/ui/kesar_ui_reference_inventory.png`). Dark ink-blue panels with crisp square pixel
/// borders, ivory text in pixel fonts, small item sprites, a mint outline on the selected control, amber only for an
/// outstanding amount and always beside a word that says so. Headings scramble two or three characters on opening
/// (<see cref="KesarGlitch"/>); balances, names, quantities and controls never do.
///
/// Every screen of the Kesar game (dashboard, checkout, basket, storage, prompts, help, menus) builds with these
/// helpers, so the look is one place. Controls: on PC a control shows its bound key in a chip; on a touch device the
/// whole control is the tappable action (<see cref="Touch"/>). Fonts are made at run time from the TTFs in
/// Resources/KesarUI/Fonts (never saved as assets); statics are cleared on play-mode entry.
/// </summary>
public static partial class KesarUI
{
    // ------------------------------------------------------------------ palette (the spec; tuned to the reference image)
    // Properties, not fields: the player's high-contrast option changes the quiet ones (accessibility, 2026-12-27); the approved values stay the default.
    public static bool HighContrast;
    public static Color Ink => HighContrast ? new Color32(0, 0, 0, 255) : new Color32(11, 18, 40, 255);              // screen backdrop
    public static Color Panel => HighContrast ? new Color32(4, 8, 20, 255) : new Color32(14, 22, 48, 255);           // panel fill
    public static Color Raised => HighContrast ? new Color32(18, 30, 62, 255) : new Color32(23, 35, 70, 255);        // a control or a card on a panel
    public static Color Line => HighContrast ? new Color32(214, 222, 255, 255) : new Color32(122, 134, 178, 255);    // pixel borders and rules
    public static Color Quiet => HighContrast ? new Color32(170, 180, 220, 255) : new Color32(58, 70, 112, 255);     // inner borders, a bar's empty part
    public static Color Ivory => HighContrast ? new Color32(255, 255, 255, 255) : new Color32(243, 235, 216, 255);   // text
    public static Color Muted => HighContrast ? new Color32(222, 228, 246, 255) : new Color32(160, 168, 196, 255);   // secondary text
    public static Color Mint => new Color32(62, 230, 160, 255);       // selection, heading accent
    public static Color Amber => new Color32(242, 179, 61, 255);      // an outstanding amount (with a label)
    public static Color Alarm => new Color32(236, 104, 88, 255);      // a refusal or an offence (with a label)
    public static Color Glitch => new Color32(170, 120, 255, 255);    // the scramble's second colour
    public const float Border = 3f;

    static TMP_FontAsset _head, _body;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _head = null; _body = null; _grid = null; _fade = null; HighContrast = false; TextScale = 1f; PlainFont = false; UiScale = 1f; Scramble = true; }

    /// <summary>The player's accessibility choices (KesarSettings owns and sets them): text size, the plain body font, the whole interface's size, heading scramble.</summary>
    public static float TextScale = 1f, UiScale = 1f;
    public static bool PlainFont, Scramble = true;

    /// <summary>True when the player is on touch: controls become tappable buttons instead of key chips.</summary>
    public static bool Touch => MobileInput.Active || Application.isMobilePlatform;

    static TMP_FontAsset Make(string res)
    {
        var f = Resources.Load<Font>("KesarUI/Fonts/" + res);
        if (!f) return TMP_Settings.defaultFontAsset;
        var fa = TMP_FontAsset.CreateFontAsset(f, 48, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (!fa) return TMP_Settings.defaultFontAsset;
        fa.name = "KesarUI_" + res;
        if (TMP_Settings.defaultFontAsset) fa.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
        return fa;
    }
    public static TMP_FontAsset HeadFont => _head ? _head : (_head = Make("Silkscreen-Bold"));
    public static TMP_FontAsset BodyFont => _body ? _body : (_body = Make("PixelifySans"));

    public enum Role { Title, Head, Body, Small, Value }

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // ------------------------------------------------------------------ building blocks

    public static RectTransform Rect(Transform parent, string name) => UIKit.Rect(parent, name);

    /// <summary>A square-cornered ink panel with a pixel border.</summary>
    public static FlatRect Box(Transform parent, string name, Color? fill = null, Color? border = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(FlatRect));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<FlatRect>();
        r.color = fill ?? Panel;
        r.borderColor = border ?? Line;
        r.borderPixels = Border;
        r.cornerRadius = 0f;
        r.raycastTarget = false;
        return r;
    }

    public static TextMeshProUGUI Text(Transform parent, string name, string text, Role role, Color? color = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        bool head = role == Role.Title || role == Role.Head;
        t.font = head ? HeadFont : PlainFont && TMP_Settings.defaultFontAsset ? TMP_Settings.defaultFontAsset : BodyFont;
        t.fontSize = role switch { Role.Title => 46, Role.Head => 28, Role.Small => 21, _ => 26 } * (head ? 1f : TextScale);
        t.color = color ?? (role == Role.Small ? Muted : Ivory);
        t.text = text;
        t.raycastTarget = false;
        t.richText = true;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        if (role == Role.Value) t.alignment = TextAlignmentOptions.Right;
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = t.fontSize * 1.25f;
        return t;
    }

    /// <summary>A heading: the first word ivory, the second mint (as in the reference), with the opening scramble.</summary>
    public static TextMeshProUGUI Heading(Transform parent, string first, string second, Role role = Role.Title)
    {
        var t = Text(parent, "Heading", "", role);
        var g = t.gameObject.AddComponent<KesarGlitch>();
        g.Set(first, second);
        return t;
    }

    /// <summary>A section title with its icon and a rule under it.</summary>
    public static RectTransform Section(Transform parent, string name, string icon, string title)
    {
        var col = Rect(parent, name);
        UIKit.Column(col, 8f, new RectOffset(0, 0, 0, 6));
        var row = Rect(col, "Title");
        UIKit.Row(row, 14f, null, TextAnchor.MiddleLeft);
        if (!string.IsNullOrEmpty(icon)) Sprite(row, "Icon", KesarSprites.Get(icon), 40);
        Text(row, "Text", title.ToUpperInvariant(), Role.Head);
        Rule(col);
        return col;
    }

    public static void Rule(Transform parent)
    {
        var r = Box(parent, "Rule", Line, Line);
        r.borderPixels = 0f;
        UIKit.Size(r, height: 3);
    }

    public static Image Sprite(Transform parent, string name, Sprite s, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var im = go.GetComponent<Image>();
        im.sprite = s; im.preserveAspect = true; im.raycastTarget = false;
        UIKit.Size(im, width: size, height: size);
        return im;
    }

    /// <summary>A label on the left and a value on the right (balances, totals). <paramref name="valueColor"/> amber is
    /// only for an outstanding amount, and the label must already say so.</summary>
    public static TextMeshProUGUI Pair(Transform parent, string label, string value, Color? valueColor = null, Role role = Role.Body)
    {
        var r = Rect(parent, "Pair");
        UIKit.Row(r, 12f, null, TextAnchor.MiddleLeft);
        var a = Text(r, "L", label, role); UIKit.Size(a, flexWidth: 1);
        var b = Text(r, "R", value, role, valueColor); b.alignment = TextAlignmentOptions.Right;
        b.textWrappingMode = TextWrappingModes.NoWrap;
        return b;
    }

    /// <summary>A key chip, "[E]" in a small pixel box (PC), from the player's own bindings.</summary>
    public static string KeyOf(GameAction a)
    {
        var p = KesarScreens.Instance ? KesarScreens.Instance.Player : null; string k = InputPrompts.For(a, p ? p.Motor.controls : null);   // the player's own keys, not the shipped ones
        return string.IsNullOrEmpty(k) ? "" : k;
    }

    public static RectTransform Chip(Transform parent, string key)
    {
        var b = Box(parent, "Key", Ink, Ivory);
        b.borderPixels = 2f;
        UIKit.Row(b, 0f, new RectOffset(8, 8, 2, 2), TextAnchor.MiddleCenter);
        var fit = b.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var t = Text(b.rectTransform, "K", key, Role.Small, Ivory);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.font = HeadFont;
        return b.rectTransform;
    }

    /// <summary>A control: a bordered button with its caption and, on PC, the bound key in a chip. On touch the chip
    /// is left out and the whole button is the tap target. Selected or hovered, the border turns mint.</summary>
    public static Button Button(Transform parent, string name, string caption, string key, Action onClick, bool primary = false)
    {
        var face = Box(parent, name, primary ? new Color32(20, 52, 60, 255) : Raised, Line);
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        b.transition = Selectable.Transition.None;
        var nav = b.navigation; nav.mode = Navigation.Mode.Automatic; b.navigation = nav;
        face.gameObject.AddComponent<KesarSelect>();
        UIKit.Row(face, 12f, new RectOffset(16, 16, 8, 8), TextAnchor.MiddleCenter);
        var t = Text(face.rectTransform, "Caption", caption, Role.Body);
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        if (!Touch && !string.IsNullOrEmpty(key)) Chip(face.rectTransform, key);
        UIKit.Size(face, height: Touch ? 64 : 50);
        if (onClick != null) b.onClick.AddListener(() => onClick());
        else b.interactable = false;
        return b;
    }

    /// <summary>One inventory square: the item sprite, its count in the corner, mint outline when selected.</summary>
    public static Button Slot(Transform parent, string name, string itemId, int count, bool selected, Action onClick, float size = 120f)
    {
        var face = Box(parent, name, Panel, selected ? Mint : Line);
        if (selected) face.borderPixels = 5f;
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face; b.transition = Selectable.Transition.None;
        if (!string.IsNullOrEmpty(itemId))
        {
            var im = Sprite(face.rectTransform, "Item", KesarSprites.ForItem(itemId), size * 0.62f);
            UIKit.Anchor(im.rectTransform, 0.5f, 0.55f, 0.5f, 0.55f);
            im.rectTransform.sizeDelta = new Vector2(size * 0.62f, size * 0.62f);
            var n = Text(face.rectTransform, "Count", count.ToString(), Role.Body);
            n.alignment = TextAlignmentOptions.BottomRight;
            UIKit.Anchor(n.rectTransform, 0f, 0f, 1f, 1f);
            n.rectTransform.offsetMin = new Vector2(8, 6); n.rectTransform.offsetMax = new Vector2(-10, -6);
        }
        UIKit.Size(face, width: size, height: size);
        if (onClick != null) b.onClick.AddListener(() => onClick());
        return b;
    }

    /// <summary>A full-screen ink backdrop and a canvas for a Kesar screen, landscape, 1920 x 1080 reference.</summary>
    public static RectTransform Canvas(Transform parent, string name, int order)
    {
        var cgo = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(parent, false);
        var c = cgo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order; c.pixelPerfect = false;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080) / Mathf.Clamp(UiScale, 0.7f, 1.4f); sc.matchWidthOrHeight = 0.5f;
        return (RectTransform)cgo.transform;
    }
}

/// <summary>Mint outline while a control is selected or under the pointer (the reference's selected square).</summary>
public class KesarSelect : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, ISubmitHandler
{
    /// <summary>A navigation line: no border until it is chosen.</summary>
    [NonSerialized] public bool quiet;
    /// <summary>Raised when the control becomes the chosen one (a list shows its details).</summary>
    [NonSerialized] public Action chosen;
    FlatRect _r; bool _sel, _hover;
    FlatRect R => _r ? _r : (_r = GetComponent<FlatRect>());
    bool Can { get { var s = GetComponent<Selectable>(); return !s || s.IsInteractable(); } }
    void Apply() { if (!R) return; bool on = (_sel || _hover) && Can; R.borderColor = on ? KesarUI.Mint : quiet ? Color.clear : KesarUI.Line; R.borderPixels = on ? 4f : KesarUI.Border; }
    public void OnSelect(BaseEventData e) { _sel = true; Apply(); KesarScreens.Sfx(UISfx.Sound.Hover); chosen?.Invoke(); }
    public void OnDeselect(BaseEventData e) { _sel = false; Apply(); }
    public void OnPointerEnter(PointerEventData e) { _hover = true; Apply(); if (Can) KesarScreens.Sfx(UISfx.Sound.Hover); }
    public void OnPointerExit(PointerEventData e) { _hover = false; Apply(); }
    public void OnPointerClick(PointerEventData e) { if (Can) KesarScreens.Sfx(UISfx.Sound.Click); }
    public void OnSubmit(BaseEventData e) { if (Can) KesarScreens.Sfx(UISfx.Sound.Click); }
    void OnDisable() { _sel = _hover = false; Apply(); }
}

/// <summary>
/// The heading's opening glitch (his brief 2026-12-11): each time the heading is shown, two or three of its letters
/// flicker through random glyphs, mint and violet, then settle in about 0.45 s. Only headings carry this; the real text
/// is set at once and is what <see cref="Final"/> returns.
/// </summary>
public class KesarGlitch : MonoBehaviour
{
    public float seconds = 0.45f;
    public float step = 0.05f;
    string _first = "", _second = "";
    int[] _idx = new int[0];
    float _start, _next;
    TextMeshProUGUI _t;
    const string Glyphs = "#%&$@!?/=+*01ABXZ";
    public string Final => (_first + " " + _second).Trim();
    public bool Running => KesarUI.Scramble && Time.unscaledTime - _start < seconds;

    public void Set(string first, string second)
    {
        _first = first ?? ""; _second = second ?? "";
        Play();
    }

    void OnEnable() => Play();

    public void Play()
    {
        if (!_t) _t = GetComponent<TextMeshProUGUI>();
        string s = Final;
        var letters = new System.Collections.Generic.List<int>();
        for (int i = 0; i < s.Length; i++) if (char.IsLetter(s[i])) letters.Add(i);
        int n = Mathf.Min(letters.Count, UnityEngine.Random.Range(2, 4));
        _idx = new int[n];
        for (int k = 0; k < n; k++) { int j = UnityEngine.Random.Range(0, letters.Count); _idx[k] = letters[j]; letters.RemoveAt(j); }
        _start = Time.unscaledTime; _next = 0f;
        Render(KesarUI.Scramble);
    }

    void Update()
    {
        if (!_t) return;
        if (!Running) { if (_idx.Length > 0) { _idx = new int[0]; Render(false); } return; }
        if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + step; Render(true); }
    }

    void Render(bool scramble)
    {
        if (!_t) return;
        string s = Final;
        var sb = new System.Text.StringBuilder();
        int split = _first.Length;
        for (int i = 0; i < s.Length; i++)
        {
            bool hit = scramble && Array.IndexOf(_idx, i) >= 0;
            string ch = hit ? Glyphs[UnityEngine.Random.Range(0, Glyphs.Length)].ToString() : s[i].ToString();
            Color c = hit ? (UnityEngine.Random.value < 0.5f ? KesarUI.Mint : KesarUI.Glitch) : (i > split ? KesarUI.Mint : KesarUI.Ivory);
            sb.Append("<color=").Append(KesarUI.Hex(c)).Append('>').Append(ch).Append("</color>");
        }
        _t.text = sb.ToString();
    }
}
