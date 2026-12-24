#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Headless check of Kesar's minimap, city map and routes (lane D, M2). Pure data and arithmetic plus one build of the map
    /// drawing into a throwaway object; no scene, no camera, no play mode. Writes Build/Kesar/kesar-map.txt (line 1: "N passed, M failed").
    /// Studio: <c>Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarMap.Batch</c> (or FPSKitBatch.VerifyKesarMap once lane A adds it).
    /// </summary>
    public static class FPSKitKesarMap
    {
        const string Home = "SLT-000003", Kirana = "SLT-000002", PolLane = "st.pol-lane";
        static readonly Vector2 StarterCar = new Vector2(-4300.9f, 1466.1f);   // ITEM-005 home bay (Docs/direction/PARKING_DESAI_NI_POL.md, option 1)

        public static void Batch() { bool ok = Verify(); if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1); }

        public static bool Verify()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            void Check(string id, bool ok, string detail) { lines.Add($"{(ok ? "PASS" : "FAIL")} {id} {detail}"); if (ok) pass++; else fail++; }
            try { Run(Check); }
            catch (Exception e) { Check("KM-XX", false, "exception: " + e); }
            finally { KesarMapData.Use(null, null); }
            var text = $"{pass} passed, {fail} failed\n" + string.Join("\n", lines) + "\n";
            Directory.CreateDirectory("Build/Kesar"); File.WriteAllText("Build/Kesar/kesar-map.txt", text);
            Debug.Log("[KesarMap] " + text);
            return fail == 0;
        }

        static string Sha16(string path) { using var h = SHA256.Create(); var b = h.ComputeHash(File.ReadAllBytes(path)); return string.Concat(b.Select(x => x.ToString("x2"))).Substring(0, 16); }

        static bool Inside(Vector2 p, float[] poly)
        {
            bool inside = false; int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = poly[2 * i], zi = poly[2 * i + 1], xj = poly[2 * j], zj = poly[2 * j + 1];
                if ((zi > p.y) != (zj > p.y) && p.x < (xj - xi) * (p.y - zi) / (zj - zi + 1e-9f) + xi) inside = !inside;
            }
            return inside;
        }

        static void Run(Action<string, bool, string> Check)
        {
            // ---- data
            var mapText = File.ReadAllText("Assets/Resources/KesarMap.json"); var cfgText = File.ReadAllText("Assets/Resources/KesarMapConfig.json");
            var map = KesarMapData.Parse(mapText); var cfg = KesarMapData.ParseConfig(cfgText); KesarMapData.Use(map, cfg);
            string expect = $"m4_map {Sha16("WorldPlan/export/m4_map.json")} g3a_streets {Sha16("WorldPlan/export/g3a_streets.json")} KesarRoads {Sha16("Assets/Resources/KesarRoads.json")}";
            Check("KM-01", map.tag == "m4-approved" && map.sourceSha == expect && map.streets.Length > 0 && map.slots.Length > 0,
                $"map data from the frozen M4 files, up to date (tag {map.tag}; {map.streets.Length} streets, {map.lanes.Length} lanes, {map.slots.Length} slots; source {(map.sourceSha == expect ? "matches" : "STALE: run Tools/kesar-map-export.py")})");
            var classes = KesarRoads.All.ToDictionary(r => r.key, r => r.road);
            var wrong = map.streets.Where(s => !classes.TryGetValue(s.key, out var c) || c != s.road).Select(s => s.key).ToList();
            Check("KM-02", wrong.Count == 0, $"every street carries its WORLD-010 class from KesarRoads ({(wrong.Count == 0 ? "all " + map.streets.Length : "wrong: " + string.Join(", ", wrong))})");
            var pol = map.streets.FirstOrDefault(s => s.key == PolLane);
            Check("KM-03", pol != null && pol.road == "pedestrian_only", $"Desai ni Pol is pedestrian only ({pol?.road ?? "missing"})");

            // ---- networks
            var drive = KesarNavigator.MakeDriving(map, cfg.route); var walk = KesarRouteGraph.WalkingFromMap(map, cfg.route.join_m);
            bool noPol = drive.edges.All(e => e.tag != PolLane);
            Check("KM-04", noPol && drive.Pieces() == 1 && drive.edges.Count > 0, $"driving network: {drive.edges.Count} edges in {drive.Pieces()} piece(s), Desai ni Pol {(noPol ? "left out" : "PRESENT")}; {drive.source}");
            Check("KM-05", walk.Pieces() == 1 && walk.edges.Any(e => e.tag == PolLane), $"walking network: {walk.edges.Count} edges in {walk.Pieces()} piece(s), Desai ni Pol walkable {walk.edges.Any(e => e.tag == PolLane)}");

            var places = KesarMapData.Places(map, cfg, File.ReadAllText("Assets/Resources/KesarJobs.json"));
            var home = places.FirstOrDefault(p => p.slot == Home); var kirana = places.FirstOrDefault(p => p.slot == Kirana);
            Check("KM-06", home.slot == Home && kirana.slot == Kirana && places.Any(p => p.slot == "SLT-000021") && places.All(p => p.at.x >= map.x && p.at.x <= map.x + map.size && p.at.y >= map.z && p.at.y <= map.z + map.size),
                $"places marked: {places.Count} ({string.Join(", ", places.Select(p => p.label))}), home and Patel Kirana present, all inside the map");

            // ---- known routes
            float straight = Vector2.Distance(home.at, kirana.at);
            var rw = walk.Find(home.at, kirana.at);
            Check("KM-07", rw != null && rw.Length >= straight && rw.Length <= straight * 2.5f && Mathf.Abs(rw.Length - 333.6f) <= 333.6f * 0.35f,
                $"walking home to Patel Kirana: {(rw == null ? "NONE" : $"{rw.Length:0} m")} (straight {straight:0} m; the M4 route RTE-000002 is 333.6 m)");
            var rd = drive.Find(home.at, kirana.at);
            bool rdClean = rd != null && rd.edges.All(e => drive.edges[e].tag != PolLane) && NetworkClear(rd, pol);
            Check("KM-08", rdClean && rd.Length >= straight, $"driving home to Patel Kirana: {(rd == null ? "NONE" : $"{rd.Length:0} m, on the network from {rd.startLegM:0} m off it, via {string.Join(" > ", rd.edges.Select(e => drive.edges[e].tag).Distinct())}")}; never through Desai ni Pol: {rdClean}");
            int pairs = 0, bad = 0; var badList = new List<string>();
            foreach (var a in places) foreach (var b in places)
                {
                    if (a.slot == b.slot) continue; pairs++; var r = drive.Find(a.at, b.at);
                    if (r == null || r.edges.Any(e => drive.edges[e].tag == PolLane) || !NetworkClear(r, pol)) { bad++; if (badList.Count < 5) badList.Add($"{a.label}>{b.label}"); }
                }
            Check("KM-09", bad == 0, $"driving routes between every two marked places: {pairs - bad}/{pairs} found and clear of Desai ni Pol{(bad > 0 ? "; bad: " + string.Join(", ", badList) : "")}");

            // ---- recalculation
            var tr = new KesarRouteTracker { cfg = cfg.route, graphFor = m => m == KesarRouteGraph.Mode.Drive ? drive : walk };
            tr.SetDestination(kirana.at, home.at, KesarRouteGraph.Mode.Walk, 0f);
            var r0 = tr.Route; var onRoute = r0 != null && r0.points.Count > 3 ? r0.points[3] : home.at;
            tr.Update(onRoute, KesarRouteGraph.Mode.Walk, 2f);
            int replans0 = tr.Replans;
            var dir = r0 != null && r0.points.Count > 4 ? (r0.points[4] - r0.points[3]).normalized : Vector2.right; var off = onRoute + new Vector2(-dir.y, dir.x) * 40f;
            tr.Update(off, KesarRouteGraph.Mode.Walk, 3f); tr.Update(off, KesarRouteGraph.Mode.Walk, 3.5f);
            bool brief = tr.Replans == replans0;
            tr.Update(off, KesarRouteGraph.Mode.Walk, 5.2f);
            bool replanned = tr.Replans == replans0 + 1 && tr.WrongTurns == 1 && tr.Route != null && Vector2.Distance(tr.Route.points[0], off) < 0.01f;
            Check("KM-10", r0 != null && replans0 == 0 && brief && replanned,
                $"wrong turn: on the route no new plan ({replans0}); 40 m off for 0.5 s no new plan ({brief}); after {cfg.route.off_route_s} s planned again from where the player is ({replanned}; reason '{tr.LastReason}')");
            tr.Update(off, KesarRouteGraph.Mode.Drive, 6f);
            bool driveNow = tr.Mode == KesarRouteGraph.Mode.Drive && tr.Route != null && tr.Route.edges.All(e => drive.edges[e].tag != PolLane);
            Check("KM-11", driveNow, $"getting into a car plans again on the driving network at once ({tr.LastReason}), clear of Desai ni Pol");
            tr.Update(kirana.at + Vector2.one * 2f, KesarRouteGraph.Mode.Drive, 8f);
            Check("KM-12", tr.Arrived && tr.RemainingM >= 0f, $"arrival within {cfg.route.arrive_drive_m} m counts as reached ({tr.Arrived})");

            // ---- ITEM-005 car marker
            var names = new List<string> { "Traffic car 3", "Starter car (ITEM-005, temporary id VEH-STARTER-TEMP)", "Police car" };
            int idx = KesarNavigator.PersonalIndex(names, cfg.vehicle.name_tag, out int count);
            int snapE = drive.Snap(StarterCar, out _, out var snapQ); float snapD = Vector2.Distance(StarterCar, snapQ);
            var east = KesarMapView.ToView(StarterCar + Vector2.right * 50f, StarterCar, 2f, KesarMapView.MapTurn(true, 90f));
            var eastN = KesarMapView.ToView(StarterCar + Vector2.right * 50f, StarterCar, 2f, KesarMapView.MapTurn(false, 90f));
            float rotOpp = KesarMapView.MarkerRotation(270f, KesarMapView.MapTurn(true, 90f));
            var held = KesarMapView.HoldInFrame(new Vector2(900f, 300f), 120f, 12f, out bool clamped);
            bool math = Vector2.Distance(east, new Vector2(0f, 100f)) < 0.01f && Vector2.Distance(eastN, new Vector2(100f, 0f)) < 0.01f
                && Mathf.Abs(Mathf.DeltaAngle(rotOpp, 180f)) < 0.01f && clamped && Mathf.Abs(held.x - 108f) < 0.01f
                && Vector2.Distance(KesarMapView.FromView(KesarMapView.ToView(kirana.at, home.at, 3f, 37f), home.at, 3f, 37f), kirana.at) < 0.01f;
            Check("KM-13", idx == 1 && count == 1 && snapE >= 0 && snapD < 8f && math,
                $"personal car (ITEM-005): found by its tag once ({count}); its home bay is {snapD:0.0} m from the driving network; marker arithmetic (heading up, north up, facing, held at the edge, round trip) {(math ? "right" : "WRONG")}");
            int dup; KesarNavigator.PersonalIndex(new List<string> { names[1], names[1] }, cfg.vehicle.name_tag, out dup);
            Check("KM-14", dup == 2, $"two cars carrying the ITEM-005 tag are counted ({dup}), so a duplicate is seen");

            // ---- layouts
            var screens = new (string name, Vector2 px, float dpi, bool handset)[]
            {
                ("desktop 1920x1080", new Vector2(1920, 1080), 96, false), ("laptop 1366x768", new Vector2(1366, 768), 96, false), ("desktop 1280x720", new Vector2(1280, 720), 96, false),
                ("phone 2400x1080 @400", new Vector2(2400, 1080), 400, true), ("phone 1600x720 @270", new Vector2(1600, 720), 270, true), ("phone 2340x1080 @450", new Vector2(2340, 1080), 450, true),
            };
            foreach (var s in screens)
            {
                float sc = KesarMapLayout.CanvasScale(s.px); var cv = KesarMapLayout.CanvasSize(s.px); var whole = new Rect(Vector2.zero, cv);
                var mini = KesarMapLayout.Minimap(cv, sc, s.dpi, s.handset, cfg.minimap); var full = KesarMapLayout.City(cv, sc, s.dpi, s.handset, cfg.full);
                float mm = s.dpi / 25.4f / sc; var probs = new List<string>();
                if (!Contains(whole, mini.frame) || !Contains(whole, mini.line)) probs.Add("minimap off the screen");
                if (s.handset && (mini.frame.width / mm < 20f || cv.y - mini.frame.yMax < cfg.minimap.handset_top_reserve_mm * mm - 0.5f)) probs.Add("handset minimap size or pause reserve");
                foreach (var (id, r) in full.controls) if (!Contains(full.panel, r)) probs.Add($"{id} outside the panel");
                for (int i = 0; i < full.controls.Count; i++) for (int j = i + 1; j < full.controls.Count; j++) if (full.controls[i].r.Overlaps(full.controls[j].r)) probs.Add($"{full.controls[i].id} overlaps {full.controls[j].id}");
                if (s.handset && full.buttonH / mm < 9f) probs.Add($"buttons {full.buttonH / mm:0.0} mm");
                if (full.legend.height < 0f || !Contains(full.panel, full.info) || !Contains(whole, full.viewport) || full.viewport.Overlaps(full.panel)) probs.Add("panel parts");
                if (full.viewport.width < cv.x * 0.45f) probs.Add($"map only {full.viewport.width / cv.x:P0} wide");
                Check("KM-15", probs.Count == 0, $"layout {s.name}: minimap {mini.frame.width:0} units{(s.handset ? $" ({mini.frame.width / mm:0} mm)" : "")}, map {full.viewport.width:0}x{full.viewport.height:0}, buttons {full.buttonH:0}{(s.handset ? $" ({full.buttonH / mm:0.0} mm)" : "")}{(probs.Count > 0 ? "; " + string.Join("; ", probs) : "")}");
            }

            // ---- drawing (one build into a throwaway object), style data, route line
            var root = new GameObject("KesarMap check (temporary)", typeof(RectTransform));
            try
            {
                var st = KesarMapDrawing.Build((RectTransform)root.transform, map, cfg);
                Check("KM-16", st.graphics > 0 && st.maxVertices < 65000, $"map drawing: {st.graphics} pieces, {st.vertices} vertices, largest piece {st.maxVertices} (UI limit 65000); no camera");
                var g = KesarMapGraphic.Make(root.transform, "route");
                KesarMapView.DrawRoute(g, rw, map.Min, 3f, Color.white, rw != null ? rw.Length * 0.5f : 0f); int halfV = g.VertexCount;
                KesarMapView.DrawRoute(g, rw, map.Min, 3f, Color.white, rw != null ? rw.Length + 5f : 0f);
                Check("KM-17", halfV > 0 && g.Empty, $"route line drawn from where the player has got to ({halfV} vertices at half way), nothing once past the end");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            var fonts = new[] { cfg.style.font_label, cfg.style.font_heading }.Where(f => !Resources.Load<Font>("KesarUI/Fonts/" + f)).ToList();
            var badHex = cfg.style.colours.Where(c => !ColorUtility.TryParseHtmlString(c.hex, out _)).Select(c => c.name).ToList();
            Check("KM-18", fonts.Count == 0 && badHex.Count == 0 && cfg.minimap.heading_up_default && cfg.full.north_up_default,
                $"style data: fonts {(fonts.Count == 0 ? "found" : "missing " + string.Join(", ", fonts))}, {cfg.style.colours.Length} colours {(badHex.Count == 0 ? "valid" : "bad: " + string.Join(", ", badHex))}; minimap heading up and city map north up by default");
        }

        /// <summary>The network part of a route (not its straight legs on and off) stays outside the pedestrian-only street.</summary>
        static bool NetworkClear(KesarRoute r, KesarMapData.Street pol)
        {
            if (pol == null || pol.poly.Length < 6) return true;
            for (int i = r.NetworkFirst; i <= r.NetworkLast && i < r.points.Count; i++)
            {
                if (i < r.points.Count - 1 && i + 1 <= r.NetworkLast)
                {
                    var mid = (r.points[i] + r.points[i + 1]) * 0.5f;   // where Desai ni Pol meets a drivable street, the overlap is that street's
                    if (Inside(mid, pol.poly) && !KesarMapData.Data.streets.Any(s => s.key != pol.key && s.road != "pedestrian_only" && s.poly.Length >= 6 && Inside(mid, s.poly))) return false;
                }
            }
            return true;
        }

        static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 0.5f && inner.yMin >= outer.yMin - 0.5f && inner.xMax <= outer.xMax + 0.5f && inner.yMax <= outer.yMax + 0.5f;
    }
}
#endif
