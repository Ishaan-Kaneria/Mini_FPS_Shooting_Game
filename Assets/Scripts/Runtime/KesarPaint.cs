using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The wall, band and roof colour of one copy of a building, chosen from its permanent placement id alone (WORLD-006, WORLD-007),
/// so it never changes and copies in a row differ. The colours are data (WorldSettings.json, kesar_new). The shader
/// FPSKit/KesarBuilding reads the choice as one number on the renderer, so every copy keeps the type's meshes and materials.
/// </summary>
public static class KesarPaint
{
    /// <summary>Which part a vertex belongs to (uv1.z in the mesh).</summary>
    public const int Wall = 1, Band = 2, Roof = 3;
    /// <summary>The picture a band or a roof is painted on (the slices of the approved street set's surface array).</summary>
    public const int BandSlice = 3, RustSlice = 4;

    struct Coat { public Color32 colour; public int slice; }
    static Coat[] _walls, _bands, _roofs;
    static readonly Dictionary<(Material, Color32), Material> _tinted = new Dictionary<(Material, Color32), Material>();
    static readonly Dictionary<Material, Material> _fading = new Dictionary<Material, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        _walls = _bands = _roofs = null;
        foreach (var m in _tinted.Values) if (m) Object.DestroyImmediate(m); _tinted.Clear();
        foreach (var m in _fading.Values) if (m) Object.DestroyImmediate(m); _fading.Clear();
    }

    static Coat[] Read(string[] from, int most)
    {
        var l = new Coat[Mathf.Min(most, from.Length)];
        for (int i = 0; i < l.Length; i++) { var p = from[i].Split(':'); ColorUtility.TryParseHtmlString("#" + p[p.Length - 1], out var c); l[i] = new Coat { colour = c, slice = p.Length > 1 ? int.Parse(p[0]) : 0 }; }
        return l;
    }

    /// <summary>Makes sure the colours are read and the shader has them.</summary>
    public static void Use()
    {
        if (_walls != null) return;
        var k = WorldSettings.KesarNew; _walls = Read(k.walls, 32); _bands = Read(k.bands, 32); _roofs = Read(k.roofs, 16);
        Vector4[] Gpu(Coat[] a, int n) { var v = new Vector4[n]; for (int i = 0; i < n; i++) { var x = a[i % a.Length]; var c = ((Color)x.colour).linear; v[i] = new Vector4(c.r, c.g, c.b, x.slice); } return v; }
        Shader.SetGlobalVectorArray("_KesarWalls", Gpu(_walls, 32)); Shader.SetGlobalVectorArray("_KesarBands", Gpu(_bands, 32)); Shader.SetGlobalVectorArray("_KesarRoofs", Gpu(_roofs, 16));
    }

    static uint Mix(uint n, uint salt) { unchecked { uint x = n * 2654435761u + salt * 40503u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; x *= 3266489917u; return x ^ (x >> 16); } }
    static float Light(Color32 c) => (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;

    /// <summary>This placement's colours as the number the shader reads. The id's own number decides: neighbours in a row have numbers
    /// in a row, and those never share a wall colour (the factors were picked so that no two of Kesar's copies within 16 m share or nearly share
    /// one: 0 of 1,136 pairs, 2026-12-16; changing them repaints the city). A band always stands out from its wall.</summary>
    public static uint Choose(string id)
    {
        Use(); uint n = 0; foreach (char ch in id) if (ch >= '0' && ch <= '9') n = unchecked(n * 10 + (uint)(ch - '0'));
        uint wall = (n * 23 + (n >> 5) * 29) % (uint)_walls.Length; float l = Light(_walls[wall].colour);
        var fit = new List<uint>(); for (uint i = 0; i < _bands.Length; i++) if (Mathf.Abs((_bands[i].slice == RustSlice ? 0.42f : Light(_bands[i].colour)) - l) > 0.16f) fit.Add(i);
        uint band = fit[(int)(Mix(n, 2) % (uint)fit.Count)], roof = Mix(n, 3) % (uint)_roofs.Length;
        return 1u | wall << 1 | band << 6 | roof << 11;
    }

    /// <summary>The same choice on the processor, for the joined far blocks: the vertex's colour and surface slice.</summary>
    public static void Apply(uint paint, int part, ref Color32 colour, ref float slice)
    {
        if ((paint & 1) == 0 || part == 0) return; Use();
        var c = part == Wall ? _walls[(paint >> 1) & 31] : part == Band ? _bands[(paint >> 6) & 31] : _roofs[(paint >> 11) & 15];
        colour = new Color32(c.colour.r, c.colour.g, c.colour.b, colour.a); if (c.slice > 0) slice = c.slice;
    }

    /// <summary>A material with Ishaan's own colour for one copy over it (kesar_changes.json); shared by every copy of that colour.</summary>
    public static Material Tinted(Material m, Color tint)
    {
        if (!m || tint == Color.white || !m.HasProperty("_Tint")) return m; var key = (m, (Color32)tint);
        if (!_tinted.TryGetValue(key, out var t) || !t) { _tinted[key] = t = new Material(m) { hideFlags = HideFlags.HideAndDontSave }; t.SetColor("_Tint", tint); }
        return t;
    }

    /// <summary>The variant of a building material that fades by a dot pattern; glass and stains have none.</summary>
    public static Material Fading(Material m)
    {
        if (!m || m.shader.name != "FPSKit/KesarBuilding") return m;
        if (!_fading.TryGetValue(m, out var f) || !f) { _fading[m] = f = new Material(m) { hideFlags = HideFlags.HideAndDontSave }; f.EnableKeyword("_KESAR_FADE"); }
        return f;
    }

    public static uint Fade(uint paint, float t, bool leaving) => paint & 0x7FFFu | (uint)Mathf.RoundToInt(Mathf.Clamp01(t) * 63f) << 16 | (leaving ? 1u << 22 : 0u);
}
