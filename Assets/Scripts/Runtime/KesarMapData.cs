using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The data behind Kesar's minimap, city map and routes (lane D, M2; Ishaan's brief 2026-12-24). Two files, both read only here:
/// <list type="bullet">
/// <item><c>Resources/KesarMap.json</c>: what the map draws, written by <c>FPSKitKesarMap.Export</c> from the frozen M4 data
/// (<c>WorldPlan/export/m4_map.json</c>, <c>g3a_streets.json</c>, tag m4-approved) and the WORLD-010 road classes
/// (<c>Resources/KesarRoads.json</c>). Generated, never edited by hand; every street, slot, crossing and gate keeps its permanent id
/// (WORLD-006). The frozen files are only read.</item>
/// <item><c>Resources/KesarMapConfig.json</c>: the look (colours, fonts, sizes), the routing knobs and the places to mark. Hand-edited
/// data, so the style stays changeable until his visual approval without touching code.</item>
/// </list>
/// Coordinates are true (basin) metres, x east and z north, as everywhere in Kesar; the streamer's origin is never in this data.
/// </summary>
public static class KesarMapData
{
    public const string MapResource = "KesarMap", ConfigResource = "KesarMapConfig";

    // ------------------------------------------------------------------ the generated map

    [Serializable] public class Street { public string id = "", key = "", name = "", cls = "", road = ""; public float width; public bool pedestrianPriority; public float[] pts = new float[0], poly = new float[0]; }
    [Serializable] public class Lane { public string key = "", kind = ""; public float width; public float[] pts = new float[0]; }
    [Serializable] public class Spot { public string id = "", street = ""; public float x, z, r; }
    [Serializable] public class Area { public string id = "", name = ""; public float[] poly = new float[0]; }
    [Serializable] public class Slot { public string id = "", key = "", kind = "", design = ""; public bool landmark; public float cx, cz; public float[] poly = new float[0], entrances = new float[0]; }
    [Serializable] public class SidewalkWidth { public string cls = ""; public float width; }
    [Serializable]
    public class Map
    {
        public string _about = "", tag = "", commit = "", sourceSha = "";
        [Tooltip("The neighbourhood's south-west corner and side, true metres.")] public float x, z, size;
        public Street[] streets = new Street[0]; public Lane[] lanes = new Lane[0]; public SidewalkWidth[] sidewalks = new SidewalkWidth[0];
        public Spot[] crossings = new Spot[0], chowks = new Spot[0], gates = new Spot[0];
        public Area[] open = new Area[0];
        [Tooltip("The river's west edge, x z pairs from south to north; the water lies east of it.")] public float[] water = new float[0];
        public Slot[] slots = new Slot[0];
        public Vector2 Min => new Vector2(x, z);
        public float SidewalkOf(string cls) { foreach (var s in sidewalks) if (s.cls == cls) return s.width; return 0f; }
        public Slot SlotById(string id) { foreach (var s in slots) if (s.id == id) return s; return null; }
    }

    // ------------------------------------------------------------------ the configuration (style, sizes, routing, places)

