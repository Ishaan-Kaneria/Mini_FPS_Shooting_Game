using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Flat shapes as one UI mesh (lane D, M2): triangles, quads, thick lines, polygons, discs, each vertex its own colour. The maps are
/// drawn with these from vector data, never by a second camera (his brief 2026-12-24: no unnecessary rendering cameras; the level
/// minimap's reasoning, <c>Minimap.cs</c>): the mesh is made once and moved, turned and scaled by its RectTransform, so a frame costs
/// a transform, not a redraw. Never a raycast target.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class KesarMapGraphic : MaskableGraphic
{
    readonly List<Vector2> _p = new List<Vector2>(); readonly List<Color32> _c = new List<Color32>(); readonly List<int> _t = new List<int>();
    Vector2 _offset;

    public int VertexCount => _p.Count;
    public bool Empty => _t.Count == 0;

    public void Clear() { _p.Clear(); _c.Clear(); _t.Clear(); SetVerticesDirty(); }

    public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) { int i = _p.Count; _p.Add(a); _p.Add(b); _p.Add(c); Color32 k = col; _c.Add(k); _c.Add(k); _c.Add(k); _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); }

    /// <summary>A quad from its four corners, in order around it.</summary>
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
    {
        int i = _p.Count; _p.Add(a); _p.Add(b); _p.Add(c); _p.Add(d); Color32 k = col; for (int n = 0; n < 4; n++) _c.Add(k);
        _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
    }

    public void Rect(Vector2 min, Vector2 max, Color col) => Quad(min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y), col);

    /// <summary>A line <paramref name="half"/> wide either side, its ends carried on by the same, so joints of a polyline close.</summary>
    public void Segment(Vector2 a, Vector2 b, float half, Color col, bool caps = true)
    {
        var d = b - a; float l = d.magnitude; if (l < 1e-4f) return; d /= l; if (caps) { a -= d * half; b += d * half; }
        var n = new Vector2(-d.y, d.x) * half; Quad(a + n, b + n, b - n, a - n, col);
    }

    public void Polyline(IList<Vector2> pts, float half, Color col, int from = 0, int to = -1)
    {
        if (to < 0) to = pts.Count - 1; for (int i = from; i < to; i++) Segment(pts[i], pts[i + 1], half, col);
    }

    public void Disc(Vector2 c, float r, Color col, int sides = 12)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
            Tri(c, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, col);
        }
    }

    /// <summary>Any simple polygon (ear clipping; collinear points dropped first).</summary>
    public void Polygon(Vector2[] poly, Color col)
    {
        var tris = new List<int>(); var pts = KesarMapDrawing.Simplify(poly); KesarMapDrawing.EarClip(pts, tris);
        for (int i = 0; i + 2 < tris.Count; i += 3) Tri(pts[tris[i]], pts[tris[i + 1]], pts[tris[i + 2]], col);
    }

    /// <summary>Puts the rect around what was drawn (anchored at the parent's bottom left): the shapes stay where they were drawn
    /// in the parent's units, and a mask can leave the whole piece out when it is off the view.</summary>
    public void Fit()
    {
        if (_p.Count == 0) { SetVerticesDirty(); return; }
        Vector2 lo = _p[0], hi = _p[0]; foreach (var p in _p) { lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
        var rt = rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero; rt.anchoredPosition = lo; rt.sizeDelta = Vector2.Max(hi - lo, Vector2.one * 0.01f); rt.localRotation = Quaternion.identity; rt.localScale = Vector3.one;
        _offset = lo; SetVerticesDirty();
    }

    /// <summary>For a marker: shapes drawn around (0, 0), the rect centred on it.</summary>
    public void Centred(float size)
    {
        var rt = rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = Vector2.one * size; _offset = Vector2.zero; SetVerticesDirty();
    }

    /// <summary>For a line drawn in its parent's units with no fitting (the route): the rect at the parent's origin.</summary>
    public void AtOrigin(Vector2 size)
    {
        var rt = rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero; rt.anchoredPosition = Vector2.zero; rt.sizeDelta = size; _offset = Vector2.zero; SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); var v = UIVertex.simpleVert;
        for (int i = 0; i < _p.Count; i++) { v.position = _p[i] - _offset; v.color = _c[i]; vh.AddVert(v); }
        for (int i = 0; i + 2 < _t.Count; i += 3) vh.AddTriangle(_t[i], _t[i + 1], _t[i + 2]);
    }

    public static KesarMapGraphic Make(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(KesarMapGraphic)); go.transform.SetParent(parent, false);
        var g = go.GetComponent<KesarMapGraphic>(); g.raycastTarget = false; return g;
    }
}

