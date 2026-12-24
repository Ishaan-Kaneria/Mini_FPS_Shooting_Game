#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Lane H on the Studio. <see cref="Extract"/> measures every anchor seed on the game's own geometry: each design's full version
    /// (<c>Assets/FPSKit_Generated/Kesar/Designs/&lt;asset&gt;.asset</c>, KesarDesign.full) goes into an empty scene with a collider on every
    /// mesh; rays from above find the piece's surface in its kind's height band around the seed; the side to stand on is the clear one that
    /// matches the kind's facing; a person-sized capsule must fit there on the floor; and the stand point must be reachable on foot from the
    /// dwelling's entry door (a 2.5-D walk on a 0.2 m grid, doors open, climbing at most the agent's step). It writes
    /// <c>Assets/Resources/KesarAnchors_Measured.json</c>; an anchor that fails keeps its reasons and is never used (no guessed positions).
    /// <see cref="Verify"/> checks the data (placements, designs, kinds, clips, schedules, keepers, recipients) and, once measured, the result.
    /// Both write Build/Kesar/kesar-anchors.txt.
    /// </summary>
    public static class FPSKitKesarAnchors
    {
        const string Designs = "Assets/FPSKit_Generated/Kesar/Designs", OutPath = "Assets/Resources/KesarAnchors_Measured.json";
        const float Cell = 0.05f, WalkCell = 0.2f, MaxSeedOffset = 1.0f;

        public static void BatchExtract() { bool ok = Extract(); if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1); }
        public static void BatchVerify() { bool ok = Verify(); if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1); }

        // ------------------------------------------------------------------ measuring

        public static bool Extract()
        {
            var seeds = KesarAnchors.Seeds; var outList = new List<KesarAnchors.Measured>(); var log = new List<string>();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var d in seeds.designs)
            {
                var kd = AssetDatabase.LoadAssetAtPath<KesarDesign>($"{Designs}/{d.asset}.asset");
                if (!kd || !kd.full) { foreach (var s in d.anchors) outList.Add(Fail(d, s, "design not built (no KesarDesign.full)")); log.Add($"{d.design}: not built"); continue; }
                var go = (GameObject)UnityEngine.Object.Instantiate(kd.full); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                try
                {
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh && !mf.GetComponent<Collider>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) { var n = c.transform.name; if (n.Contains("Door") || n.Contains("Shutter") || n.Contains("Leaf") || n.Contains("leaves")) c.enabled = false; else c.enabled = true; }
                    Physics.SyncTransforms();
                    var reach = new Dictionary<string, HashSet<(int, int, int)>>();
                    foreach (var s in d.anchors)
                    {
                        var m = Measure(d, s, seeds.agent, reach); outList.Add(m);
                    }
                    log.Add($"{d.design}: {d.anchors.Length} seeds, {outList.Count(x => x.design == d.design && x.passed)} passed");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
            var doc = new KesarAnchors.MeasuredDoc { version = 1, madeOn = DateTime.UtcNow.ToString("u"), unity = Application.unityVersion, seedSha = Sha("Assets/Resources/KesarAnchors.json"), anchors = outList.ToArray() };
            File.WriteAllText(OutPath + ".tmp", JsonUtility.ToJson(doc, true)); File.Copy(OutPath + ".tmp", OutPath, true); File.Delete(OutPath + ".tmp");
            AssetDatabase.ImportAsset(OutPath); KesarAnchors.Use(null, File.ReadAllText(OutPath));
            var text = $"EXTRACT {outList.Count(x => x.passed)}/{outList.Count} anchors passed\n" + string.Join("\n", log) + "\n" +
                       string.Join("\n", outList.Where(x => !x.passed).Select(x => $"  unusable {x.design} {x.id}: {string.Join("; ", x.problems)}")) + "\n";
            Directory.CreateDirectory("Build/Kesar"); File.WriteAllText("Build/Kesar/kesar-anchors-extract.txt", text); Debug.Log("[KesarAnchors] " + text);
            return outList.Count > 0;
        }

        static KesarAnchors.Measured Fail(KesarAnchors.Design d, KesarAnchors.Seed s, string why) =>
            new KesarAnchors.Measured { design = d.design, id = s.id, kind = s.kind, seats = s.seats, passed = false, problems = new[] { why }, at = s.seed, stand = new float[0] };

        static float[] F(Vector3 v) => new[] { (float)Math.Round(v.x, 3), (float)Math.Round(v.y, 3), (float)Math.Round(v.z, 3) };

        static KesarAnchors.Measured Measure(KesarAnchors.Design d, KesarAnchors.Seed s, KesarAnchors.Agent agent, Dictionary<string, HashSet<(int, int, int)>> reach)
        {
            var k = KesarAnchors.KindOf(s.kind); if (k == null) return Fail(d, s, $"no kind '{s.kind}'");
            var m = new KesarAnchors.Measured { design = d.design, id = s.id, kind = s.kind, posture = k.posture, clip = k.clip, seats = s.seats };
            var probs = new List<string>(); float y0 = s.levelY;
            Vector3 at; float yaw = s.rotHint; Vector3 stand;
            if (k.posture == "target") { m.at = s.seed; m.stand = new float[0]; m.yaw = yaw; m.passed = true; m.problems = new string[0]; return m; }   // a TV: a look target only
            if (s.kind == "recipient_wait")
            {
                at = KesarAnchors.V(s.seed); stand = at;
                if (!Floor(at, y0, out float fy)) probs.Add("no floor at the waiting place"); else stand.y = at.y = fy;
            }
            else
            {
                // the piece's surface in the kind's band around the seed
                var lo = KesarAnchors.V(s.planMin) - new Vector3(0.25f, 0, 0.25f); var hi = KesarAnchors.V(s.planMax) + new Vector3(0.25f, 0, 0.25f);
                var cells = new List<Vector3>();
                for (float x = lo.x; x <= hi.x; x += Cell) for (float z = lo.z; z <= hi.z; z += Cell)
                    {
                        var o = new Vector3(x, y0 + k.high + 0.6f, z);
                        if (!Physics.Raycast(o, Vector3.down, out var h, k.high - k.low + 0.7f)) continue;
                        if (h.point.y >= y0 + k.low && h.point.y <= y0 + k.high) cells.Add(h.point);
                    }
                float area = cells.Count * Cell * Cell; m.area = (float)Math.Round(area, 3);
                if (area < k.area) return Done(m, s, probs.Append($"no surface of {k.area} m2 in {k.low}-{k.high} m (found {area:0.00} m2)").ToList());
                at = Vector3.zero; foreach (var c in cells) at += c; at /= cells.Count;
                m.offsetM = (float)Math.Round(Vector2.Distance(new Vector2(at.x, at.z), new Vector2(s.seed[0], s.seed[2])), 3);
                if (m.offsetM > MaxSeedOffset) probs.Add($"the piece is {m.offsetM:0.0} m from its planned place (moved or merged differently)");
                // the side to stand on: the clear one that suits the facing
                Vector3 best = Vector3.zero; float bestYaw = yaw; float bestScore = float.MinValue; bool any = false;
                for (int q = 0; q < 4; q++)
                {
                    float cy = s.rotHint + q * 90f; var f = Quaternion.Euler(0, cy, 0) * Vector3.forward;
                    float depth = cells.Max(c => Vector3.Dot(c - at, f)); var p = at + f * (depth + k.approach + agent.radius); p.y = y0;
                    if (!Floor(p, y0, out float fy) || !Clear(new Vector3(p.x, fy, p.z), agent)) continue;
                    p.y = fy; any = true; float score = 0f;
                    var back = at - f * (cells.Max(c => Vector3.Dot(c - at, -f)) + 0.15f) + Vector3.up * (y0 + 0.8f - at.y);
                    bool backBlocked = Physics.CheckSphere(back, 0.12f);
                    switch (k.facing)
                    {
                        case "away_from_back": score = backBlocked ? 2f : 0f; break;                 // the open front, opposite the back or wall
                        case "behind_toward_street": score = -Vector3.Dot(f, Vector3.forward); break; // stand on the side away from the street
                        case "toward_street": score = Vector3.Dot(f, Vector3.forward); break;
                        default: score = 0f; break;
                    }
                    if (score > bestScore + 1e-3f) { bestScore = score; best = p; bestYaw = cy; }
                }
                if (!any) return Done(m, s, probs.Append("no clear side to stand on (a person does not fit beside it)").ToList());
                stand = best;
                yaw = k.facing == "behind_toward_street" || k.facing == "toward_piece" ? bestYaw + 180f : bestYaw;   // the person faces the piece or the street over it
            }
            m.at = F(at); m.stand = F(stand); m.yaw = Mathf.Repeat(yaw, 360f);
            // reachable on foot from the dwelling's entry door (doors open)
            var unit = s.unit == "shared" ? null : d.dwellings.FirstOrDefault(w => w.unit == s.unit) ?? d.dwellings.FirstOrDefault();
            var door = unit != null ? KesarAnchors.V(unit.doorAt) : Vector3.zero;
            string key = d.design + "|" + (unit?.unit ?? "site");
            if (!reach.TryGetValue(key, out var set)) reach[key] = set = Walk(unit != null ? door : stand, agent);
            if (!set.Contains(KeyOf(stand))) probs.Add(unit != null ? $"not reachable on foot from {unit.entry}" : "not reachable");
            return Done(m, s, probs);
        }

        static KesarAnchors.Measured Done(KesarAnchors.Measured m, KesarAnchors.Seed s, List<string> probs) { m.problems = probs.ToArray(); m.passed = probs.Count == 0; if (m.at == null || m.at.Length == 0) m.at = s.seed; m.stand ??= new float[0]; return m; }

        static bool Floor(Vector3 p, float near, out float y)
        {
            y = near; if (!Physics.Raycast(new Vector3(p.x, near + 0.5f, p.z), Vector3.down, out var h, 1.0f)) return false;
            y = h.point.y; return Mathf.Abs(y - near) <= 0.35f;
        }
        static bool Clear(Vector3 foot, KesarAnchors.Agent a) => !Physics.CheckCapsule(foot + Vector3.up * (a.radius + 0.06f), foot + Vector3.up * (a.height - a.radius), a.radius * 0.95f);
        static (int, int, int) KeyOf(Vector3 p) => (Mathf.RoundToInt(p.x / WalkCell), Mathf.RoundToInt(p.z / WalkCell), Mathf.RoundToInt(p.y / 0.25f));

        /// <summary>Every 0.2 m cell a person can walk to from <paramref name="from"/>: floor under it within the agent's climb, a capsule fits.</summary>
        static HashSet<(int, int, int)> Walk(Vector3 from, KesarAnchors.Agent a)
        {
            var seen = new HashSet<(int, int, int)>(); var q = new Queue<Vector3>();
            if (!Physics.Raycast(from + Vector3.up * 0.6f, Vector3.down, out var h0, 1.5f)) return seen;
            var s = new Vector3(Mathf.Round(from.x / WalkCell) * WalkCell, h0.point.y, Mathf.Round(from.z / WalkCell) * WalkCell); q.Enqueue(s); seen.Add(KeyOf(s));
            var steps = new[] { new Vector3(WalkCell, 0, 0), new Vector3(-WalkCell, 0, 0), new Vector3(0, 0, WalkCell), new Vector3(0, 0, -WalkCell) };
            int guard = 0;
            while (q.Count > 0 && guard++ < 120000)
            {
                var p = q.Dequeue();
                foreach (var st in steps)
                {
                    var n = p + st; if (!Physics.Raycast(new Vector3(n.x, p.y + a.climb + 0.05f, n.z), Vector3.down, out var h, a.climb * 2f + 0.1f)) continue;
                    if (Mathf.Abs(h.point.y - p.y) > a.climb || Vector3.Angle(h.normal, Vector3.up) > 50f) continue;
                    var f = new Vector3(n.x, h.point.y, n.z); var key = KeyOf(f); if (seen.Contains(key) || !Clear(f, a)) continue;
                    seen.Add(key); q.Enqueue(f);
                }
            }
            // a stand point next to a walked cell counts (the stand point is not on the 0.2 m grid)
            var near = new HashSet<(int, int, int)>(seen);
            foreach (var (x, z, y) in seen) for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) near.Add((x + dx, z + dz, y + dy));
            return near;
        }

        static string Sha(string path) { using var h = System.Security.Cryptography.SHA256.Create(); return string.Concat(h.ComputeHash(File.ReadAllBytes(path)).Take(8).Select(b => b.ToString("x2"))); }

        // ------------------------------------------------------------------ checking

        [Serializable] class SlotDoc { public SlotRow[] slots = new SlotRow[0]; }
        [Serializable] class SlotRow { public string id = "", design = ""; }
        [Serializable] class JobsDoc { public JobRow[] jobs = new JobRow[0]; }
        [Serializable] class JobRow { public string id = ""; public JobPlace pickup, dropoff; }
        [Serializable] class JobPlace { public string slot = ""; }

        public static bool Verify()
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            void Check(string id, bool ok, string detail) { lines.Add($"{(ok ? "PASS" : "FAIL")} {id} {detail}"); if (ok) pass++; else fail++; }
            try { Run(Check); } catch (Exception e) { Check("KH-XX", false, "exception: " + e); }
            var text = $"{pass} passed, {fail} failed\n" + string.Join("\n", lines) + "\n";
            Directory.CreateDirectory("Build/Kesar"); File.WriteAllText("Build/Kesar/kesar-anchors.txt", text); Debug.Log("[KesarAnchors] " + text);
            return fail == 0;
        }

        static void Run(Action<string, bool, string> Check)
        {
            KesarAnchors.Use(File.ReadAllText("Assets/Resources/KesarAnchors.json"), File.Exists(OutPath) ? File.ReadAllText(OutPath) : null);
            KesarSchedules.Use(File.ReadAllText("Assets/Resources/KesarSchedules.json"));
            var A = KesarAnchors.Seeds; var S = KesarSchedules.D;
            var slots = JsonUtility.FromJson<SlotDoc>(File.ReadAllText("WorldPlan/export/m4_map.json")).slots.ToDictionary(x => x.id, x => x.design);
            var jobs = JsonUtility.FromJson<JobsDoc>(File.ReadAllText("Assets/Resources/KesarJobs.json")).jobs;
            // placements and designs
            var badPl = A.placements.Where(p => !slots.TryGetValue(p.placement, out var dz) || dz != p.design || KesarAnchors.DesignOf(p.design) == null).Select(p => p.placement).ToList();
            Check("KH-01", A.placements.Length >= 8 && badPl.Count == 0, $"sample placements use their frozen M4 design and have its anchors: {A.placements.Length} ({string.Join(", ", A.placements.Select(p => p.placement))}){(badPl.Count > 0 ? "; bad " + string.Join(", ", badPl) : "")}");
            var needed = new[] { "SLT-000003", "SLT-000002", "SLT-000026" }.Concat(jobs.Where(j => j.dropoff != null).Select(j => j.dropoff.slot)).Concat(jobs.Where(j => j.pickup != null).Select(j => j.pickup.slot)).Distinct().ToList();
            var missing = needed.Where(id => A.placements.All(p => p.placement != id)).ToList();
            Check("KH-02", missing.Count == 0, $"every brief placement (home, Patel Kirana, Mehta Sweets, every delivery pickup and destination) is in the sample{(missing.Count > 0 ? "; missing " + string.Join(", ", missing) : "")}");
            var kinds = A.designs.SelectMany(d => d.anchors).Select(s => s.kind).Distinct().ToList();
            var noKind = kinds.Where(k => KesarAnchors.KindOf(k) == null).ToList();
            var clips = A.kinds.Select(k => k.clip).Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
            var noClip = clips.Where(c => !AssetDatabase.FindAssets(c + " t:AnimationClip").Any() && !AssetDatabase.FindAssets(c).Any()).ToList();
            Check("KH-03", noKind.Count == 0 && noClip.Count == 0, $"anchor kinds defined ({kinds.Count}); clips found in the project ({clips.Count - noClip.Count}/{clips.Count}{(noClip.Count > 0 ? ", missing " + string.Join(", ", noClip) : "")})");
            // schedules
            var badT = new List<string>();
            foreach (var t in S.templates)
            {
                var b = t.blocks.OrderBy(x => x.from).ToList(); float at = 0f; foreach (var x in b) { if (Mathf.Abs(x.from - at) > 1e-3f || x.to <= x.from) badT.Add($"{t.id} at {x.from}"); at = x.to; }
                if (Mathf.Abs(at - 24f) > 1e-3f) badT.Add($"{t.id} ends {at}");
                if (t.blocks.Any(x => x.choices.Any(c => KesarSchedules.ActivityOf(c.activity) == null))) badT.Add($"{t.id}: unknown activity");
                float sleep = t.blocks.Where(x => x.choices.All(c => KesarSchedules.ActivityOf(c.activity)?.counts_as_sleep == true)).Sum(x => x.to - x.from);
                if (sleep < 6f) badT.Add($"{t.id}: only {sleep} sure sleep hours");
            }
            Check("KH-04", badT.Count == 0 && S.residents.All(r => KesarSchedules.TemplateOf(r.template) != null), $"day templates cover 0-24 h without gaps, with at least 6 sure sleep hours ({S.templates.Length} templates, {S.residents.Length} residents){(badT.Count > 0 ? "; " + string.Join(", ", badT) : "")}");
            bool same = true, varies = false, disabledChosen = false; int asked = 0;
            foreach (var r in S.residents) for (int day = 1; day <= 14; day++) for (double h = 0; h < 24; h += 0.5)
                    {
                        var a = KesarSchedules.At(r, day, h); var b = KesarSchedules.At(r, day, h); asked++; same &= a == b; if (a != null && !a.enabled) disabledChosen = true;
                        if (day > 1 && a != KesarSchedules.At(r, 1, h)) varies = true;
                    }
            Check("KH-05", same && varies && !disabledChosen, $"schedules come from the clock alone: the same answer every time ({same}), days differ ({varies}), a switched-off activity never chosen ({!disabledChosen}); {asked} questions");
            var homeless = new List<string>();
            foreach (var r in S.residents)
            {
                var parts = r.home.Split('/'); var pl = A.placements.FirstOrDefault(p => p.placement == parts[0]); var d = pl != null ? KesarAnchors.DesignOf(pl.design) : null;
                if (d == null) { homeless.Add(r.id + ": no design"); continue; }
                var t = KesarSchedules.TemplateOf(r.template); if (t == null) continue;
                foreach (var act in t.blocks.SelectMany(b => b.choices).Select(c => KesarSchedules.ActivityOf(c.activity)).Where(a => a != null && a.enabled && a.where == "home").Distinct())
                    if (!d.anchors.Any(s => act.kinds.Contains(s.kind) && (s.unit == parts[1] || s.unit == "shared" || (parts[1] == "home" && s.unit != "shop")))) homeless.Add($"{r.id}: no {act.id} anchor in {r.home}");
            }
            Check("KH-06", homeless.Count == 0, $"every activity a resident's day uses at home has an anchor of its kind in that dwelling{(homeless.Count > 0 ? "; " + string.Join("; ", homeless.Take(6)) : "")}");
            var badK = S.keepers.Where(k => { var pl = A.placements.FirstOrDefault(p => p.placement == k.shop.Split('/')[0]); var d = pl != null ? KesarAnchors.DesignOf(pl.design) : null; return d == null || k.anchors.Any(a => d.anchors.All(s => s.id != a)); }).Select(k => k.resident).ToList();
            Check("KH-07", S.keepers.Length >= 2 && badK.Count == 0, $"shopkeepers' counter positions exist in their shop's design ({string.Join(", ", S.keepers.Select(k => k.shop))}){(badK.Count > 0 ? "; bad " + string.Join(", ", badK) : "")}");
            var badR = jobs.Where(j => j.dropoff != null).Where(j => { var r = S.recipients.FirstOrDefault(x => x.job == j.id); if (r == null) return true; var pl = A.placements.FirstOrDefault(p => p.placement == r.dwelling.Split('/')[0]); var d = pl != null ? KesarAnchors.DesignOf(pl.design) : null; return r.dwelling.Split('/')[0] != j.dropoff.slot || d == null || d.anchors.All(s => s.id != r.anchor); }).Select(j => j.id).ToList();
            Check("KH-08", badR.Count == 0, $"every delivery has a recipient inside its destination building, at a waiting place of that design ({S.recipients.Length} recipients; data only, not wired until LIFE-008 r3 is approved){(badR.Count > 0 ? "; bad " + string.Join(", ", badR) : "")}");
            // the measurement
            var M = KesarAnchors.MeasuredAnchors;
            if (M == null) { Check("KH-09", false, "not measured yet: run FPSKitKesarAnchors.BatchExtract on the Studio first"); return; }
            int seedsN = A.designs.Sum(d => d.anchors.Length), measured = M.anchors.Length, ok = M.anchors.Count(x => x.passed);
            bool current = M.seedSha == Sha("Assets/Resources/KesarAnchors.json");
            Check("KH-09", measured == seedsN && current, $"measured on the game geometry: {ok}/{measured} anchors usable (seeds {seedsN}; measured from the current seeds: {current}); the rest are unusable with their reasons, never guessed");
            var must = new List<(string design, string id)>();
            foreach (var k in S.keepers) { var pl = A.placements.First(p => p.placement == k.shop.Split('/')[0]); must.AddRange(k.anchors.Select(a => (pl.design, a))); }
            foreach (var r in S.recipients) { var pl = A.placements.FirstOrDefault(p => p.placement == r.dwelling.Split('/')[0]); if (pl != null) must.Add((pl.design, r.anchor)); }
            var notOk = must.Where(x => !M.anchors.Any(a => a.design == x.design && a.id == x.id && a.passed)).Select(x => $"{x.design} {x.id}: {string.Join("; ", M.anchors.FirstOrDefault(a => a.design == x.design && a.id == x.id)?.problems ?? new[] { "not measured" })}").ToList();
            Check("KH-10", notOk.Count == 0, $"the brief's anchors are usable: every shopkeeper counter and every delivery recipient's waiting place ({must.Count}){(notOk.Count > 0 ? "; unusable: " + string.Join(" | ", notOk) : "")}");
            var perHome = A.placements.Select(p => (p, KesarAnchors.Usable(p.design, new[] { "sleep_bed", "sleep_charpai" }).Count, KesarAnchors.Usable(p.design, new[] { "sit_sofa", "sit_chair", "sit_floor", "sit_bench", "sit_swing" }).Count)).ToList();
            var bare = perHome.Where(x => x.Item2 == 0 || x.Item3 == 0).Select(x => x.p.placement).ToList();
            Check("KH-11", bare.Count == 0, $"every sample building has at least one usable place to sleep and to sit: {string.Join(", ", perHome.Select(x => $"{x.p.placement} sleep {x.Item2} sit {x.Item3}"))}");
        }
    }
}
#endif
