using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The parts every Kesar screen is made of, on top of the theme (KesarUI.cs): cards, navigation rows, bars, scrolling lists, key hints, empty
/// states, the technical grid. A screen never draws its own version of one of these.
/// </summary>
public static partial class KesarUI
{
    static Texture2D _grid, _fade;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetParts() { _grid = null; _fade = null; }

    public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); UnityEngine.Object.Destroy(c); } }

    /// <summary>A box anchored by fractions with insets in canvas units.</summary>
    public static RectTransform At(RectTransform r, float x0, float y0, float x1, float y1, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top); return r;
    }

    /// <summary>Pinned to a corner or edge (0..1 each way) at an offset; its size is its own or its content's.</summary>
    public static RectTransform Pin(RectTransform r, float x, float y, float dx, float dy, float w = -1, float h = -1)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(x, y); r.anchoredPosition = new Vector2(dx, dy); if (w >= 0 || h >= 0) r.sizeDelta = new Vector2(Mathf.Max(0, w), Mathf.Max(0, h)); return r;
    }

    public static ContentSizeFitter Fit(Component c, bool wide, bool tall)
    {
        var f = c.gameObject.AddComponent<ContentSizeFitter>(); f.horizontalFit = wide ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
        f.verticalFit = tall ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained; return f;
    }

    /// <summary>A control with no key of its own.</summary>
    public static Button Button(Transform parent, string name, string caption, Action onClick, bool primary = false) => Button(parent, name, caption, "", onClick, primary);

    /// <summary>The faint technical grid behind a portrait or an empty panel.</summary>
    public static RawImage Grid(Transform parent, float cell = 32f)
    {
        if (!_grid)
        {
            _grid = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "KesarGrid" };
            var px = new Color32[256]; for (int i = 0; i < 256; i++) px[i] = i % 16 == 0 || i < 16 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0); _grid.SetPixels32(px); _grid.Apply(false, true);
        }
        var go = new GameObject("Grid", typeof(RectTransform), typeof(RawImage), typeof(KesarTile2D)); go.transform.SetParent(parent, false); var im = go.GetComponent<RawImage>(); im.texture = _grid; im.raycastTarget = false;
        var c = Line; c.a = 0.10f; im.color = c; At(im.rectTransform, 0, 0, 1, 1); go.GetComponent<KesarTile2D>().cell = cell; go.AddComponent<LayoutElement>().ignoreLayout = true; return im;
    }

    /// <summary>A picture that keeps its shape and covers its box (cut, never stretched).</summary>
    public static RawImage Picture(Transform parent, string name, Texture tex)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage), typeof(KesarCover)); go.transform.SetParent(parent, false); var im = go.GetComponent<RawImage>(); im.texture = tex; im.raycastTarget = false; At(im.rectTransform, 0, 0, 1, 1); return im;
    }

    /// <summary>Ink at the bottom (or the left) fading to clear, so words over a picture can be read.</summary>
    public static RawImage Shade(Transform parent, bool fromLeft, float strength = 1f)
    {
        if (!_fade) { _fade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "KesarFade" }; for (int i = 0; i < 64; i++) { float k = 1f - i / 63f; _fade.SetPixel(0, i, new Color(1, 1, 1, k * k * (3 - 2 * k))); } _fade.Apply(false, true); }
        var go = new GameObject("Shade", typeof(RectTransform), typeof(RawImage)); go.transform.SetParent(parent, false); var im = go.GetComponent<RawImage>(); im.texture = _fade; im.raycastTarget = false; var c = Ink; c.a = strength; im.color = c;
        At(im.rectTransform, 0, 0, 1, 1); if (fromLeft) { im.rectTransform.localEulerAngles = new Vector3(0, 0, -90); go.AddComponent<KesarQuarterTurn>(); } return im;
    }

    /// <summary>Small angular marks at a box's four corners.</summary>
    public static void Corners(RectTransform r, Color c, float arm = 18f, float thick = 4f)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2, y = i / 2; for (int k = 0; k < 2; k++)
            {
                var b = Box(r, "Corner", c, c); b.borderPixels = 0f; Pin(b.rectTransform, x, y, 0, 0, k == 0 ? arm : thick, k == 0 ? thick : arm); b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
        }
    }

    /// <summary>A panel with an icon, a title and a rule; returns the column its content goes in.</summary>
    public static RectTransform Card(Transform parent, string name, string icon, string title, float spacing = 8f)
    {
        var b = Box(parent, name); var col = UIKit.Column(b, spacing, new RectOffset(24, 24, 18, 20));
        if (!string.IsNullOrEmpty(title)) Section(b.rectTransform, "Head", icon, title);
        return b.rectTransform;
    }

    /// <summary>Text that is one line and is cut with dots, never spilled.</summary>
    public static TextMeshProUGUI Line1(Transform parent, string name, string text, Role role, Color? color = null)
    {
        var t = Text(parent, name, text, role, color); t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; return t;
    }

    /// <summary>A bar with a square end: how full, never by colour alone (the caller puts the number beside it).</summary>
    public static KesarBar Bar(Transform parent, string name, Color c, float height = 18f)
    {
        var back = Box(parent, name, Ink, Line); back.borderPixels = 2f; UIKit.Size(back, height: height, flexWidth: 1);
        var fill = Box(back.rectTransform, "Fill", c, c); fill.borderPixels = 0f; var bar = back.gameObject.AddComponent<KesarBar>(); bar.fill = fill; bar.Set(1f); return bar;
    }

    /// <summary>A list that scrolls (wheel, touchpad, drag, and by itself to the chosen control); returns its content column.</summary>
    public static RectTransform Scroll(Transform parent, string name, float spacing = 6f)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(KesarScrollFollow)); go.transform.SetParent(parent, false);
        var hit = go.GetComponent<Image>(); hit.color = Color.clear; var view = (RectTransform)go.transform;
        var content = Rect(view, "Content"); content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1); content.sizeDelta = Vector2.zero;
        UIKit.Column(content, spacing, new RectOffset(4, 20, 4, 4)); Fit(content, false, true);
        var s = go.GetComponent<ScrollRect>(); s.viewport = view; s.content = content; s.horizontal = false; s.movementType = ScrollRect.MovementType.Clamped; s.scrollSensitivity = 40f;
        var track = Box(view, "Track", Quiet, Quiet); track.borderPixels = 0; At(track.rectTransform, 1, 0, 1, 1, -8, 0, 0, 0); track.raycastTarget = true;
        var knob = Box(track.rectTransform, "Knob", Line, Line); knob.borderPixels = 0; knob.raycastTarget = true; At(knob.rectTransform, 0, 0, 1, 1);
        var sb = track.gameObject.AddComponent<Scrollbar>(); sb.handleRect = knob.rectTransform; sb.direction = Scrollbar.Direction.BottomToTop; sb.transition = Selectable.Transition.None; var nav = sb.navigation; nav.mode = Navigation.Mode.None; sb.navigation = nav;
        s.verticalScrollbar = sb; s.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide; return content;
    }

    /// <summary>A menu or navigation line: icon, words, an optional tag at the right. No click = not available: grey, with the tag saying so.</summary>
    public static Button NavRow(Transform parent, string name, string icon, string caption, string tag, Action onClick, bool current = false, float height = 58f)
    {
        bool can = onClick != null; var face = Box(parent, name, current ? Raised : new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)); face.raycastTarget = true;
        if (current) { face.stripeSide = FlatRect.Side.Left; face.stripeColor = Mint; face.stripePixels = 5f; }
        var b = face.gameObject.AddComponent<Button>(); b.targetGraphic = face; b.transition = Selectable.Transition.None; b.interactable = can;
        var sel = face.gameObject.AddComponent<KesarSelect>(); sel.quiet = true;
        UIKit.Row(face, 16f, new RectOffset(18, 14, 4, 4)); UIKit.Size(face, height: height);
        if (!string.IsNullOrEmpty(icon)) { var im = Sprite(face.rectTransform, "Icon", KesarSprites.Get(icon), 32); if (!can) im.color = new Color(1, 1, 1, 0.45f); }
        var t = Line1(face.rectTransform, "Caption", caption, Role.Body, can ? (current ? Mint : Ivory) : Muted); UIKit.Size(t, flexWidth: 1);
        if (!string.IsNullOrEmpty(tag)) { var g = Text(face.rectTransform, "Tag", tag, Role.Small); g.textWrappingMode = TextWrappingModes.NoWrap; }
        if (can) b.onClick.AddListener(() => onClick()); return b;
    }

    /// <summary>What a page shows when there is nothing, or the system is not in the game yet: said plainly, on purpose.</summary>
    public static RectTransform Empty(Transform parent, string icon, string title, string why)
    {
        var b = Box(parent, "Empty"); Grid(b.rectTransform); UIKit.Column(b, 14f, new RectOffset(60, 60, 50, 50), TextAnchor.MiddleCenter); UIKit.Size(b, flexWidth: 1, flexHeight: 1);
        var row = Rect(b.rectTransform, "Icon"); UIKit.Row(row, 0, null, TextAnchor.MiddleCenter); Sprite(row, "Sprite", KesarSprites.Get(icon), 96).color = new Color(1, 1, 1, 0.6f);
        var t = Text(b.rectTransform, "Title", title, Role.Head); t.alignment = TextAlignmentOptions.Center; var w = Text(b.rectTransform, "Why", why, Role.Body, Muted); w.alignment = TextAlignmentOptions.Center; return b.rectTransform;
    }

    /// <summary>The line of keys at the foot of a screen.</summary>
    public static RectTransform Hints(Transform parent, params (string key, string what)[] keys)
    {
        var r = Rect(parent, "Hints"); UIKit.Row(r, 12f, null, TextAnchor.MiddleLeft);
        foreach (var (k, w) in keys) { if (string.IsNullOrEmpty(k)) continue; if (!Touch) Chip(r, k); var t = Text(r, "What", w, Role.Small); t.textWrappingMode = TextWrappingModes.NoWrap; var gap = Rect(r, "Gap"); UIKit.Size(gap, width: 14); }
        return r;
    }

    public static RectTransform Gap(Transform parent, float height = -1) { var g = Rect(parent, "Gap"); if (height >= 0) UIKit.Size(g, height: height); else UIKit.Size(g, flexWidth: 1, flexHeight: 1); return g; }
}

