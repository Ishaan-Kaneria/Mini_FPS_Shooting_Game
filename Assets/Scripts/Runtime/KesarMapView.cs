using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// The arithmetic both maps share (lane D, M2), plain so the headless check can test it: true x z to a map's own units and back,
/// with the map turned (heading up) or not (north up), and a marker held at the frame's edge when it is outside. Angles: a heading
/// is degrees clockwise from north (the player's and a car's yaw); a UI rotation is counter-clockwise, so turning the map by
/// +heading brings the player's forward to the top.
/// </summary>
public static class KesarMapView
{
    /// <summary>A vector turned counter-clockwise by <paramref name="deg"/>.</summary>
    public static Vector2 Rotate(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y); }

    /// <summary>Where true point <paramref name="p"/> is drawn, relative to the view's centre, in canvas units.</summary>
    public static Vector2 ToView(Vector2 p, Vector2 centre, float pxPerM, float mapTurnDeg) => Rotate((p - centre) * pxPerM, mapTurnDeg);

    /// <summary>The true point drawn at <paramref name="v"/> (the inverse of <see cref="ToView"/>).</summary>
    public static Vector2 FromView(Vector2 v, Vector2 centre, float pxPerM, float mapTurnDeg) => centre + Rotate(v, -mapTurnDeg) / Mathf.Max(1e-6f, pxPerM);

    /// <summary>The map's turn: the heading when it turns with the player, else 0 (north up).</summary>
    public static float MapTurn(bool headingUp, float headingDeg) => headingUp ? headingDeg : 0f;

    /// <summary>A marker's own rotation for something facing <paramref name="yawDeg"/> on a map turned by <paramref name="mapTurnDeg"/>.</summary>
    public static float MarkerRotation(float yawDeg, float mapTurnDeg) => -(yawDeg - mapTurnDeg);

    /// <summary>A point held inside a square frame of half side <paramref name="half"/> less <paramref name="inset"/>, on the line
    /// from the centre; <paramref name="clamped"/> says it was outside.</summary>
    public static Vector2 HoldInFrame(Vector2 v, float half, float inset, out bool clamped)
    {
        float lim = Mathf.Max(1f, half - inset); float m = Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.y));
        clamped = m > lim; return clamped ? v * (lim / m) : v;
    }

    /// <summary>The minimap's reach: the walking radius on foot; in a car, eased towards the driving radius with speed.</summary>
    public static float MiniRadius(KesarMapData.Minimap c, bool driving, float kmh) =>
        driving ? Mathf.Lerp(c.radius_walk_m, c.radius_drive_m, Mathf.Clamp01(kmh / Mathf.Max(1f, c.drive_zoom_kmh))) : c.radius_walk_m;

    /// <summary>Metres as the player reads them.</summary>
    public static string Distance(float m) => m >= 1000f ? $"{m / 1000f:0.0} km" : $"{Mathf.Max(0f, Mathf.Round(m / 5f) * 5f):0} m";

    // ------------------------------------------------------------------ fonts from the configuration

    static readonly Dictionary<string, TMP_FontAsset> _fonts = new Dictionary<string, TMP_FontAsset>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => _fonts.Clear();

    /// <summary>The configured font (a file under Resources/KesarUI/Fonts); the Kesar UI fonts for their own names or a missing file.</summary>
    public static TMP_FontAsset Font(string name, bool heading)
    {
        if (string.IsNullOrEmpty(name) || name == "Silkscreen-Bold") return heading || name == "Silkscreen-Bold" ? KesarUI.HeadFont : KesarUI.BodyFont;
        if (name == "PixelifySans") return KesarUI.BodyFont;
        if (_fonts.TryGetValue(name, out var f) && f) return f;
        var src = Resources.Load<Font>("KesarUI/Fonts/" + name);
        f = src ? TMP_FontAsset.CreateFontAsset(src, 48, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true) : null;
        if (!f) return heading ? KesarUI.HeadFont : KesarUI.BodyFont;
        f.name = "KesarMap_" + name; _fonts[name] = f; return f;
    }

    public static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color col, bool heading = false)
    {
        var cfg = KesarMapData.Settings.style;
        var t = KesarUI.Text(parent, name, text, heading ? KesarUI.Role.Head : KesarUI.Role.Body, col);
        t.font = Font(heading ? cfg.font_heading : cfg.font_label, heading); t.fontSize = size;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.alignment = TextAlignmentOptions.Center;
        var le = t.GetComponent<UnityEngine.UI.LayoutElement>(); if (le) le.ignoreLayout = true;
        return t;
    }

    /// <summary>A marker graphic: an arrow (pointing up) or a square with a dot, drawn around (0, 0).</summary>
    public static KesarMapGraphic Arrow(Transform parent, string name, float size, Color fill, Color edge)
    {
        var g = KesarMapGraphic.Make(parent, name); float s = size * 0.5f;
        g.Tri(new Vector2(0, s * 1.25f), new Vector2(-s * 1.05f, -s * 1.05f), new Vector2(s * 1.05f, -s * 1.05f), edge);
        g.Tri(new Vector2(0, s), new Vector2(-s * 0.75f, -s * 0.8f), new Vector2(s * 0.75f, -s * 0.8f), fill);
        g.Centred(size * 2.6f); return g;
    }

    public static KesarMapGraphic Pin(Transform parent, string name, float size, Color fill, Color edge)
    {
        var g = KesarMapGraphic.Make(parent, name); float s = size * 0.5f;
        g.Rect(new Vector2(-s - 2f, -s - 2f), new Vector2(s + 2f, s + 2f), edge); g.Rect(new Vector2(-s, -s), new Vector2(s, s), fill);
        g.Disc(Vector2.zero, s * 0.35f, edge, 8); g.Centred(size + 6f); return g;
    }

    /// <summary>The personal car: a car-shaped block pointing up (its bonnet a lighter strip).</summary>
    public static KesarMapGraphic Car(Transform parent, string name, float size, Color fill, Color edge)
    {
        var g = KesarMapGraphic.Make(parent, name); float w = size * 0.32f, l = size * 0.5f;
        g.Rect(new Vector2(-w - 2f, -l - 2f), new Vector2(w + 2f, l + 2f), edge); g.Rect(new Vector2(-w, -l), new Vector2(w, l), fill);
        g.Rect(new Vector2(-w, l * 0.45f), new Vector2(w, l), Color.Lerp(fill, Color.white, 0.45f)); g.Centred(size * 1.2f); return g;
    }

    /// <summary>Draws a route's line into <paramref name="g"/> (units: metres from <paramref name="min"/>), from where the player has
    /// got to on it; the line keeps <paramref name="halfM"/> metres either side (its on-screen width divided by the zoom).</summary>
    public static void DrawRoute(KesarMapGraphic g, KesarRoute r, Vector2 min, float halfM, Color col, float alongM)
    {
        g.Clear(); if (r == null || r.points.Count < 2) { g.AtOrigin(Vector2.zero); return; }
        var pts = new List<Vector2>(r.points.Count);
        int i = 1; while (i < r.points.Count && r.along[i] <= alongM) i++;
        if (i >= r.points.Count) { g.AtOrigin(Vector2.zero); return; }
        float a = r.along[i - 1], b = r.along[i]; float t = b > a ? Mathf.Clamp01((alongM - a) / (b - a)) : 0f;
        pts.Add(Vector2.Lerp(r.points[i - 1], r.points[i], t) - min); for (; i < r.points.Count; i++) pts.Add(r.points[i] - min);
        g.Polyline(pts, halfM, col); g.Disc(pts[pts.Count - 1], halfM * 2.2f, col, 12); g.AtOrigin(Vector2.zero);
    }
}

/// <summary>
/// Puts the map rig into a Kesar scene (lane D, M2): the navigator, the minimap and the city map on one object. Lane A calls
/// <see cref="Ensure"/> once where it builds the Kesar runtime (one line, see Docs/direction/d/PROGRESS.md); nothing here edits A's files.
/// </summary>
public static class KesarMapRig
{
    public static GameObject Ensure(Transform parent = null)
    {
        if (KesarNavigator.Instance) return KesarNavigator.Instance.gameObject;
        var go = new GameObject("Kesar Map (lane D)"); if (parent) go.transform.SetParent(parent, false);
        go.AddComponent<KesarNavigator>(); go.AddComponent<KesarMinimap>(); go.AddComponent<KesarCityMap>();
        return go;
    }
}