/// <summary>
/// Draws the static city map from <see cref="KesarMapData.Map"/> into a content rect whose units are metres from the area's
/// south-west corner (lane D, M2). Layers, bottom to top: ground, water, open spaces and chowks, plots by kind, pavements, lanes,
/// streets by WORLD-010 class, crossings and gates. Each layer is cut into squares (chunk_m) so a mask leaves out what is off the view.
/// </summary>
public static class KesarMapDrawing
{
    public struct Stats { public int graphics, vertices, maxVertices; }

    public static Color C(KesarMapData.Config cfg, string name, Color fallback) => cfg.style.Get(name, fallback);

    public static Stats Build(RectTransform content, KesarMapData.Map map, KesarMapData.Config cfg)
    {
        var st = new Stats(); if (map == null) return st;
        var min = map.Min; float chunk = Mathf.Max(32f, cfg.chunk_m);
        var layers = new List<RectTransform>(); var pieces = new Dictionary<(int, int, int), KesarMapGraphic>();
        string[] names = { "Ground", "Water", "Open", "Plots", "Pavements", "Lanes", "Streets", "Marks" };
        foreach (var n in names) { var r = UIKit.Rect(content, n); r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; r.sizeDelta = Vector2.zero; layers.Add(r); }
        KesarMapGraphic G(int layer, Vector2 at)
        {
            var k = (layer, Mathf.FloorToInt((at.x - min.x) / chunk), Mathf.FloorToInt((at.y - min.y) / chunk));
            if (!pieces.TryGetValue(k, out var g)) pieces[k] = g = KesarMapGraphic.Make(layers[layer], $"{names[layer]} {k.Item2},{k.Item3}");
            return g;
        }
        Vector2 L(float x, float z) => new Vector2(x, z) - min;
        Vector2[] P(float[] f) { var p = KesarRouteGraph.Pts(f); for (int i = 0; i < p.Length; i++) p[i] -= min; return p; }
        Vector2 Mid(Vector2[] p) { var s = Vector2.zero; foreach (var q in p) s += q; return p.Length > 0 ? s / p.Length : s; }

        // ground and water
        float size = map.size; G(0, min + Vector2.one * size * 0.5f).Rect(Vector2.zero, Vector2.one * size, C(cfg, "ground", new Color32(26, 34, 56, 255)));
        var water = C(cfg, "water", new Color32(31, 59, 92, 255));
        for (int i = 0; i + 3 < map.water.Length; i += 2)
        {
            var a = L(map.water[i], map.water[i + 1]); var b = L(map.water[i + 2], map.water[i + 3]);
            G(1, new Vector2(map.water[i], map.water[i + 1])).Quad(a, b, new Vector2(size, b.y), new Vector2(size, a.y), water);
        }
        // open spaces and chowks
        var open = C(cfg, "open", new Color32(34, 53, 46, 255));
        foreach (var o in map.open) { var p = P(o.poly); if (p.Length >= 3) G(2, Mid(p) + min).Polygon(p, open); }
        var chowk = C(cfg, "chowk", new Color32(42, 58, 70, 255));
        foreach (var c in map.chowks) G(2, new Vector2(c.x, c.z)).Disc(L(c.x, c.z), Mathf.Max(2f, c.r), chowk);
        // plots
        if (cfg.minimap.show_footprints)
        {
            var usable = new HashSet<string>(); foreach (var pl in KesarMapData.Places()) if (pl.available) usable.Add(pl.slot);
            foreach (var s in map.slots)
            {
                var p = P(s.poly); if (p.Length < 3) continue;
                var ps = KesarMapData.StatusOf(s, cfg, usable);
                string tone = ps == KesarMapData.PlotStatus.Accessible ? "plot_accessible" : ps == KesarMapData.PlotStatus.Closed ? "plot_closed" : ps == KesarMapData.PlotStatus.ComingSoon ? "plot_coming_soon" : cfg.style.ToneOf(s.kind);
                G(3, new Vector2(s.cx, s.cz)).Polygon(p, C(cfg, tone, C(cfg, cfg.style.ToneOf(s.kind), new Color32(46, 55, 86, 255))));
            }
        }
        // pavements, lanes, streets
        var pave = C(cfg, "pavement", new Color32(89, 97, 127, 255));
        foreach (var s in map.streets) { var p = P(s.pts); float half = s.width * 0.5f + map.SidewalkOf(s.cls); for (int i = 0; i + 1 < p.Length; i++) G(4, (p[i] + p[i + 1]) * 0.5f + min).Segment(p[i], p[i + 1], half, pave); }
        var lane = C(cfg, "lane", new Color32(110, 118, 152, 255));
        foreach (var l in map.lanes) { var p = P(l.pts); for (int i = 0; i + 1 < p.Length; i++) G(5, (p[i] + p[i + 1]) * 0.5f + min).Segment(p[i], p[i + 1], Mathf.Max(0.8f, l.width * 0.5f), lane); }
        foreach (var s in map.streets)
        {
            var col = C(cfg, "road_" + s.road, new Color32(169, 163, 144, 255)); var p = P(s.poly);
            if (p.Length >= 3) G(6, Mid(p) + min).Polygon(p, col);
            else { var c = P(s.pts); for (int i = 0; i + 1 < c.Length; i++) G(6, (c[i] + c[i + 1]) * 0.5f + min).Segment(c[i], c[i + 1], s.width * 0.5f, col, false); }
        }
        // crossings (a bar across the street) and pol gates
        var zebra = C(cfg, "crossing", new Color32(232, 226, 208, 255));
        foreach (var x in map.crossings)
        {
            Street(map, x.street, out var dir, out float w); var at = L(x.x, x.z); var across = new Vector2(-dir.y, dir.x);
            G(7, new Vector2(x.x, x.z)).Segment(at - across * w * 0.5f, at + across * w * 0.5f, 1.5f, zebra, false);
        }
        var gate = C(cfg, "gate", new Color32(160, 168, 196, 255));
        foreach (var g in map.gates) G(7, new Vector2(g.x, g.z)).Rect(L(g.x, g.z) - Vector2.one * 1.6f, L(g.x, g.z) + Vector2.one * 1.6f, gate);

        foreach (var g in pieces.Values) { g.Fit(); st.graphics++; st.vertices += g.VertexCount; st.maxVertices = Mathf.Max(st.maxVertices, g.VertexCount); }
        return st;
    }