/// <summary>A grid texture repeated at a fixed cell size whatever its box.</summary>
public sealed class KesarTile2D : MonoBehaviour
{
    public float cell = 32f;
    void Start() => OnRectTransformDimensionsChange();
    void OnRectTransformDimensionsChange() { var im = GetComponent<RawImage>(); if (!im) return; var r = im.rectTransform.rect; im.uvRect = new Rect(0, 0, r.width / cell, r.height / cell); }
}

/// <summary>Cuts a picture to fill its box without stretching it.</summary>
public sealed class KesarCover : MonoBehaviour
{
    void Start() => OnRectTransformDimensionsChange();
    public void OnRectTransformDimensionsChange()
    {
        var im = GetComponent<RawImage>(); if (!im || !im.texture) return; var r = im.rectTransform.rect; if (r.height <= 0f || r.width <= 0f) return;
        float box = r.width / r.height, pic = im.texture.width / (float)im.texture.height;
        im.uvRect = box < pic ? new Rect((1f - box / pic) * 0.5f, 0, box / pic, 1) : new Rect(0, (1f - pic / box) * 0.5f, 1, pic / box);
    }
}

/// <summary>Keeps a quarter-turned child the size of its parent (the left-to-right shade).</summary>
public sealed class KesarQuarterTurn : MonoBehaviour
{
    void LateUpdate() { var r = (RectTransform)transform; var p = ((RectTransform)r.parent).rect; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(p.height, p.width); r.anchoredPosition = Vector2.zero; }
}