    [Serializable] public class Colour { public string name = "", hex = ""; }
    [Serializable] public class KindTone { public string kind = "", tone = ""; }
    [Serializable]
    public class Style
    {
        [Tooltip("Font files under Resources/KesarUI/Fonts (no extension). The Kesar UI fonts by default; any OFL font placed there can be named.")]
        public string font_label = "PixelifySans", font_heading = "Silkscreen-Bold";
        public float label_size = 18f, small_label_size = 15f, street_label_size = 16f;
        public Colour[] colours = new Colour[0];
        [Tooltip("Which colour (by name) each slot kind is drawn in; kinds not listed use 'plot'.")] public KindTone[] kinds = new KindTone[0];
        public Color Get(string name, Color fallback)
        {
            if (colours != null) foreach (var c in colours) if (c.name == name && ColorUtility.TryParseHtmlString(c.hex, out var v)) return v;
            return fallback;
        }
        public string ToneOf(string kind) { if (kinds != null) foreach (var k in kinds) if (k.kind == kind) return k.tone; return "plot"; }
    }
    [Serializable]
    public class Minimap
    {
        [Tooltip("True: the minimap turns with the player (his default, 2026-12-24). The player can switch it to north up on the city map.")] public bool heading_up_default = true;
        [Tooltip("Metres from the centre to the edge on foot.")] public float radius_walk_m = 110f;
        [Tooltip("Metres from the centre to the edge in a car, reached at drive_zoom_kmh.")] public float radius_drive_m = 200f;
        public float drive_zoom_kmh = 35f;
        [Tooltip("Desktop: the minimap's side as a share of the canvas height.")] public float desktop_height_share = 0.25f;
        [Tooltip("Handset: the minimap's side in millimetres of glass.")] public float handset_mm = 26f;
        [Tooltip("Gap to the screen edge, canvas units (desktop) and millimetres (handset).")] public float margin_px = 28f, margin_mm = 3f;
        [Tooltip("Handset: millimetres kept free at the top right for the pause button.")] public float handset_top_reserve_mm = 12f;
        public bool show_footprints = true, show_street_line = true;
        [Tooltip("Which corner the minimap sits in: top_right (default), top_left, bottom_right, bottom_left.")] public string corner = "top_right";
    }
    [Serializable]
    public class Full
    {
        [Tooltip("True: the full map is north up (his default, 2026-12-24); it can be switched to turn with the player.")] public bool north_up_default = true;
        [Tooltip("Zoom limits, canvas units per metre; the smallest zoom always fits the whole area.")] public float max_px_per_m = 8f;
        public float zoom_step = 1.25f, open_px_per_m = 2f;
        [Tooltip("Pan speed with the movement keys or a stick, canvas units a second.")] public float pan_px_s = 700f;
        [Tooltip("Desktop: the side panel's width, canvas units.")] public float side_panel_px = 440f;
        [Tooltip("Handset: the side column's width and each control's height, millimetres.")] public float handset_panel_mm = 34f, handset_button_mm = 10f;
        [Tooltip("A click this close (canvas units) to a place marker picks the place instead of a bare point.")] public float pick_px = 22f;
    }
    [Serializable]
    public class Route
    {
        [Tooltip("The route line's width on the minimap and on the city map, canvas units (constant on screen at any zoom).")] public float line_px = 6f, line_px_full = 7f;
        [Tooltip("Off the route by more than this (metres) for off_route_s seconds: a wrong turn, the route is planned again.")] public float walk_off_route_m = 10f, drive_off_route_m = 18f;
        public float off_route_s = 1.5f;
        [Tooltip("Never plan again sooner than this, seconds.")] public float min_replan_s = 1f;
        [Tooltip("Within this of the destination it counts as reached, metres.")] public float arrive_walk_m = 6f, arrive_drive_m = 15f;
        [Tooltip("'time' (the fastest by WORLD-010's limits) or 'distance' (the shortest) for driving routes.")] public string drive_cost = "time";
        [Tooltip("Pedestrian-priority streets (the bazaars) cost this many times their time or length to drive through; 1 = no extra.")] public float drive_pedestrian_priority_factor = 1f;
        [Tooltip("Lane endpoints join a street or another lane within its half width plus this, metres (walking fallback graph).")] public float join_m = 1.5f;
        [Tooltip("Follow the delivery job's target when no waypoint is set.")] public bool follow_job_target = true;
        [Tooltip("A destination farther than this from the driving network (or on a pedestrian-only street) is reached by parking and walking, metres.")] public float drive_reach_m = 25f;
        [Tooltip("Parking is looked for within this of a walk-only destination, metres.")] public float park_search_m = 400f;
    }
    [Serializable] public class PlaceDef { public string slot = "", label = "", kind = "", glyph = ""; }
    [Serializable] public class IconDef { [Tooltip("Place kind: home, shop, business, police, hospital, activity, landmark, owned_vehicle, property, parking, destination.")] public string kind = ""; public string glyph = "", colour = "", shape = "pin"; public float size = 14f; }
    [Serializable] public class ParkSpot { public string id = "", label = ""; public float x, z; [Tooltip("Street keys whose walk-only destinations this spot serves first (empty: any).")] public string[] serves = new string[0]; }
    [Serializable] public class StatusRules { public string[] closed_design_contains = { "closed" }; public string[] coming_soon_kinds = { "vacant", "development" }; }
    [Serializable] public class Vehicle { [Tooltip("ITEM-005: the personal vehicle is found by this text in its name until it has its permanent id (vehicle persistence, after PT-1a).")] public string name_tag = "ITEM-005"; public string glyph = "CAR"; }
    [Serializable]
    public class Config
    {
        public string _about = "";
        public Style style = new Style(); public Minimap minimap = new Minimap(); public Full full = new Full(); public Route route = new Route(); public Vehicle vehicle = new Vehicle();
        [Tooltip("Important places, by permanent slot id.")] public PlaceDef[] places = new PlaceDef[0];
        [Tooltip("Mark the shops the player can use in this build: the delivery jobs' pickups that are on (KesarJobs.json) and its shop item's shop.")] public bool shops_from_jobs = true;
        [Tooltip("The static map is cut into squares this many metres a side, so the minimap draws only the squares in view.")] public float chunk_m = 192f;
        [Tooltip("Map icons by place kind (glyph, colour name, size): data, so future businesses, police, hospitals, activities, owned vehicles and properties need no code.")] public IconDef[] icons = new IconDef[0];
        [Tooltip("Legal parking for walk-only destinations (true x z). Lane F's bays (Resources/KesarParking.json) are used too when present.")] public ParkSpot[] parking = new ParkSpot[0];
        public StatusRules status = new StatusRules();
        public IconDef IconFor(string kind) { if (icons != null) foreach (var i in icons) if (i.kind == kind) return i; return new IconDef { kind = kind, glyph = "?", colour = "place_landmark" }; }
    }