    /// <summary>A street's direction (its first segment) and width, by id or key.</summary>
    public static void Street(KesarMapData.Map map, string id, out Vector2 dir, out float width)
    {
        dir = Vector2.up; width = 6f;
        foreach (var s in map.streets) if (s.id == id || s.key == id) { if (s.pts.Length >= 4) dir = new Vector2(s.pts[2] - s.pts[0], s.pts[3] - s.pts[1]).normalized; width = s.width; return; }
    }

    // ------------------------------------------------------------------ polygons

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    /// <summary>The polygon without repeated or collinear points, and without a closing repeat of the first.</summary>
    public static Vector2[] Simplify(Vector2[] poly)
    {
        var l = new List<Vector2>(poly); bool again = true;
        while (again && l.Count > 3)
        {
            again = false;
            for (int i = 0; i < l.Count && l.Count > 3; i++)
            {
                var a = l[(i + l.Count - 1) % l.Count]; var b = l[i]; var c = l[(i + 1) % l.Count];
                if ((b - a).sqrMagnitude < 1e-6f || Mathf.Abs(Cross(b - a, c - b)) < 1e-4f) { l.RemoveAt(i); again = true; i--; }
            }
        }
        return l.ToArray();
    }

    /// <summary>Ear clipping of a simple polygon into triangle indices (counter-clockwise output).</summary>
    public static void EarClip(Vector2[] p, List<int> tris)
    {
        int n = p.Length; if (n < 3) return; float area = 0f; for (int i = 0; i < n; i++) area += Cross(p[i], p[(i + 1) % n]);
        var idx = new List<int>(n); for (int i = 0; i < n; i++) idx.Add(area >= 0f ? i : n - 1 - i);
        int guard = 0;
        while (idx.Count > 3 && guard++ < 4 * n)
        {
            bool cut = false;
            for (int i = 0; i < idx.Count; i++)
            {
                int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                if (Cross(p[b] - p[a], p[c] - p[b]) <= 1e-6f) continue;
                bool inside = false;
                foreach (int j in idx) { if (j == a || j == b || j == c) continue; if (InTri(p[j], p[a], p[b], p[c])) { inside = true; break; } }
                if (inside) continue;
                tris.Add(a); tris.Add(b); tris.Add(c); idx.RemoveAt(i); cut = true; break;
            }
            if (!cut) break;
        }
        for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }   // the last three (or a fan of what would not clip)
    }

    static bool InTri(Vector2 q, Vector2 a, Vector2 b, Vector2 c) => Cross(b - a, q - a) >= 0f && Cross(c - b, q - b) >= 0f && Cross(a - c, q - c) >= 0f;
}
