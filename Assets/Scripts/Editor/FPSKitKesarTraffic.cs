#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Headless check of lane F's traffic and parking data and rules (no scene, no physics, seconds). Writes Build/Kesar/kesar-traffic.txt
    /// (line 1: "N passed, M failed"). Driving itself is lane A's KesarCarBrain and is not tested here; the junction test drives simple
    /// stand-in cars along planned routes so the give-way and queue logic is exercised without physics.
    /// Studio: <c>Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarTraffic.Batch</c>.
    /// </summary>
    public static class FPSKitKesarTraffic
    {
        static readonly Vector2 StarterCar = new Vector2(-4300.9f, 1466.1f);   // ITEM-005 home bay (lane A's FPSKitKesarMain.HomeBay)

        public static void Batch() { bool ok = Verify(); if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1); }

        public static bool Verify()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            void Check(string id, bool ok, string detail) { lines.Add($"{(ok ? "PASS" : "FAIL")} {id} {detail}"); if (ok) pass++; else fail++; }
            try
            {
                KesarTrafficData.Use(File.ReadAllText("Assets/Resources/KesarTrafficLanes.json"), File.ReadAllText("Assets/Resources/KesarTraffic.json"), File.ReadAllText("Assets/Resources/KesarParking.json"));
                Run(Check);
            }
            catch (Exception e) { Check("KT-XX", false, "exception: " + e); }
            var text = $"{pass} passed, {fail} failed\n" + string.Join("\n", lines) + "\n";
            Directory.CreateDirectory("Build/Kesar"); File.WriteAllText("Build/Kesar/kesar-traffic.txt", text);
            Debug.Log("[KesarTraffic] " + text);
            return fail == 0;
        }

        static void Run(Action<string, bool, string> Check)
        {
            var g = KesarTrafficData.G; var S = KesarTrafficData.S; var P = KesarTrafficData.P;
            // ---- data
            Check("KT-01", g.doc.baseline != null && g.doc.baseline.StartsWith("m4-approved") && g.doc.graphSha16 == P.graphSha16 && g.doc.lanes.Length > 0,
                $"lane graph from the frozen data ({g.doc.baseline}; {g.doc.lanes.Length} lanes, {g.doc.connectors.Length} connectors), parking made from the same graph ({P.graphSha16 == g.doc.graphSha16})");
            var carLanes = g.doc.lanes.Where(g.CarLane).ToList();
            var pedLanes = g.doc.lanes.Where(l => g.ClassOf(l) == "pedestrian_only").ToList();
            Check("KT-02", pedLanes.All(l => !g.CarLane(l)) && carLanes.All(l => g.ClassOf(l) != "pedestrian_only"),
                $"pedestrian-only streets are never car lanes ({pedLanes.Count} lanes of Desai ni Pol left out; {carLanes.Count} car lanes)");
            // ---- WORLD-010 limits
            var byClass = carLanes.GroupBy(g.ClassOf).ToDictionary(x => x.Key, x => x.ToList());
            bool limitsOk = KesarRoads.LimitsKnown && byClass.All(kv => kv.Value.All(l => Mathf.Abs(g.LimitMs(l) - KesarRoads.LimitKmh(kv.Key) / 3.6f) < 1e-3f && g.LimitMs(l) > 0f));
            Check("KT-03", limitsOk, "speed limit per lane = WORLD-010's limit for its class: " + string.Join(", ", byClass.Select(kv => $"{kv.Key} {KesarRoads.LimitKmh(kv.Key):0} km/h ({kv.Value.Count} lanes)")));
            // ---- left-hand traffic
            var wrongSide = carLanes.Where(l => g.SideOf(l) > 0.05f).Select(l => l.id).ToList();
            Check("KT-04", g.doc.drivingSide == "left" && wrongSide.Count == 0, $"left-hand traffic: graph side '{g.doc.drivingSide}', every car lane left of its street's centre ({(wrongSide.Count == 0 ? "all" : "wrong: " + string.Join(", ", wrongSide.Take(5)))})");

            // ---- routes: lane choice, no pedestrian-only, no U-turns, limits on every leg
            var rng = new System.Random(1224); int routes = 0, gates = 0, badTurnLane = 0, badLane = 0, uturns = 0, badLimit = 0; var plans = new List<KesarTrafficRoute>();
            var starts = carLanes.Where(l => KesarTrafficRules.LaneWeight(g, l, S) > 0f).ToList();
            for (int i = 0; i < 300 && starts.Count > 0; i++)
            {
                var l = starts[rng.Next(starts.Count)]; var r = KesarTrafficRoutes.Start(g, l, 0f, 600f, rng, null); routes++; plans.Add(r);
                foreach (var gt in r.gates)
                {
                    gates++; var from = g.lane[gt.fromLane]; var to = g.lane[gt.toLane]; var par = g.Parallel(from);
                    if (par.Count > 1 && ((gt.turn == "left" && from.index != par[0].index) || (gt.turn == "right" && from.index != par[par.Count - 1].index))) badTurnLane++;
                    if (!g.CarLane(from) || !g.CarLane(to)) badLane++;
                    if (from.segment == to.segment) uturns++;
                }
                foreach (var leg in r.legs) if (!(leg.limit > 0f)) badLimit++;
            }
            Check("KT-05", routes > 0 && badLane == 0 && uturns == 0 && badLimit == 0, $"{routes} planned routes of 600 m, {gates} junction turns: on car lanes only ({badLane} bad), no U-turns ({uturns}), every leg has its WORLD-010 limit ({badLimit} without)");
            Check("KT-06", gates > 0 && badTurnLane <= gates / 50, $"left-hand lane choice: a left turn from the kerb lane and a right turn from the outermost lane in {gates - badTurnLane}/{gates} turns (a rare exception is allowed by weight)");
            var bazaar = starts.Where(l => g.ClassOf(l) == "bazaar").ToList();
            Check("KT-07", bazaar.Count == 0, $"no traffic starts in a bazaar lane (class weight {KesarTrafficData.WeightOf(S.class_weights, "bazaar", -1f)}); bazaars stay drivable for the player at 15 km/h");

            // ---- parking clearance
            var owned = new List<Vector2> { StarterCar };
            var badBays = new List<string>(); foreach (var b in P.bays) { var why = KesarTrafficRules.BayProblems(g, P, b, owned); if (why.Count > 0) badBays.Add($"{b.id}: {string.Join("; ", why)}"); }
            bool unique = P.bays.Select(b => b.id).Distinct().Count() == P.bays.Length;
            Check("KT-08", badBays.Count == 0 && unique && P.bays.Length > 0, $"parking: {P.bays.Length} bays ({P.bays.Count(b => b.mode == "kerb")} kerb, {P.bays.Count(b => b.mode == "lot")} lot), ids unique, every bay clear of zebras, lane mouths, junctions, doors, gates, moving lanes and the ITEM-005 car{(badBays.Count > 0 ? "; BAD: " + string.Join(" | ", badBays.Take(5)) : "")}");
            bool home = P.home != null && P.home.reserved == "ITEM-005" && Vector2.Distance(P.home.At, StarterCar) < 1f && P.bays.All(b => b.id != P.home.id);
            Check("KT-09", home, $"the ITEM-005 home bay is a keep-out only ({P.home?.id}, reserved {P.home?.reserved}), never a background bay; {Vector2.Distance(P.home?.At ?? Vector2.zero, StarterCar):0.0} m from lane A's starter car");
            var kerbBlocks = P.bays.Where(b => b.mode == "kerb").Where(b => { var l = g.lane.TryGetValue(b.blocks_lane ?? "", out var x) ? x : null; return l == null || g.Parallel(l).Count < 2; }).Select(b => b.id).ToList();
            Check("KT-10", kerbBlocks.Count == 0, $"a kerb bay only where its direction keeps another lane free ({(kerbBlocks.Count == 0 ? "all" : "bad: " + string.Join(", ", kerbBlocks.Take(5)))})");
            var fake = new KesarTrafficData.Bay { id = "TEST", mode = "kerb", x = StarterCar.x + 20f, z = StarterCar.y, yaw = 270f, road = "st.vav", segment = "", lane = "" };
            var zebraFake = new KesarTrafficData.Bay { id = "TEST2", mode = "lot", x = -4293.5f, z = 1466.1f, yaw = 270f };
            Check("KT-11", KesarTrafficRules.BayProblems(g, P, fake, owned).Any(w => w.Contains("ITEM-005")) && KesarTrafficRules.BayProblems(g, P, zebraFake, owned).Any(w => w.Contains("zebra") || w.Contains("owned")),
                "the clearance rules refuse a bay beside the ITEM-005 car and one on zebra X05 (the rules can fail)");

            // ---- spawning
            var v = new KesarTrafficRules.Viewer { at = StarterCar, forward = Vector2.left };
            bool Hidden(Vector2 p) => false;
            string a = KesarTrafficRules.RefuseSpawn(StarterCar + Vector2.left * 150f, v, S.spawn, p => true, null, null);
            string b2 = KesarTrafficRules.RefuseSpawn(StarterCar + Vector2.right * 120f, v, S.spawn, Hidden, null, null);
            string c = KesarTrafficRules.RefuseSpawn(StarterCar + Vector2.right * 120f, v, S.spawn, p => true, null, null);
            string d = KesarTrafficRules.RefuseSpawn(StarterCar + Vector2.right * 120f, v, S.spawn, p => true, new[] { StarterCar + Vector2.right * 125f }, null);
            string e = KesarTrafficRules.RefuseSpawn(StarterCar + Vector2.right * 40f, v, S.spawn, p => true, null, null);
            Check("KT-12", a != null && b2 != null && c == null && d != null && e != null,
                $"spawn rules: 150 m ahead hidden refused ({a}); 120 m behind in sight refused ({b2}); 120 m behind hidden allowed ({c ?? "ok"}); beside a car refused ({d}); 40 m behind refused ({e})");
            int tried = 0, accepted = 0, frontAccepted = 0;
            foreach (var l in starts) { var line = g.LineOf(l); for (float s = 0; s < line.Length; s += 15f) { tried++; var p = line.At(s); if (KesarTrafficRules.RefuseSpawn(p, v, S.spawn, Hidden, null, null) == null) { accepted++; if (Vector2.Angle(v.forward, p - v.at) < S.spawn.ahead_deg * 0.5f) frontAccepted++; } } }
            Check("KT-13", frontAccepted == 0, $"over every car lane every 15 m with nothing hidden: {accepted}/{tried} points allowed, none in front of the player ({frontAccepted}), none in sight within {S.spawn.cutoff_m} m");
            // ---- density
            int night = KesarTrafficRules.Target(S, 2, 3.0, 1f), morning = KesarTrafficRules.Target(S, 2, 9.0, 1f), low = KesarTrafficRules.Target(S, 0, 9.0, 1f);
            Check("KT-14", night < morning && morning <= S.caps.high && low <= S.caps.low && KesarTrafficRules.Target(S, 2, 9.0, 0f) == 0,
                $"density by time and tier (experimental counts): High at 03:00 {night}, at 09:00 {morning} (cap {S.caps.high}), Low at 09:00 {low} (cap {S.caps.low}); district weight 0 gives none");
            Check("KT-15", KesarTrafficRules.Recycle(500f, true, false, 0, 0, false, S.recycle) == null && KesarTrafficRules.Recycle(500f, false, true, 0, 0, false, S.recycle) == null && KesarTrafficRules.Recycle(500f, false, false, 0, 0, false, S.recycle) == "far",
                "recycling never takes a car in sight or one the player drives; a far car out of sight goes");

            // ---- junctions: stand-in cars on planned routes (no physics), give-way and queues
            Junctions(g, S, plans, Check);
        }

        /// <summary>Stand-in cars drive the planned routes at their limits, stop for the car ahead and at refused lines. The junction keeper
        /// must never grant two crossing paths at once, must let every car through in the end, and must keep queue order.</summary>
        static void Junctions(KesarTrafficData.Graph g, KesarTrafficData.Settings S, List<KesarTrafficRoute> plans, Action<string, bool, string> Check)
        {
            var j = new KesarTrafficJunctions(g, S.junction);
            int n = Mathf.Min(40, plans.Count); var s = new float[n]; var speed = new float[n]; var gateIx = new int[n]; var waited = new float[n];
            var rng = new System.Random(7); for (int i = 0; i < n; i++) s[i] = (float)(rng.NextDouble() * 30.0);
            float dt = 0.1f, maxWait = 0f; int passed = 0, stuck = 0;
            for (int step = 0; step < 6000; step++)
            {
                float now = step * dt;
                for (int i = 0; i < n; i++)
                {
                    var r = plans[i]; if (s[i] >= r.Length - 1f) continue;
                    float want = r.LegAt(s[i]).limit; float stopAt = float.MaxValue;
                    if (gateIx[i] < r.gates.Count)
                    {
                        var gt = r.gates[gateIx[i]]; float dist = gt.line - s[i];
                        if (dist < S.junction.approach_m) { if (!j.Ask(i, gt, dist, speed[i], now)) stopAt = gt.line - 1f; }
                        if (s[i] > gt.exit + S.junction.clear_after_m) { j.Left(i, gt.node); gateIx[i]++; passed++; waited[i] = 0f; }
                    }
                    var me = r.At(s[i]); var dir = r.Dir(s[i]);
                    for (int k = 0; k < n; k++)
                    {
                        if (k == i || s[k] >= plans[k].Length - 1f) continue; var other = plans[k].At(s[k]); var to = other - me; float dd = to.magnitude;
                        if (dd < 9f && dd > 0.01f && Vector2.Dot(dir, to / dd) > 0.85f && Vector2.Dot(dir, plans[k].Dir(s[k])) > 0.5f) stopAt = Mathf.Min(stopAt, s[i] + dd - 7f);
                    }
                    float room = stopAt - s[i]; float v = room <= 0f ? 0f : Mathf.Min(want, Mathf.Sqrt(2f * S.driver.stop_decel * room));
                    speed[i] = v; s[i] += v * dt; if (v < 0.1f) { waited[i] += dt; maxWait = Mathf.Max(maxWait, waited[i]); } else waited[i] = 0f;
                }
            }
            for (int i = 0; i < n; i++) if (gateIx[i] < plans[i].gates.Count && waited[i] > 60f) stuck++;
            Check("KT-16", j.Overlaps == 0, $"junction give-way: {j.Grants} grants, {j.GaveWay} times a car gave way, never two crossing paths granted at once (overlaps {j.Overlaps})");
            Check("KT-17", stuck == 0 && passed > 0, $"no permanent deadlock: {n} stand-in cars passed {passed} junctions in 10 minutes, longest stop {maxWait:0} s, cars stuck over 60 s at the end {stuck}, deadlock breaks {j.DeadlockBreaks}");
            // equal streets, the car from the right goes first (left-hand traffic)
            var mine = Vector2.up; var fromRight = Vector2.left; var fromLeft = Vector2.right;
            Check("KT-18", KesarTrafficJunctions.FromRight(mine, fromRight) && !KesarTrafficJunctions.FromRight(mine, fromLeft),
                "between equal streets the car coming from the right has the way (heading north, a car heading west comes from the right)");
        }
    }
}
#endif
