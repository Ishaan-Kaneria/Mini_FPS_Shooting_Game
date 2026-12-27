using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Kesar UI's small pixel sprites (approved style 2026-12-11, `Docs/rules/UI.md` "Kesar UI style"), drawn in code
/// from 16 x 16 pixel maps so they stay crisp (point filtering, no mipmaps, no import settings to drift) and need no
/// asset. One character per pixel; '.' is clear. Item sprites are chosen by a product id's kind (<see cref="ForItem"/>).
/// The cache is cleared on play-mode entry (domain reload is off).
/// </summary>
public static partial class KesarSprites
{
    static Dictionary<string, Sprite> _cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _cache = null;

    // palette: i ivory, k ink outline, g green, G dark green, c cork, w white, s steel, S dark steel, r red, R dark red,
    // y amber, b blue, B dark blue, t tan, T dark tan, m mint, l light grey
    static readonly Dictionary<char, Color32> Pal = new Dictionary<char, Color32>
    {
        { 'i', new Color32(243, 235, 216, 255) }, { 'k', new Color32(10, 14, 30, 255) },
        { 'g', new Color32(46, 170, 92, 255) }, { 'G', new Color32(24, 110, 60, 255) },
        { 'c', new Color32(196, 150, 96, 255) }, { 'w', new Color32(250, 250, 245, 255) },
        { 's', new Color32(170, 178, 196, 255) }, { 'S', new Color32(96, 104, 126, 255) },
        { 'r', new Color32(214, 64, 56, 255) }, { 'R', new Color32(140, 36, 36, 255) },
        { 'y', new Color32(242, 179, 61, 255) }, { 'b', new Color32(80, 150, 230, 255) },
        { 'B', new Color32(36, 70, 140, 255) }, { 't', new Color32(232, 214, 176, 255) },
        { 'T', new Color32(170, 140, 100, 255) }, { 'm', new Color32(62, 230, 160, 255) },
        { 'l', new Color32(200, 206, 222, 255) },
    };