public sealed class KesarBar : MonoBehaviour
{
    public FlatRect fill; float _shown = -1f;
    public void Set(float k) { k = Mathf.Clamp01(k); if (Mathf.Abs(k - _shown) < 0.002f) return; _shown = k; KesarUI.At(fill.rectTransform, 0, 0, k, 1, 4, 4, k > 0f ? 4 : 0, 4); }
    public void Tint(Color c) { fill.color = c; fill.borderColor = c; }
}

/// <summary>Brings the chosen control of a list into view when it is chosen with the keys or a pad.</summary>
public sealed class KesarScrollFollow : MonoBehaviour
{
    GameObject _last; ScrollRect _s;
    void LateUpdate()
    {
        var es = EventSystem.current; var now = es ? es.currentSelectedGameObject : null; if (now == _last) return; _last = now; if (!now || !now.transform.IsChildOf(transform)) return;
        if (!_s) _s = GetComponent<ScrollRect>(); var b = RectTransformUtility.CalculateRelativeRectTransformBounds(_s.viewport, (RectTransform)now.transform); var v = _s.viewport.rect; float d = 0f;
        if (b.max.y > v.yMax) d = b.max.y - v.yMax + 6f; else if (b.min.y < v.yMin) d = b.min.y - v.yMin - 6f; if (d != 0f) _s.content.anchoredPosition -= new Vector2(0f, d);
    }
}
