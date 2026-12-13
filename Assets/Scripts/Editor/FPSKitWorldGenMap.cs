#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G1 map import: the approved M4 map (<c>WorldPlan/export/m4_map.json</c>, written by
    /// <c>Tools/worldmap/wm_export.py</c>) and the frozen id list (<c>WorldPlan/baseline/m4-frozen-ids.json</c>).
    /// The shapes are JsonUtility-friendly on purpose (flat float arrays, lists of records): no new package.
    ///
    /// <see cref="Validate"/> runs on every load and before every generation run: ids unique, each frozen generation id
    /// present under its own key, no retired id in use, and each element's cell/tile/region equal to
    /// <see cref="WorldGrid"/> of its position (the cross-language grid check on real data). A failing map refuses to
    /// generate, so a lost frozen id can never be published (G1 requirement 8; WORLD-006).
    /// </summary>
    public static class WorldGenMap
    {
        [Serializable] public class Grid { public double origin, extent; public int cell, tile, region; }
        [Serializable] public class Area { public double x, z, size, ground; }

        [Serializable]
        public class Slot
        {
            public string id, key, kind, design, designType;
            public int storeys;
            public float heightLimit;
            public bool secured, interior, @fixed;
            public string[] roofRemoved;
            public double[] poly;
            public double cx, cz;
            public double[] entrances;
            public string cell, tile, region;
        }

        [Serializable] public class District { public string id, key, name, style, use; public double[] poly; }
        [Serializable] public class Road { public string id, key, cls; public double width; public double[] pts, poly; }
        [Serializable] public class Point { public string id, key, kind; public double x, z, size; }

        [Serializable]
        public class Map
        {
            public int version;
            public string tag, commit, registrySha256, placeholderText;
            public int seed;
            public Grid grid;
            public Area neighbourhood;
            public List<Slot> slots = new List<Slot>();
            public List<District> districts = new List<District>();
            public List<Road> roads = new List<Road>();
            public List<Point> points = new List<Point>();
        }

        [Serializable] public class FrozenEntry { public string key, id; }

        [Serializable]
        public class Frozen
        {
            public string tag, commit;
            public List<string> generationIds = new List<string>();
            public List<FrozenEntry> frozen = new List<FrozenEntry>();
            public List<string> retired = new List<string>();
        }

        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
        public static string DefaultMapPath => Path.Combine(ProjectRoot, "WorldPlan", "export", "m4_map.json");
        public static string DefaultFrozenPath => Path.Combine(ProjectRoot, "WorldPlan", "baseline", "m4-frozen-ids.json");

        public static Map Load(string path = null) => JsonUtility.FromJson<Map>(File.ReadAllText(path ?? DefaultMapPath));
        public static Frozen LoadFrozen(string path = null) => JsonUtility.FromJson<Frozen>(File.ReadAllText(path ?? DefaultFrozenPath));

        /// <summary>A deep copy (tests edit copies, never the approved map).</summary>
        public static Map Clone(Map m) => JsonUtility.FromJson<Map>(JsonUtility.ToJson(m));

        public static IEnumerable<(string id, string key)> AllIds(Map m) =>
            m.slots.Select(s => (s.id, s.key)).Concat(m.districts.Select(d => (d.id, d.key)))
             .Concat(m.roads.Select(r => (r.id, r.key))).Concat(m.points.Select(p => (p.id, p.key)));

        /// <summary>Save v2 occupied-slot protection (SAVE_V2_PROPOSAL.md section 4): the save's occupied slots (SaveV2.OccupiedSlots)
        /// join the frozen ids, so a re-plan or design swap that drops one fails validation before anything is published.</summary>
        public static Frozen WithOccupied(Frozen f, IEnumerable<string> occupied)
        {
            var c = new Frozen { tag = f?.tag, commit = f?.commit, frozen = f?.frozen.ToList() ?? new List<FrozenEntry>(), retired = f?.retired.ToList() ?? new List<string>() };
            c.generationIds = (f?.generationIds ?? new List<string>()).Concat(occupied).Distinct().ToList();
            return c;
        }

        /// <summary>Problems that refuse generation; empty = the map may be generated.</summary>
        public static List<string> Validate(Map m, Frozen f)
        {
            var problems = new List<string>();
            if (m == null) { problems.Add("no map"); return problems; }
            if (m.grid == null || m.grid.origin != WorldGrid.OriginM || m.grid.cell != WorldGrid.CellM || m.grid.tile != WorldGrid.TileM || m.grid.region != WorldGrid.RegionM)
                problems.Add("the map's grid differs from WorldGrid (origin -12544, 128 / 256 / 1,024 m)");
            var byId = new Dictionary<string, string>();
            foreach (var (id, key) in AllIds(m))
            {
                if (string.IsNullOrEmpty(id)) { problems.Add($"element {key} has no id"); continue; }
                if (byId.TryGetValue(id, out var other)) problems.Add($"id {id} used by {other} and {key}");
                else byId[id] = key;
            }
            if (f != null)
            {
                var frozenKey = new Dictionary<string, string>();
                foreach (var e in f.frozen) frozenKey[e.id] = e.key;
                foreach (var id in f.generationIds)
                {
                    if (!byId.TryGetValue(id, out var key)) problems.Add($"frozen id {id} ({(frozenKey.TryGetValue(id, out var k) ? k : "?")}) is missing from the map");
                    else if (frozenKey.TryGetValue(id, out var fk) && fk != key) problems.Add($"frozen id {id} belongs to {fk} but the map gives it to {key}");
                }
                var retired = new HashSet<string>(f.retired);
                foreach (var id in byId.Keys)
                    if (retired.Contains(id)) problems.Add($"retired id {id} is in use by {byId[id]}");
            }
            foreach (var s in m.slots)
            {
                string c = WorldGrid.CellName(s.cx, s.cz), t = WorldGrid.TileName(s.cx, s.cz), r = WorldGrid.RegionName(s.cx, s.cz);
                if (c != s.cell || t != s.tile || r != s.region)
                    problems.Add($"{s.id} {s.key}: grid names {s.cell}/{s.tile}/{s.region} but WorldGrid gives {c}/{t}/{r}");
                if (s.poly == null || s.poly.Length < 6) problems.Add($"{s.id} {s.key}: no footprint");
            }
            return problems;
        }

        // ------------------------------------------------------------------ geometry helpers (thread-safe, pure)

        public static bool PointInPoly(double x, double z, double[] poly)
        {
            bool c = false;
            int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = poly[2 * i], zi = poly[2 * i + 1], xj = poly[2 * j], zj = poly[2 * j + 1];
                if ((zi > z) != (zj > z) && x < (xj - xi) * (z - zi) / (zj - zi) + xi) c = !c;
            }
            return c;
        }

        /// <summary>True when the polygon (or polyline, when <paramref name="closed"/> is false) touches the rectangle.</summary>
        public static bool TouchesRect(double[] pts, bool closed, double x0, double z0, double x1, double z1)
        {
            int n = pts.Length / 2;
            if (n == 0) return false;
            double minx = double.MaxValue, minz = double.MaxValue, maxx = double.MinValue, maxz = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                double x = pts[2 * i], z = pts[2 * i + 1];
                if (x >= x0 && x <= x1 && z >= z0 && z <= z1) return true;
                minx = Math.Min(minx, x); maxx = Math.Max(maxx, x); minz = Math.Min(minz, z); maxz = Math.Max(maxz, z);
            }
            if (maxx < x0 || minx > x1 || maxz < z0 || minz > z1) return false;
            if (closed && PointInPoly((x0 + x1) / 2, (z0 + z1) / 2, pts)) return true;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int k = (i + 1) % n;
                double ax = pts[2 * i], az = pts[2 * i + 1], bx = pts[2 * k], bz = pts[2 * k + 1];
                if (SegHits(ax, az, bx, bz, x0, z0, x1, z0) || SegHits(ax, az, bx, bz, x1, z0, x1, z1) ||
                    SegHits(ax, az, bx, bz, x1, z1, x0, z1) || SegHits(ax, az, bx, bz, x0, z1, x0, z0)) return true;
            }
            return false;
        }

        static bool SegHits(double ax, double az, double bx, double bz, double cx, double cz, double dx, double dz)
        {
            double d1 = Cross(cx, cz, dx, dz, ax, az), d2 = Cross(cx, cz, dx, dz, bx, bz);
            double d3 = Cross(ax, az, bx, bz, cx, cz), d4 = Cross(ax, az, bx, bz, dx, dz);
            return ((d1 > 0) != (d2 > 0)) && ((d3 > 0) != (d4 > 0));
        }

        static double Cross(double ax, double az, double bx, double bz, double px, double pz) => (bx - ax) * (pz - az) - (bz - az) * (px - ax);
    }
}
#endif