    static readonly Dictionary<string, string[]> Maps = new Dictionary<string, string[]>
    {
        ["bottle_green"] = new[] {
            "......cc........", "......cc........", "......gg........", "......gg........", ".....gggg.......", "....gggggg......",
            "....gwgggg......", "....gwgggg......", "....gwgggg......", "....gwgggG......", "....gwgggG......", "....gwgggG......",
            "....ggggGG......", "....ggggGG......", "....GGGGGG......", "................" },
        ["bottle_red"] = new[] {
            "......rr........", "......ww........", "......rr........", "......rr........", ".....rrrr.......", "....rrrrrr......",
            "....rwwwwr......", "....rwyywr......", "....rwwwwr......", "....rrrrrR......", "....rwrrrR......", "....rwrrrR......",
            "....rrrrRR......", "....rrrrRR......", "....RRRRRR......", "................" },
        ["can"] = new[] {
            "................", "................", "................", ".....ssss.......", "....SssssS......", "....rrrrrr......",
            "....rwrrrR......", "....rwwwrR......", "....rwrrrR......", "....rwrrrR......", "....rwwwrR......", "....rrrrrR......",
            "....rrrrRR......", "....SssssS......", ".....SSSS.......", "................" },
        ["soap"] = new[] {
            "................", "................", "................", "................", "...tttttttttt...", "..tiiiiiiiiiiT..",
            "..tiTTiTTiTTiT..", "..tiTiiTiiTiiT..", "..tiTTiTiiTTiT..", "..tiiTiTiiTiiT..", "..tiTTiTTiTiiT..", "..tiiiiiiiiiiT..",
            "...TTTTTTTTTT...", "................", "................", "................" },
        ["pack"] = new[] {
            "................", "....yyyyyyyy....", "....yrrrrrry....", "....yyyyyyyy....", "....ywwwwwwy....", "....ywrrrrwy....",
            "....ywwwwwwy....", "....ywrrwwwy....", "....ywwwwwwy....", "....yyyyyyyy....", "....yTTTTTTy....", "....yyyyyyyy....",
            "....TTTTTTTT....", "................", "................", "................" },
        ["tv"] = new[] {
            "................", "................", ".kkkkkkkkkkkkkk.", ".kSSSSSSSSSSSSk.", ".kSbbbbbbbbbbSk.", ".kSbBbbbbbbbbSk.",
            ".kSbbBbbbbbbbSk.", ".kSbbbbbbbbbbSk.", ".kSbbbbbbbbbbSk.", ".kSbbbbbbbbbbSk.", ".kSSSSSSSSSSSSk.", ".kkkkkkkkkkkkkk.",
            "......kSSk......", "....kkkkkkkk....", "................", "................" },
        ["tiffin"] = new[] {
            "................", ".......ss.......", "......s..s......", "....ssssssss....", "...slllllllls...", "...sSSSSSSSSs...",
            "...slllllllls...", "...sSSSSSSSSs...", "...slllllllls...", "...sSSSSSSSSs...", "...slllllllls...", "...sSSSSSSSSs...",
            "....SSSSSSSS....", "................", "................", "................" },
        // interface icons (ivory line art, as in the reference)
        ["bag"] = new[] {
            "................", ".....iiiiii.....", "....i......i....", "....i......i....", "..iiiiiiiiiiii..", ".iiiiiiiiiiiiii.",
            ".ii..........ii.", ".ii..iiiiii..ii.", ".ii..i....i..ii.", ".ii..iiiiii..ii.", ".ii..........ii.", ".iiiiiiiiiiiiii.",
            ".iiiiiiiiiiiiii.", "................", "................", "................" },
        ["coins"] = new[] {
            "................", ".........iiiii..", "........i.....i.", "........iiiiiii.", "........i.....i.", "...iiiiiiiiiiii.",
            "..i.....i.....i.", "..iiiiiiiiiiiii.", "..i.....i.....i.", "..iiiiiiiiiiiii.", "..i.....i.....i.", "..iiiiiiiiiiii..",
            "..i.....i.......", "...iiiii........", "................", "................" },
        ["fridge"] = new[] {
            "....iiiiiiii....", "....i......i....", "....i.i....i....", "....i.i....i....", "....i......i....", "....iiiiiiii....",
            "....i......i....", "....i.i....i....", "....i.i....i....", "....i.i....i....", "....i......i....", "....i......i....",
            "....iiiiiiii....", ".....i....i.....", "................", "................" },
        ["box"] = new[] {
            "................", "................", "..iiiiiiiiiiii..", "..i..........i..", "..iiiiiiiiiiii..", "..ii........ii..",
            "..ii..iiii..ii..", "..ii........ii..", "..ii........ii..", "..ii........ii..", "..ii........ii..", "..iiiiiiiiiiii..",
            "................", "................", "................", "................" },
        ["bill"] = new[] {
            "...iiiiiiii.....", "...i......ii....", "...i......i.i...", "...i......iiii..", "...i.iiii....i..", "...i.........i..",
            "...i.iiiiiii.i..", "...i.........i..", "...i.iiiiiii.i..", "...i.........i..", "...i.iiiii...i..", "...i.........i..",
            "...iiiiiiiiiii..", "................", "................", "................" },
        ["shop"] = new[] {
            "................", ".iiiiiiiiiiiiii.", ".i.i.i.i.i.i.ii.", "iiiiiiiiiiiiiiii", ".i.ii.ii.ii.ii.i", "..iiiiiiiiiiii..",
            "..i..........i..", "..i.iiii.iii.i..", "..i.i..i.i.i.i..", "..i.i..i.iii.i..", "..i.i..i.....i..", "..iiiiiiiiiiii..",
            "................", "................", "................", "................" },
        ["badge"] = new[] {
            "................", ".......ii.......", ".....ii..ii.....", "...ii......ii...", "...i...ii...i...", "...i..iiii..i...",
            "...i...ii...i...", "...i..i..i..i...", "....i......i....", ".....i....i.....", "......i..i......", ".......ii.......",
            "................", "................", "................", "................" },
        ["map"] = new[] {
            "................", "..iii....iii....", ".i..iiiii..iiii.", ".i..i...i..i..i.", ".i..i...i..i..i.", ".i..i...i..i..i.",
            ".i..i...i..i..i.", ".i..i...i..i..i.", ".i..i...i..i..i.", ".i..i...i..i..i.", ".iiii..iiii...i.", "......i....iii..",
            "................", "................", "................", "................" },
        ["person"] = new[] {
            "................", "......iiii......", ".....i....i.....", ".....i....i.....", ".....i....i.....", "......iiii......",
            "....iiiiiiii....", "...i........i...", "...i........i...", "...i........i...", "...iiiiiiiiii...", "................",
            "................", "................", "................", "................" },
        ["pin"] = new[] {
            "................", "......iiii......", ".....i....i.....", "....i..ii..i....", "....i.i..i.i....", "....i..ii..i....",
            ".....i....i.....", ".....i....i.....", "......i..i......", "......i..i......", ".......ii.......", "................",
            "................", "................", "................", "................" },
    };

    /// <summary>A sprite by id (see the maps); an unknown id gets the plain box.</summary>
    public static Sprite Get(string id)
    {
        if (_cache == null) _cache = new Dictionary<string, Sprite>();
        if (string.IsNullOrEmpty(id) || !Maps.ContainsKey(id) && !Icons.ContainsKey(id)) id = "box";
        if (_cache.TryGetValue(id, out var s) && s) return s;
        var map = Maps.TryGetValue(id, out var m0) ? m0 : Icons[id];
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Kesar_" + id };
        var px = new Color32[256];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                char c = y < map.Length && x < map[y].Length ? map[y][x] : '.';
                px[(15 - y) * 16 + x] = Pal.TryGetValue(c, out var col) ? col : new Color32(0, 0, 0, 0);
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        s = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        s.name = tex.name;
        return _cache[id] = s;
    }

    /// <summary>The item sprite for a product or household item id.</summary>
    public static Sprite ForItem(string itemId)
    {
        string i = (itemId ?? "").ToLowerInvariant();
        if (i.Contains("_can")) return Get("can");
        if (i.Contains("cola")) return Get("bottle_red");
        if (i.Contains("lemon") || i.Contains("nimbu") || i.Contains("soda")) return Get("bottle_green");
        if (i.Contains("soap")) return Get("soap");
        if (i.Contains("tv")) return Get("tv");
        if (i.Contains("tiffin")) return Get("tiffin");
        return Get("pack");
    }
}
