#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Save v2 checks (FPSKitBatch.VerifySaveV2), on isolated data only: every case uses its own folder under
    /// Temp/SaveV2Test/ through SaveV2.RootOverride, and its own v1 file; his real save, persistentDataPath and PlayerPrefs
    /// are never read or written. Covers: round trip, incremental writes, an interrupted write at every file step, a
    /// corrupt section, a newer version (read-only), authority, migration (copy, once, v1 untouched, v1 read again),
    /// the live safe point, the one-command rollback (Tools/save-v2-rollback.sh), occupied slots, and the rules
    /// NPC-006, ITEM-004 (with TIME-001) and IDENTITY-004. Writes Build/SaveV2/save-v2-report.json.
    /// </summary>
    public static class FPSKitSaveV2Test
    {
        static int _pass, _fail;
        static readonly List<string> _lines = new List<string>();
        static string Base => Path.Combine(WorldGenMap.ProjectRoot, "Temp", "SaveV2Test");

        static void Check(string id, string what, bool ok, string detail)
        {
            if (ok) _pass++; else _fail++;
            string l = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})";
            _lines.Add(l); Debug.Log("[SaveV2Test] " + l);
        }

        static string Case(string name)
        {
            string d = Path.Combine(Base, name);
            if (Directory.Exists(d)) Directory.Delete(d, true);
            Directory.CreateDirectory(d);
            SaveV2.RootOverride = Path.Combine(d, SaveV2.Folder);
            SaveV2.BeforeStep = null;
            return d;
        }

        public static int Verify()
        {
            _pass = 0; _fail = 0; _lines.Clear();
            try
            {
                RoundTrip(); Incremental(); Interrupted(); Corrupt(); Newer(); Authority(); Migration(); LiveSafePoint(); Rollback();
                Occupied(); Npc006(); Item004(); Identity004(); LedgerReplay(); LiveNumbers(); Readers(); ClockFields();
            }
            catch (Exception e) { Check("SV2-CRASH", "the checks ran to the end", false, e.ToString()); }
            finally { SaveV2.RootOverride = null; SaveV2.BeforeStep = null; RuleParams.Use((string)null); }
            Debug.Log($"[SaveV2Test] {_pass} passed, {_fail} failed");
            string dir = Path.Combine(WorldGenMap.ProjectRoot, "Build", "SaveV2");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "save-v2-report.json"), "{\n \"passed\": " + _pass + ",\n \"failed\": " + _fail + ",\n \"lines\": [\n" +
                string.Join(",\n", _lines.Select(l => "  " + JsonString(l))) + "\n ]\n}\n");
            return _fail == 0 ? 0 : 1;
        }

        static string JsonString(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";

        // ------------------------------------------------------------------ a full world with every kind of record

        static SaveV2.World Sample(string id)
        {
            var w = new SaveV2.World { worldId = id };
            w.meta.createdUtc = "2026-12-13T00:00:00Z"; w.meta.gameDay = 1.5;
            w.roster.players.Add(new SaveV2.RosterEntry { playerId = "local", characterId = "C-local" });
            w.characters["C-local"] = new SaveV2.Character
            {
                id = "C-local", name = "Test", appearance = "{\"h\":1.8}", district = "Kesar", hasPosition = true, x = -4100.25, y = 132.5, z = 1200.75, yaw = 90,
                skills = { new SaveV2.KV { key = "driving", value = 0.4f } }, relationships = { new SaveV2.Relationship { otherId = "N-1", kind = "friend", value = 0.6f } },
                inventory = { new SaveV2.Item { instanceId = "IT-1", itemId = "phone", category = "phone" } }, moneyAccount = "ACC-C-local",
            };
            w.ledger.Apply(new SaveV2.Transaction { id = "TX-1", to = "ACC-C-local", amount = 500, reason = "test" });
            w.story.deaths = 2; w.story.playSeconds = 3600; w.story.flags.Add("met-patel"); w.story.districts.Add(new SaveV2.DistrictState { key = "Kesar", control = 0.25f, kills = 7 });
            var r = w.RegionFor("R_07_13");
            r.buildings.Add(new SaveV2.Building { slot = "SLT-000250", owner = "C-local", rent = 1200 });
            r.households.Add(new SaveV2.Household { id = "HH-SLT-000250", homeSlot = "SLT-000250", members = { "C-local" } });
            r.doors.Add(new SaveV2.Door { slot = "SLT-000250", part = "door.front", locked = true, keyHolders = { "C-local" } });
            r.containers.Add(new SaveV2.Container { slot = "SLT-000250", part = "fridge.1", items = { new SaveV2.Item { instanceId = "IT-2", itemId = "milk", food = true } } });
            r.furniture.Add(new SaveV2.Furniture { slot = "SLT-000250", part = "sofa.1", moved = true, lx = 1, lz = 2 });
            r.ground.Add(new SaveV2.Item { instanceId = "IT-3", itemId = "bottle", droppedGameDay = 1.0 });
            var nr = w.NpcsFor("R_07_13");
            var npc = new SaveV2.Npc { id = "N-1", homeSlot = "SLT-000251", region = "R_07_13" };
            NpcPersistence.Note(npc, "property");
            nr.npcs.Add(npc);
            return w;
        }

        static void RoundTrip()
        {
            Case("roundtrip");
            var w = Sample("W-test");
            SaveV2.Write(w, true);
            var b = SaveV2.Load("W-test");
            var names = SaveV2.Sections(w).Select(s => s.name).ToList();
            Check("SV2-01", "round trip: every section written and read back identical", b != null && b.badSections.Count == 0 && SaveV2.Fingerprint(b) == SaveV2.Fingerprint(w),
                  $"{names.Count} sections: {string.Join(", ", names)}");
        }

        static void Incremental()
        {
            string d = Case("incremental");
            var w = Sample("W-test");
            SaveV2.Write(w, true);
            var files1 = Directory.GetFiles(SaveV2.WorldDir("W-test"), "*.json", SearchOption.AllDirectories).Select(Path.GetFileName).ToHashSet();
            w.story.deaths++;
            SaveV2.Write(w, true);
            var files2 = Directory.GetFiles(SaveV2.WorldDir("W-test"), "*.json", SearchOption.AllDirectories).Select(Path.GetFileName).ToHashSet();
            var fresh = files2.Except(files1).OrderBy(x => x).ToList();
            bool ok = fresh.Count == 2 && fresh.Any(f => f.StartsWith("meta.")) && fresh.Any(f => f.StartsWith("story.")) && SaveV2.Fingerprint(SaveV2.Load("W-test")) == SaveV2.Fingerprint(w);
            Check("SV2-02", "a save writes only the sections that changed (and the manifest); old generations are removed", ok, $"new files: {string.Join(" ", fresh)}");
        }

        static void Interrupted()
        {
            // count the file steps of one save, then crash at each of them in turn
            Case("interrupted");
            var a = Sample("W-test"); SaveV2.Write(a, true);
            string fa = SaveV2.Fingerprint(SaveV2.Load("W-test"));
            var steps = new List<string>();
            var probe = Sample("W-test"); Mutate(probe);
            SaveV2.BeforeStep = s => steps.Add(s);
            SaveV2.Write(probe, true);
            SaveV2.BeforeStep = null;
            string fb = SaveV2.Fingerprint(probe);
            int ok = 0; var bad = new List<string>();
            for (int k = 0; k < steps.Count; k++)
            {
                Case("interrupted-" + k);
                var w0 = Sample("W-test"); SaveV2.Write(w0, true);
                var w1 = Sample("W-test"); Mutate(w1);
                int n = 0;
                SaveV2.BeforeStep = s => { if (n++ == k) { // a crash halfway through writing the file this step was about to write
                        if (s.StartsWith("section:")) File.WriteAllText(Path.Combine(SaveV2.WorldDir("W-test"), s.Substring(8) + ".999999.json"), "{\"half");
                        throw new IOException("simulated crash at " + s); } };
                try { SaveV2.Write(w1, true); } catch (IOException) { }
                SaveV2.BeforeStep = null;
                var got = SaveV2.Load("W-test");
                string f = got == null ? "none" : SaveV2.Fingerprint(got);
                bool before = steps[k] != "cleanup";
                bool good = got != null && got.badSections.Count == 0 && (before ? f == fa : f == fb);
                // and the next save succeeds and leaves no orphan
                SaveV2.Write(w1, true);
                var man = JsonUtility.FromJson<SaveV2.Manifest>(File.ReadAllText(Path.Combine(SaveV2.WorldDir("W-test"), SaveV2.ManifestFile)));
                int files = Directory.GetFiles(SaveV2.WorldDir("W-test"), "*.json", SearchOption.AllDirectories).Count(p => Path.GetFileName(p) != SaveV2.ManifestFile);
                // the retry reads back what it wrote (after a crash at cleanup it is the next generation)
                good &= SaveV2.Fingerprint(SaveV2.Load("W-test")) == SaveV2.Fingerprint(w1) && files == man.sections.Count;
                if (good) ok++; else bad.Add($"{steps[k]} -> {(got == null ? "no world" : f == fa ? "old" : f == fb ? "new" : "MIXED")}, files {files}/{man.sections.Count}");
            }
            Check("SV2-03", "interrupted write: a crash at every file step (sections half-written, manifest, swap, cleanup) leaves the old save or the new one, never a mix; the next save cleans up",
                  ok == steps.Count && steps.Count > 0, $"{ok} of {steps.Count} steps: {string.Join(", ", steps)}" + (bad.Count > 0 ? "; bad: " + string.Join("; ", bad) : ""));
        }

        static void Mutate(SaveV2.World w)
        {
            w.story.deaths = 9; w.characters["C-local"].x += 10; w.RegionFor("R_07_13").ground.Clear();
            w.RegionFor("R_08_13").buildings.Add(new SaveV2.Building { slot = "SLT-000900", owner = "civic" });
        }

        static void Corrupt()
        {
            Case("corrupt");
            var w = Sample("W-test"); SaveV2.Write(w, true);
            var man = JsonUtility.FromJson<SaveV2.Manifest>(File.ReadAllText(Path.Combine(SaveV2.WorldDir("W-test"), SaveV2.ManifestFile)));
            var e = man.sections.First(x => x.section.StartsWith("characters/"));
            string p = Path.Combine(SaveV2.WorldDir("W-test"), e.file);
            File.WriteAllText(p, File.ReadAllText(p).Replace("Test", "Tost"));
            var b = SaveV2.Load("W-test");
            bool ok = b != null && b.badSections.SequenceEqual(new[] { e.section }) && File.Exists(Path.Combine(SaveV2.WorldDir("W-test"), e.section + ".bad.json"))
                      && b.story.deaths == w.story.deaths && b.regions.ContainsKey("R_07_13") && !b.characters.ContainsKey("C-local");
            Check("SV2-04", "a corrupt section is kept as .bad and the rest loads", ok, $"bad: {string.Join(" ", b?.badSections ?? new List<string>())}");
        }

        static void Newer()
        {
            Case("newer");
            var w = Sample("W-test"); SaveV2.Write(w, true);
            string mp = Path.Combine(SaveV2.WorldDir("W-test"), SaveV2.ManifestFile);
            File.WriteAllText(mp, File.ReadAllText(mp).Replace("\"version\": 1,", "\"version\": 2,"));
            string before = File.ReadAllText(mp);
            var b = SaveV2.Load("W-test");
            bool refused = false;
            try { SaveV2.Write(b, true); } catch (InvalidOperationException) { refused = true; }
            Check("SV2-05", "a save from a newer version opens read-only and is never written (no downgrade)", b != null && b.readOnly && refused && File.ReadAllText(mp) == before,
                  $"readOnly {b?.readOnly}, write refused {refused}");
        }

        static void Authority()
        {
            Case("authority");
            bool refused = false;
            try { SaveV2.Write(Sample("W-test"), authority: false); } catch (InvalidOperationException) { refused = true; }
            SaveV2Live.AtSafePoint(false, default, new WorldSave.State());
            Check("SV2-06", "IDENTITY-004 / MULTIPLAYER: only the authority (host) writes the world save", refused && !Directory.Exists(SaveV2.Root) && SaveV2Live.LastResult.StartsWith("not the authority"),
                  $"write refused {refused}; safe point: {SaveV2Live.LastResult}");
        }

        // ------------------------------------------------------------------ migration from v1 (copy, once)

        const string V1Json = "{\"version\":1,\"planet\":\"Earth\",\"district\":\"Kesar\",\"hasPosition\":true,\"position\":{\"x\":-4100.5,\"y\":133.25,\"z\":1201.0},\"yaw\":45.0," +
                              "\"deaths\":3,\"playSeconds\":21600.0,\"flags\":[\"met-patel\",\"saw-vav\"],\"districts\":[{\"key\":\"Kesar\",\"control\":0.5,\"kills\":12}]}";

        static SaveV2Migration.V1Source V1(string dir)
        {
            string p = Path.Combine(dir, "v1", "world.json");
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, V1Json);
            return new SaveV2Migration.V1Source { worldJsonPath = p, walletBalance = 1234, lifetimeEarned = 5000, playerName = "Ishaan-test" };
        }

        static string Sha(string path) { using var h = System.Security.Cryptography.SHA256.Create(); return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))); }

        static void Migration()
        {
            string d = Case("migration");
            var src = V1(d);
            string sha0 = Sha(src.worldJsonPath);
            var (id, migrated) = SaveV2Migration.Migrate(src);
            var w = SaveV2.Load(id);
            var v1 = WorldSave.Parse(File.ReadAllText(src.worldJsonPath));
            var c = w?.characters[SaveV2Migration.LocalCharacter];
            bool same = w != null && c != null && c.district == v1.district && Math.Abs(c.x - v1.position.x) < 1e-4 && Math.Abs(c.z - v1.position.z) < 1e-4 && c.yaw == v1.yaw
                        && w.story.deaths == v1.deaths && w.story.flags.SequenceEqual(v1.flags) && w.story.districts.Count == 1 && w.story.districts[0].kills == 12
                        && w.ledger.accounts.Single().balance == 1234 && Math.Abs(w.meta.gameDay - 6 * 60 / GameClock.RealMinutesPerGameDay) < 1e-9;   // TIME-001 from the rule data
            Check("SV2-07", "migration copies v1 (world.json + wallet) into a new world, verified by reading it back; TIME-001 clock (6 real hours = 360 / real_minutes_per_game_day game days)",
                  migrated && same && SaveV2Migration.ReadMarker()?.worldId == id, $"world {id}; game day {w?.meta.gameDay:F3}; ledger {w?.ledger.accounts.Single().balance}");
            Check("SV2-08", "v1 stays intact: world.json byte-identical after migration and still reads the same (v1 read again)",
                  Sha(src.worldJsonPath) == sha0 && WorldSave.Parse(File.ReadAllText(src.worldJsonPath)).deaths == 3, "sha256 unchanged");
            long seq = w.seq;
            var (id2, again) = SaveV2Migration.Migrate(src);
            Check("SV2-09", "migration runs once: a second run changes nothing", !again && id2 == id && SaveV2.Load(id).seq == seq, $"second run migrated {again}, seq {SaveV2.Load(id).seq} vs {seq}");
        }

        static void LiveSafePoint()
        {
            string d = Case("live");
            var src = V1(d);
            var v1 = WorldSave.Parse(File.ReadAllText(src.worldJsonPath));
            SaveV2Live.AtSafePoint(true, src, v1);
            string r1 = SaveV2Live.LastResult;
            v1.deaths = 4; v1.position = new Vector3(-4090, 133, 1210); src.walletBalance = 1300;
            SaveV2Live.AtSafePoint(true, src, v1);
            string r2 = SaveV2Live.LastResult;
            SaveV2Live.AtSafePoint(true, src, v1);   // nothing changed: no new ledger transaction
            var w = SaveV2.Load(SaveV2Migration.ReadMarker().worldId);
            var acc = w.ledger.accounts.Single();
            bool ok = r1.Contains("read back identical") && r2.Contains("read back identical") && w.story.deaths == 4 && Math.Abs(w.characters["C-local"].x + 4090) < 1e-3
                      && acc.balance == 1300 && w.ledger.transactions.Count == 2;
            Check("SV2-10", "live safe point: migrates once, mirrors v1 (story, position) and the wallet into the ledger, reads back identical; v1 stays the reader",
                  ok, $"{r2}; ledger {acc.balance} in {w.ledger.transactions.Count} transactions");
        }

        static void Rollback()
        {
            string d = Case("rollback");
            var src = V1(d);
            string sha0 = Sha(src.worldJsonPath);
            var v1 = WorldSave.Parse(File.ReadAllText(src.worldJsonPath));
            SaveV2Live.AtSafePoint(true, src, v1);
            string script = Path.Combine(WorldGenMap.ProjectRoot, "Tools", "save-v2-rollback.sh");
            var (rc1, out1) = Run(script, $"--dir \"{d}\"");
            bool off = !Directory.Exists(SaveV2.Root) && File.Exists(SaveV2Live.OffPath) && Directory.GetDirectories(d, SaveV2.Folder + ".rolledback-*").Length == 1;
            SaveV2Live.AtSafePoint(true, src, v1);
            string whileOff = SaveV2Live.LastResult;
            var (rc2, out2) = Run(script, $"--on --dir \"{d}\"");
            SaveV2Live.AtSafePoint(true, src, v1);
            string after = SaveV2Live.LastResult;
            bool ok = rc1 == 0 && off && whileOff.StartsWith("off") && rc2 == 0 && !File.Exists(SaveV2Live.OffPath)
                      && after.Contains("read back identical") && Sha(src.worldJsonPath) == sha0;
            Check("SV2-11", "one-command rollback (Tools/save-v2-rollback.sh): v2 moved aside (kept, not deleted) and switched off, v1 untouched; --on migrates afresh",
                  ok, $"rollback exit {rc1} ({out1.Trim().Split('\n').LastOrDefault()}); while off: {whileOff}; --on exit {rc2}; after: {after}");
        }

        static (int, string) Run(string script, string args)
        {
            var p = Process.Start(new ProcessStartInfo("bash", $"\"{script}\" {args}") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false });
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            return (p.ExitCode, o);
        }

        static void Occupied()
        {
            Case("occupied");
            var w = Sample("W-test");
            var occ = SaveV2.OccupiedSlots(w);
            var map = WorldGenMap.Load();
            var slot = map.slots.First();
            var m2 = WorldGenMap.Clone(map); m2.slots = m2.slots.Where(s => s.id != slot.id).ToList();
            var none = new WorldGenMap.Frozen();
            bool refused = WorldGenMap.Validate(m2, WorldGenMap.WithOccupied(none, new[] { slot.id })).Any(p => p.Contains(slot.id));
            bool freeOk = !WorldGenMap.Validate(m2, none).Any(p => p.Contains(slot.id));
            Check("SV2-12", "occupied slots: every slot with saved state is listed, and a re-plan that drops an occupied slot fails validation",
                  occ.SetEquals(new[] { "SLT-000250", "SLT-000251" }) && refused && freeOk, $"occupied {string.Join(" ", occ)}; dropping {slot.id}: refused {refused} (unoccupied: allowed {freeOk})");
        }

        // ------------------------------------------------------------------ the approved rules

        static void Npc006()
        {
            bool cases = NpcPersistence.ShouldPersist(true, false, false, false) && NpcPersistence.ShouldPersist(false, true, false, false)
                         && NpcPersistence.ShouldPersist(false, false, true, false) && NpcPersistence.ShouldPersist(false, false, false, true)
                         && !NpcPersistence.ShouldPersist(false, false, false, false);
            bool meaningful = !NpcPersistence.IsMeaningful(NpcPersistence.Interaction.Trade) && NpcPersistence.IsMeaningful(NpcPersistence.Interaction.Crime)
                              && NpcPersistence.IsMeaningful(NpcPersistence.Interaction.Injury) && NpcPersistence.IsMeaningful(NpcPersistence.Interaction.Relationship);
            var shopper = new SaveV2.Npc { id = "N-trade" }; NpcPersistence.NoteInteraction(shopper, NpcPersistence.Interaction.Trade);
            var victim = new SaveV2.Npc { id = "N-crime" }; NpcPersistence.NoteInteraction(victim, NpcPersistence.Interaction.Crime);
            // never ambient again: a round trip keeps it persistent with its reason, and no later fact clears it
            Case("npc006");
            var w = new SaveV2.World { worldId = "W-npc" }; w.NpcsFor("R_07_13").npcs.Add(victim); SaveV2.Write(w, true);
            var back = SaveV2.Load("W-npc").npcs["R_07_13"].npcs.Single();
            NpcPersistence.NoteInteraction(back, NpcPersistence.Interaction.Trade);
            Check("SV2-NPC-006", "NPC-006: persistent for property, job, mission or a meaningful interaction (crime, injury, relationship); trade is not; never ambient again",
                  cases && meaningful && !shopper.persistent && victim.persistent && back.persistent && back.reasons.SequenceEqual(new[] { "crime" }) && !NpcPersistence.Saved(shopper),
                  $"trade -> persistent {shopper.persistent}; crime -> {victim.persistent}, after reload {back.persistent} ({string.Join(",", back.reasons)})");
        }

        /// <summary>M0 save guard: every section a full world writes has a reader (else it is dropped on load), and a name with none is refused.</summary>
        static void Readers()
        {
            // regions and NPC regions are written only when they hold something, so each gets one thing
            var w = new SaveV2.World { worldId = "W-readers" }; w.RegionFor("R_07_13").doors.Add(new SaveV2.Door { slot = "SLT-000001", part = "door.1", open = true });
            w.characters["C-x"] = new SaveV2.Character { id = "C-x" }; w.jobs.current = "job.x";
            w.NpcsFor("R_07_13").npcs.Add(new SaveV2.Npc());
            var names = SaveV2.Sections(w).Select(x => x.name).ToList();
            var none = names.Where(n => !SaveV2.Reads(n)).ToList();
            Check("SV2-READERS", "every section written has a reader; an unknown name has none", names.Count >= 8 && names.Any(n => n.StartsWith("buildings/")) && names.Any(n => n.StartsWith("npcs/")) && none.Count == 0 && !SaveV2.Reads("weather") && !SaveV2.Reads(""), $"{names.Count} sections ({string.Join(" ", names)}); without a reader: {string.Join(" ", none)}");
        }

        /// <summary>M0 clock fields in meta (TIME-001, TIME-004): round trip, and a save without them (older builds) reads as "clock never set".</summary>
        static void ClockFields()
        {
            var m = new SaveV2.Meta { gameDay = 3.3375, clockSet = true, dayMinutes = 45, lastSeenUtc = "2026-12-23T10:00:00.0000000Z" };
            var back = JsonUtility.FromJson<SaveV2.Meta>(JsonUtility.ToJson(m));
            var old = JsonUtility.FromJson<SaveV2.Meta>("{\"worldId\":\"W-kesar\",\"gameDay\":0.0,\"saves\":12}");
            Check("SV2-CLOCK", "the clock's meta fields round-trip, and an older save reads as never set (no version raised)", back.gameDay == m.gameDay && back.clockSet && back.dayMinutes == 45 && back.lastSeenUtc == m.lastSeenUtc && !old.clockSet && old.dayMinutes == 0 && old.saves == 12 && SaveV2.SectionVersion == 1,
                $"back {back.gameDay}/{back.clockSet}/{back.dayMinutes}; old {old.clockSet}/{old.dayMinutes}; section version {SaveV2.SectionVersion}");
        }

        static void Item004()
        {
            double days = DroppedItems.DroppedItemDays;   // from the rule's data
            var w = new SaveV2.World { worldId = "W-items" };
            var r = w.RegionFor("R_07_13");
            r.ground.Add(new SaveV2.Item { instanceId = "IT-junk", itemId = "bottle", droppedGameDay = 0 });
            r.ground.Add(new SaveV2.Item { instanceId = "IT-food", itemId = "samosa", food = true, condition = 0.9f, droppedGameDay = 0 });
            r.ground.Add(new SaveV2.Item { instanceId = "IT-gun", itemId = "pistol", category = "weapon", droppedGameDay = 0 });
            r.ground.Add(new SaveV2.Item { instanceId = "IT-ring", itemId = "ring", valuable = true, droppedGameDay = 0 });
            r.containers.Add(new SaveV2.Container { slot = "SLT-000250", part = "fridge.1", items = { new SaveV2.Item { instanceId = "IT-milk", itemId = "milk", food = true, droppedGameDay = 0 } } });
            w.meta.gameDay = days - 0.01; DroppedItems.Prune(w);
            bool beforeOk = r.ground.Count == 4 && r.ground.Any(i => i.instanceId == "IT-food" && i.droppedGameDay == 0 && i.condition == 0.9f);
            w.meta.gameDay = days; DroppedItems.Prune(w);
            bool atOk = r.ground.Select(i => i.instanceId).OrderBy(x => x).SequenceEqual(new[] { "IT-gun", "IT-ring" });
            w.meta.gameDay = 10000; DroppedItems.Prune(w);
            bool foreverOk = r.ground.Count == 2 && r.containers[0].items.Count == 1;
            // the number comes from the rule's data: with dropped_item_days = 5 the same junk is still there on day 3
            var doc = JsonUtility.FromJson<RuleParams.Doc>(File.ReadAllText(RuleParams.ProjectPath));
            doc.rules.First(x => x.id == "ITEM-004").parameters.First(p => p.name == "dropped_item_days").value = "5";
            RuleParams.Use(doc);
            bool dataDriven = !DroppedItems.Expired(new SaveV2.Item { itemId = "bottle", droppedGameDay = 0 }, 3) && DroppedItems.Expired(new SaveV2.Item { itemId = "bottle", droppedGameDay = 0 }, 5);
            RuleParams.Use((string)null);
            double sixHours = GameClock.GameDaysFromSeconds(6 * 3600);
            Check("SV2-ITEM-004", "ITEM-004: valuables (flag, weapon, money, phone) stay forever; other dropped items go after dropped_item_days game days (rule data); food keeps its drop day; storage untouched",
                  days == 3 && beforeOk && atOk && foreverOk && dataDriven && Math.Abs(sixHours - 6 * 60 / GameClock.RealMinutesPerGameDay) < 1e-9,
                  $"dropped_item_days {days}; before {beforeOk}, at {atOk}, day 10000 {foreverOk}; parameter 5 changes it {dataDriven}; TIME-001: 6 real hours = {sixHours:F2} game days");
        }

        static void Identity004()
        {
            var c = Sample("W-x").characters["C-local"];
            var g = PortableCharacter.GuestCopy(c);
            bool ok = g.inventory.Count == 0 && g.moneyAccount == "" && !g.hasPosition && g.appearance == c.appearance && g.skills.Count == c.skills.Count && g.skills[0].key == "driving"
                      && g.relationships.Count == 1 && g.relationships[0].otherId == "N-1" && c.inventory.Count == 1;
            Check("SV2-IDENTITY-004", "IDENTITY-004: a character joins another host's world with appearance, skills and relationships, never items or money",
                  ok, $"guest copy: {g.inventory.Count} items, money account '{g.moneyAccount}', {g.skills.Count} skills, {g.relationships.Count} relationships");
        }

        static void LiveNumbers()
        {
            // numbers as live play makes them: float positions widened to double, a fractional game day, odd floats
            Case("numbers");
            var w = Sample("W-num");
            var c = w.characters["C-local"];
            c.x = (double)-4100.1237f; c.y = (double)132.71234f; c.z = (double)1201.3317f; c.yaw = 271.33331f;
            w.meta.gameDay = GameClock.GameDaysFromSeconds(63.48219f);   // TIME-001
            w.story.playSeconds = 63.48219f; w.story.districts[0].control = 0.1f / 3f;
            w.RegionFor("R_07_13").ground[0].droppedGameDay = 1.0 / 3.0;
            SaveV2.Write(w, true);
            var b = SaveV2.Load("W-num");
            bool same = b != null && b.badSections.Count == 0 && SaveV2.Fingerprint(b) == SaveV2.Fingerprint(w);
            double dx = Math.Abs(b.characters["C-local"].x - (double)-4100.1237f);
            Check("SV2-14", "numbers from live play (float positions as double, fractional game days) are saved, kept in memory and read back identically (VerifyWorldFlow found this)",
                  same && dx < 1e-6, $"position error {dx:E1} m, game day {b?.meta.gameDay:R}");
        }

        static void LedgerReplay()
        {
            var l = new SaveV2.Ledger();
            var t = new SaveV2.Transaction { id = "TX-buy-7", from = "ACC-a", to = "ACC-b", amount = 40 };
            bool first = l.Apply(t), second = l.Apply(t);
            Check("SV2-13", "ledger: a replayed transaction id (a resent co-op intent) applies once", first && !second && l.AccountFor("ACC-b", "").balance == 40 && l.transactions.Count == 1,
                  $"first {first}, replay {second}, balance {l.AccountFor("ACC-b", "").balance}");
        }
    }
}
#endif
