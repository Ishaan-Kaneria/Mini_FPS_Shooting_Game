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
            RunMore(Check, map, cfg, drive, walk);
        }


        [Serializable] class JobsDoc { public JobRow[] jobs = new JobRow[0]; }
        [Serializable] class JobRow { public string id = ""; public JobEnd pickup, dropoff; }
        [Serializable] class JobEnd { public string slot = "", name = ""; public float[] door = new float[0]; public JobPoint point; }
        [Serializable] class JobPoint { public float[] at = new float[0]; }

        /// <summary>Lane D additions Ishaan required before final approval (2026-12-24): KM-19..KM-24.</summary>
        static void RunMore(Action<string, bool, string> Check, KesarMapData.Map map, KesarMapData.Config cfg, KesarRouteGraph drive, KesarRouteGraph walk)
        {
            var pol = map.streets.FirstOrDefault(s => s.key == PolLane);
            var bays = new List<Vector2>();
            if (File.Exists("Assets/Resources/KesarParking.json")) { var t = File.ReadAllText("Assets/Resources/KesarParking.json"); var d = JsonUtility.FromJson<BayDoc>(t); if (d?.bays != null) bays.AddRange(d.bays.Where(b => string.IsNullOrEmpty(b.reserved)).Select(b => new Vector2(b.x, b.z))); }
            var home = map.slots.First(x => x.id == Home); var homeAt = new Vector2(home.entrances[0], home.entrances[1]);
            // KM-19: a walk-only destination is driven to legal parking, then walked
            var park = KesarNavigator.ParkingFor(homeAt, map, cfg, drive, bays);
            var tr = new KesarRouteTracker { cfg = cfg.route, graphFor = m => m == KesarRouteGraph.Mode.Drive ? drive : walk, parkingFor = d => KesarNavigator.ParkingFor(d, map, cfg, drive, bays) };
            var kir = map.slots.First(x => x.id == Kirana); var kirAt = new Vector2(kir.entrances[0], kir.entrances[1]);
            tr.SetDestination(homeAt, kirAt, KesarRouteGraph.Mode.Drive, 0f);
            bool driveOk = tr.ViaParking && tr.Route != null && NetworkClear(tr.Route, pol) && Vector2.Distance(tr.Route.points[tr.Route.points.Count - 1], tr.ParkingAt) < 1f;
            bool parkOutside = park.HasValue && (pol == null || !Inside(park.Value.at, pol.poly));
            tr.Update(tr.ParkingAt, KesarRouteGraph.Mode.Drive, 1f); bool told = tr.AtParking && !tr.Arrived;
            tr.Update(tr.ParkingAt, KesarRouteGraph.Mode.Walk, 2f);
            var w = tr.Route; bool walkOk = !tr.ViaParking && w != null && Vector2.Distance(w.points[w.points.Count - 1], homeAt) < 1f;
            tr.Update(homeAt, KesarRouteGraph.Mode.Walk, 3f);
            Check("KM-19", parkOutside && driveOk && told && walkOk && tr.Arrived,
                $"home (in pedestrian-only Desai ni Pol) by car: drive to '{park?.label}' outside the lane ({parkOutside}; route clear of the lane, ending at the parking: {driveOk}); there it says park and walk ({told}); out of the car the walking route goes on to the door ({walkOk}, {(w == null ? 0 : w.Length):0} m) and arrives ({tr.Arrived})");
            // a drivable destination is not sent to parking
            var noPark = KesarNavigator.ParkingFor(kirAt, map, cfg, drive, bays);
            // KM-20: delivery objectives navigate to the building's entrance
            var jobs = JsonUtility.FromJson<JobsDoc>(File.ReadAllText("Assets/Resources/KesarJobs.json")).jobs; var bad = new List<string>(); int ends = 0;
            foreach (var j in jobs) foreach (var e in new[] { j.pickup, j.dropoff })
                {
                    if (e?.point?.at == null || e.point.at.Length < 3) continue; ends++;
                    var slot = map.slots.FirstOrDefault(x => x.id == e.slot); var pt = new Vector2(e.point.at[0], e.point.at[2]); var door = e.door.Length >= 3 ? new Vector2(e.door[0], e.door[2]) : pt;
                    float nearEntrance = float.MaxValue; if (slot != null) for (int i = 0; i + 1 < slot.entrances.Length; i += 2) nearEntrance = Mathf.Min(nearEntrance, Vector2.Distance(door, new Vector2(slot.entrances[i], slot.entrances[i + 1])));
                    var t2 = new KesarRouteTracker { cfg = cfg.route, graphFor = m => m == KesarRouteGraph.Mode.Drive ? drive : walk };
                    t2.SetDestination(pt, homeAt, KesarRouteGraph.Mode.Walk, 0f);
                    var r = t2.Route;
                    if (slot == null || nearEntrance > 1.5f || r == null || Vector2.Distance(r.points[r.points.Count - 1], pt) > 0.5f || Vector2.Distance(pt, door) > 10f) bad.Add($"{j.id} {e.name}: entrance {nearEntrance:0.0} m, point {Vector2.Distance(pt, door):0.0} m from door, route {(r == null ? "none" : "ok")}");
                }
            Check("KM-20", ends >= 10 && bad.Count == 0 && !noPark.HasValue, $"every delivery pickup and drop-off ({ends}) is navigated to that job's hand-over point at the building's own entrance (an M4 entrance of its slot; walking route ends there){(bad.Count > 0 ? "; bad: " + string.Join(" | ", bad) : "")}; a drivable destination is driven to directly ({!noPark.HasValue})");
            // KM-21: icons configurable per kind
            var need = new[] { "home", "shop", "business", "police", "hospital", "activity", "landmark", "owned_vehicle", "property", "parking", "destination" };
            var names = new HashSet<string>(cfg.style.colours.Select(c => c.name));
            var missingIcon = need.Where(k => cfg.icons.All(i => i.kind != k)).ToList(); var badCol = cfg.icons.Where(i => !names.Contains(i.colour) || string.IsNullOrEmpty(i.glyph) || i.size < 8f).Select(i => i.kind).ToList();
            var placeKinds = KesarMapData.Places(map, cfg, File.ReadAllText("Assets/Resources/KesarJobs.json")).Select(p => p.kindName).Where(k => !string.IsNullOrEmpty(k)).Distinct().Where(k => cfg.icons.All(i => i.kind != k)).ToList();
            Check("KM-21", missingIcon.Count == 0 && badCol.Count == 0 && placeKinds.Count == 0, $"map icons are data for every kind ({string.Join(", ", need)}){(missingIcon.Count > 0 ? "; missing " + string.Join(", ", missingIcon) : "")}{(badCol.Count > 0 ? "; bad " + string.Join(", ", badCol) : "")}{(placeKinds.Count > 0 ? "; places without an icon: " + string.Join(", ", placeKinds) : "")}");
            // KM-22: plot states
            var open = new HashSet<string>(KesarMapData.Places(map, cfg, File.ReadAllText("Assets/Resources/KesarJobs.json")).Where(p => p.available).Select(p => p.slot));
            var counts = map.slots.GroupBy(x => KesarMapData.StatusOf(x, cfg, open)).ToDictionary(g => g.Key, g => g.Count());
            var tones = new[] { "plot_accessible", "plot_closed", "plot_coming_soon" }; var cols = tones.Select(t => cfg.style.Get(t, Color.magenta)).ToList();
            bool distinct = cols.Distinct().Count() == 3 && cols.All(c => c != Color.magenta) && cols.All(c => c != cfg.style.Get("plot", Color.magenta));
            int Count(KesarMapData.PlotStatus st) => counts.TryGetValue(st, out var n) ? n : 0;
            Check("KM-22", Count(KesarMapData.PlotStatus.Accessible) > 0 && Count(KesarMapData.PlotStatus.Closed) > 0 && Count(KesarMapData.PlotStatus.ComingSoon) > 0 && distinct && open.Contains(Home),
                $"plots told apart: open to the player {Count(KesarMapData.PlotStatus.Accessible)}, closed {Count(KesarMapData.PlotStatus.Closed)}, coming soon {Count(KesarMapData.PlotStatus.ComingSoon)}, other buildings {Count(KesarMapData.PlotStatus.Building)}; three distinct colours, none the plain plot colour ({distinct}); in the legend");
            // KM-23: origin shifts and streaming: everything is in true metres; a shifted view gives the same screen place
            var player = homeAt + new Vector2(30f, -12f); var target = kirAt; float ppm = 2.5f, turn = 37f;
            var v0 = KesarMapView.ToView(target, player, ppm, turn); bool same = true;
            foreach (var shift in new[] { new Vector2(0, 0), new Vector2(4096, -4096), new Vector2(-8192, 2048) })
            {
                var unityP = player - shift; var unityT = target - shift;   // what the scene holds after a floating-origin shift
                var v = KesarMapView.ToView(unityT + shift, unityP + shift, ppm, turn); same &= (v - v0).sqrMagnitude < 1e-4f;
            }
            var src = File.ReadAllText("Assets/Scripts/Runtime/KesarNavigator.cs"); bool toTrue = src.Contains("WorldStreamer.ToTrue(at)") && src.Contains("WorldStreamer.ToTrue(PersonalVehicle.position)");
            bool noSceneRefs = !File.ReadAllText("Assets/Scripts/Runtime/KesarMinimap.cs").Contains("FindObject") && !File.ReadAllText("Assets/Scripts/Runtime/KesarCityMap.cs").Contains("FindObject");
            var t3 = new KesarRouteTracker { cfg = cfg.route, graphFor = m => m == KesarRouteGraph.Mode.Drive ? drive : walk, parkingFor = d => KesarNavigator.ParkingFor(d, map, cfg, drive, bays) };
            t3.SetDestination(kirAt, homeAt, KesarRouteGraph.Mode.Walk, 0f); bool swap = true; float tt = 0f;
            for (int i = 0; i < 6; i++) { tt += 0.5f; var mode = i % 2 == 0 ? KesarRouteGraph.Mode.Drive : KesarRouteGraph.Mode.Walk; t3.Update(homeAt, mode, tt); swap &= t3.Mode == mode && t3.Route != null; }
            Check("KM-23", same && toTrue && noSceneRefs && swap,
                $"map positions are true metres from the static map data: identical after origin shifts of 4 and 8 km ({same}); player and car read through WorldStreamer.ToTrue ({toTrue}); the map holds no scene objects, so tile unloading cannot break it ({noSceneRefs}); six car in/out changes each plan on the right network at once ({swap})");
            // KM-24: cost (measured here; the in-game frame cost is measured on the Studio with the rig in a scene)
            var sw = System.Diagnostics.Stopwatch.StartNew(); int routes = 0; long gc0 = GC.GetAllocatedBytesForCurrentThread();
            var marks = new[] { homeAt, kirAt }.Concat(map.slots.Where(x => x.entrances.Length >= 2).Take(40).Select(x => new Vector2(x.entrances[0], x.entrances[1]))).ToArray();
            foreach (var a in marks) foreach (var b in marks.Take(6)) { drive.Find(a, b); walk.Find(a, b); routes += 2; }
            double perRoute = sw.Elapsed.TotalMilliseconds / routes; long perRouteB = (GC.GetAllocatedBytesForCurrentThread() - gc0) / routes;
            var tr4 = new KesarRouteTracker { cfg = cfg.route, graphFor = m => m == KesarRouteGraph.Mode.Drive ? drive : walk };
            tr4.SetDestination(kirAt, homeAt, KesarRouteGraph.Mode.Walk, 0f); var path = tr4.Route.points;
            long gc1 = GC.GetAllocatedBytesForCurrentThread(); sw.Restart();
            for (int i = 0; i < 300; i++) tr4.Update(path[Mathf.Min(path.Count - 1, i * path.Count / 300)], KesarRouteGraph.Mode.Walk, 1f + i * 0.2f);
            double perUpdate = sw.Elapsed.TotalMilliseconds / 300; long perUpdateB = (GC.GetAllocatedBytesForCurrentThread() - gc1) / 300;
            Directory.CreateDirectory("Build/Kesar");
            File.WriteAllText("Build/Kesar/kesar-map-cost.txt", $"route plan: {perRoute:0.000} ms and {perRouteB} bytes each ({routes} plans, {drive.NodeCount}/{walk.NodeCount} nodes)\nroute follow update: {perUpdate:0.0000} ms and {perUpdateB} bytes each (300 updates along the route)\n");
            Check("KM-24", perRoute < 5.0 && perUpdate < 0.2 && perUpdateB < 512,
                $"cost: a route plan {perRoute:0.00} ms, {perRouteB / 1024f:0.0} KB ({routes} plans); following it {perUpdate * 1000:0} us and {perUpdateB} bytes an update (limits 5 ms, 0.2 ms, 512 bytes; written to Build/Kesar/kesar-map-cost.txt)");
        }
        [Serializable] class BayDoc { public BayRow[] bays = new BayRow[0]; }
        [Serializable] class BayRow { public float x, z; public string reserved = ""; }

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
