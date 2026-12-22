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
    /// FP1.5, the files of Kesar's save (<c>FPSKitBatch.VerifyKesarSave</c>), on folders of its own under Temp/KesarSaveTest: what opening finds, a stop at every
    /// step of a write, every file damaged in turn, the save before always kept, damaged files kept, newer versions, authority, the backup. Limits:
    /// Docs/FP15_SAVE.md. The built game's part (real quits, real kills) is Tools/Cloud/remote/kesar-save.sh, and
    /// <c>FPSKitBatch.MakeKesarSaveSpots</c> writes the places it stands at. Report Build/Kesar/kesar-save.txt.
    /// </summary>
    public static class FPSKitKesarSaveTest
    {
        const string Id = "W-kesar"; static readonly List<string> _lines = new List<string>(); static int _failed;
        static string Base => Path.Combine(WorldGenMap.ProjectRoot, "Temp", "KesarSaveTest", DateTime.UtcNow.ToString("HHmmss"));
        static string _base;
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        static string Case(string name) { string d = Path.Combine(_base, name); Directory.CreateDirectory(d); return d; }

        public static int Verify()
        {
            _lines.Clear(); _failed = 0; _base = Base;
            try { Finds(); Stops(); Damage(); Together(); Later(); Rights(); Backup(); MainStore(); }
            catch (Exception e) { Check("KF-RUN", "ran to the end", false, e.ToString()); }
            finally { SaveV2.BeforeStep = null; SaveV2.RootOverride = null; }
            Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-save.txt"), _lines); Debug.Log($"[Kesar] save files: {_lines.Count - _failed} passed, {_failed} failed"); return _failed == 0 ? 0 : 1;
        }

        /// <summary>A world as Kesar keeps it, every part of it saying which save it is.</summary>
        static SaveV2.World Sample(int k)
        {
            var w = new SaveV2.World { worldId = Id }; w.meta.createdUtc = "2026-12-21T00:00:00Z"; w.meta.gameDay = k; w.story.deaths = k; w.ledger.AccountFor("ACC", "x").balance = k;
            w.roster.players.Add(new SaveV2.RosterEntry { playerId = "local", characterId = "C-local" }); w.roster.players.Add(new SaveV2.RosterEntry { playerId = "k", characterId = k.ToString() });
            w.characters["C-local"] = new SaveV2.Character { id = "C-local", district = "kesar", hasPosition = true, x = -4168.25 + k, y = 140.5, z = 1022.125, yaw = k };
            w.jobs.current = "job." + k; w.jobs.stage = "carrying"; w.jobs.done.Add("job.0");
            foreach (var r in new[] { "R_08_13", "R_08_14" }) for (int i = 0; i < 12; i++) w.RegionFor(r).doors.Add(new SaveV2.Door { slot = $"SLT-{i:000000}", part = "HINGE_" + r, open = (k >> i % 4 & 1) == 1 });
            return w;
        }

        static readonly string[] Parts = { "meta", "roster", "ledger", "story", "characters/C-local", "jobs", "buildings/R_08_13", "buildings/R_08_14" };

        static int StampOf(SaveV2.World w, string part)
        {
            switch (part)
            {
                case "meta": return (int)w.meta.gameDay;
                case "story": return w.story.deaths;
                case "jobs": return w.jobs.current.StartsWith("job.") ? int.Parse(w.jobs.current.Substring(4)) : 0;
                case "ledger": return (int)(w.ledger.accounts.FirstOrDefault()?.balance ?? 0);
                case "roster": return int.Parse(w.roster.players.FirstOrDefault(p => p.playerId == "k")?.characterId ?? "0");
                case "characters/C-local": return w.characters.TryGetValue("C-local", out var c) ? (int)c.yaw : 0;
                default: return w.regions.TryGetValue(part.Substring(10), out var r) ? Enumerable.Range(0, 4).Sum(i => r.doors[i].open ? 1 << i : 0) : 0;
            }
        }
        static string Stamps(SaveV2.World w) => w == null ? "none" : string.Join(" ", Parts.Select(p => StampOf(w, p)));
        static bool All(SaveV2.World w, int k) => w != null && Parts.All(p => StampOf(w, p) == k);

        static void Finds()
        {
            string r = Case("finds"); var a = SaveV2.Open(r, Id); SaveV2.WriteSafe(r, Sample(1), true); var b = SaveV2.Open(r, Id);
            Check("KF-01", "No save and a good save are different results", a.found == SaveV2.Found.None && a.world == null && b.found == SaveV2.Found.Whole && All(b.world, 1), $"{a.found}, {b.found}, {Stamps(b.world)}");
            string dir = Path.Combine(r, Id); for (int i = 2; i <= 9; i++) SaveV2.WriteSafe(r, Sample(i), true);
            var after = Directory.GetFiles(dir, "*", SearchOption.AllDirectories); File.Delete(Path.Combine(dir, SaveV2.ManifestFile)); var prev = SaveV2.Open(r, Id);
            Check("KF-02", "The save before the last is always kept whole, and nothing older piles up", prev.found == SaveV2.Found.Previous && All(prev.world, 8) && after.Length == 18, $"{prev.found}, {Stamps(prev.world)}; {after.Length} files after nine saves");
        }

        /// <summary>Stopped at every step, as a crash would: the save before or the new one, never a mix; and the next save works.</summary>
        static void Stops()
        {
            string r = Case("steps"); SaveV2.WriteSafe(r, Sample(1), true); SaveV2.WriteSafe(r, Sample(2), true); var steps = new List<string>(); SaveV2.BeforeStep = s => steps.Add(s); SaveV2.WriteSafe(r, Sample(3), true); SaveV2.BeforeStep = null;
            var bad = new List<string>(); int swap = steps.IndexOf("manifest-swap");
            for (int k = 0; k < steps.Count; k++)
            {
                r = Case("stop-" + k); SaveV2.WriteSafe(r, Sample(1), true); SaveV2.WriteSafe(r, Sample(2), true); int n = 0;
                SaveV2.BeforeStep = s => { if (n++ == k) throw new IOException("stopped at " + s); }; try { SaveV2.WriteSafe(r, Sample(3), true); } catch (IOException) { } SaveV2.BeforeStep = null;
                var o = SaveV2.Open(r, Id); int want = k > swap ? 3 : 2; if (o.found != SaveV2.Found.Whole || !All(o.world, want)) bad.Add($"{steps[k]}: {o.found} {Stamps(o.world)}");
                SaveV2.WriteSafe(r, Sample(4), true); o = SaveV2.Open(r, Id); if (!All(o.world, 4) || o.found != SaveV2.Found.Whole || Directory.GetFiles(r, "*.tmp", SearchOption.AllDirectories).Length > 0) bad.Add($"{steps[k]}: the next save {o.found} {Stamps(o.world)}");
                // the very first save, stopped: there is no save or that one, never a damaged one
                r = Case("first-" + k); n = 0; SaveV2.BeforeStep = s => { if (n++ == k) throw new IOException(); }; try { SaveV2.WriteSafe(r, Sample(1), true); } catch (IOException) { } SaveV2.BeforeStep = null;
                o = SaveV2.Open(r, Id); bool fine = o.found == SaveV2.Found.None || o.found == SaveV2.Found.Whole && All(o.world, 1); if (!fine) bad.Add($"first save, {steps[k]}: {o.found} {Stamps(o.world)}");
            }
            Check("KF-03", "Stopped at every step of a save: the one before or the new one, whole", bad.Count == 0 && swap > 0 && steps.Count >= 20, $"{steps.Count} steps: {string.Join(", ", steps)}; {bad.Count} wrong: {string.Join("; ", bad.Take(6))}");
        }

        static readonly (string name, Action<string> how)[] Ways =
        {
            ("empty", f => File.WriteAllText(f, "")),
            ("cut short", f => { var b = File.ReadAllBytes(f); File.WriteAllBytes(f, b.Take(b.Length / 2).ToArray()); }),
            ("wrong content", f => File.WriteAllText(f, "{\n    \"version\": 1,\n    \"worldId\": \"W-kesar\",\n    \"seq\": 77,\n    \"id\": \"C-local\"\n}")),
            ("zeros", f => File.WriteAllBytes(f, new byte[new FileInfo(f).Length])),
            ("one letter", f => { var t = File.ReadAllText(f).ToCharArray(); int i = t.Length / 2; t[i] = t[i] == '~' ? '^' : '~'; File.WriteAllText(f, new string(t)); }),
            ("missing", File.Delete),
        };

        static void Damage()
        {
            var bad = new List<string>(); int n = 0; string b = Case("whole"); for (int k = 1; k <= 3; k++) SaveV2.WriteSafe(b, Sample(k), true);
            string from = Path.Combine(b, Id); var files = Directory.GetFiles(from, "*.json", SearchOption.AllDirectories).Select(f => f.Substring(from.Length + 1)).OrderBy(f => f, StringComparer.Ordinal).ToList();
            foreach (var file in files) foreach (var (way, how) in Ways)
            {
                n++; string r = Case($"damage-{n}"), dir = Path.Combine(r, Id); foreach (var f in files) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, f))); File.Copy(Path.Combine(from, f), Path.Combine(dir, f)); }
                string hit = Path.Combine(dir, file); how(hit); byte[] left = File.Exists(hit) ? File.ReadAllBytes(hit) : null; var o = SaveV2.Open(r, Id);
                string part = file.EndsWith(".000003.json", StringComparison.Ordinal) ? file.Substring(0, file.Length - 12) : null, why = null;
                if (file == SaveV2.ManifestFile) { if (o.found != SaveV2.Found.Previous || !All(o.world, 2)) why = "want the save before"; }
                else if (part != null) { if (o.found != SaveV2.Found.Repaired || o.fromPrevious.Count != 1 || o.fromPrevious[0] != part || Parts.Any(p => StampOf(o.world, p) != (p == part ? 2 : 3))) why = "want the rest new and this part from the save before"; }
                else if (o.found != SaveV2.Found.Whole || !All(o.world, 3)) why = "want the newest, untouched";
                if (left != null && (o.keptIn == null || !File.Exists(Path.Combine(o.keptIn, file)) || !File.ReadAllBytes(Path.Combine(o.keptIn, file)).SequenceEqual(left))) why = "the damaged file was not kept";
                if (File.Exists(hit) != (left != null) || left != null && !File.ReadAllBytes(hit).SequenceEqual(left)) why = "opening changed the damaged file";
                if (why == null)
                {
                    SaveV2.WriteSafe(r, Sample(5), true); SaveV2.WriteSafe(r, Sample(6), true); var o2 = SaveV2.Open(r, Id); if (o2.found != SaveV2.Found.Whole || !All(o2.world, 6)) why = "after the next saves: " + o2.found;
                    if (o.keptIn != null && !Directory.Exists(o.keptIn)) why = "the kept copy went with the next saves";
                }
                if (why != null) bad.Add($"{file} {way}: {why}; {o.found} {Stamps(o.world)}");
            }
            Check("KF-04", "Every file damaged in turn, in six ways: the rest loads, the damaged one is kept, the next saves are good", bad.Count == 0 && files.Count == 18, $"{files.Count} files, {n} cases; {bad.Count} wrong: {string.Join("; ", bad.Take(6))}");
        }

        static void Together()
        {
            string r = Case("both"); SaveV2.WriteSafe(r, Sample(1), true); SaveV2.WriteSafe(r, Sample(2), true); string dir = Path.Combine(r, Id); foreach (var f in Directory.GetFiles(Path.Combine(dir, "characters"))) File.WriteAllText(f, "x"); var o = SaveV2.Open(r, Id);
            Check("KF-05", "A part damaged in both saves is lost alone, and it is said", o.found == SaveV2.Found.Repaired && o.lost.SequenceEqual(new[] { "characters/C-local" }) && o.world.regions.Count == 2 && o.world.story.deaths == 2, $"{o.found}, lost {string.Join(",", o.lost)}, {Stamps(o.world)}");
            foreach (var f in new[] { SaveV2.ManifestFile, SaveV2.PreviousFile }) File.WriteAllText(Path.Combine(dir, f), "{");
            o = SaveV2.Open(r, Id); int Count() => o.keptIn == null ? 0 : Directory.GetFiles(o.keptIn, "*", SearchOption.AllDirectories).Length; int kept = Count(); SaveV2.WriteSafe(r, Sample(9), true); var again = SaveV2.Open(r, Id);
            Check("KF-06", "Both index files damaged: said to be unreadable, everything kept, a new save starts", o.found == SaveV2.Found.Unreadable && o.world == null && kept == 18 && Count() == kept && All(again.world, 9) && again.found == SaveV2.Found.Whole, $"{o.found}, {kept} files kept, then {again.found}");
            // damaged while the game runs: the next save keeps it and does not make it the save before
            r = Case("while"); for (int k = 1; k <= 3; k++) SaveV2.WriteSafe(r, Sample(k), true); dir = Path.Combine(r, Id); File.WriteAllText(Path.Combine(dir, SaveV2.ManifestFile), "gone"); SaveV2.WriteSafe(r, Sample(4), true); var now = SaveV2.Open(r, Id);
            File.Delete(Path.Combine(dir, SaveV2.ManifestFile)); var before = SaveV2.Open(r, Id); string aside = Path.Combine(dir, SaveV2.DamagedFolder); bool has = Directory.Exists(aside) && Directory.GetFiles(aside, SaveV2.ManifestFile, SearchOption.AllDirectories).Any(f => File.ReadAllText(f) == "gone");
            Check("KF-07", "Damaged while playing: kept, and the last good save stays the one before", All(now.world, 4) && before.found == SaveV2.Found.Previous && All(before.world, 2) && has, $"{Stamps(now.world)}, before it {Stamps(before.world)}, kept {has}");
        }

        static void Later()
        {
            string r = Case("newer"); SaveV2.WriteSafe(r, Sample(1), true); string p = Path.Combine(r, Id, SaveV2.ManifestFile); var m = JsonUtility.FromJson<SaveV2.Manifest>(File.ReadAllText(p)); m.version = 2; File.WriteAllText(p, JsonUtility.ToJson(m)); var bytes = File.ReadAllBytes(p); var o = SaveV2.Open(r, Id);
            int refused = 0; foreach (var w in new[] { o.world, Sample(2) }) try { SaveV2.WriteSafe(r, w, true); } catch (InvalidOperationException) { refused++; }
            Check("KF-08", "A save from a newer version is said to be that and never written over", o.found == SaveV2.Found.Newer && o.world.readOnly && refused == 2 && File.ReadAllBytes(p).SequenceEqual(bytes), $"{o.found}, refused {refused} of 2");
        }

        static void Rights()
        {
            string r = Case("host"); bool no = false; try { SaveV2.WriteSafe(r, Sample(1), false); } catch (InvalidOperationException) { no = true; }
            Check("KF-09", "Only the host writes (IDENTITY-004)", no && Directory.GetFileSystemEntries(r).Length == 0, "a guest's write is refused before a file is made");
            var w = Sample(1); w.roster.players.Add(new SaveV2.RosterEntry { playerId = "P2", characterId = "C-2" }); w.characters["C-2"] = new SaveV2.Character { id = "C-2", hasPosition = true, x = 5 }; w.RegionFor("R_99_99").containers.Add(new SaveV2.Container { slot = "SLT-9", part = "fridge" }); SaveV2.WriteSafe(r, w, true); var o = SaveV2.Open(r, Id);
            Check("KF-10", "Room for more players, districts and things: they come back untouched", o.world.characters.Count == 2 && o.world.characters["C-2"].x == 5 && o.world.regions["R_99_99"].containers.Count == 1, $"{o.world.characters.Count} players, {o.world.regions.Count} regions");
        }

        static void Backup()
        {
            string r = Case("backup"), root = Path.Combine(r, "worlds"), back = Path.Combine(r, "backups"); SaveV2.WriteSafe(root, Sample(3), true); string a = SaveV2.SetAside(root, Id, back); var none = SaveV2.Open(root, Id); SaveV2.WriteSafe(root, Sample(4), true); string b = SaveV2.SetAside(root, Id, back);
            var kept = SaveV2.Open(back, Path.GetFileName(a)); var kept2 = SaveV2.Open(back, Path.GetFileName(b));
            Check("KF-11", "Start from home: the old save is set aside whole, and two in one second are two backups", none.found == SaveV2.Found.None && a != b && kept.found == SaveV2.Found.Whole && All(kept.world, 3) && All(kept2.world, 4), $"{Path.GetFileName(a)}, {Path.GetFileName(b)}: {kept.found}, {kept2.found}");
        }

        /// <summary>The main game's store writes the files it wrote before, and never sees this one's.</summary>
        static void MainStore()
        {
            string r = Case("main"); SaveV2.RootOverride = r; var w = Sample(1); w.jobs = new SaveV2.Jobs(); /* the main game has no jobs */ SaveV2.Write(w, true); w.story.deaths = 7; SaveV2.Write(w, true); string dir = Path.Combine(r, Id); var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(dir.Length + 1)).OrderBy(f => f, StringComparer.Ordinal).ToList();
            string man = File.ReadAllText(Path.Combine(dir, SaveV2.ManifestFile)); var got = SaveV2.Load(Id); SaveV2.RootOverride = null;
            Check("KF-12", "The main game's save store is as it was: its own files, no previous copy, no extra field", !man.Contains("self") && !files.Contains(SaveV2.PreviousFile) && files.Count == 8 && files.Count(f => f.Contains("000002")) == 2 && got.story.deaths == 7, $"{files.Count} files: {string.Join(" ", files)}");
        }

        // ---------------------------------------------------------------- the places the built game is tested at

        public static int MakeSpots()
        {
            EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single);
            foreach (var f in Directory.GetFiles(Path.Combine(WorldGenMap.ProjectRoot, FPSKitKesar.TileFolder), "Kesar_T_*.unity")) EditorSceneManager.OpenScene(FPSKitKesar.TileFolder + "/" + Path.GetFileName(f), OpenSceneMode.Additive);
            Physics.SyncTransforms(); var g = KesarWalkGraph.From(AssetDatabase.LoadAssetAtPath<TextAsset>(FPSKitKesar.WalkGraphPath)); var kw = UnityEngine.Object.FindAnyObjectByType<KesarWorld>(); var home = kw.places[0].at; var l = new List<KesarSaveStage.Spot>();
            var buildings = UnityEngine.Object.FindObjectsByType<KesarBuilding>(FindObjectsSortMode.None).Where(b => b.design && b.design.full && !b.closed && !b.design.closed).OrderBy(b => (b.transform.position - home).sqrMagnitude).ToList();
            bool Free(Vector3 p, float r) => !Physics.CheckCapsule(p + Vector3.up * (0.4f + r), p + Vector3.up * (1.8f - r), r, ~0, QueryTriggerInteraction.Ignore);
            bool Under(Vector3 p) => Physics.Raycast(p + Vector3.up * 1.7f, Vector3.up, 4f, ~0, QueryTriggerInteraction.Ignore);
            void Put(string name, Vector3 at, float yaw, float open = 0) { l.Add(new KesarSaveStage.Spot { name = name, at = at, yaw = yaw, open = open }); Debug.Log($"[Kesar] spot {name}: {at.ToString("F2")}"); }
            float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            foreach (var b in buildings)
            {
                var h = StreetSetScene.Read(FPSKitFp1Buildings.PlanOf(b.design.design)); var r = h.routes.FirstOrDefault(x => x.label.Contains("roof")); if (r == null || h.levels.Length < 3) continue; float top = h.levels.Max(x => x.z), one = h.levels.Where(x => x.z > 2f).Min(x => x.z);
                Vector3 W(Vector3 p) => b.transform.TransformPoint(new Vector3(-p.x, p.z, -p.y)); var pts = r.points.Select(p => new Vector3(p.x, p.y, p.z)).ToList();
                var stairs = new List<Vector3>(); for (int i = 1; i < pts.Count; i++) if (Mathf.Abs(pts[i].z - pts[i - 1].z) > 0.8f && pts[i].z < top) stairs.Add(W(Vector3.Lerp(pts[i - 1], pts[i], 0.45f)));
                var roof = pts.Where(p => Mathf.Abs(p.z - top) < 0.1f).Select(W).Where(p => Free(p, 0.35f) && !Under(p)).ToList();
                var up = h.routes.SelectMany(x => x.points).Where(p => Mathf.Abs(p.z - one) < 0.1f).Select(p => W(new Vector3(p.x, p.y, p.z))).Where(p => Free(p, 0.35f) && Under(p)).ToList(); var st = stairs.Where(p => Free(p + Vector3.up * 0.2f, 0.3f)).ToList();
                if (roof.Count == 0 || up.Count == 0 || st.Count == 0) continue; var e = b.transform.TransformPoint(b.design.entrances[0]);
                Put("roof", roof[roof.Count / 2], 201.3f); Put("upstairs", up[up.Count / 2], 118.8f); Put("stairs", st[0], 304.4f); Put("doorway", e, b.transform.eulerAngles.y + 180f, 3f); Debug.Log($"[Kesar] spots in {b.id} {b.design.title}");
                float bd = 1e9f; KesarSaveStage.Spot street = null; for (int i = 0; i < g.links.Length; i++) if (g.links[i].kind == KesarWalkGraph.Footway) for (float t = 2f; t < g.links[i].length - 3f; t += 1f) { float d = (g.Point(i, t, 0f) - e).sqrMagnitude; if (d >= bd) continue; bd = d; g.Band(i, t, out float lo, out float hi); street = new KesarSaveStage.Spot { name = "street", at = g.Point(i, t, (lo + hi) / 2f), yaw = Yaw(g.Dir(i)) }; }
                if (street != null) { l.Add(street); Debug.Log($"[Kesar] spot street: {street.at.ToString("F2")}, {Mathf.Sqrt(bd):0.0} m from the door"); } break;
            }
            // the tightest lane of the contact check, where KC-15 is
            int lane = Enumerable.Range(0, g.links.Length).OrderBy(i => { var p = g.Point(i, g.links[i].length / 2f, 0f); return (p.x + 4391) * (p.x + 4391) + (p.z - 1177) * (p.z - 1177); }).First(); Put("lane", g.Point(lane, g.links[lane].length / 2f, 0f), Yaw(g.Dir(lane)));
            Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllText(Path.Combine(FPSKitKesar.ReportDir, "save-spots.json"), JsonUtility.ToJson(new KesarSaveStage.Spots { spots = l.ToArray() }, true));
            bool ok = new[] { "street", "roof", "upstairs", "stairs", "doorway", "lane" }.All(n => l.Any(x => x.name == n)); Debug.Log($"[Kesar] {(ok ? "PASS" : "FAIL")} save spots: {string.Join(", ", l.Select(x => x.name))}"); return ok ? 0 : 1;
        }
    }
}
#endif