    // ------------------------------------------------------------------ loading

    static Map _map; static Config _cfg; static bool _mapMissing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _map = null; _cfg = null; _mapMissing = false; }

    /// <summary>The generated map, or null if it has not been exported yet (reported once).</summary>
    public static Map Data
    {
        get
        {
            if (_map != null || _mapMissing) return _map;
            var t = Resources.Load<TextAsset>(MapResource);
            if (!t) { _mapMissing = true; Debug.LogError("[KesarMap] Resources/KesarMap.json is missing: run Tools/kesar-map-export.py"); return null; }
            _map = Parse(t.text); return _map;
        }
    }

    public static Map Parse(string json) { var m = JsonUtility.FromJson<Map>(json) ?? new Map(); m.streets ??= new Street[0]; m.lanes ??= new Lane[0]; m.slots ??= new Slot[0]; m.crossings ??= new Spot[0]; m.chowks ??= new Spot[0]; m.gates ??= new Spot[0]; m.open ??= new Area[0]; m.water ??= new float[0]; m.sidewalks ??= new SidewalkWidth[0]; return m; }

    /// <summary>The configuration; the defaults above if the file is missing (reported once).</summary>
    public static Config Settings
    {
        get
        {
            if (_cfg != null) return _cfg;
            var t = Resources.Load<TextAsset>(ConfigResource);
            if (!t) Debug.LogError("[KesarMap] Resources/KesarMapConfig.json is missing; the built-in defaults are used");
            _cfg = t ? ParseConfig(t.text) : new Config();
            return _cfg;
        }
    }

    public static Config ParseConfig(string json) { var c = JsonUtility.FromJson<Config>(json) ?? new Config(); c.style ??= new Style(); c.minimap ??= new Minimap(); c.full ??= new Full(); c.route ??= new Route(); c.vehicle ??= new Vehicle(); c.places ??= new PlaceDef[0]; c.icons ??= new IconDef[0]; c.parking ??= new ParkSpot[0]; c.status ??= new StatusRules(); return c; }

    /// <summary>Tests: use these instead of the Resources files (null puts the files back).</summary>
    public static void Use(Map map, Config cfg) { _map = map; _cfg = cfg; _mapMissing = false; }

    // ------------------------------------------------------------------ places to mark

    public enum PlaceKind { Home, Shop, Landmark, Police }
    public struct Place { public string slot, label, glyph, kindName; public PlaceKind kind; public Vector2 at; public bool available; }

    /// <summary>What a plot is on the map: a building, one the player can use now, a closed one, or a coming-soon plot.</summary>
    public enum PlotStatus { Building, Accessible, Closed, ComingSoon }
    public static PlotStatus StatusOf(Slot s, Config c, ICollection<string> accessible)
    {
        if (accessible != null && accessible.Contains(s.id)) return PlotStatus.Accessible;
        foreach (var k in c.status.coming_soon_kinds) if (s.kind == k) return PlotStatus.ComingSoon;
        foreach (var d in c.status.closed_design_contains) if (!string.IsNullOrEmpty(s.design) && s.design.Contains(d)) return PlotStatus.Closed;
        return PlotStatus.Building;
    }

    [Serializable] class JobsDoc { public bool optional_jobs; public JobRow[] jobs = new JobRow[0]; public ShopItem shop_item; }
    [Serializable] class JobRow { public string id = ""; public bool essential; public JobPlace pickup; }
    [Serializable] class JobPlace { public string slot = "", name = ""; public double[] door = new double[0]; }
    [Serializable] class ShopItem { public string slot = "", place = ""; public double[] door = new double[0]; }

    /// <summary>
    /// The places the maps mark: the configured important places, then (with shops_from_jobs) every shop the player can use in this
    /// build, read from the jobs' own data (<c>Resources/KesarJobs.json</c>, LIFE-008): the pickups of the jobs that are on and the shop
    /// that sells the shop item. A place stands at its slot's first entrance (its door), else its footprint's centre.
    /// </summary>
    public static List<Place> Places(Map map, Config cfg, string jobsJson)
    {
        var list = new List<Place>(); var seen = new HashSet<string>();
        if (map == null) return list;
        Vector2 At(Slot s, double[] door) => door != null && door.Length >= 3 ? new Vector2((float)door[0], (float)door[2]) : s.entrances != null && s.entrances.Length >= 2 ? new Vector2(s.entrances[0], s.entrances[1]) : new Vector2(s.cx, s.cz);
        foreach (var p in cfg.places)
        {
            var s = map.SlotById(p.slot); if (s == null || !seen.Add(p.slot)) continue;
            list.Add(new Place { slot = p.slot, label = p.label, glyph = p.glyph, kindName = p.kind, kind = KindOf(p.kind), at = At(s, null), available = true });
        }
        if (!cfg.shops_from_jobs || string.IsNullOrEmpty(jobsJson)) return list;
        JobsDoc d; try { d = JsonUtility.FromJson<JobsDoc>(jobsJson); } catch (ArgumentException) { return list; }
        if (d == null) return list;
        if (d.jobs != null)
            foreach (var j in d.jobs)
            {
                if (j?.pickup == null || !(j.essential || d.optional_jobs)) continue;
                var s = map.SlotById(j.pickup.slot); if (s == null) continue;
                int i = list.FindIndex(x => x.slot == j.pickup.slot); var label = Short(j.pickup.name);
                var place = new Place { slot = s.id, label = label, glyph = "S", kindName = "shop", kind = PlaceKind.Shop, at = At(s, j.pickup.door), available = true };
                if (i >= 0) list[i] = place; else { list.Add(place); seen.Add(s.id); }
            }
        if (d.shop_item != null && !string.IsNullOrEmpty(d.shop_item.slot) && seen.Add(d.shop_item.slot))
        {
            var s = map.SlotById(d.shop_item.slot);
            if (s != null) list.Add(new Place { slot = s.id, label = Short(d.shop_item.place), glyph = "S", kindName = "shop", kind = PlaceKind.Shop, at = At(s, d.shop_item.door), available = true });
        }
        return list;
    }

    static PlaceKind KindOf(string k) => k == "home" ? PlaceKind.Home : k == "shop" ? PlaceKind.Shop : k == "police" ? PlaceKind.Police : PlaceKind.Landmark;
    static string Short(string name) { if (string.IsNullOrEmpty(name)) return ""; int c = name.IndexOf(','); return c > 0 ? name.Substring(0, c) : name; }

    /// <summary>The places for the running game (the jobs file from Resources).</summary>
    public static List<Place> Places() { var t = Resources.Load<TextAsset>("KesarJobs"); return Places(Data, Settings, t ? t.text : null); }
}
