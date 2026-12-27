using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// The save checks inside the built game (Tools/Cloud/remote/kesar-save.sh): started with <c>-kesarSaveTest &lt;folder&gt; "step;step"</c>, each start
/// of the game is a process of its own, so a quit is a real quit and a kill a real kill. What the player had is written to ref.json by one process
/// and compared by the next. Does nothing in a normal game.
/// </summary>
public sealed partial class KesarSaveStage : MonoBehaviour
{
    [Serializable] public class DoorRef { public string id, part; public bool open; }
    /// <summary>Where the player was and how every door near them and every used one stood.</summary>
    [Serializable] public class Ref { public string name = ""; public double x, y, z; public float yaw; public long credits; public string job = "", parcel = ""; public int done, chai; public List<DoorRef> near = new List<DoorRef>(), used = new List<DoorRef>(); }
    [Serializable] public class Pair { public Ref before = new Ref(), after = new Ref(); public bool killed, expectNew, none; public string at = ""; }
    [Serializable] public class Spot { public string name = ""; public Vector3 at; public float yaw; [Tooltip("Open the doors this near first.")] public float open; }
    [Serializable] public class Spots { public Spot[] spots = new Spot[0]; }

    public static bool Asked => KesarTestHooks.Asked;
    // the stage attaches itself to the save owner when it is ready; no production class names it (2026-12-26)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Attach() { if (Asked) KesarTestHooks.SaveReady += owner => { if (owner && !owner.GetComponent<KesarSaveStage>()) owner.AddComponent<KesarSaveStage>(); }; }

    string _dir; PlayerMotor _m; KesarSave _s; KesarBuildings _kb; bool _broke;
    void Say(string l) { File.AppendAllText(Path.Combine(_dir, "results.txt"), l + "\n"); Debug.Log("[KesarSave] " + l); }
    void Check(string id, string what, bool ok, string detail) => Say($"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})");
    static string F(double v, string f = "0.000") => v.ToString(f, CultureInfo.InvariantCulture);

    void Start()
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kesarSaveTest"); _dir = a[i + 1]; Directory.CreateDirectory(_dir);
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Assert) { _broke = true; Say("FAIL KS-ERROR an error while running (" + m.Split('\n')[0] + ")");
            // an error in the test's own steps stops them: end now instead of waiting for the outside time limit
            if ((st ?? "").Contains("KesarSaveStage") || (st ?? "").Contains("KesarCredits")) { Say("END after an error in a test step"); Application.Quit(); } } };
        StartCoroutine(Run(a[i + 2].Split(';')));
    }

    IEnumerator Run(string[] steps)
    {
        _s = KesarSave.Instance; _kb = KesarBuildings.Instance; _m = FindAnyObjectByType<PlayerMotor>(); /* the motor keeps running (no keys reach it here) so the player settles on the ground as in play */ Application.targetFrameRate = 60;
        while (KesarSave.Placing || Time.timeSinceLevelLoad < 0.5f || WorldStreamer.Instance.Holding) yield return null; for (int f = 0; f < 5; f++) yield return null;
        // the saved cars are put back after the car's skin loads: a step starts once they are, or it races them (KS-CRASH rear, 2026-12-27)
        float tv = Time.realtimeSinceStartup; while (_s != null && !_s.VehiclesSettled && Time.realtimeSinceStartup - tv < 40f) yield return null;
        foreach (var step in steps)
        {
            var w = step.Trim().Split(' '); if (w[0] == "") continue; IEnumerator e = w[0] switch
            {
                "check" => CheckRef(w[1]), "go" => Go(w[1]), "doors" => UseDoors(int.Parse(w[1])), "shift" => Shift(), "far" => Far(), "bad" => Bad(), "stutter" => Stutter(int.Parse(w[1])), "killat" => KillAt(string.Join(" ", w.Skip(1))), "whole" => WholeCheck(), "home" => Home(), "wait" => Wait(float.Parse(w[1], CultureInfo.InvariantCulture)), "pause" => PauseThenDie(), "door-die" => DoorThenDie(), "minute-die" => MinuteThenDie(), "at-home" => AtHome(), "job-at" => JobAt(w[1]), "job-use" => JobUse(), "job-is" => JobIs(w[1] == "-" ? "" : w[1], int.Parse(w[2]), long.Parse(w[3])), "job-not" => JobNot(), "job-wall" => JobWall(), "job-door" => JobDoor(), "job-hammer" => JobHammer(int.Parse(w[1])), "job-pay-again" => JobPayAgain(), "chai-poor" => ChaiPoor(), "job-confirm" => Confirmed(long.Parse(w[1])), "no-confirm" => NoConfirm(), "job-hint" => JobHint(w[1], string.Join(" ", w.Skip(2))), "credits" => Credits(long.Parse(w[1])), "job-end" => Ending(long.Parse(w[1])), "after-end" => AfterEnd(), "fp15-save" => Fp15Save(), "job-fresh" => Fresh(), "job-ready" => Ready(), "pay-kill" => PayKill(string.Join(" ", w.Skip(1))), "money" => Money(), "once" => Once(), "audio" => AudioAt(w[1], w[2]), "audio-door" => AudioDoor(), "keys" => Keys(), "clock-rate" => ClockRate(float.Parse(w[1], CultureInfo.InvariantCulture)), "clock-keep" => ClockKeep(), "clock-resumed" => ClockResumed(), "clock-is" => ClockIs(w[1]), "drive" => Drive(w[1], int.Parse(w[2]), w.Length > 3 ? w[3] : ""), "drive-out" => DriveOut(), "car" => CarCase(w[1]), "crash" => Crash(w[1]), "parked" => Parked(), "carbase" => CarBase(int.Parse(w[1])), "carground" => CarGround(), "entity" => Entities(), "damage" => DamageChecks(), "body" => BodyCheck(w[1]), "bodyview" => BodyView(w[1]), "arms" => Arms(w[1]), "bodyplaces" => BodyPlaces(w[1]), "shadowcost" => ShadowCost(), "veh-is" => VehIs(w[1]), "veh-park" => VehPark(), "veh-mark" => VehMark(w[1]), "veh-check" => VehCheck(w[1]), "veh-drive" => VehDrive(w[1]), "veh-drove" => VehDrove(w[1]), "veh-migrated" => VehMigrated(), "veh-note" => VehNote(w[1]), "impact" => Impacts(w[1], w.Length > 2 ? int.Parse(w[2]) : 0), "rhd" => RightHandDrive(), "bench" => Bench(w[1], w[2], float.Parse(w[3], CultureInfo.InvariantCulture)), "sky-pause" => SkyPause(), _ => null
            };
            if (w[0] == "mark") Mark(string.Join(" ", w.Skip(1))); else if (w[0] == "found") Check("KS-FOUND", step, _s.Found.ToString() == w[1], $"found {_s.Found}; the player is told: \"{_s.Message}\"; {_kb.UsedDoors().Count} doors");
            else if (e != null) while (e.MoveNext()) yield return e.Current; else Check("KS-STEP", "a known step", false, step);
        }
        Say("END " + string.Join(";", steps)); if (_broke) Say("FAIL KS-ERROR errors were logged"); Application.Quit();
    }

    static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) yield return null; }

    // ---------------------------------------------------------------- what is compared

    Ref Now(string name)
    {
        var o = WorldStreamer.Instance.Origin; var p = _m.transform.position; var r = new Ref { name = name, x = (double)p.x + o.x, y = (double)p.y + o.y, z = (double)p.z + o.z, yaw = _m.transform.eulerAngles.y, credits = KesarCredits.Balance, job = _s.Jobs.current + "/" + _s.Jobs.stage, parcel = _s.Jobs.parcel, done = _s.Jobs.done.Count, chai = KesarJobs.Instance ? KesarJobs.Instance.Bought : 0 };
        foreach (var t in _kb.Tiles) foreach (var b in t.buildings) if (b && b.design && b.design.full && b.PlotDistance(p) < 1f) { var f = _kb.FullOf(b.id); if (f) foreach (var d in f.GetComponentsInChildren<InspectionDoor>(true)) r.near.Add(new DoorRef { id = b.id, part = d.name, open = d.IsOpen }); }
        foreach (var d in _kb.UsedDoors()) r.used.Add(new DoorRef { id = d.slot, part = d.part, open = d.open }); return r;
    }

    string RefFile => Path.Combine(_dir, "ref.json");
    void Mark(string name) { var r = Now(name); File.WriteAllText(RefFile, JsonUtility.ToJson(r, true)); if (name == "first") File.WriteAllText(Path.Combine(_dir, "first.json"), JsonUtility.ToJson(r, true)); }

    static string DoorsDiffer(List<DoorRef> was, List<DoorRef> now, bool all)
    {
        var n = new Dictionary<string, bool>(); foreach (var d in now) n[d.id + "/" + d.part] = d.open; int missing = 0; var wrong = new List<string>(); foreach (var d in was) { if (!n.TryGetValue(d.id + "/" + d.part, out bool open)) missing++; else if (open != d.open) wrong.Add(d.id + "/" + d.part); }
        return wrong.Count > 0 ? $"{wrong.Count} doors differ: {string.Join(", ", wrong.Take(4))}" : all && missing > 0 ? $"{missing} doors missing" : "";
    }

    IEnumerator CheckRef(string id)
    {
        yield return Wait(1f); var r = JsonUtility.FromJson<Ref>(File.ReadAllText(RefFile)); Compare(id, r, "as the last process left it");
        string first = Path.Combine(_dir, "first.json"); if (id.StartsWith("KS-20") && File.Exists(first)) Compare(id + "-DRIFT", JsonUtility.FromJson<Ref>(File.ReadAllText(first)), "against the first of the row");
    }

    void Compare(string id, Ref r, string what)
    {
        var n = Now(""); double d = Math.Sqrt((n.x - r.x) * (n.x - r.x) + (n.y - r.y) * (n.y - r.y) + (n.z - r.z) * (n.z - r.z)); float turn = Mathf.Abs(Mathf.DeltaAngle(n.yaw, r.yaw)); string near = DoorsDiffer(r.near, n.near, false), used = DoorsDiffer(r.used, n.used, true);
        int same = r.near.Count(x => n.near.Exists(y => y.id == x.id && y.part == x.part));
        bool money = n.credits == r.credits && n.job == r.job && n.parcel == r.parcel && n.done == r.done && n.chai == r.chai;
        Check(id, $"{r.name}: place, facing, doors, credits and job {what}", money && d <= 0.05 && turn <= 1f && near == "" && used == "" && !_s.Moved && (r.near.Count == 0 || same > 0), $"{F(d * 100, "0.00")} cm, {F(turn)} degrees, {r.used.Count} used doors {(used == "" ? "right" : used)}, {same} of {r.near.Count} doors nearby compared {(near == "" ? "right" : near)}{(_s.Moved ? "; PUT ELSEWHERE" : "")}; {n.credits} credits (was {r.credits}), job {n.job} (was {r.job})");
    }

    // ---------------------------------------------------------------- places

    Spot Find(string name)
    {
        var g = KesarPeople.Instance.Graph; var s = WorldStreamer.Instance;
        if (name == "edge")
        {
            float best = 1e9f; var at = Vector3.zero; for (int i = 0; i < g.links.Length; i++) for (float t = 0.5f; t < g.links[i].length; t += 0.25f) { g.Band(i, t, out float lo, out float hi); if (hi < lo) continue; var p = g.Point(i, t, (lo + hi) / 2f); foreach (var tile in s.tiles) foreach (float e in new[] { Mathf.Abs(p.x - tile.min.x), Mathf.Abs(p.z - tile.min.y) }) if (tile.DistanceTo(p) < 1f && e < best && p.x > s.tiles.Min(q => q.min.x) + 20 && p.z > s.tiles.Min(q => q.min.y) + 20) { best = e; at = p; } }
            return new Spot { name = $"edge ({best * 100:0} cm from it)", at = at, yaw = 77.7f };
        }
        return JsonUtility.FromJson<Spots>(File.ReadAllText(Path.Combine(_dir, "spots.json"))).spots.First(x => x.name == name);
    }

    IEnumerator Go(string name)
    {
        var spot = Find(name); var e = _s.Place(spot.at, spot.yaw, false); while (e.MoveNext()) yield return e.Current;
        if (spot.open > 0f)
        {
            // the door in the way is opened as a player does, then they stand in the doorway
            foreach (var d in _kb.GetComponentsInScene().Where(d => !d.locked && d.kind != InspectionDoor.Kind.Seat && !d.name.Contains("_cab_") && !d.IsOpen && (d.transform.position - WorldStreamer.ToLocal(spot.at)).magnitude < spot.open)) _m.GetComponent<KesarPlayer>().Use(d);
            yield return Wait(4.5f); e = _s.Place(spot.at, spot.yaw, false); while (e.MoveNext()) yield return e.Current;
        }
        yield return Wait(1f); var at = WorldStreamer.ToTrue(_m.transform.position); float off = Vector3.Distance(at, spot.at); Check("KS-SPOT", $"standing at {spot.name}", off < 0.6f && _m.IsGrounded, $"{at.ToString("F2")}, {off:0.00} m from the plan's point");
    }

    IEnumerator UseDoors(int n)
    {
        var p = _m.GetComponent<KesarPlayer>(); int used = 0; foreach (var d in _kb.GetComponentsInScene().Where(d => !d.locked).OrderBy(d => (d.transform.position - _m.transform.position).sqrMagnitude).Where(d => (d.transform.position - _m.transform.position).magnitude > 1.6f).Take(n)) { p.Use(d); used++; }
        yield return Wait(4.5f); Check("KS-DOORS", "doors used", used > 0, $"{used} doors, cupboards and seats; {_kb.UsedDoors().Count} remembered");
    }

    IEnumerator Shift() { var s = WorldStreamer.Instance; int was = s.Shifts; var r = Now(""); s.ShiftOrigin(_m.transform.position); yield return Wait(0.5f); var n = Now(""); Check("KS-SHIFT", "the world was re-centred", s.Shifts == was + 1 && Math.Abs(n.x - r.x) + Math.Abs(n.z - r.z) < 0.01, $"origin now {s.Origin.ToString("F0")}"); }

    /// <summary>Far enough that this building's tile is unloaded, then back to the same place.</summary>
    IEnumerator Far()
    {
        var was = Now("far and back"); var at = new Vector3((float)was.x, (float)was.y, (float)was.z); var s = WorldStreamer.Instance; string tile = s.tiles.First(t => t.Contains(at)).scene; var atm = AtmosphericVisibility.Active; bool tier = atm.radiusFromTier; float r = atm.radiusM; atm.radiusFromTier = false; atm.radiusM = 30f; atm.Apply();
        var there = _s.GetComponent<KesarWorld>().places.OrderByDescending(p => (p.at - at).sqrMagnitude).First(); var e = _s.Place(there.at, there.yaw, false); while (e.MoveNext()) yield return e.Current;
        float t0 = Time.realtimeSinceStartup; while (s.IsLoaded(tile) && Time.realtimeSinceStartup - t0 < 60f) yield return null; bool gone = !s.IsLoaded(tile); yield return Wait(0.5f);
        atm.radiusFromTier = tier; atm.radiusM = r; atm.Apply(); e = _s.Place(at, was.yaw, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        var n = Now(""); string near = DoorsDiffer(was.near, n.near, true); Check("KS-FAR", "doors after walking far away and back", gone && near == "" && was.near.Count > 0, $"{(gone ? "its tile was unloaded" : "ITS TILE STAYED")}, {was.near.Count} doors {(near == "" ? "right" : near)}");
    }

    // ---------------------------------------------------------------- killed while saving

    /// <summary>One whole state of its own: a place at least 45 cm from the last, a facing, and a pattern of the same ten doors.</summary>
    IEnumerator State(int k)
    {
        var spot = Find("street"); var e = _s.Place(spot.at + Quaternion.Euler(0, spot.yaw, 0) * Vector3.forward * (0.45f * (k % 5)), (k * 37) % 360, false); while (e.MoveNext()) yield return e.Current; yield return Wait(0.4f);
        var p = _m.GetComponent<KesarPlayer>(); var doors = _kb.GetComponentsInScene().Where(d => !d.locked && (d.transform.position - _m.transform.position).magnitude > 2.5f).OrderBy(d => d.GetComponentInParent<KesarBuilding>().id + d.name, StringComparer.Ordinal).Take(10).ToList();
        for (int i = 0; i < doors.Count; i++) { bool open = ((k * 5 + 3) >> i % 6 & 1) > 0; p.Use(doors[i]); if (doors[i].IsOpen != open) p.Use(doors[i]); }
        // the money and the job: a payment of its own and a stage of its own each time
        KesarCredits.Earn("kill-" + k, k + 1, "test"); _s.Jobs.current = "job.test-" + k; _s.Jobs.stage = (k % 2 == 0) ? "carrying" : "to-pickup"; _s.MoneyChanged++;
        yield return null; yield return null;
    }

    /// <summary>One state saved whole, then another whose save is killed at one step. "first": there is no save before it.</summary>
    IEnumerator KillAt(string label)
    {
        string kf = Path.Combine(_dir, "k.txt"); int k = File.Exists(kf) ? int.Parse(File.ReadAllText(kf)) : 0; File.WriteAllText(kf, (k + 2).ToString()); bool first = label.StartsWith("first "); if (first) label = label.Substring(6);
        // the timed and door saves wait, and nothing is being written, so "before" is what is on disk and the killed save is the only one
        _s.HoldAuto = true; while (_s.Writing) yield return null;
        if (!first) { yield return State(k); _s.SaveNow(); } yield return State(k + 1); while (_s.Writing) yield return null; var pair = new Pair { after = Now("after"), at = (first ? "the very first save, " : "") + label, killed = true, none = first, expectNew = label == "manifest-sync" || label.StartsWith("cleanup") || label == "done" };
        if (!first) pair.before = Loaded(); File.WriteAllText(Path.Combine(_dir, "pair.json"), JsonUtility.ToJson(pair, true)); bool hit = false;
        SaveV2.BeforeStep = l => { if (hit || !(l == label || label.EndsWith("*") && l.StartsWith(label.TrimEnd('*')))) return; hit = true; Die(); };
        _s.Save(); yield return Wait(20f); SaveV2.BeforeStep = null; Check("KS-KILL", "the process was killed at " + label, false, "it lived: that step never came");
    }

    /// <summary>What the file held when this process started.</summary>
    Ref Loaded() { var c = SaveV2.Open(KesarSave.Root, KesarSave.WorldId); var r = new Ref(); if (c.world == null) return r; var me = c.world.characters.Values.First(); r.x = me.x; r.y = me.y; r.z = me.z; r.yaw = me.yaw; r.credits = c.world.jobs.money.AccountFor(KesarCredits.Account, "").balance; r.job = c.world.jobs.current + "/" + c.world.jobs.stage; r.parcel = c.world.jobs.parcel; r.done = c.world.jobs.done.Count; r.chai = c.world.jobs.counts.Where(x => x.key.StartsWith("item.")).Sum(x => Mathf.RoundToInt(x.value)); foreach (var g in c.world.regions.Values) foreach (var d in g.doors) r.used.Add(new DoorRef { id = d.slot, part = d.part, open = d.open }); return r; }

    /// <summary>After a kill: the save is the one before or the new one, whole, and the one that the killed step should have left.</summary>
    IEnumerator WholeCheck()
    {
        var pair = JsonUtility.FromJson<Pair>(File.ReadAllText(Path.Combine(_dir, "pair.json"))); var l = Loaded();
        bool Is(Ref r) => Math.Abs(l.x - r.x) + Math.Abs(l.z - r.z) < 0.02 && Math.Abs(l.y - r.y) < 0.05 && Mathf.Abs(Mathf.DeltaAngle(l.yaw, r.yaw)) < 0.1f && l.credits == r.credits && l.job == r.job && l.parcel == r.parcel && l.done == r.done && l.used.Count == r.used.Count && DoorsDiffer(r.used, l.used, true) == "";
        if (pair.none) { Check("KS-KILLED", "killed at " + pair.at, _s.Found == SaveV2.Found.None && _s.Message == "", $"opened as {_s.Found}: no save yet, a clean start"); yield break; }
        bool old = Is(pair.before), now = Is(pair.after); bool right = old != now && now == pair.expectNew && _s.Found == SaveV2.Found.Whole && _s.Message == "" && !_s.Moved;
        Check("KS-KILLED", "killed at " + pair.at, right, $"{(old && now ? "OLD AND NEW THE SAME" : old ? "the old save, whole" : now ? "the new save, whole" : $"NEITHER: {F(l.x)} {F(l.z)} {F(l.yaw)} against {F(pair.before.x)} {F(pair.before.z)} {F(pair.before.yaw)} and {F(pair.after.x)} {F(pair.after.z)} {F(pair.after.yaw)}; doors {DoorsDiffer(pair.before.used, l.used, true)} / {DoorsDiffer(pair.after.used, l.used, true)}")}; opened as {_s.Found}"); yield break;
    }

    // ---------------------------------------------------------------- saves nobody asks for

    IEnumerator PauseThenDie() { yield return UseQuiet(); Mark("pause"); _m.GetComponent<KesarPlayer>().Pause(true); yield return Wait(1.5f); Say("END pause"); Die(); }
    IEnumerator DoorThenDie() { while (_s.Writing) yield return null; yield return UseQuiet(); yield return Wait(WorldSettings.KesarSave.after_door_s + 2f); Mark("door"); Say("END door"); Die(); }
    IEnumerator MinuteThenDie()
    {
        // from a continue nothing but the minute is due; then the player only turns
        float t = Time.realtimeSinceStartup; int n = _s.Saves; _m.Teleport(_m.transform.position, _m.transform.eulerAngles.y + 33f); while (_s.Saves == n && Time.realtimeSinceStartup - t < 90f) yield return null; float took = Time.realtimeSinceStartup - t;
        Check("KS-MINUTE", "saves by itself every minute", took > 50f && took < 62f, $"{took:0.0} s after the start"); Mark("minute"); Say("END minute"); Die();
    }
    IEnumerator UseQuiet() { var p = _m.GetComponent<KesarPlayer>(); foreach (var d in _kb.GetComponentsInScene().Where(d => !d.locked && (d.transform.position - _m.transform.position).magnitude > 1.6f).OrderBy(d => (d.transform.position - _m.transform.position).sqrMagnitude).Take(3)) p.Use(d); yield return null; }

    IEnumerator Home()
    {
        int used = _kb.UsedDoors().Count; bool ok = _s.StartFromHome(); while (KesarSave.Placing) yield return null; yield return Wait(4f); var h = _s.GetComponent<KesarWorld>().places[0].at; var n = Now(""); var kept = Directory.Exists(KesarSave.Backups) ? Directory.GetDirectories(KesarSave.Backups) : new string[0];
        var b = kept.Length > 0 ? SaveV2.Open(KesarSave.Backups, Path.GetFileName(kept.OrderBy(x => x).Last())) : null; int inBackup = b?.world?.regions.Values.Sum(r => r.doors.Count) ?? -1;
        Check("KS-HOME", "Start from home: at home, doors as built, the old save kept whole", ok && Vector3.Distance(new Vector3((float)n.x, (float)n.y, (float)n.z), h) < 0.3f && n.used.Count == 0 && b?.found == SaveV2.Found.Whole && inBackup == used && used > 0 && _s.Saves > 0 && KesarCredits.Balance == (long)RuleParams.Number("ECON-004", "start_credits") && _s.Jobs.current == (KesarJobs.Instance ? KesarJobs.Instance.D.jobs[0].id : "") && _s.Jobs.done.Count == 0, $"{KesarCredits.Balance} credits and job '{_s.Jobs.current}' now; {used} used doors before, {n.used.Count} now, {inBackup} in the backup ({b?.found})"); Mark("home");
    }

    /// <summary>Credits paid in, one spent, and a job half done, saved with everything else.</summary>
    IEnumerator Money()
    {
        long was = KesarCredits.Balance; bool a = KesarCredits.Earn("pay:job.test", 40, "delivery"), b = KesarCredits.Earn("pay:job.test", 40, "delivery"), c = KesarCredits.TrySpend("buy:chai-1", 10, "chai"), d = KesarCredits.TrySpend("buy:big", 99999, "too much");
        _s.Jobs.current = "job.test"; _s.Jobs.stage = "carrying"; _s.MoneyChanged++; yield return Wait(1.5f);
        Check("KS-MONEY", "credits: paid once per id, refused when short, never below zero, never the main game's coins", a && !b && c && !d && KesarCredits.Balance == was + 30 && KesarCredits.Balance >= 0, $"{was} -> {KesarCredits.Balance}; again {(b ? "PAID TWICE" : "refused")}; too much {(d ? "ALLOWED" : "refused")}");
    }

    /// <summary>After quitting: the same payment is still refused, and the balance did not change.</summary>
    IEnumerator Once() { long was = KesarCredits.Balance; bool again = KesarCredits.Earn("pay:job.test", 40, "delivery"); yield return null; Check("KS-ONCE", "a payment made before quitting is not made again after continuing", !again && KesarCredits.Balance == was && KesarCredits.Has("pay:job.test"), $"{KesarCredits.Balance} credits"); }

    // ---------------------------------------------------------------- delivery jobs (LIFE-008, ECON-004), through the player's resolver

    KesarJobs.Point JobPoint(string what)
    {
        var j = KesarJobs.Instance; var c = j.Current;
        return what switch { "pickup" => c?.pickup.point, "dropoff" => c?.dropoff.point, "home" => j.D.ending.point, "chai" => j.D.shop_item.point, _ => j.Target() };
    }

    static Vector3 V(KesarJobs.Point p) => new Vector3((float)p.at[0], p.floor_y, (float)p.at[2]);
    KesarInteract R => KesarInteract.Instance;
    static KesarInteract.Kind KindFor(string what) => what switch { "pickup" => KesarInteract.Kind.Collect, "dropoff" => KesarInteract.Kind.Deliver, "home" => KesarInteract.Kind.Finish, "chai" => KesarInteract.Kind.Buy, _ => KesarInteract.Kind.Hint };
    string Cands() => string.Join("; ", R.All.Select(c => c.ToString()));

    IEnumerator Stand(KesarJobs.Point p, Vector3 at, float yaw) { var e = _s.Place(at, yaw, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f); R.Resolve(); }

    /// <summary>Stand at a job point facing in, as a player does: the resolver offers that action, and the prompt names it.</summary>
    IEnumerator JobAt(string what)
    {
        var j = KesarJobs.Instance; if (!j) { Check("KS-JOB-AT", "a job design is loaded", false, "no KesarJobs"); yield break; }
        var p = JobPoint(what); yield return Stand(p, V(p), p.facing_deg); yield return null; yield return null;
        var b = R.Best; float off = Vector3.Distance(WorldStreamer.ToTrue(_m.transform.position), V(p)); string shown = FindAnyObjectByType<KesarPlayer>().PromptText;
        Check("KS-JOB-AT", $"at the {what} point of {j.Current?.id ?? "the ending"} the resolver offers it and the prompt names it", b != null && b.Value.kind == KindFor(what) && shown.Contains(b.Value.prompt), $"'{shown}', {off:0.00} m from the point, {p.where}; {Cands()}");
    }

    IEnumerator JobUse() { R.Resolve(); R.Press(); yield return Wait(1.5f); }

    /// <summary>Many presses in a row, one a frame: exactly one job action, then nothing (P-02, Q-04).</summary>
    IEnumerator JobHammer(int n)
    {
        // n presses spread over 0.4 s, as a player hammering the key (one a frame at most)
        int before = R.Done; var kinds = new List<string>(); float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < n; i++) { R.Resolve(); var did = R.Press(); if (did != null) kinds.Add(did.Value.kind.ToString()); float until = t0 + 0.4f * (i + 1) / n; do yield return null; while (Time.realtimeSinceStartup < until); }
        int jobs = kinds.Count(k => k != "Door" && k != "Hint"); yield return Wait(1.5f);
        Check("KS-JOB-ONCE", $"{n} presses at the point do one job action", jobs == 1, $"{string.Join(", ", kinds)}; {R.Done - before} actions in all");
    }

    IEnumerator JobIs(string stage, int done, long credits)
    {
        yield return null; var j = _s.Jobs; bool parcel = (j.stage == KesarJobs.Carrying) == (j.parcel != "");
        Check("KS-JOB-IS", $"job stage {stage}, {done} delivered, {credits} credits, the parcel held only while carrying", j.stage == stage && j.done.Count == done && KesarCredits.Balance == credits && parcel, $"{j.current}/{j.stage}, parcel '{j.parcel}' to '{j.destination}', {j.done.Count} delivered, {KesarCredits.Balance} credits");
    }

    /// <summary>LIFE-008's limits at the active point: facing away, 2.2 m out, and from a floor 3 m up or down (when the building has one) give no job action.</summary>
    IEnumerator JobNot()
    {
        var p = KesarJobs.Instance.Target(); var at = V(p); var bad = new List<string>(); var kind = KesarJobs.Instance.State.stage == KesarJobs.Carrying ? KesarInteract.Kind.Deliver : KesarInteract.Kind.Collect;
        bool Offered() => R.All.Any(c => c.kind == kind && c.Available);
        yield return Stand(p, at, p.facing_deg + 180f); if (Offered()) bad.Add("facing away");
        yield return Stand(p, at + Quaternion.Euler(0, p.facing_deg, 0) * Vector3.back * 2.2f, p.facing_deg); if (Offered()) bad.Add("2.2 m out");
        string floors = "";
        foreach (float up in new[] { 3.1f, -3.1f })
        {
            yield return Stand(p, at + Vector3.up * up, p.facing_deg); float dy = WorldStreamer.ToTrue(_m.transform.position).y - at.y;
            if (Mathf.Abs(dy) > 2f) { floors += $" {dy:+0.0;-0.0} m: {(Offered() ? "OFFERED" : "none")}"; if (Offered()) bad.Add("another floor"); } else floors += $" {up:+0;-0} m: no floor there";
        }
        Check("KS-JOB-NOT", "no job action facing away, 2.2 m out, or from another floor", bad.Count == 0, $"{(bad.Count == 0 ? "none offered" : string.Join(", ", bad))};{floors}");
    }

    /// <summary>Around the active point, every spot with something solid between the eye and the point gives no job action (E-02: never through a wall).</summary>
    IEnumerator JobWall()
    {
        var p = KesarJobs.Instance.Target(); var at = V(p); int blocked = 0, wrong = 0; var kind = KesarJobs.Instance.State.stage == KesarJobs.Carrying ? KesarInteract.Kind.Deliver : KesarInteract.Kind.Collect;
        for (int i = 0; i < 12; i++)
        {
            var q = at + Quaternion.Euler(0, 30 * i, 0) * Vector3.forward * 0.95f; yield return Stand(p, q, p.facing_deg);
            var c = R.All.FirstOrDefault(x => x.kind == kind); if (c.reason != null && c.reason.StartsWith("in the way")) blocked++;
            if (c.Available && Physics.Linecast(KesarJobs.Instance.GetComponent<KesarPlayer>().eye.transform.position, WorldStreamer.ToLocal(at) + Vector3.up, out var h) && !h.collider.transform.IsChildOf(_m.transform) && !h.collider.GetComponentInParent<KesarCitizen>()) wrong++;
        }
        Check("KS-JOB-WALL", "never offered through something solid", wrong == 0, $"{blocked} of 12 spots around the point blocked by a solid and refused; {wrong} offered through one");
    }

    /// <summary>A door in aim at the job point (E-09/E-10): the job action outranks it, one press does only that, and the next press opens the door as before.</summary>
    IEnumerator JobDoor()
    {
        var p = KesarJobs.Instance.Target(); var at = WorldStreamer.ToLocal(V(p)); var pl = KesarJobs.Instance.GetComponent<KesarPlayer>();
        var door = _kb.GetComponentsInScene().Where(d => !d.locked && Vector3.Distance(d.transform.position, at) < 3.5f).OrderBy(d => Vector3.Distance(d.transform.position, at)).FirstOrDefault();
        if (!door) { Say("UNTESTED KS-JOB-DOOR no door within 3.5 m of this point"); yield return JobAt(_s.Jobs.stage == KesarJobs.Carrying ? "dropoff" : "pickup"); R.Press(); yield return Wait(1.5f); yield break; }
        // turned toward the door, but no further than the point allows (60 of its 75 degrees), so the job still holds there
        float toDoor = Quaternion.LookRotation(Vector3.ProjectOnPlane(door.transform.position - at, Vector3.up)).eulerAngles.y, yaw = p.facing_deg + Mathf.Clamp(Mathf.DeltaAngle(p.facing_deg, toDoor), -60f, 60f);
        yield return Stand(p, V(p), yaw);
        bool aimed = R.All.Any(c => c.kind == KesarInteract.Kind.Door) && R.All.Any(c => c.kind != KesarInteract.Kind.Door && c.kind != KesarInteract.Kind.Hint && c.Available), was = door.IsOpen;
        if (!aimed) { Say($"UNTESTED KS-JOB-DOOR from the point no door is in aim while the job holds: {Cands()}"); yield return JobAt(_s.Jobs.stage == KesarJobs.Carrying ? "dropoff" : "pickup"); R.Press(); yield return Wait(1.5f); yield break; } var first = R.Best; R.Press(); yield return Wait(1f);
        bool doorStill = door.IsOpen == was; R.Resolve(); var second = R.Best; if (second != null) R.Press(); yield return Wait(1f);
        bool jobFirst = first != null && first.Value.kind != KesarInteract.Kind.Door;
        Check("KS-JOB-DOOR", "door in aim at the job point: the job first, one action, then the door works", jobFirst && doorStill && second != null && second.Value.kind == KesarInteract.Kind.Door && door.IsOpen != was,
            $"first press {first?.kind}, door {(doorStill ? "unchanged" : "TOGGLED")}; second press {second?.kind}, door {(door.IsOpen != was ? "toggled" : "UNCHANGED")} ({door.name})");
    }

    /// <summary>Paying again: the same delivery is refused by id, and no job action is offered at that door (P-01).</summary>
    IEnumerator JobPayAgain()
    {
        var j = _s.Jobs; string last = j.done.LastOrDefault() ?? ""; long was = KesarCredits.Balance; if (last == "") { Check("KS-JOB-PAID-ONCE", "a delivered job is not paid again", false, "nothing delivered yet"); yield break; }
        bool again = KesarCredits.Earn("pay:" + last, 999, "again"); yield return null;
        Check("KS-JOB-PAID-ONCE", "a delivered job is not paid again", !again && KesarCredits.Balance == was && last != "", $"{last}: {(again ? "PAID AGAIN" : "refused")}, {KesarCredits.Balance} credits");
    }

    /// <summary>The chai with too few credits: refused, nothing charged (P-05).</summary>
    IEnumerator ChaiPoor()
    {
        long was = KesarCredits.Balance; int chai = KesarJobs.Instance.Bought; yield return JobAt("chai"); R.Resolve(); R.Press(); yield return Wait(1f);
        Check("KS-CHAI-POOR", "the chai with too few credits is refused and nothing is charged", KesarCredits.Balance == was && KesarJobs.Instance.Bought == chai && was < KesarJobs.Instance.D.shop_item.price, $"{was} credits, {KesarJobs.Instance.Bought} chai");
    }

    IEnumerator Confirmed(long pay)
    {
        float t = Time.realtimeSinceStartup; var j = KesarJobs.Instance; while (!j.LastConfirmation.Contains($"+{pay} ") && Time.realtimeSinceStartup - t < 5f) yield return null;
        Check("KS-JOB-CONFIRM", $"the payment of {pay} is confirmed with the new balance, after its save is on the disk", j.LastConfirmation.Contains($"+{pay}") && j.LastConfirmation.Contains("Balance " + KesarCredits.Balance) && _s.SavedChange >= _s.MoneyChanged - 1, $"'{j.LastConfirmation}'");
    }

    /// <summary>E-05 / E-08: at another job's house while carrying, or at this job's house before collecting: a hint, nothing delivered,
    /// and the same hint not again within 20 s.</summary>
    IEnumerator JobHint(string which, string says)
    {
        var k = KesarJobs.Instance; var job = k.Current; var other = k.D.jobs.FirstOrDefault(x => x.id != job.id && x.essential);
        var p = which == "other" ? other.dropoff.point : job.dropoff.point; string Key() => $"{_s.Jobs.current}/{_s.Jobs.stage}/{_s.Jobs.parcel}/{_s.Jobs.done.Count}/{_s.Jobs.money.transactions.Count}"; var st = Key(); long was = KesarCredits.Balance;
        yield return Stand(p, V(p), p.facing_deg); yield return null; var b = R.Best; var pl = FindAnyObjectByType<KesarPlayer>(); string before = pl.LastToast;
        R.Press(); yield return null; string first = pl.LastToast; yield return Wait(0.7f); pl.Toast(""); R.Resolve(); R.Press(); yield return null; string second = pl.LastToast;
        bool same = Key() == st &&  // the job, stage, parcel, deliveries and payments; the play time grows by itself
            KesarCredits.Balance == was;
        Check("KS-JOB-HINT", $"at {(which == "other" ? "another job's house" : "this job's house before collecting")}: a hint once, nothing delivered", b != null && b.Value.kind == KesarInteract.Kind.Hint && first.Contains(says) && second == "" && same,
            $"best {b?.kind}; said '{first}', again within 20 s '{second}'; job and credits {(same ? "unchanged" : "CHANGED")}");
    }

    /// <summary>Not enough credits by one (P-05 with 9): the chai is refused, nothing charged.</summary>
    IEnumerator Credits(long n) { long b = KesarCredits.Balance; if (n > b) KesarCredits.Earn("test-top-up", n - b, "test"); else if (n < b) KesarCredits.TrySpend("test-spend", b - n, "test"); _s.MoneyChanged++; yield return null; Say($"INFO credits set to {KesarCredits.Balance} for the test"); }

    IEnumerator NoConfirm() { yield return Wait(3f); Check("KS-JOB-NO-REPEAT", "no payment confirmation on continuing", KesarJobs.Instance.Confirmations == 0, $"{KesarJobs.Instance.Confirmations} shown"); }

    /// <summary>The ending: the demo-complete screen with the deliveries, 150 earned, the balance, the chai and the time played.</summary>
    IEnumerator Ending(long earned)
    {
        var j = KesarJobs.Instance; yield return Wait(0.5f);
        Check("KS-JOB-END", $"the demo-complete screen, {earned} credits earned", j.EndingShown && j.Earned == earned && j.State.finished && j.State.playedSeconds > 0, $"shown {j.EndingShown}, earned {j.Earned}, balance {KesarCredits.Balance}, chai {j.Bought}, played {j.State.playedSeconds:0} s");
        j.CloseEnding(); yield return Wait(0.5f);
    }

    IEnumerator AfterEnd() { yield return Wait(2f); var j = KesarJobs.Instance; Check("KS-JOB-AFTER-END", "after the ending: not shown again, still finished, free to walk", !j.EndingShown && j.State.finished && PlayerMotor.InputEnabled, $"finished {j.State.finished}, shown {j.EndingShown}"); }

    /// <summary>An FP1.5 save: no job progress (and a credit of the old kind outside the job section). It must load as a fresh first day.</summary>
    IEnumerator Fp15Save()
    {
        _s.HoldAuto = true; while (_s.Writing) yield return null; var w = SaveV2.Open(KesarSave.Root, KesarSave.WorldId).world;
        _s.Jobs.current = _s.Jobs.stage = _s.Jobs.parcel = _s.Jobs.destination = ""; _s.Jobs.done.Clear(); _s.Jobs.counts.Clear(); _s.Jobs.money = new SaveV2.Ledger(); _s.Jobs.finished = false; _s.Jobs.playedSeconds = 0; _s.MoneyChanged++;
        _s.SaveNow(); var again = SaveV2.Open(KesarSave.Root, KesarSave.WorldId).world;
        Check("KS-FP15-SAVE", "an FP1.5-style save without job progress written", again != null && !again.jobs.Used, $"jobs section {(again != null && again.jobs.Used ? "STILL USED" : "empty")}");
    }

    IEnumerator Fresh()
    {
        yield return Wait(2f); var j = _s.Jobs; var k = KesarJobs.Instance;
        Check("KS-JOB-FRESH", "a fresh first day: the first job at its shop, 0 credits, nothing done, the intro card", j.current == k.D.jobs[0].id && j.stage == KesarJobs.ToPickup && j.done.Count == 0 && KesarCredits.Balance == 0 && !j.finished, $"{j.current}/{j.stage}, {KesarCredits.Balance} credits");
    }

    /// <summary>For the payment kills: a parcel in hand again (from the start when the jobs ran out), at its delivery point.</summary>
    IEnumerator Ready()
    {
        var j = _s.Jobs; if (j.stage != KesarJobs.Carrying && (j.finished || j.stage == KesarJobs.ToHome || j.current == "")) { if (!_s.StartFromHome()) Say("FAIL KS-JOB-READY start from home refused"); yield return Wait(2f); }
        if (_s.Jobs.stage != KesarJobs.Carrying) { yield return JobAt("pickup"); R.Press(); yield return Wait(1.5f); }
        yield return JobAt("dropoff");
    }

    /// <summary>A delivery whose save is killed at one step: before = on the disk now (carrying), after = paid and delivered; the next process must find one of them whole.</summary>
    IEnumerator PayKill(string label)
    {
        _s.HoldAuto = true; while (_s.Writing) yield return null; _s.SaveNow(); var before = Loaded();
        R.Resolve(); var did = R.Press(); while (_s.Writing) yield return null;
        var pair = new Pair { before = before, after = Now("after"), at = "a payment, " + label, killed = true, expectNew = label == "manifest-sync" || label.StartsWith("cleanup") || label == "done" };
        File.WriteAllText(Path.Combine(_dir, "pair.json"), JsonUtility.ToJson(pair, true)); bool hit = false;
        if (did == null || did.Value.kind != KesarInteract.Kind.Deliver) { Check("KS-PAY-KILL", "the press delivered", false, Cands()); yield break; }
        SaveV2.BeforeStep = l => { if (hit || !(l == label || label.EndsWith("*") && l.StartsWith(label.TrimEnd('*')))) return; hit = true; Die(); };
        _s.Save(); yield return Wait(20f); SaveV2.BeforeStep = null; Check("KS-KILL", "the process was killed at " + label, false, "it lived: that step never came");
    }

    // ---------------------------------------------------------------- sound (M0). The Studio has no sound card: these prove the clips are in the
    // build and follow the player; only his listening check proves they reach a speaker.

    /// <summary>At a spot ("here" = where the player is), after the beds settle: every clip loaded, the named bed leads, the footsteps are that surface.</summary>
    IEnumerator AudioAt(string spot, string want)
    {
        if (spot != "here") { var g = Go(spot); while (g.MoveNext()) yield return g.Current; }
        yield return Wait(4f); var a = KesarAudio.Instance;
        if (!a) { Check("KS-AUDIO", $"sound at {spot}", false, "no KesarAudio"); yield break; }
        Check("KS-AUDIO-CLIPS", "every demo sound is in the build", a.Missing.Count == 0, $"{KesarAudio.Required.Length - a.Missing.Count}/{KesarAudio.Required.Length}{(a.Missing.Count > 0 ? " missing " + string.Join(",", a.Missing) : "")}");
        var parts = want.Split('/'); int lead = 0; for (int i = 1; i < 4; i++) if (a.Weight[i] > a.Weight[lead]) lead = i;
        string beds = string.Join(" ", KesarAudio.Beds.Select((n, i) => $"{n} {a.Weight[i]:0.00}"));
        Check("KS-AUDIO-BED", $"at {spot} the {parts[0].Replace("|", " or ")} bed leads", parts[0].Split('|').Any(x => KesarAudio.Beds[lead] == "amb_" + x), beds);
        if (parts.Length > 1) Check("KS-AUDIO-STEP", $"at {spot} footsteps are {parts[1]}", a.Surface == parts[1], $"surface {a.Surface}, {_m.footstepClips?.Length ?? 0} clips, first {(_m.footstepClips?.Length > 0 ? _m.footstepClips[0].name : "-")}");
        var src = a.GetComponentsInChildren<AudioSource>(); int looping = src.Count(x => x.loop && x.clip), playing = src.Count(x => x.loop && x.isPlaying);
        Say($"INFO KS-AUDIO-OUT {AudioSettings.driverCapabilities}, {AudioSettings.outputSampleRate} Hz; loops with a clip {looping}, playing {playing}; listener volume {AudioListener.volume:0.00}");
    }

    // ---------------------------------------------------------------- the car streaming proof (M1, ROADMAP_V2 section 16)

    /// <summary>The streets of the approved map (WorldPlan/export/g3a_streets.json), true coordinates: a centre line and its width.</summary>
    readonly Dictionary<string, (Vector2 a, Vector2 b, float w)> Streets = new Dictionary<string, (Vector2, Vector2, float)>
    {
        ["mill"] = (new Vector2(-4608, 918), new Vector2(-4004, 918), 10), ["station"] = (new Vector2(-4608, 1098), new Vector2(-3918, 1098), 20),
        ["vav"] = (new Vector2(-4608, 1468), new Vector2(-4004, 1468), 12), ["pol"] = (new Vector2(-4408, 768), new Vector2(-4408, 1536), 12),
        ["bazaar"] = (new Vector2(-4168, 918), new Vector2(-4168, 1468), 8), ["ghat"] = (new Vector2(-4004, 768), new Vector2(-4004, 1536), 14),
        ["mochi"] = (new Vector2(-4508, 1098), new Vector2(-4508, 1468), 7), ["kansara"] = (new Vector2(-4408, 1238), new Vector2(-4168, 1238), 7),
    };

    /// <summary>A route of true points in the left-hand lane: "station-e" east along Station Road, "pol-s" south; "turn" is Station Road east,
    /// then a sharp left onto Pol Road north. Ends are kept 25 m from the area's edge.</summary>
    List<Vector2> Route(string name)
    {
        if (name == "turn")
        {   // Station Road east, then the left turn north into Pol Road, a 7 m kerb radius round the inner corner (-4414, 1108): 2.5 m clear
            var r = new List<Vector2> { new Vector2(-4583, 1103), new Vector2(-4418, 1103) };
            for (int i = 1; i < 9; i++) { float t = 90f * i / 8f * Mathf.Deg2Rad; r.Add(new Vector2(-4418, 1110) + new Vector2(Mathf.Sin(t), -Mathf.Cos(t)) * 7f); }
            r.Add(new Vector2(-4411, 1300)); return r;
        }
        var parts = name.Split('-'); var st = Streets[parts[0]]; bool back = parts[1] == "w" || parts[1] == "s";
        Vector2 a = back ? st.b : st.a, b = back ? st.a : st.b, d = (b - a).normalized, left = new Vector2(-d.y, d.x) * (st.w / 4f);
        Vector2 lo = new Vector2(-4608 + 25, 768 + 25), hi = new Vector2(-3840 - 25, 1536 - 25);
        Vector2 Clamp(Vector2 p) => new Vector2(Mathf.Clamp(p.x, lo.x, hi.x), Mathf.Clamp(p.y, lo.y, hi.y));
        return new List<Vector2> { Clamp(a + left), Clamp(b + left) };
    }

    /// <summary>A short stretch of a street's left-hand lane, true metres: <paramref name="from"/> and <paramref name="to"/> along its axis (x for an east-west street, z for north-south).</summary>
    List<Vector2> Stretch(string street, bool back, float from, float to, out Vector2 dir, out Vector2 leftOfLane)
    {
        var st = Streets[street]; Vector2 d = (st.b - st.a).normalized; if (back) d = -d; var left = new Vector2(-d.y, d.x); bool ew = Mathf.Abs(st.b.x - st.a.x) > Mathf.Abs(st.b.y - st.a.y);
        Vector2 At(float t) => (ew ? new Vector2(t, st.a.y) : new Vector2(st.a.x, t)) + left * (st.w / 4f);
        dir = d; leftOfLane = left; return new List<Vector2> { At(from), At(to) };
    }

    /// <summary>
    /// Workstream C's test hook (NPC-011): put one of the town's own people at a true point, facing <c>heading</c> degrees, in a mode:
    /// "stand", "walk-along" (walking the way it faces), "cross" (walking across, the way it faces), "face-away" (standing, its back to
    /// whatever comes). The person then lives as any other (it reacts to cars and horns in C's own way). Null until C's code sets it:
    /// the car cases then fail plainly, never pass with nobody there. <see cref="ReleasePerson"/> hands it back to the population.
    /// </summary>
    static Func<Vector3, float, string, KesarCitizen> PlacePerson => KesarTestHooks.PlacePerson;
    static Action<KesarCitizen> ReleasePerson => KesarTestHooks.ReleasePerson;

    /// <summary>
    /// M1 car cases (Ishaan 2026-12-23, NPC-010/011): an AI car (the town's own driver, keeping to the road's limit) meets people. Each passes when
    /// nobody is driven into, every stop is short of the person, and the car gets through or, where there is honestly no way, waits safely
    /// without a deadlock dance; a blocked route is reported as blocked, not as passed.
    /// </summary>
    /// <summary>
    /// The crash checks (Ishaan's play-test 2026-12-25: after a wall crash the right-hand-drive car's body and interior lay metres off its
    /// chassis). The starter car itself, mirrored as he drives it, is put on Station Road and sent into a solid test wall: "front" (50 km/h),
    /// "rear" (reversing at 25 km/h), "side" (sliding sideways at 30 km/h), "corner" (the wall at 45 degrees), "repeat" (three times at the
    /// same point), "roll" (dropped on its roof), "multi" (front then rear). After each: no dented vertex past the cap, every number finite,
    /// nothing of the passenger cell dented, every part of the model still on the car (its renderers inside the car's colliders, 0.5 m
    /// allowed), the same after an origin shift, and the car still drives away.
    /// </summary>
    /// <summary>"There is no car" (Ishaan 2026-12-25): the starter car stays in its bay, active, drawn, on loaded ground, through a start,
    /// far away and back (its tile unloaded and reloaded), back home, an origin shift and every quality level; and the locator's jump
    /// (F6, -kesarDevTools) puts the player beside it without moving it. Each state goes to the results as KS-PARKED-STATE.</summary>
    IEnumerator Parked()
    {
        yield return Wait(3f);
        DrivableCar car = null; foreach (var c in FindObjectsByType<DrivableCar>(FindObjectsSortMode.None)) if (KesarVehicle.IsBuiltStarter(c)) car = c;
        if (!car) { Check("KS-PARKED", "the starter car is in the town", false, "no car named VEH-STARTER"); yield break; }
        var bay = WorldStreamer.ToTrue(car.transform.position); bool ok = true; string detail = $"bay {bay.ToString("F2")}; ";
        void Look(string when, bool mustUse)
        {
            var d = KesarCarLocator.Describe(car, _m.transform.position, Camera.main, out bool usable); float moved = (WorldStreamer.ToTrue(car.transform.position) - bay).magnitude;
            if (moved > 0.1f || (mustUse && !usable)) ok = false;
            detail += $"{when}: {(usable ? "usable" : "NOT usable")}, {(moved <= 0.1f ? "in its bay" : $"MOVED {moved:0.00} m")}; "; Say($"INFO KS-PARKED-STATE {when}: {d}");
        }
        Look("start", true);
        var kw = _s.GetComponent<KesarWorld>(); var far = kw.places.OrderByDescending(p => (p.at - bay).sqrMagnitude).First();
        var e = _s.Place(far.at, far.yaw, false); while (e.MoveNext()) yield return e.Current; yield return Wait(4f); Look($"far away at {far.name}", false);
        e = _s.Place(kw.places[0].at, kw.places[0].yaw, false); while (e.MoveNext()) yield return e.Current; yield return Wait(4f); Look("back home", true);
        WorldStreamer.Instance.ShiftOrigin(_m.transform.position); yield return Wait(1f); Look("after an origin shift", true);
        int q0 = QualitySettings.GetQualityLevel();
        for (int q = 0; q < QualitySettings.names.Length; q++) { QualitySettings.SetQualityLevel(q, true); yield return Wait(0.5f); Look($"quality {QualitySettings.names[q]}", true); }
        QualitySettings.SetQualityLevel(q0, true); yield return null;
        var loc = FindAnyObjectByType<KesarCarLocator>();
        if (loc) { loc.Jump(); yield return null; while (KesarSave.Placing) yield return null; yield return Wait(1f); float m = Vector3.Distance(_m.transform.position, car.transform.position); if (m > 5f) ok = false; detail += $"jump: {m:0.0} m from the car; "; Look("after the jump", true); }
        else detail += "no locator (run without -kesarDevTools); ";
        Check("KS-PARKED", "the parked starter car stays in its bay, active, drawn and on loaded ground (start, far and back, home, shift, every quality), and the jump lands beside it", ok, detail);
    }

    /// <summary>Each visible tyre's gap to the road under it (cm), whether its collider touches, and the worst gap.</summary>
    (string text, float worst, int on) TyreGaps(DrivableCar car)
    {
        var sb = new System.Text.StringBuilder(); float worst = 0f; int on = 0; string[] wn = { "FL", "FR", "RL", "RR" }; var rb = car.Body;
        for (int i = 0; i < 4; i++)
        {
            var v = i < car.wheelVisuals.Length ? car.wheelVisuals[i] : null; var r = v ? v.GetComponentInChildren<Renderer>() : null;
            if (!r) { sb.Append($"{wn[i]} no wheel; "); worst = float.NaN; continue; }
            // the tyre's surface along the road's normal: its centre's height over the road plane under it, less its own radius (the
            // lowest corner of its box was 2.8 cm too low on a wheel rolled 16 degrees half on a kerb, 2026-12-26)
            Vector3 mid = r.bounds.center; var lb = r.localBounds.extents; var sc = v.lossyScale; sc = new Vector3(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z));
            var ex = new[] { lb.x * sc.x, lb.y * sc.y, lb.z * sc.z }; System.Array.Sort(ex); float radius = ex[2];      // the two large extents are the radius, the small one half the width
            float gap = float.NaN;
            int hn = Physics.RaycastNonAlloc(mid + Vector3.up * 0.2f, Vector3.down, _down, 6f, ~0, QueryTriggerInteraction.Ignore); float hy = float.NegativeInfinity; RaycastHit hit = default;
            for (int k = 0; k < hn; k++) if (_down[k].collider.attachedRigidbody != rb && _down[k].point.y > hy && _down[k].point.y < mid.y) { hy = _down[k].point.y; hit = _down[k]; }
            if (!float.IsNegativeInfinity(hy)) gap = Vector3.Dot(mid - hit.point, hit.normal) - radius;
            if (float.IsNaN(gap) || Mathf.Abs(gap) > Mathf.Abs(worst)) worst = gap;
            var w = i == 0 ? car.frontLeft : i == 1 ? car.frontRight : i == 2 ? car.rearLeft : car.rearRight; bool touch = w && w.GetGroundHit(out _); if (touch) on++;
            sb.Append($"{wn[i]} {gap * 100f:+0.0;-0.0} cm{(touch ? "" : " (collider off)")}; ");
        }
        return (sb.ToString(), worst, on);
    }

    /// <summary>
    /// KS-CARGROUND (Ishaan 2026-12-26, "Verify all four wheels"): the parked car put down high (as the Kesar builder does, 0.4 m up) at the
    /// bay, on a flat road, half on the kerb, across a tile edge, on the steepest and the most uneven stretch found on the streets, must come
    /// to rest with every visible tyre within 3 cm of the road under it and every wheel collider touching; then the same after getting in
    /// and out, and after an origin shift. The car is put back in its bay (and settled) at the end. Not saved yet: ITEM-006 comes later.
    /// </summary>
    IEnumerator CarGround()
    {
        DrivableCar car = null; foreach (var c in FindObjectsByType<DrivableCar>(FindObjectsSortMode.None)) if (!car || KesarVehicle.IsBuiltStarter(c)) car = c;
        if (!car) { Check("KS-CARGROUND", "parked car on the road", false, "no car"); yield break; }
        if (car.Seated) { car.Leave(); yield return Wait(3f); }
        var rb = car.Body; bool ok = true; var log = new System.Text.StringBuilder();
        Vector3 T(Vector2 q) => new Vector3(q.x, 0f, q.y);
        IEnumerator Rest(string what, float limit = 12f)
        {
            float t0 = Time.realtimeSinceStartup; while (!car.Settled && Time.realtimeSinceStartup - t0 < limit) yield return null; yield return Wait(0.3f);
            var g = TyreGaps(car); bool good = car.Settled && g.on == 4 && !float.IsNaN(g.worst) && Mathf.Abs(g.worst) <= 0.03f; if (!good) ok = false;
            var up = car.transform.up; float under = GroundBelow(car.transform.position + Vector3.up * 0.5f, rb, 6f);
            log.Append($"{what}: {(good ? "ok" : "FAIL")}, {g.text}worst {g.worst * 100f:+0.0;-0.0} cm, {(car.Settled ? "settled" : "NOT settled")} ({car.SettleReport}), tilt {Vector3.Angle(up, Vector3.up):0.0} deg. ");
        }
        // the bay, as the game started
        var bayLocal = car.transform.position; var bayRot = car.transform.rotation; var bayTrue = WorldStreamer.ToTrue(bayLocal);
        yield return Rest("at the bay after the start");
        bayLocal = car.transform.position; bayRot = car.transform.rotation; bayTrue = WorldStreamer.ToTrue(bayLocal);
        // the steepest and the most uneven 8 m along two streets
        Vector2 Steep(string street, bool uneven, out float yaw, out float grade)
        {
            var st = Streets[street]; Vector2 d = (st.b - st.a).normalized; float len = (st.b - st.a).magnitude; var ys = new List<float>(); var ps = new List<Vector2>();
            for (float t = 30f; t < len - 30f; t += 8f) { var q = st.a + d * t + new Vector2(-d.y, d.x) * (st.w / 4f); var l = WorldStreamer.ToLocal(T(q)); ys.Add(GroundBelow(l + Vector3.up * 400f, rb, 800f)); ps.Add(q); }
            int best = 1; float most = -1f;
            for (int i = 1; i < ys.Count - 1; i++) { float v = uneven ? Mathf.Abs((ys[i + 1] - ys[i]) - (ys[i] - ys[i - 1])) : Mathf.Abs(ys[i + 1] - ys[i - 1]) / 16f; if (!float.IsInfinity(v) && !float.IsNaN(v) && v > most) { most = v; best = i; } }
            yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; grade = most; return ps[best];
        }
        var spots = new List<(string name, Vector2 at, float yaw)>
        {
            ("flat, Station Road", new Vector2(-4500f, 1098f + 5f), 90f),
            ("half on the kerb, Station Road", new Vector2(-4470f, 1098f + 9.9f), 90f),
            ("across the tile edge x -4352, Station Road", new Vector2(-4352f, 1098f + 5f), 90f),
        };
        var sp = Steep("pol", false, out float py, out float pg); spots.Add(($"steepest 16 m of Pol Road ({pg * 100f:0.0}% grade)", sp, py));
        var su = Steep("ghat", true, out float uy, out float ug); spots.Add(($"most uneven 8 m of Ghat Road ({ug * 100f:0} cm change of rise)", su, uy));
        foreach (var s in spots)
        {
            var e = _s.Place(T(s.at + new Vector2(Mathf.Cos(s.yaw * Mathf.Deg2Rad), -Mathf.Sin(s.yaw * Mathf.Deg2Rad)) * -4f) + Vector3.up * 200f, s.yaw, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
            var l = WorldStreamer.ToLocal(T(s.at)); float gy = GroundBelow(l + Vector3.up * 400f, rb, 800f);
            if (float.IsNegativeInfinity(gy)) { ok = false; log.Append($"{s.name}: no ground. "); continue; }
            car.PlaceParked(new Vector3(l.x, gy + 0.4f + 0.3f, l.z), Quaternion.Euler(0f, s.yaw, 0f)); yield return null;
            yield return Rest(s.name);
        }
        // in and out, then an origin shift, where it stands now
        car.Enter(); float t1 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t1 < 6f) yield return null;
        if (car.Seated) { yield return Wait(2f); car.Leave(); t1 = Time.realtimeSinceStartup; while (!rb.isKinematic && Time.realtimeSinceStartup - t1 < 10f) yield return null; yield return Rest("after getting in and out"); }
        else { ok = false; log.Append("could not get in. "); }
        var before = WorldStreamer.ToTrue(car.transform.position); WorldStreamer.Instance.ShiftOrigin(_m.transform.position); yield return Wait(1f);
        float drift = (WorldStreamer.ToTrue(car.transform.position) - before).magnitude; if (drift > 0.02f) ok = false;
        yield return Rest($"after an origin shift (moved {drift * 100f:0.0} cm in true coordinates)");
        // back to its bay
        var eb = _s.Place(bayTrue + Vector3.up * 200f + car.transform.right * 3f, bayRot.eulerAngles.y, false); while (eb.MoveNext()) yield return eb.Current; yield return Wait(1f);
        car.PlaceParked(WorldStreamer.ToLocal(bayTrue) + Vector3.up * 0.4f, bayRot); yield return null; yield return Rest("back in the bay");
        log.Append("save and load: the car is not saved yet (ITEM-006, after his driving review)");
        Check("KS-CARGROUND", "the parked car comes to rest on its own wheels on the road: every tyre within 3 cm, every wheel touching (bay, flat, kerb, tile edge, slope, uneven, in and out, origin shift)", ok, log.ToString());
    }

    /// <summary>
    /// The vehicle baseline (PT-1a foundation, Ishaan 2026-12-26: "Establish baseline measurements first"). Measures, does not judge:
    /// the gap between each visible tyre and the road under it (parked as built, driven and settled, parked again after leaving), then on
    /// Station Road (20 m wide, 690 m straight) 0-50 and 0-100 km/h, braking from 100 and from 50, the turning circle at 15 km/h, reverse,
    /// and a handbrake drift at 50 km/h with Space pressed on a keyboard device, so the real input path is what is tested.
    /// </summary>
    IEnumerator CarBase(int fps)
    {
        string id = $"KS-CARBASE {fps} fps";
        DrivableCar car = null; foreach (var c in FindObjectsByType<DrivableCar>(FindObjectsSortMode.None)) if (!car || KesarVehicle.IsBuiltStarter(c)) car = c;
        if (!car) { Check("KS-CARBASE", id, false, "no car"); yield break; }
        var rb = car.Body; string[] wn = { "FL", "FR", "RL", "RR" };
        var log = new System.Text.StringBuilder(); bool measured = true;
        if (fps == 60)
        {   // KS-VDESIGN: the car drives from a design it shares, and its own changes never reach the design (Ishaan 2026-12-26: "Changing one
            // vehicle's damage or configuration must never accidentally modify another vehicle's state"). A second copy of the design is
            // applied to a stand-in car body made for the test, changed, and the starter car and the design are checked untouched.
            var des = car.design; bool okD = des != null; string dd = des == null ? "no design on the car" : $"design \"{des.designId}\" ({des.name}), mass {des.mass:0} kg, peak torque {des.peakTorque:0} N m, {des.gears.Length} gears; ";
            if (okD)
            {
                float g0 = des.gears[0], carG0 = car.gears[0], m0 = car.mass;
                car.gears[0] = g0 * 2f; bool sharedArray = des.gears[0] != g0; car.gears[0] = carG0;
                var stand = new GameObject("Design test car (KS-VDESIGN)"); stand.SetActive(false); var srb = stand.AddComponent<Rigidbody>(); var other = stand.AddComponent<DrivableCar>();
                des.ApplyTo(other); other.mass = 9999f; other.gears[1] = 99f; other.peakTorque = 1f;
                bool leaked = des.mass != m0 || des.gears[1] == 99f || des.peakTorque == 1f || car.mass != m0 || car.gears[1] == 99f;
                Destroy(stand);
                okD = !sharedArray && !leaked && car.mass == m0;
                dd += $"the car's gear array {(sharedArray ? "IS the design's" : "is its own copy")}; a second car changed (mass, gears, torque): {(leaked ? "LEAKED into the design or the starter car" : "design and starter car untouched")}";
            }
            Check("KS-VDESIGN", "the car drives from a shared design and its own changes never reach the design or another car", okD, dd);
        }
        string Gaps()
        {
            var sb = new System.Text.StringBuilder(); float worst = 0f;
            for (int i = 0; i < 4; i++)
            {
                var v = i < car.wheelVisuals.Length ? car.wheelVisuals[i] : null; var r = v ? v.GetComponentInChildren<Renderer>() : null;
                if (!r) { sb.Append($"{wn[i]} no wheel; "); continue; }
                float bottom = r.bounds.min.y, road = GroundBelow(new Vector3(r.bounds.center.x, bottom + 0.5f, r.bounds.center.z), rb, 6f);
                float gap = float.IsNegativeInfinity(road) ? float.NaN : bottom - road; if (Mathf.Abs(gap) > Mathf.Abs(worst)) worst = gap;
                bool on = false; var w = i == 0 ? car.frontLeft : i == 1 ? car.frontRight : i == 2 ? car.rearLeft : car.rearRight;
                if (w) on = w.GetGroundHit(out _);
                sb.Append($"{wn[i]} {gap * 100f:+0.0;-0.0} cm{(w ? (on ? " (collider on ground)" : " (collider off ground)") : "")}; ");
            }
            float under = GroundBelow(car.transform.position + Vector3.up * 0.5f, rb, 6f);
            return sb.Append($"worst {worst * 100f:+0.0;-0.0} cm, body origin {(car.transform.position.y - under) * 100f:0} cm over the road, {(rb.isKinematic ? "kinematic" : "physics")}").ToString();
        }
        if (fps == 60)
        {   // parked as the scene builder left it, then driven and settled where it stands, then parked again by leaving it
            log.Append($"parked as built: {Gaps()}. ");
            var bay = WorldStreamer.ToTrue(car.transform.position); var right = car.transform.right; right.y = 0f;
            var e0 = _s.Place(bay - right.normalized * 2.6f + Vector3.up * 200f, car.transform.eulerAngles.y, false); while (e0.MoveNext()) yield return e0.Current; yield return Wait(1f);
            car.Enter(); float t0 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            if (car.Seated) { yield return Wait(3f); log.Append($"driven, settled in the bay: {Gaps()}. "); car.Leave(); t0 = Time.realtimeSinceStartup; while (!rb.isKinematic && Time.realtimeSinceStartup - t0 < 10f) yield return null; yield return Wait(0.5f); log.Append($"parked again after leaving: {Gaps()}. "); }
            else { log.Append("could not get in at the bay. "); measured = false; }
        }

        // ---- the straight: Station Road eastbound, its left lane
        var pts = Stretch("station", false, -4590, -3940, out var d, out var left); Vector3 T(Vector2 q) => new Vector3(q.x, 0f, q.y);
        float yaw0 = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; Vector2 cmd = Vector2.zero; float laneSteer = 0f;
        Vector2 Pos() { var q = WorldStreamer.ToTrue(car.transform.position); return new Vector2(q.x, q.z); }
        float Speed() => Vector3.Dot(rb.linearVelocity, car.transform.forward);
        float laneOff = 0f;
        float Lane() { var p = Pos() - pts[0]; float lat = Vector2.Dot(p, new Vector2(-d.y, d.x)) - laneOff; float yerr = Mathf.DeltaAngle(car.transform.eulerAngles.y, yaw0); return Mathf.Clamp(yerr / 25f + lat * 0.12f, -1f, 1f); }
        DrivableCar.Autopilot = () => cmd;
        int was = Application.targetFrameRate, vs = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps;
        bool ok = true;
        IEnumerator StartAt(float along, float lateral = 0f)
        {
            ok = false; laneOff = lateral; var at2 = pts[0] + d * along + left * lateral;
            if (car.Seated) { cmd = Vector2.zero; car.Leave(); float tl = Time.realtimeSinceStartup; while (car.Seated && Time.realtimeSinceStartup - tl < 6f) yield return null; yield return Wait(1f); }
            var e = _s.Place(T(at2 - left * 3f) + Vector3.up * 200f, yaw0, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
            var local = WorldStreamer.ToLocal(T(at2)); float gy = GroundBelow(local + Vector3.up * 400f, rb, 800f); if (float.IsNegativeInfinity(gy)) yield break;
            rb.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(local.x, gy + 0.5f, local.z), Quaternion.Euler(0f, yaw0, 0f)); Physics.SyncTransforms();
            car.Enter(); float t1 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t1 < 6f) yield return null;
            if (!car.Seated) yield break; yield return Wait(2f); ok = true;
        }
        float frames = 0f, frameTime = 0f;
        float Pitch() => -Mathf.Asin(Mathf.Clamp(car.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;      // nose down positive
        float Roll() => Mathf.Asin(Mathf.Clamp(car.transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;
        float Slip() { var vel = rb.linearVelocity; vel.y = 0f; var f = car.transform.forward; f.y = 0f; return vel.magnitude > 1f ? Vector3.Angle(f, vel) : 0f; }

        // 1. flat out to 100 km/h (or the end of the straight), then the full brake
        yield return StartAt(0f);
        if (ok)
        {
            float t0 = Time.time, t50 = -1f, t100 = -1f, top = 0f; int shifts = 0, g = car.Gear; Vector2 from = Pos(); var shiftAt = new List<string>();
            while (Time.time - t0 < 45f && (Pos() - pts[0]).magnitude < 540f)
            {
                cmd = new Vector2(Lane(), 1f); float kmh = Speed() * 3.6f; top = Mathf.Max(top, kmh);
                if (car.Gear != g) { shifts++; if (shiftAt.Count < 8) shiftAt.Add($"{g}->{car.Gear} at {kmh:0} km/h {car.Rpm:0} rpm"); g = car.Gear; }
                if (t50 < 0f && kmh >= 50f) t50 = Time.time - t0; if (kmh >= 100f) { t100 = Time.time - t0; break; }
                frames++; frameTime += Time.unscaledDeltaTime; yield return null;
            }
            float brakeFrom = Speed() * 3.6f, run = (Pos() - from).magnitude; Vector2 b0 = Pos(); float tb = Time.time, dive = 0f, pitch0 = Pitch();
            // the lane change at speed first: 0.35 of the lock for 0.5 s and back, then the brake (high-speed stability)
            float tl = Time.time, laneSlip = 0f; Vector2 lane0 = Pos();
            while (Time.time - tl < 2.5f) { float u = Time.time - tl; cmd = new Vector2(u < 0.5f ? 0.35f : u < 1.0f ? -0.35f : Lane() * 0.5f, 0.6f); laneSlip = Mathf.Max(laneSlip, Slip()); yield return null; }
            log.Append($"lane change at {brakeFrom:0} km/h (35% lock 0.5 s each way): slip up to {laneSlip:0.0} deg; ");
            brakeFrom = Speed() * 3.6f; b0 = Pos(); tb = Time.time; pitch0 = Pitch();
            while (Speed() > 0.2f && Time.time - tb < 15f) { cmd = new Vector2(Lane(), -1f); dive = Mathf.Max(dive, Mathf.DeltaAngle(pitch0, Pitch())); yield return null; }
            log.Append($"0-50 km/h {(t50 < 0 ? "not reached" : t50.ToString("0.0") + " s")}, 0-100 km/h {(t100 < 0 ? $"not reached (top {top:0} km/h)" : t100.ToString("0.0") + " s")} over {run:0} m; gears: {string.Join(", ", shiftAt)}; ");
            log.Append($"braking from {brakeFrom:0} km/h: {(Pos() - b0).magnitude:0.0} m in {Time.time - tb:0.0} s, nose down {dive:0.0} deg. ");
        }
        else { log.Append("acceleration run: could not start. "); measured = false; }

        // 2. braking from 50
        yield return StartAt(0f);
        if (ok)
        {
            float t0 = Time.time; while (Speed() * 3.6f < 50f && Time.time - t0 < 20f) { cmd = new Vector2(Lane(), 1f); yield return null; }
            float brakeFrom = Speed() * 3.6f; Vector2 b0 = Pos(); float tb = Time.time;
            while (Speed() > 0.2f && Time.time - tb < 10f) { cmd = new Vector2(Lane(), -1f); yield return null; }
            log.Append($"braking from {brakeFrom:0} km/h: {(Pos() - b0).magnitude:0.0} m in {Time.time - tb:0.0} s. ");
        }

        // 3. turning circle at 15 km/h, full lock to the right (15 m of road that side)
        yield return StartAt(0f);
        if (ok)
        {
            float t0 = Time.time; while (Speed() * 3.6f < 15f && Time.time - t0 < 10f) { cmd = new Vector2(Lane(), 0.6f); yield return null; }
            float ts = Time.time, yawSum = 0f, vSum = 0f, n = 0f, lastYaw = car.transform.eulerAngles.y; int k0 = car.Knocks;
            while (Time.time - ts < 5f)
            {
                cmd = new Vector2(1f, Mathf.Clamp((4.17f - Speed()) * 0.6f, -1f, 1f)); yield return null;
                float y = car.transform.eulerAngles.y; if (Time.time - ts > 2f) { yawSum += Mathf.DeltaAngle(lastYaw, y); vSum += Speed() * Time.deltaTime; n += Time.deltaTime; } lastYaw = y;
            }
            float omega = Mathf.Abs(yawSum) * Mathf.Deg2Rad / Mathf.Max(0.01f, n), v = vSum / Mathf.Max(0.01f, n);
            log.Append($"turning circle at {v * 3.6f:0} km/h, full lock: radius {v / Mathf.Max(0.001f, omega):0.0} m (diameter {2f * v / Mathf.Max(0.001f, omega):0.0} m){(car.Knocks > k0 ? ", touched something" : "")}. ");
        }

        // 3b. body roll: 40 km/h, then a quarter of the lock to the right for 2.5 s
        yield return StartAt(0f);
        if (ok)
        {
            float t0 = Time.time; while (Speed() * 3.6f < 40f && Time.time - t0 < 15f) { cmd = new Vector2(Lane(), 1f); yield return null; }
            float tr = Time.time, roll = 0f, r0 = Roll(), slip = 0f, v0 = Speed() * 3.6f;
            while (Time.time - tr < 2.5f) { cmd = new Vector2(0.25f, Mathf.Clamp((v0 / 3.6f - Speed()) * 0.5f, 0f, 1f)); roll = Mathf.Max(roll, Mathf.Abs(Mathf.DeltaAngle(r0, Roll()))); slip = Mathf.Max(slip, Slip()); yield return null; }
            log.Append($"steady turn at {v0:0} km/h, quarter lock: body roll {roll:0.0} deg, slip {slip:0.0} deg. ");
        }

        // 4. reverse from a standstill, 4 s
        yield return StartAt(60f);
        if (ok)
        {
            Vector2 r0 = Pos(); float t0 = Time.time, most = 0f;
            while (Time.time - t0 < 4f) { cmd = new Vector2(0f, -1f); most = Mathf.Min(most, Speed()); yield return null; }
            cmd = Vector2.zero; log.Append($"reverse, 4 s from standstill: {(Pos() - r0).magnitude:0.0} m, fastest {-most * 3.6f:0} km/h. ");
        }

        // 5. the handbrake: 50 km/h, right lock and Space for 1.2 s, then both let go (no counter-steer) for 4 s
        yield return StartAt(0f);
        if (ok)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current; bool added = false;
            if (kb == null) { kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>(); added = true; }
            float t0 = Time.time; while (Speed() * 3.6f < 50f && Time.time - t0 < 20f) { cmd = new Vector2(Lane(), 1f); yield return null; }
            float v0 = Speed() * 3.6f, y0 = car.transform.eulerAngles.y, th = Time.time, maxSlip = 0f, maxDrift = 0f, yaw = 0f, lastY = y0, recover = -1f; bool held = false, heldSeen = false; int k0 = car.Knocks;
            while (Time.time - th < 5.2f)
            {
                bool press = Time.time - th < 1.2f;
                if (press != held) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, press ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space) : new UnityEngine.InputSystem.LowLevel.KeyboardState()); held = press; }
                cmd = new Vector2(press ? 1f : 0f, press ? 0f : 0.3f); yield return null;
                if (press && GameInput.Held(GameAction.Jump)) heldSeen = true;
                var vel = rb.linearVelocity; vel.y = 0f; var f = car.transform.forward; f.y = 0f;
                float slip = vel.magnitude > 1f ? Vector3.Angle(f, vel) : 0f; maxSlip = Mathf.Max(maxSlip, slip); maxDrift = Mathf.Max(maxDrift, car.Drift);
                float y = car.transform.eulerAngles.y; yaw += Mathf.DeltaAngle(lastY, y); lastY = y;
                if (!press && recover < 0f && slip < 5f) recover = Time.time - th - 1.2f;
            }
            if (held) UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null; if (added) UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
            log.Append($"handbrake at {v0:0} km/h: Space read as the handbrake {(heldSeen ? "yes" : "NO")}, drift amount {maxDrift:0.00}, slip angle up to {maxSlip:0} deg, turned {Mathf.Abs(yaw):0} deg, grip back (slip under 5 deg) {(recover < 0 ? "not within 4 s" : recover.ToString("0.0") + " s after letting go")}, {Speed() * 3.6f:0} km/h at the end{(car.Knocks > k0 ? ", hit something" : "")}. ");
        }

        // 6. a held drift: 50 km/h, Space with right lock for 0.6 s, then counter-steer (left, half lock) and part throttle for 2.5 s
        yield return StartAt(0f);
        if (ok)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current; bool added = false;
            if (kb == null) { kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>(); added = true; }
            float t0 = Time.time; while (Speed() * 3.6f < 50f && Time.time - t0 < 20f) { cmd = new Vector2(Lane(), 1f); yield return null; }
            float v0 = Speed() * 3.6f, th = Time.time; var slips = new List<float>(); bool held = false; int k0 = car.Knocks; float maxSlip = 0f;
            while (Time.time - th < 3.1f)
            {
                float u = Time.time - th; bool press = u < 0.6f;
                if (press != held) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, press ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space) : new UnityEngine.InputSystem.LowLevel.KeyboardState()); held = press; }
                cmd = press ? new Vector2(1f, 0.3f) : new Vector2(-0.5f, 0.5f); yield return null;
                float sl = Slip(); maxSlip = Mathf.Max(maxSlip, sl); if (u > 1.0f) slips.Add(sl);
            }
            if (held) UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null; if (added) UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
            float avg = slips.Count > 0 ? slips.Average() : 0f, lo = slips.Count > 0 ? slips.Min() : 0f, hi = slips.Count > 0 ? slips.Max() : 0f;
            log.Append($"held drift from {v0:0} km/h (0.6 s handbrake, then counter-steer and part throttle): slip up to {maxSlip:0} deg, from 0.4 s after the handbrake {lo:0}-{hi:0} deg (mean {avg:0}), {Speed() * 3.6f:0} km/h at the end{(car.Knocks > k0 ? ", hit something" : "")}. ");
        }

        // 7. drift control: 3 m from the left kerb (17 m of road to the right), 45 km/h, Space held 2.4 s: right lock 0.4 s to start the slide,
        // into it (40% right) 0.8 s, counter-steer (40% left) 0.8 s, straight 0.4 s; then Space and the wheel let go for 1.5 s
        yield return StartAt(0f, 2f);
        if (ok)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current; bool added = false;
            if (kb == null) { kb = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>(); added = true; }
            float t0 = Time.time; while (Speed() * 3.6f < 45f && Time.time - t0 < 20f) { cmd = new Vector2(Lane(), 1f); yield return null; }
            float v0 = Speed() * 3.6f, th = Time.time, vRel = -1f, back = -1f, knockAt = -1f; bool held = false; int k0 = car.Knocks; string firstKnock = "";
            var intoS = new List<float>(); var counterS = new List<float>();
            while (Time.time - th < 3.9f)
            {
                float u = Time.time - th; bool press = u < 2.4f;
                if (press != held) { UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, press ? new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Space) : new UnityEngine.InputSystem.LowLevel.KeyboardState()); held = press; if (!press) vRel = Speed() * 3.6f; }
                cmd = new Vector2(u < 0.4f ? 1f : u < 1.2f ? 0.4f : u < 2.0f ? -0.4f : 0f, 0f); yield return null;
                float sl = Slip(); if (knockAt < 0f && car.Knocks > k0) { knockAt = u; firstKnock = $"{car.LastKnock} (slip {sl:0} deg, {Speed() * 3.6f:0} km/h, {Vector2.Dot(Pos() - pts[0], new Vector2(-d.y, d.x)):0.0} m left of the lane line)"; }
                if (knockAt < 0f) { if (u > 0.9f && u < 1.2f) intoS.Add(sl); if (u > 1.7f && u < 2.0f) counterS.Add(sl); if (!press && back < 0f && sl < 5f) back = u - 2.4f; }
            }
            if (held) UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null; if (added) UnityEngine.InputSystem.InputSystem.RemoveDevice(kb);
            string M(List<float> l) => l.Count > 0 ? $"{l.Average():0} deg" : "not reached (hit first)";
            log.Append($"drift control from {v0:0} km/h, Space held: slide angle steering into it {M(intoS)}, counter-steering {M(counterS)}; {(vRel < 0 ? "hit before letting go" : $"{vRel:0} km/h when let go")}, grip back {(back < 0 ? "not seen" : back.ToString("0.0") + " s after letting go")}{(knockAt >= 0f ? $", first touched {firstKnock} {knockAt:0.0} s in" : ", touched nothing")}. ");
        }

        DrivableCar.Autopilot = null; cmd = Vector2.zero; if (car.Seated) car.Leave();
        Application.targetFrameRate = was; QualitySettings.vSyncCount = vs;
        log.Append($"frame rate during the acceleration run {(frames > 0 ? frames / frameTime : 0f):0.0} fps");
        Check("KS-CARBASE", id, measured, log.ToString());
    }

    /// <summary>How many of the car's stops were for one of the people the case placed (their names are in the stop's description).</summary>
    /// <summary>Stops for the people the case placed, by identity: the stop's object belongs to one of them (Ishaan 2026-12-26, no name parsing).</summary>
    static int StopsFor(KesarCarBrain brain, List<KesarCitizen> placed)
    {
        int n = 0;
        foreach (var who in brain.StopForWho)
        {
            var cit = who is Component comp && comp ? comp.GetComponentInParent<KesarCitizen>() : null;
            if (cit != null && placed.Contains(cit)) n++;
        }
        return n;
    }

    /// <summary>
    /// KS-IMPACT (Ishaan 2026-12-26, the damage step): one kind of blow at 5, 20, 40, 60 and 100 km/h on Station Road, the car repaired
    /// between speeds. Kinds: head (square into a wall), offset (40% of the nose overlapping the wall), glance (a wall 15 degrees off the way
    /// it goes), side (a wall 1.2 m off the flank, driven into sideways), rear (reversing into the wall), wheel (a 0.3 m post in line with the
    /// front left wheel), car (into the flank of a parked copy of itself). Each blow must be read once by the damage authority, dent no
    /// panel 2.5 m or more from the blow by over 2 mm, stay finite, leave the cabin parts undented and every part on the car, never set it
    /// alight or blacken it, and leave it on its wheels (righted if it went over) with throttle and steering still working. Across the
    /// speeds the damage must grow (a glance dents less than the square blow at the same speed: the head results are kept for that).
    /// </summary>
    /// <summary>
    /// KS-ENTITY (Ishaan 2026-12-26, the architecture foundations): the player is PLY-000001; the starter car is VEH-000001 with its
    /// model, owner and condition kept apart (the condition is the damage authority's own state, not a copy); a copy of the car is not
    /// that vehicle; a person placed into a pooled body gets a lifetime never used before and the body is told to clear its state
    /// (NPC-006: nobody gets a permanent id).
    /// </summary>
    IEnumerator Entities()
    {
        const string id = "KS-ENTITY"; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        var player = FindAnyObjectByType<KesarPlayer>(); var me = player ? player.GetComponent<KesarEntity>() : null;
        Need(me && me.Id == KesarEntity.Player, $"the player is {(me ? me.Id.ToString() : "nobody")}");
        var v = KesarVehicle.ClaimStarter();
        Need(v && v.Id == KesarVehicle.StarterId, $"the starter is {(v ? v.Id.ToString() : "missing")}");
        if (v)
        {
            var dmg = v.GetComponent<VehicleDamage>();
            Need(v.Model == "Saloon" && v.Owner == KesarEntity.Player, $"model {v.Model}, owner {v.Owner}");
            Need(dmg && ReferenceEquals(v.Condition, dmg.State), "its condition is the damage authority's own state");
            var copy = Instantiate(v.gameObject); copy.name = "Copy (KS-ENTITY)"; yield return null;
            var cv = copy.GetComponent<KesarVehicle>(); var ce = copy.GetComponent<KesarEntity>();
            Need(!(cv && cv.Id.IsValid) && !KesarVehicle.IsBuiltStarter(copy.GetComponent<DrivableCar>()) && KesarVehicle.Starter == v, "a copy of the car is not VEH-000001");
            Need(ce == null || ce.Lifetime != v.Entity.Lifetime, "the copy has its own lifetime");
            Destroy(copy);
        }
        // a person placed into a pooled body (the hook recycles one out of view first): a new lifetime, and the body told to clear
        if (PlacePerson != null && KesarPeople.Instance)
        {
            uint most = 0; foreach (var c in KesarPeople.Live) { var e = KesarEntity.Of(c); if (e) most = Math.Max(most, e.Lifetime); }
            int renewed = 0; var watched = new List<KesarEntity>();
            foreach (var c in FindObjectsByType<KesarCitizen>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { var e = KesarEntity.Of(c, true); e.Renewed += _ => renewed++; watched.Add(e); }
            var at = car0Spot(); var placed = PlacePerson(at, 0f, "stand"); yield return null;
            var pe = placed ? KesarEntity.Of(placed) : null;
            Need(pe && pe.Lifetime > most && !pe.Id.IsValid, $"the placed person's lifetime {(pe ? pe.Lifetime : 0)} is new (highest before {most}) and has no permanent id");
            // the hook makes a new body only when nobody is free to take (everyone in view or held, 2026-12-27 at 104 C): a new body has
            // nothing to clear, so the reuse is then made for certain: the placed body back to the pool, and a person placed again
            string how = "a reused body";
            // a person's body is one of four types (from its seed): a type with no spare body makes a new one, which has nothing to clear.
            // Every body seen is watched, the placed one put back in its pool, and a person placed again, until a body is reused
            uint first = pe ? pe.Lifetime : 0; int tries = 0, fresh = 0; var lastPlaced = pe;
            while (renewed == 0 && lastPlaced && !watched.Contains(lastPlaced) && tries < 8)
            {
                fresh++; watched.Add(lastPlaced); lastPlaced.Renewed += _ => renewed++; KesarPeople.Instance.ClearPlaced(); yield return null;
                var again = PlacePerson(at, 0f, "stand"); yield return null; lastPlaced = again ? KesarEntity.Of(again) : null; tries++;
            }
            if (tries > 0)
            {
                how = $"{fresh} new bodies first (no spare of their type), then {(renewed > 0 ? "a reused one" : "none reused")} after {tries} more placings, lifetime {(lastPlaced ? lastPlaced.Lifetime : 0)}";
                Need(lastPlaced && lastPlaced.Lifetime > first, $"the later placing has a new lifetime ({(lastPlaced ? lastPlaced.Lifetime : 0)}, the first {first})");
            }
            Need(renewed > 0, $"its body was told to clear its state ({renewed} renewals; {how})");
            if (placed) ReleasePerson?.Invoke(placed);
        }
        else Need(false, "no person placing hook");
        Check(id, "stable ids: the player, the starter car (identity, model, owner, condition apart), a fresh lifetime for a reused body", ok, log.ToString());
        Vector3 car0Spot() { var c = KesarVehicle.Starter ? KesarVehicle.Starter.transform.position : player.transform.position; return WorldStreamer.ToTrue(c + Vector3.right * 4f); }
    }

    /// <summary>
    /// KS-DAMAGE (Ishaan 2026-12-26, lane G integration): with the combat switch on for this check only (KesarCombatRules.active, off in
    /// play until PT-1b), a person placed standing on Station Road. A real car driven through them at 20 km/h hurts them exactly once;
    /// the same impact offered every frame for 2 s (steady contact) hurts once; separate impacts each hurt; each pellet of a shot hurts;
    /// a gun hit straight into Health passes the same decision; the player walking into them does nothing; a renewed body (a recycled
    /// walker) is whole with nothing remembered; and a body with no gate (an arena's) takes a repeated attack as before.
    /// </summary>
    IEnumerator DamageChecks()
    {
        const string id = "KS-DAMAGE"; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        var was = KesarCombatRules.Override; KesarCombatRules.Override = new KesarCombatRules.Doc { active = true };
        KesarHitTarget target = null; Health h = null; KesarCitizen person = null;
        try
        {
            var v = KesarVehicle.ClaimStarter(); var car = v ? v.GetComponent<DrivableCar>() : null; var st = WorldStreamer.Instance;
            if (!car || !st || PlacePerson == null) { Need(false, "no car, streamer or person placing"); yield break; }
            if (car.Seated) { car.Leave(); yield return Wait(3f); }
            var pts = Stretch("station", false, -4560, -4300, out var d, out var left);
            Vector3 T(Vector2 q) => new Vector3(q.x, 0f, q.y); float Yaw(Vector2 dv) => Mathf.Atan2(dv.x, dv.y) * Mathf.Rad2Deg;
            var pe = _s.Place(T(pts[0] - left * 8f) + Vector3.up * 200f, Yaw(d), false); while (pe.MoveNext()) yield return pe.Current; yield return Wait(1.5f);
            // facing away and deaf: someone who never sees or hears the car (one facing it steps aside, NPC-011, as the run of 2026-12-27 showed)
            person = PlacePerson(T(pts[0] + d * 30f), Yaw(d), "face-away-deaf"); yield return Wait(1f);
            if (!person) { Need(false, "nobody placed"); yield break; }
            target = KesarHitTarget.Attach(person.gameObject, KesarBodyRole.Civilian); h = target.Health;
            Need(h != null && ReferenceEquals(h.gate, target), "the person's Health has the damage decision as its gate");
            var vs = car.GetComponent<VehicleStrike>();
            Need(vs != null && !VehicleStrike.LegacyDamage, $"the car's VehicleStrike {(vs ? "is there" : "MISSING")} and the arenas' car damage is {(VehicleStrike.LegacyDamage ? "STILL ON" : "off")} in Kesar");

            // A. a real car through them at 20 km/h (people and cars pass through each other: the car does not stop)
            // the car on the person's own line, 12 m behind them (the placing hook stands people on the pavement, from their walk graph:
            // the first run, 2026-12-27, started the car on the road's line and it passed them 3.3 m away)
            var rb = car.Body; var fwd3 = new Vector3(d.x, 0f, d.y); var start = person.transform.position - fwd3 * 12f; float gy = GroundBelow(start + Vector3.up * 400f, rb, 800f);
            if (float.IsNegativeInfinity(gy)) gy = person.transform.position.y;
            rb.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(start.x, gy + 0.5f, start.z), Quaternion.Euler(0f, Yaw(d), 0f)); Physics.SyncTransforms(); rb.isKinematic = false;
            foreach (var wc in new[] { car.frontLeft, car.frontRight, car.rearLeft, car.rearRight }) if (wc) wc.brakeTorque = 0f;   // a parked car's brakes (see KS-CRASH)
            float hp0 = h.Current; int hurts0 = target.Hurts, blows0 = target.Blows, met0 = vs.KesarMet;
            car.aiDriver = () => new Vector2(0f, car.ForwardSpeed < 20f / 3.6f ? 0.7f : 0f);
            float closest = float.MaxValue, top = 0f; var p0 = car.transform.position;
            float t0 = Time.time; while (Time.time - t0 < 12f && Vector3.Dot(car.transform.position - person.transform.position, car.transform.forward) < 6f)
            { yield return new WaitForFixedUpdate(); closest = Mathf.Min(closest, Vector3.ProjectOnPlane(car.transform.position - person.transform.position, Vector3.up).magnitude); top = Mathf.Max(top, car.ForwardSpeed); }
            car.aiDriver = () => new Vector2(0f, -1f); yield return Wait(2f); car.aiDriver = null;
            int carHurts = target.Hurts - hurts0;
            string layers = string.Join(",", person.GetComponentsInChildren<Collider>(true).Select(c => $"{LayerMask.LayerToName(c.gameObject.layer)}{(c.enabled ? "" : "(off)")}{(c.isTrigger ? "(trigger)" : "")}").Distinct());
            Need(carHurts == 1, $"the car at 20 km/h hurt them {carHurts} time(s) ({hp0:0} -> {h.Current:0} health, {target.Blows - blows0} blows, {target.Repeats} repeats refused; the car drove {(car.transform.position - p0).magnitude:0.0} m, top {top * 3.6f:0} km/h, closest {closest:0.00} m to them; their colliders {layers}; withheld {vs.Withheld}, met through the registry {vs.KesarMet - met0})");
            // the body under the blow (PT-1b Build A): knocked down limp, thrown along the car's way, then up again and walking from where it lay
            var bp = person.GetComponent<KesarBodyPhysics>(); var hipsT = person.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.EndsWith("Hips"));
            if (bp != null)
            {
                float tw = Time.time; while (Time.time - tw < 10f && (bp.Limp || target.Phase != KesarReactionPhase.Standing)) yield return null;
                var walkerBack = person.GetComponent<KesarCitizen>(); bool animOn = walkerBack != null && walkerBack.animator != null && walkerBack.animator.enabled;
                Need(bp.Falls >= 1 && bp.Standings >= 1 && !bp.Limp && animOn, $"the car's blow knocked them down {bp.Falls} time(s) and they stood again {bp.Standings} time(s) ({target.State.Falls} falls, {target.State.GetUps} get-ups in the timeline; now {target.Phase}, animator {(animOn ? "on" : "OFF")}, hips at {(hipsT ? (hipsT.position - person.transform.position).magnitude : -1f):0.00} m from the root)");
            }
            else Need(false, "no body physics on the person (KesarBodyPhysics not attached with the hit target)");
            h.ResetHealth(); target.ResetForReuse(); yield return Wait(0.5f);

            // B. steady contact: the same impact every frame for 2 s
            int hb = target.Hurts; var ev = new KesarHitEvent { kind = KesarHitKind.Vehicle, instigator = car.gameObject, target = target, point = person.transform.position, direction = car.transform.forward, speed = 4f, attack = DamageAttacks.Next() };
            t0 = Time.time; while (Time.time - t0 < 2f) { var e = ev; KesarHits.Raise(ref e); yield return null; }
            Need(target.Hurts - hb == 1, $"one impact held for 2 s hurt {target.Hurts - hb} time(s)");
            // C. separate impacts
            hb = target.Hurts; for (int i = 0; i < 3; i++) { var e = ev; e.attack = DamageAttacks.Next(); KesarHits.Raise(ref e); yield return Wait(0.3f); }
            Need(target.Hurts - hb == 3, $"3 separate impacts hurt {target.Hurts - hb} time(s)");
            h.ResetHealth(); target.ResetForReuse();
            // D. a gun's hits straight into Health (the desert path): each pellet once, a repeated pellet refused, the same decision
            float before = h.Current; var info = new DamageInfo(10f, person.transform.position, Vector3.back, Vector3.forward, car.gameObject);
            int dealt = 0; for (int i = 0; i < 4; i++) { var p2 = info; p2.attack = DamageAttacks.Next(); if (h.ApplyDamage(p2) > 0f) dealt++; }
            var rep = info; rep.attack = DamageAttacks.Next(); h.ApplyDamage(rep); bool repeated = h.ApplyDamage(rep) > 0f;
            Need(dealt == 4 && !repeated && Mathf.Abs(before - h.Current - 50f) < 0.01f, $"4 pellets {dealt} hurt, the repeated pellet {(repeated ? "HURT AGAIN" : "refused")}, {before - h.Current:0} health taken (50 sent)");
            h.ResetHealth(); target.ResetForReuse(); yield return Wait(0.3f);
            // E. the player walks into them for 2 s: ordinary contact, no damage
            var cc = _m ? _m.GetComponent<CharacterController>() : null; hb = target.Hurts; int bb = target.Blows; float hpw = h.Current;
            if (cc)
            {
                var near = person.transform.position - person.transform.forward * 3f; _m.transform.position = near + Vector3.up * 0.1f; Physics.SyncTransforms();
                t0 = Time.time; while (Time.time - t0 < 2f) { var to = person.transform.position - _m.transform.position; to.y = 0f; cc.Move(to.normalized * 1.4f * Time.deltaTime + Vector3.down * 0.05f); yield return null; }
                Need(target.Hurts == hb && target.Blows == bb && Mathf.Approximately(h.Current, hpw), $"walking into them: {target.Hurts - hb} hurts, {target.Blows - bb} blows, health {hpw:0} -> {h.Current:0}");
            }
            else Need(false, "no player controller to walk");
            // F. a recycled body: hurt, then renewed as a pooled body is for its next person
            var hit = ev; hit.attack = DamageAttacks.Next(); hit.speed = 6f; KesarHits.Raise(ref hit); float hurtHp = h.Current; uint life0 = target.Lifetime;
            KesarEntity.Of(person).Renew(); yield return null;
            Need(h.Current >= h.maxHealth - 0.01f && target.Hurts == 0 && target.Phase == KesarReactionPhase.Standing && target.Lifetime != life0, $"renewed: health {hurtHp:0} -> {h.Current:0}, hurts {target.Hurts}, {target.Phase}, lifetime {life0} -> {target.Lifetime}");
            var again = hit; bool sameAttackHurtsNewPerson = KesarHits.Raise(ref again).harmful;
            Need(sameAttackHurtsNewPerson, "the old attack number means nothing to the new person (a new lifetime)");
            // G. an arena body (no gate): a repeated attack still lands, as it always has
            var arena = new GameObject("Arena body (KS-DAMAGE)"); var ah = arena.AddComponent<Health>(); yield return null;
            var ai = new DamageInfo(5f, arena.transform.position, Vector3.up, Vector3.down, null) { attack = 42 }; ah.ApplyDamage(ai); ah.ApplyDamage(ai);
            Need(Mathf.Abs(ah.maxHealth - ah.Current - 10f) < 0.01f && ah.gate == null, $"an arena body took the repeated attack twice ({ah.maxHealth - ah.Current:0} of 10), no gate");
            Destroy(arena);
        }
        finally
        {
            KesarCombatRules.Override = was;
            if (target) Destroy(target); if (h) Destroy(h);
            if (person) ReleasePerson?.Invoke(person);
            Check(id, "one decision before health changes; one impact hurts once; separate impacts and pellets count; contact harmless; a reused body starts whole; arenas unchanged", ok, log.ToString());
        }
    }

    IEnumerator Impacts(string kind, int fps = 0)
    {
        // at a set frame rate (15/30 fps, the phone's and a slow PC's): the physics step stays fixed, only the frames between change
        int was = Application.targetFrameRate, vs = QualitySettings.vSyncCount; if (fps > 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps; }
        try { var e = ImpactsAt(kind, fps); while (e.MoveNext()) yield return e.Current; }
        finally { if (fps > 0) { Application.targetFrameRate = was; QualitySettings.vSyncCount = vs; } }
    }

    IEnumerator ImpactsAt(string kind, int fps)
    {
        string id = "KS-IMPACT-" + kind + (fps > 0 ? $" {fps} fps" : ""); var car = FindAnyObjectByType<DrivableCar>(); var st = WorldStreamer.Instance;
        foreach (var c in FindObjectsByType<DrivableCar>(FindObjectsSortMode.None)) if (KesarVehicle.IsBuiltStarter(c)) car = c;
        if (!car || !st) { Check(id, kind, false, "no car or streamer"); yield break; }
        if (car.Seated) { car.Leave(); yield return Wait(3f); }
        var look = car.GetComponent<CarLook>(); var dents = car.GetComponent<CarDents>(); var dmg = car.GetComponent<VehicleDamage>(); var wreck = car.GetComponent<CarWreck>(); var rb = car.Body;
        if (!dmg) { Check(id, kind, false, "no damage authority on the car"); yield break; }
        var pts = Stretch("station", false, -4560, -4300, out var d, out var left);
        Vector3 T(Vector2 q) => new Vector3(q.x, 0f, q.y); float Yaw(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        var pe = _s.Place(T(pts[0] - left * 8f) + Vector3.up * 200f, Yaw(d), false); while (pe.MoveNext()) yield return pe.Current; yield return Wait(1.5f);
        var at = WorldStreamer.ToLocal(T(pts[0])); float gy = GroundBelow(at + Vector3.up * 400f, rb, 800f);
        if (float.IsNegativeInfinity(gy)) { Check(id, kind, false, "no ground at the start"); yield break; }
        Vector3 fwd = new Vector3(d.x, 0f, d.y), side = new Vector3(left.x, 0f, left.y);
        float halfW = KesarVehicles.SizeOf(car).x, halfL = KesarVehicles.SizeOf(car).y;
        bool ok = true; var log = new System.Text.StringBuilder(); float lastTotal = -1f, lastDent = -1f;
        Vector3 Own(Vector3 w) => Quaternion.Inverse(car.transform.rotation) * (w - car.transform.position);    // in the car's frame (rotation only)
        if (kind == "head")
        {   // what the car is made of for collisions: where the blow lands depends on it
            var cols = new System.Text.StringBuilder();
            foreach (var c in car.GetComponentsInChildren<Collider>()) if (!c.isTrigger && !(c is WheelCollider) && c.enabled) { var b = c.bounds; var m = Own(b.center); cols.Append($"{c.name} ({c.GetType().Name}) at x {m.x:0.00} z {m.z:0.00} y {m.y:0.00}, {b.size.x:0.00}x{b.size.z:0.00}x{b.size.y:0.00}; "); }
            log.Append($"colliders: {cols}");
        }
        GameObject other = null;
        var speeds = new List<float> { 5f, 20f, 40f, 60f, 100f }; int retries = 0;
        for (int si = 0; si < speeds.Count; si++)
        {
            float kmh = speeds[si];
            dmg.Repair(); if (other) Destroy(other);
            float speed = kmh / 3.6f; bool rear = kind == "rear", sideways = kind == "side";
            Vector3 travel = sideways ? side : fwd; Quaternion carRot = Quaternion.LookRotation(rear ? -fwd : fwd, Vector3.up);
            Vector3 start = new Vector3(at.x, gy + 0.6f, at.z);
            // what it hits
            GameObject target; float gap = sideways ? halfW + 1.2f + halfL : 14f;
            DrivableCar mover = car;                                 // the car that is driven into the blow: this one, or for "side" the one that rams it
            if (sideways)
            {   // a T-bone: a copy of the car (no skin) driven square into the parked car's left flank
                other = Instantiate(car.gameObject); other.name = "Ramming car (KS-IMPACT)"; foreach (var skin in other.GetComponents<SaloonSkin>()) Destroy(skin);
                target = other; mover = other.GetComponent<DrivableCar>();
                var orb = other.GetComponent<Rigidbody>(); orb.isKinematic = true;
                other.transform.SetPositionAndRotation(start + side * gap, Quaternion.LookRotation(-side, Vector3.up)); Physics.SyncTransforms();
                car.PlaceParked(start, carRot); float tp = Time.realtimeSinceStartup; while (!car.Settled && Time.realtimeSinceStartup - tp < 8f) yield return null;
                travel = -side; orb.isKinematic = false;
            }
            else if (kind == "car")
            {
                other = Instantiate(car.gameObject); other.name = "Struck car (KS-IMPACT)"; foreach (var skin in other.GetComponents<SaloonSkin>()) Destroy(skin);
                target = other; var ocar = other.GetComponent<DrivableCar>();
                ocar.PlaceParked(start + travel * (gap + halfW) + Vector3.up * 0.1f, Quaternion.LookRotation(side, Vector3.up));
                float tw = Time.realtimeSinceStartup; while (!ocar.Settled && Time.realtimeSinceStartup - tw < 6f) yield return null;
            }
            else
            {
                target = GameObject.CreatePrimitive(kind == "wheel" ? PrimitiveType.Cylinder : PrimitiveType.Cube); target.name = "Impact test " + kind;
                target.AddComponent<Rigidbody>().isKinematic = true;
                if (kind == "wheel")
                {   // a post in line with the front left wheel (left of the car's own frame), 0.3 m across and 1 m high
                    var wl = car.frontLeft ? Quaternion.Inverse(car.transform.rotation) * (car.frontLeft.transform.position - car.transform.position) : new Vector3(-halfW + 0.2f, 0f, 0f);
                    target.transform.localScale = new Vector3(0.3f, 0.5f, 0.3f);
                    target.transform.position = start + travel * gap + carRot * new Vector3(wl.x, 0f, 0f) + Vector3.up * 0.0f;
                }
                else
                {
                    // the side blow is a car-sized barrier driven into the parked car's flank (a T-bone): a car shoved sideways on its own tyres
                    // trips over them, and that was what the first run measured. The glance wall is 30 m long, so its end never meets the nose.
                    target.transform.localScale = sideways ? new Vector3(4.4f, 1.3f, 1.5f) : new Vector3(kind == "glance" ? 30f : 8f, 3f, 1f);
                    Vector3 pos = start + travel * gap + Vector3.up * (sideways ? 0.75f : 1.0f); var rot = Quaternion.LookRotation(travel, Vector3.up);
                    if (kind == "glance") rot *= Quaternion.Euler(0f, 75f, 0f);                                   // the face 15 degrees off the way the car goes
                    if (kind == "offset") pos += carRot * Vector3.right * (4f + halfW * 2f * 0.5f - halfW * 2f * 0.4f);   // overlapping 40% of the nose (right side)
                    target.transform.SetPositionAndRotation(pos, rot);
                }
            }
            if (!sideways) { rb.isKinematic = true; car.transform.SetPositionAndRotation(start, carRot); Physics.SyncTransforms(); rb.isKinematic = false; }
            // a driver at the wheel who lifts off: no throttle, no brake (unseated, a car ran with its parking brake on, skidded at the first
            // touch and parked itself the moment it slowed, which is what made the first two runs' offset and glance results noise)
            var mrb = mover.Body; mover.aiDriver = () => Vector2.zero; mrb.isKinematic = false; mrb.linearVelocity = travel * speed; mrb.angularVelocity = Vector3.zero;
            int blows0 = dmg.Blows, scrapes0 = dmg.Scrapes, knocks0 = car.Knocks;
            // every collision in the window: the hardest is the one reported, every blow's point (in the car's frame) bounds "local"
            VehicleDamage.Impact worstHit = default; bool any = false; Vector3 worstLocal = Vector3.zero; var blowLocal = new List<Vector3>();
            bool touched = false;
            System.Action<VehicleDamage.Impact> onHit = h => { if (target && h.struckCollider && h.struckCollider.transform.IsChildOf(target.transform)) touched = true; if (!h.scrape) blowLocal.Add(car.transform.InverseTransformPoint(h.point)); if (!any || h.severity > worstHit.severity) { worstHit = h; any = true; worstLocal = Own(h.point); } };
            dmg.Impacted += onHit;
            // the speed is held only until the car first touches anything (a glance only scrapes: held on, it shoved the car into the wall)
            float t0 = Time.time; float hold = Mathf.Max(0.6f, (gap + 1f) / Mathf.Max(1f, speed));
            float touchedAt = -1f;
            while (Time.time - t0 < hold + 2.5f)
            {
                if (touched && touchedAt < 0f) touchedAt = Time.time;
                if (Time.time - t0 < hold && !touched) mrb.linearVelocity = travel * speed + Vector3.up * mrb.linearVelocity.y;   // until it meets the test object itself
                yield return new WaitForFixedUpdate();
            }
            yield return Wait(0.5f);
            dmg.Impacted -= onHit; mover.aiDriver = null;
            if (any && hit_is_person(worstHit) && retries < 3)
            {
                retries++; log.Append($"{kmh:0} km/h: a passer-by ({worstHit.struck}) walked into the test, run again; ");
                if (target) Destroy(target); if (other) Destroy(other); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                if (!sideways) car.PlaceParked(start, carRot); float tr = Time.realtimeSinceStartup; while (!car.Settled && Time.realtimeSinceStartup - tr < 8f) yield return null;
                yield return Wait(3f); si--; continue;
            }
            bool blow = dmg.Blows > blows0; var hit = worstHit;
            var blowWorld = new List<Vector3>(); foreach (var q in blowLocal) blowWorld.Add(car.transform.TransformPoint(q));
            bool fin = true; float most = dents ? dents.MostDisplaced(out fin, out _) : 0f;
            float far = dents && blowWorld.Count > 0 ? dents.MostDisplacedAway(blowWorld, 2.5f) : most;
            bool cell = false; foreach (var n in dents ? dents.DentedNames() : Enumerable.Empty<string>()) { var l = n.ToLowerInvariant(); if (l.Contains("interior") || l.Contains("seat") || l.Contains("steer") || l.Contains("glass")) cell = true; }
            var box = new Bounds(car.transform.position, Vector3.zero); foreach (var c in car.GetComponentsInChildren<Collider>()) if (!c.isTrigger) box.Encapsulate(c.bounds); box.Expand(1f);
            bool partsOn = true; if (look && look.model) foreach (var r in look.model.GetComponentsInChildren<Renderer>()) if (r.enabled && !box.Contains(r.bounds.center)) partsOn = false;
            bool fire = wreck && (wreck.Burning || wreck.Burnt);
            float total = dmg.Total; string state = dmg.Describe();      // read now, before the drive afterwards can add anything
            string struckState = other && other.TryGetComponent<VehicleDamage>(out var od) ? $", the struck car: {od.Describe()}" : "";
            if (target) Destroy(target); if (other) Destroy(other);
            // back on its wheels, settled, then backing away with the wheel turned (the road it came along is clear)
            float up = Vector3.Dot(car.transform.up, Vector3.up); rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            if (up < 0.8f) car.PlaceParked(car.transform.position + Vector3.up * 1f, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized, Vector3.up));
            else car.PlaceParked(car.transform.position, car.transform.rotation);
            float ts = Time.realtimeSinceStartup; while (!car.Settled && Time.realtimeSinceStartup - ts < 8f) yield return null; yield return Wait(0.3f);
            var g = TyreGaps(car); bool onRoad = car.Settled && g.on == 4 && Mathf.Abs(g.worst) <= 0.03f;
            float yaw0 = car.transform.eulerAngles.y; var p0 = car.transform.position;
            var holding = new HashSet<string>(); System.Action<VehicleDamage.Impact> onHold = h => holding.Add(h.struck);
            dmg.Impacted += onHold;
            car.aiDriver = () => new Vector2(0.6f, -0.8f); yield return Wait(2.5f); car.aiDriver = null;
            dmg.Impacted -= onHold;
            string backing = $"kinematic {rb.isKinematic}, speed {rb.linearVelocity.magnitude:0.0} m/s{(holding.Count > 0 ? ", touching " + string.Join("/", holding) : "")}";
            float moved = (car.transform.position - p0).magnitude, turned = Mathf.Abs(Mathf.DeltaAngle(yaw0, car.transform.eulerAngles.y)); bool drives = moved > 2f && turned > 5f;
            rb.linearVelocity = Vector3.zero;
            bool grows = kmh <= 5f || (total >= lastTotal - 0.001f && most >= lastDent - 0.002f);
            bool expectBlow = kmh >= 20f && kind != "glance";
            bool good = (blow || !expectBlow) && far <= 0.002f && fin && !cell && partsOn && !fire && onRoad && drives && grows && (kmh > 5f || most < 0.01f);
            if (kind == "glance" && kmh >= 40f && _headDent.TryGetValue(kmh, out float hd) && most >= hd) good = false;   // a glance dents less than the square blow
            // an offset blow (40% of the nose, on its right) stays on the struck side: the right lamp takes more than the left, the left fender none
            if (kind == "offset" && kmh >= 20f && (dmg.State[VehicleDamage.Part.HeadlightR] <= dmg.State[VehicleDamage.Part.HeadlightL] || dmg.State[VehicleDamage.Part.FenderFL] > 0.001f)) good = false;
            if (kind == "head") _headDent[kmh] = most;
            if (!good) ok = false; lastTotal = total; lastDent = most;
            var hq = worstLocal;
            log.Append($"{kmh:0} km/h: {(good ? "ok" : "FAIL")}, {(any ? $"hardest {(hit.scrape ? "scrape" : "blow")} {hit.severity:0.0} m/s at the {hit.zone} [car frame x {hq.x:0.00} z {hq.z:0.00} y {hq.y:0.00}, {hit.spread:0.00} m across] (closing {hit.closing:0.0}, sliding {hit.sliding:0.0}, {hit.struck} x{hit.struckFactor:0.00})" : "touched nothing")}, {(blow ? "" : "no blow, ")}dent {most * 100f:0.0} cm, 2.5 m from every blow {far * 1000f:0.0} mm, {state}; damage total {total:0.00}{(fire ? ", ON FIRE" : "")}{(partsOn ? "" : ", PART OFF THE CAR")}{(cell ? ", CABIN DENTED" : "")}, upright {up:0.00}, wheels {(onRoad ? "on the road" : "NOT on the road: " + g.text)}, then backed {moved:0.0} m turning {turned:0} deg{(drives ? "" : " (" + backing + ")")}{struckState}. ");
        }
        if (other) Destroy(other);
        dmg.Repair();
        Check(id, $"{kind} impacts at 5-100 km/h: read once, local, finite, growing with speed, no fire, no part off, cabin undented, on its wheels and drivable after", ok, log.ToString());
    }
    static bool hit_is_person(VehicleDamage.Impact h) => h.struckCollider && h.struckCollider.GetComponentInParent<KesarCitizen>() != null;
    readonly Dictionary<float, float> _headDent = new Dictionary<float, float>();     // the head blow's dent by speed, for the glance

    IEnumerator Crash(string kind)
    {
        string id = "KS-CRASH-" + kind; var car = FindAnyObjectByType<DrivableCar>(); var st = WorldStreamer.Instance;
        if (!car || !st) { Check(id, kind, false, "no car or streamer"); yield break; }
        if (car.Seated) { car.Leave(); yield return Wait(3f); }
        var look = car.GetComponent<CarLook>(); var dents = car.GetComponent<CarDents>();
        var pts = Stretch("station", false, -4520, -4300, out var d, out var left);
        Vector3 T(Vector2 q) => new Vector3(q.x, 0f, q.y); float Yaw(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        var pe = _s.Place(T(pts[0] - left * 8f) + Vector3.up * 200f, Yaw(d), false); while (pe.MoveNext()) yield return pe.Current; yield return Wait(1.5f);
        var rb = car.Body; var at = WorldStreamer.ToLocal(T(pts[0])); float gy = GroundBelow(at + Vector3.up * 400f, rb, 800f);
        if (float.IsNegativeInfinity(gy)) { Check(id, kind, false, "no ground at the start"); yield break; }
        Vector3 fwd = new Vector3(d.x, 0f, d.y), side = new Vector3(left.x, 0f, left.y);
        // a solid test wall, 8 x 3 x 1 m, 14 m along the road (on its own object, not part of the town)
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.name = "Crash test wall"; wall.transform.localScale = new Vector3(8f, 3f, 1f);
        var wallBody = wall.AddComponent<Rigidbody>(); wallBody.isKinematic = true;
        int hits = kind == "repeat" ? 3 : kind == "multi" ? 2 : 1; float worst = 0f; bool finite = true, cellDented = false, partsOn = true, drives = true; string detail = "";
        // Codex's gaps (Ishaan 2026-12-25): a crash check must also show the crash happened and dented where it hit
        bool happened = true, dentedThere = true, farKept = true, wantDent = kind != "roll";
        for (int h = 0; h < hits; h++)
        {
            bool rear = kind == "rear" || (kind == "multi" && h == 1), sideways = kind == "side", roll = kind == "roll";
            float speed = rear ? 25f / 3.6f : sideways ? 30f / 3.6f : 50f / 3.6f;
            Vector3 travel = sideways ? side : fwd;                          // the way the car moves
            Quaternion carRot = Quaternion.LookRotation(rear ? -fwd : fwd, Vector3.up);   // reversing: the car faces away from the wall
            Vector3 start = new Vector3(at.x, gy + 0.5f, at.z);
            // sideways the wall is 1.2 m off the flank: the velocity is held only 0.6 s, and a car pushed sideways 14 m tripped on its tyres and
            // rolled before it got there (656afc50: NO KNOCK, the 11.9 cm dent was from the ground), so the "side" case never met the wall
            Vector3 wallAt = start + travel * (sideways ? KesarVehicles.SizeOf(car).x + 1.2f + 0.5f : 14f) + Vector3.up * 1.0f;
            wall.transform.SetPositionAndRotation(wallAt, Quaternion.LookRotation(travel, Vector3.up) * (kind == "corner" ? Quaternion.Euler(0f, 45f, 0f) : Quaternion.identity));
            rb.isKinematic = true;
            if (roll) car.transform.SetPositionAndRotation(start + travel * 6f + Vector3.up * 2.5f, carRot * Quaternion.Euler(0f, 0f, 180f));
            else car.transform.SetPositionAndRotation(start, carRot);
            // a moving car, its brakes off: since ITEM-006 a continued car is parked first, and a parked car settles with its brakes on
            // (DrivableCar.SettleParked), which stopped the 25 km/h reversing hit 7 m short of the wall (2026-12-27); before, every later
            // process began with a car never parked, brakes off: this puts back what the check measured then
            foreach (var wc in new[] { car.frontLeft, car.frontRight, car.rearLeft, car.rearRight }) if (wc) wc.brakeTorque = 0f;
            Physics.SyncTransforms(); rb.isKinematic = false; rb.linearVelocity = roll ? Vector3.zero : travel * speed; rb.angularVelocity = Vector3.zero;
            int knocks0 = car.Knocks, dents0 = dents ? dents.Dents : 0; string startState = $"settled {car.Settled} ({car.SettleReport})"; float went0 = 0f; var p0 = car.transform.position;
            float t0 = Time.time; while (Time.time - t0 < 3f) { if (!roll && Time.time - t0 < 0.6f) rb.linearVelocity = travel * speed + Vector3.up * rb.linearVelocity.y; yield return new WaitForFixedUpdate(); if (Time.time - t0 < 1.2f) went0 = (car.transform.position - p0).magnitude; }
            if (!roll) detail += $"[start {startState}, {went0:0.0} m in 1.2 s, kinematic {rb.isKinematic}] ";
            yield return Wait(1f);
            bool hit = car.Knocks > knocks0, dentNew = dents && dents.Dents > dents0;
            float near = dentNew ? dents.MostDisplacedAround(dents.LastPoint, 0f, 1.5f) : 0f, far = dentNew && h == 0 ? dents.MostDisplacedAround(dents.LastPoint, 2.5f, 99f) : 0f;
            if (!roll && (!hit || car.LastKnockSpeed < speed * 0.5f)) happened = false;        // into the wall at about the speed sent
            if (wantDent && (!dentNew || near < 0.005f)) dentedThere = false;                   // a real dent, within 1.5 m of the blow
            if (far > 0.002f) farKept = false;                                                  // panels 2.5 m and more away untouched
            detail += $"hit {h + 1}: {(hit ? $"wall met at {car.LastKnockSpeed:0.0} m/s (sent {speed:0.0})" : "NO KNOCK")}, dent {(dentNew ? $"{near * 100f:0.0} cm within 1.5 m of the blow, {far * 1000f:0.0} mm beyond 2.5 m" : "NONE")}; ";
        }
        float CheckState(string when)
        {
            bool fin = true; int meshes = 0; float most = dents ? dents.MostDisplaced(out fin, out meshes) : 0f; if (!fin) finite = false;
            foreach (var n in dents ? dents.DentedNames() : Enumerable.Empty<string>()) { var l = n.ToLowerInvariant(); if (l.Contains("interior") || l.Contains("seat") || l.Contains("steer") || l.Contains("glass")) cellDented = true; }
            var box = new Bounds(car.transform.position, Vector3.zero); foreach (var c in car.GetComponentsInChildren<Collider>()) if (!c.isTrigger) box.Encapsulate(c.bounds);
            box.Expand(1.0f);   // 0.5 m each way
            string off = "";
            if (look && look.model) foreach (var r in look.model.GetComponentsInChildren<Renderer>()) if (r.enabled && !box.Contains(r.bounds.center)) { partsOn = false; off += $" {r.name} {(r.bounds.center - box.ClosestPoint(r.bounds.center)).magnitude:0.0} m off;"; }
            detail += $"{when}: most dented {most * 100f:0.0} cm, dented meshes {(dents ? string.Join("/", dents.DentedNames()) : "none")}{(off.Length > 0 ? ", OFF THE CAR:" + off : "")}; ";
            return most;
        }
        worst = CheckState("after the crash");
        UnityEngine.Object.Destroy(wall);
        // the same after an origin shift (streaming), then it still drives: 2 s of throttle moves it
        st.ShiftOrigin(car.transform.position); yield return new WaitForFixedUpdate(); yield return null;
        worst = Mathf.Max(worst, CheckState("after an origin shift"));
        float upright = Vector3.Dot(car.transform.up, Vector3.up); detail += $"upright {upright:0.00}; ";
        if (upright < 0.8f) { rb.isKinematic = true; car.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized, Vector3.up); car.transform.position += Vector3.up * 1f; Physics.SyncTransforms(); rb.isKinematic = false; yield return Wait(1.5f); }
        var from = car.transform.position; car.aiDriver = () => new Vector2(0f, 1f); yield return Wait(2f); car.aiDriver = null;
        float went = (car.transform.position - from).magnitude; drives = went > 1f;
        // in, the view switched both ways, out: the damaged car is still a car to use
        bool used = false; car.Body.linearVelocity = Vector3.zero; yield return Wait(1f);
        car.Enter(); float tIn = Time.time; while (!car.Seated && Time.time - tIn < 8f) yield return null;
        if (car.Seated)
        {
            car.SetChaseView(true); yield return Wait(1f); bool chased = car.ChaseView; car.SetChaseView(false); yield return Wait(0.5f); bool seat = !car.ChaseView;
            CheckState("seated, after the view switch");
            car.Leave(); float tOut = Time.time; while (DrivableCar.Driving == car && Time.time - tOut < 10f) yield return null;
            used = chased && seat && DrivableCar.Driving != car;
            detail += $"in, chase view {chased}, seat view {seat}, out {DrivableCar.Driving != car}; ";
        }
        else detail += "could NOT get in; ";
        float cap = dents ? dents.maxTotal : 0f;
        Check(id, $"{kind}: a real crash into the wall dents the mirrored car where it hit and nowhere else (no dent past {cap * 100f:0} cm, finite, passenger cell untouched, every part on the car, also after an origin shift); it drives on, takes a driver, switches view and lets them out",
              worst <= cap + 0.01f && finite && !cellDented && partsOn && drives && happened && dentedThere && farKept && used,
              $"mirrored {(look && look.mirrored)}, {detail}finite {finite}, cell dented {cellDented}, drove {went:0.0} m in 2 s");
    }

    IEnumerator CarCase(string name)
    {
        string id = "KS-CAR-" + name; var car = FindAnyObjectByType<DrivableCar>(); var st = WorldStreamer.Instance;
        if (!car || !st) { Check(id, name, false, "no car or streamer"); yield break; }
        if (PlacePerson == null && name != "two-cars") { Check(id, name, false, "no person placing hook yet (workstream C, KesarSaveStage.PlacePerson): not run"); yield break; }
        if (car.Seated) { car.Leave(); yield return Wait(3f); }
        Vector2 d, left; List<Vector2> pts; var people = new List<(Vector3 at, float yaw, string mode, float when)>(); float hornWant = -1f;
        Vector3 T(Vector2 p) => new Vector3(p.x, 0f, p.y); float Yaw(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
        switch (name)
        {
            case "still": pts = Stretch("pol", false, 1000, 1200, out d, out left); people.Add((T(pts[0] + d * 90f), Yaw(-d), "stand", 0)); break;
            case "several": pts = Stretch("pol", false, 1000, 1200, out d, out left); for (int k = 0; k < 4; k++) people.Add((T(pts[0] + d * (88f + k * 0.8f) + left * (-1.5f + k)), Yaw(-d), "stand", 0)); break;
            case "crossing": pts = Stretch("vav", false, -4560, -4380, out d, out left); people.Add((T(pts[0] + d * 70f + left * 4f), Yaw(-left), "cross", 48f)); break;
            case "along": pts = Stretch("mill", false, -4560, -4300, out d, out left); people.Add((T(pts[0] + d * 40f), Yaw(d), "walk-along", 0)); break;
            case "away": pts = Stretch("pol", true, 1300, 1120, out d, out left); people.Add((T(pts[0] + d * 80f), Yaw(d), "face-away", 0)); break;
            case "wall": pts = Stretch("mochi", false, 1120, 1300, out d, out left); people.Add((T(pts[0] + d * 80f + left * 1.4f), Yaw(-d), "stand", 0)); break;
            case "narrow": pts = Stretch("kansara", false, -4390, -4190, out d, out left); people.Add((T(pts[0] + d * 90f - left * 1.75f), Yaw(-d), "stand", 0)); break;
            case "junction": pts = Stretch("station", false, -4520, -4300, out d, out left); for (int k = 0; k < 8; k++) people.Add((new Vector3(-4408f + (k % 2 == 0 ? -8f : 8f), 0f, 1092f + k * 1.6f), k % 2 == 0 ? 90f : 270f, "cross", 30f)); break;
            case "horn": pts = Stretch("pol", true, 1300, 1120, out d, out left); people.Add((T(pts[0] + d * 80f), Yaw(d), "face-away-deaf", 0)); hornWant = 1f; break;   // hears horns only (C3b test mode), so the horn is what moves them
            case "reverse": pts = Stretch("pol", false, 1000, 1080, out d, out left); people.Add((T(pts[1] - d * 9f), Yaw(left), "stand", -1f)); break;
            case "deadlock": pts = Stretch("kansara", false, -4390, -4190, out d, out left); for (int k = 0; k < 3; k++) people.Add((T(pts[0] + d * 90f + left * (-2.5f + k * 2.5f)), Yaw(-d), "stand", 0)); break;
            case "two-cars": pts = Stretch("mill", false, -4540, -4380, out d, out left); break;
            default: Check(id, name, false, "no such case"); yield break;
        }
        // the player stands off the street beside the start, so the tiles there are loaded and the people live there
        var e = _s.Place(T(pts[0] - left * 8f) + Vector3.up * 200f, Yaw(d), false); while (e.MoveNext()) yield return e.Current; yield return Wait(1.5f);
        var rb = car.Body; var startLocal = WorldStreamer.ToLocal(T(pts[0])); float gy = GroundBelow(startLocal + Vector3.up * 400f, rb, 800f);
        if (float.IsNegativeInfinity(gy)) { Check(id, name, false, "no ground at the start"); yield break; }
        rb.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(startLocal.x, gy + 0.5f, startLocal.z), Quaternion.Euler(0, Yaw(d), 0)); Physics.SyncTransforms();
        var brain = new KesarCarBrain(car, pts) { keepToLimits = true }; car.aiDriver = brain.Move;
        DrivableCar other = null; KesarCarBrain otherBrain = null; float carsNearest = float.PositiveInfinity;
        if (name == "two-cars")
        {
            other = Instantiate(car.gameObject, car.transform.parent).GetComponent<DrivableCar>(); other.name = car.name + " (oncoming)";
            var back = Stretch("mill", true, -4380, -4540, out var d2, out _); var ol = WorldStreamer.ToLocal(T(back[0])); float og = GroundBelow(ol + Vector3.up * 400f, other.Body, 800f);
            other.Body.isKinematic = true; other.transform.SetPositionAndRotation(new Vector3(ol.x, og + 0.5f, ol.z), Quaternion.Euler(0, Yaw(d2), 0)); Physics.SyncTransforms();
            otherBrain = new KesarCarBrain(other, back) { keepToLimits = true }; other.aiDriver = otherBrain.Move;
        }
        var placed = new List<KesarCitizen>(); var pending = new List<(Vector3 at, float yaw, string mode, float when)>(people);
        float caseT0 = Time.time, started = Time.realtimeSinceStartup, hornAt = -1f, honksSeen = 0, moveAfterHorn = 0f; Vector3 hornPersonAt = Vector3.zero; bool reversing = false, reverseWaited = false; float reverseFrom = -1f;
        KesarVehicles.HornHandler onHorn = (in KesarVehicles.Horn h) => { if (h.car == car && hornAt < 0f) { hornAt = Time.time; if (placed.Count > 0 && placed[0]) hornPersonAt = placed[0].transform.position; } };
        KesarVehicles.Honked += onHorn;
        Vector2 Pos() { var q = WorldStreamer.ToTrue(car.transform.position); return new Vector2(q.x, q.z); }
        float timeLimit = name == "deadlock" ? 110f : 180f;
        while (Time.realtimeSinceStartup - started < timeLimit)
        {
            // people placed now, or when the car comes within their trigger distance (a sudden crossing)
            for (int k = pending.Count - 1; k >= 0; k--)
            {
                var pp = pending[k]; float dist = (Pos() - new Vector2(pp.at.x, pp.at.z)).magnitude;
                if (pp.when == 0f || (pp.when > 0f && dist < pp.when)) { var c = PlacePerson(pp.at, pp.yaw, pp.mode); if (c) placed.Add(c); pending.RemoveAt(k); }
            }
            if (other)
            {   // the gap between the two bodies in the first car's frame: the larger of the length-wise and the side-wise separation (a box lower bound)
                var rel = other.transform.position - car.transform.position; var f = car.transform.forward; f.y = 0f; f.Normalize(); var sd = Vector3.Cross(Vector3.up, f);
                var s1 = KesarVehicles.SizeOf(car); var s2 = KesarVehicles.SizeOf(other); float cosA = Mathf.Abs(Vector3.Dot(other.transform.forward, f)), sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
                float hl2 = s2.y * cosA + s2.x * sinA, hw2 = s2.x * cosA + s2.y * sinA;
                carsNearest = Mathf.Min(carsNearest, Mathf.Max(Mathf.Abs(Vector3.Dot(rel, f)) - s1.y - hl2, Mathf.Abs(Vector3.Dot(rel, sd)) - s1.x - hw2));
            }
            if (hornAt > 0f && placed.Count > 0 && placed[0]) moveAfterHorn = Mathf.Max(moveAfterHorn, Vector3.Distance(placed[0].transform.position, hornPersonAt));
            if (brain.Arrived && name == "reverse")
            {   // backing up with someone placed close behind: it waits for them rather than reversing into them
                if (!reversing) { reversing = true; reverseFrom = Time.time; var pp = pending.Find(x => x.when < 0f); if (pp.mode != null) { var c = PlacePerson(pp.at, pp.yaw, pp.mode); if (c) placed.Add(c); pending.Remove(pp); } }
                car.aiDriver = () => { brain.Measure(); if (!brain.BackClear()) { reverseWaited = true; return new Vector2(0f, car.ForwardSpeed < -0.2f ? 1f : 0f); } return new Vector2(0f, -0.5f); };
                if (Time.time - reverseFrom > 20f) break;
            }
            else if (brain.Arrived && (otherBrain == null || otherBrain.Arrived)) break;
            if (brain.Blocked && name != "deadlock") break;
            yield return null;
        }
        KesarVehicles.Honked -= onHorn; car.aiDriver = null; if (other) { other.aiDriver = null; Destroy(other.gameObject); }
        foreach (var c in placed) if (c) ReleasePerson?.Invoke(c);
        bool noContact = brain.NearestPerson > 0.15f && brain.ContactsStruck == 0 && (otherBrain == null || (otherBrain.NearestPerson > 0.15f && otherBrain.ContactsStruck == 0)) && (other == null || carsNearest > 0.3f);   // + Ishaan 2026-12-25: no one struck at any speed, all round
        bool got = brain.Arrived && (otherBrain == null || otherBrain.Arrived);
        int placedStops = StopsFor(brain, placed), otherStops = brain.Stops - placedStops;
        // the outcome, kept apart (Ishaan 2026-12-26): a safe wait is never counted as completed
        bool stoppedAtEnd = brain.Now == KesarCarBrain.State.Stopped || brain.Now == KesarCarBrain.State.Honking || brain.Now == KesarCarBrain.State.Blocked;
        var lastWho = brain.StopForWho.Count > 0 ? brain.StopForWho[brain.StopForWho.Count - 1] : null;
        bool waitingForPlaced = lastWho is Component lw && lw && lw.GetComponentInParent<KesarCitizen>() is KesarCitizen lc && placed.Contains(lc);
        string outcome = !noContact ? "SAFETY FAILURE"
            : got ? (brain.LongestHold > brain.blockedAfter ? "route completed, after a temporary blockage" : "route completed")
            : brain.Blocked && stoppedAtEnd && !waitingForPlaced ? "PERMANENT DEADLOCK (held for something other than the person placed)"
            : stoppedAtEnd && waitingForPlaced ? (brain.Blocked ? "legitimate safe waiting (for the person placed, past the blocked time)" : "legitimate safe waiting (for the person placed)")
            : !stoppedAtEnd ? $"not through, still moving at the time limit ({brain.Now}, {brain.Why})"
            : "temporary blockage (stopped at the end for something other than the person placed, not yet the blocked time)";
        bool ok = name switch
        {
            // a person who never moves: a safe wait, no dance, through when they go. All stops count (6 at most); the report splits them into
            // stops for the people the case placed and for the town's own walkers (2026-12-25: up to 3 of 7 were for passers-by). Counting
            // only the placed people's stops is a change to the pass rule and waits on Ishaan
            // the six-stop limit counts only stops for the people the case placed (approved by Ishaan 2026-12-26); others are reported apart
            "deadlock" => noContact && brain.BackOffs <= 3 && (got || placedStops <= 6),
            "reverse" => noContact && got && (reverseWaited || !brain.BackClear()),
            "horn" => noContact && got && brain.Honks > 0,   // stepped aside before any horn was needed: the horn response is not tested, so not a pass
            _ => noContact && got && !brain.Blocked,
        };
        string limits = brain.LimitsKnown ? "WORLD-010 limits" : "WORLD-010's limits MISSING from the data (crawl)";
        Check(id, $"{name}: nobody driven into, stops short, through or a safe wait", ok,
            $"{(got ? "through" : brain.Blocked ? "BLOCKED (" + brain.Why + ")" : "not through (" + brain.Now + ", " + brain.Why + ")")}; nearest person while moving {(float.IsInfinity(brain.NearestPerson) ? "none near" : brain.NearestPerson.ToString("0.00") + " m (" + brain.NearestWhat + ")")}, all round (0.6 m at both bumpers) {(float.IsInfinity(brain.NearestPersonAllRound) ? "none near" : brain.NearestPersonAllRound.ToString("0.00") + " m (" + brain.NearestWhatAllRound + ")")}; " +
            $"contacts: {brain.ContactLine}; " +
            $"outcome: {outcome}; safe stops {brain.Stops} ({brain.StoppedSeconds:0} s; for the people placed {placedStops} (the limit is 6), for others {otherStops}, by identity), horns {brain.Honks}{(hornAt > 0f ? $" (first {hornAt - caseT0:0} s into the case, the car waits {brain.hornAfter:0} s before one)" : "")}, passed round {brain.Passes}, backed off {brain.BackOffs}; " +
            $"people placed {placed.Count} of {people.Count}{(hornWant > 0 ? $", the person moved {moveAfterHorn:0.0} m after the horn" : "")}{(other ? $", cars nearest {carsNearest:0.0} m, oncoming {(otherBrain.Arrived ? "through" : otherBrain.Now.ToString())}" : "")}{(name == "reverse" ? $", reverse waited for the person behind {reverseWaited}" : "")}; {limits}; {Time.realtimeSinceStartup - started:0} s");
    }

    /// <summary>
    /// The rendered people benchmark (M1/M3, Ishaan 2026-12-23), one place and one count per call, for Tools/kesar-people-bench.sh: PREPARED,
    /// run only on a machine that draws (his laptop needs his scheduling approval). Places and facings are fixed (C2's three, plus a
    /// drive along Station Road through a populated street), so every count sees the same view. Count "approved" = the tier's own
    /// count (8/16/24, the fallback); a number is the experimental CountOverride (NPC-013 proposed). 10 s to spread, then measured.
    /// Writes one JSON line to bench.jsonl: average fps, 1% low, CPU main ms, GPU ms (FrameTimingManager, where the driver has it),
    /// memory, draws, triangles, animation and navigation ms, visible people, streaming hitches.
    /// </summary>
    IEnumerator Bench(string place, string count, float seconds)
    {
        int n = count == "approved" ? -1 : int.Parse(count, CultureInfo.InvariantCulture); KesarPeople.CountOverride = n;
        var args = Environment.GetCommandLineArgs(); int ci = Array.IndexOf(args, "-kesarBenchCap");   // the frame cap the bench script hands in (his heat rule: capped)
        if (ci >= 0 && ci + 1 < args.Length) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = int.Parse(args[ci + 1], CultureInfo.InvariantCulture); }
        (Vector2 at, float yaw) spot = place switch { "bazaar" => (new Vector2(-4168, 1116), 0f), "residential" => (new Vector2(-4289, 1376), 180f), "quiet" => (new Vector2(-3994, 1368), 0f), _ => (new Vector2(-4583, 1103), 90f) };
        var e = _s.Place(new Vector3(spot.at.x, 200f, spot.at.y), spot.yaw, false); while (e.MoveNext()) yield return e.Current;
        KesarCarBrain brain = null; DrivableCar car = null;
        if (place == "drive")
        {
            car = FindAnyObjectByType<DrivableCar>(); var startLocal = WorldStreamer.ToLocal(new Vector3(-4583, 0, 1103)); float gy = GroundBelow(startLocal + Vector3.up * 400f, car.Body, 800f);
            car.Body.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(startLocal.x, gy + 0.5f, startLocal.z), Quaternion.Euler(0, 90f, 0)); Physics.SyncTransforms();
            car.Enter(); float t0 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t0 < 6f) yield return null;
            brain = new KesarCarBrain(car, new List<Vector2> { new Vector2(-4583, 1103), new Vector2(-3943, 1103) }) { keepToLimits = true };
        }
        yield return Wait(10f);
        if (brain != null) DrivableCar.Autopilot = brain.Move;
        var main = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread", 1);
        var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
        var tris = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
        var mem = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "System Used Memory");
        var anim = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Animation, "Animators.Update");
        var nav = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Ai, "NavMeshManager");
        var ft = new FrameTiming[1]; var frames = new List<float>(); var cpu = new List<float>(); var gpu = new List<float>(); var visible = new List<int>();
        long drawSum = 0, triSum = 0, memMax = 0; double animSum = 0, navSum = 0; int samples = 0, hitches = 0, loads0 = WorldStreamer.Instance ? WorldStreamer.Instance.LoadsCompleted : 0;
        var people = FindObjectsByType<KesarCitizen>(FindObjectsSortMode.None);
        float started = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - started < seconds)
        {
            yield return null;
            float dt = Time.unscaledDeltaTime * 1000f; frames.Add(dt); if (dt > 50f) hitches++;
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { cpu.Add((float)ft[0].cpuMainThreadFrameTime); if (ft[0].gpuFrameTime > 0) gpu.Add((float)ft[0].gpuFrameTime); }
            else if (main.Valid) cpu.Add(main.LastValue * 1e-6f);
            if (draws.Valid) drawSum += draws.LastValue; if (tris.Valid) triSum += tris.LastValue; if (mem.Valid) memMax = Math.Max(memMax, mem.LastValue);
            if (anim.Valid) animSum += anim.LastValue * 1e-6; if (nav.Valid) navSum += nav.LastValue * 1e-6; samples++;
            if (samples % 10 == 0) { int v = 0; foreach (var c in people) if (c && c.Shown >= 0 && c.levels != null) foreach (var l in c.levels) if (l?.renderers != null && l.renderers.Length > 0 && l.renderers[0] && l.renderers[0].isVisible) { v++; break; } visible.Add(v); }
        }
        if (brain != null) { DrivableCar.Autopilot = null; car.Leave(); }
        main.Dispose(); draws.Dispose(); tris.Dispose(); mem.Dispose(); anim.Dispose(); nav.Dispose(); KesarPeople.CountOverride = -1;
        var sorted = new List<float>(frames); sorted.Sort(); float avg = frames.Count > 0 ? frames.Average() : 0f;
        float low1 = sorted.Count > 0 ? sorted.Skip((int)(sorted.Count * 0.99f)).Average() : 0f;
        string J(float f) => float.IsNaN(f) ? "null" : f.ToString("0.###", CultureInfo.InvariantCulture);
        string line = "{" + $"\"place\":\"{place}\",\"count\":\"{count}\",\"people\":{(KesarPeople.Instance ? KesarPeople.Instance.Target : -1)},\"frames\":{frames.Count},\"seconds\":{J(seconds)}," +
            $"\"fpsAvg\":{J(avg > 0 ? 1000f / avg : 0f)},\"fps1Low\":{J(low1 > 0 ? 1000f / low1 : 0f)},\"cpuMs\":{J(cpu.Count > 0 ? cpu.Average() : float.NaN)},\"gpuMs\":{J(gpu.Count > 0 ? gpu.Average() : float.NaN)}," +
            $"\"memMB\":{J(memMax / 1048576f)},\"draws\":{J(samples > 0 && draws.Valid ? drawSum / (float)samples : float.NaN)},\"tris\":{J(samples > 0 && tris.Valid ? triSum / (float)samples : float.NaN)}," +
            $"\"animMs\":{J(samples > 0 ? (float)(animSum / samples) : float.NaN)},\"navMs\":{J(samples > 0 ? (float)(navSum / samples) : float.NaN)},\"visiblePeople\":{J(visible.Count > 0 ? (float)visible.Average() : float.NaN)}," +
            $"\"hitches50ms\":{hitches},\"tileLoads\":{(WorldStreamer.Instance ? WorldStreamer.Instance.LoadsCompleted - loads0 : 0)},\"gpuTimingAvailable\":{(gpu.Count > 0 ? "true" : "false")}" + "}";
        File.AppendAllText(Path.Combine(_dir, "bench.jsonl"), line + "\n"); Say("INFO KS-BENCH " + line);
    }

    /// <summary>
    /// M1's one controllable car (Ishaan's brief: right-hand drive, left-hand traffic): the driver sits on the right and looks out from
    /// there, the model is the mirrored one, its wheel and dials turn the right way, the engine sounds, it steers both ways and brakes to
    /// a stop under the player's own keys (the Autopilot stands in for them, the same path as the keyboard), and the way out is on the
    /// right, onto clear ground. Every part a plain measurement; nothing here judges the look (that is his PT-1a drive).
    /// </summary>
    IEnumerator RightHandDrive()
    {
        var car = FindAnyObjectByType<DrivableCar>(); var look = car ? car.GetComponent<CarLook>() : null;
        if (!car || !look) { Check("KS-RHD", "a Kesar car", false, "no car"); yield break; }
        var pts = Route("station-e"); Vector3 T(Vector2 p) => new Vector3(p.x, 0, p.y);
        var e = _s.Place(T(pts[0] + new Vector2(0, -3f)) + Vector3.up * 200f, 90f, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        var startLocal = WorldStreamer.ToLocal(T(pts[0])); float gy = GroundBelow(startLocal + Vector3.up * 400f, car.Body, 800f);
        car.Body.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(startLocal.x, gy + 0.5f, startLocal.z), Quaternion.Euler(0, 90f, 0)); Physics.SyncTransforms();
        Check("KS-RHD-MODEL", "the right-hand-drive model: mirrored, the eye on the right", look.mirrored && look.model.localScale.x < 0f && look.seatEye.x > 0f && car.exitOffset.x > 0f,
            $"mirrored {look.mirrored}, model scale x {look.model.localScale.x:0.00}, seat eye x {look.seatEye.x:0.00} (+ = right), way out x {car.exitOffset.x:0.00}");
        car.Enter(); float t0 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t0 < 6f) yield return null;
        yield return Wait(1f);
        var cam = Camera.main ? Camera.main.transform : null; float camX = cam ? car.transform.InverseTransformPoint(cam.position).x : float.NaN;
        var audio = car.GetComponentsInChildren<AudioSource>(); int sounding = audio.Count(a => a.isPlaying && a.loop);
        Check("KS-RHD-SEAT", "seated on the right, the driving camera there, the engine running", car.Seated && camX > 0.15f && sounding > 0,
            $"seated {car.Seated}, camera {camX:0.00} m right of the centre line, engine loops playing {sounding}, rpm {car.Rpm:0}");
        // the player's keys: throttle, left, right, brake (the Autopilot is read exactly where the keyboard is)
        float yawA = car.transform.eulerAngles.y, wheelL = 0f, wheelR = 0f, top = 0f; float phase0 = Time.time; float stopIn = float.NaN;
        DrivableCar.Autopilot = () =>
        {
            float t = Time.time - phase0;
            if (t < 4f) return new Vector2(0f, 1f);
            if (t < 6f) { wheelL = Mathf.Min(wheelL, car.Steer); return new Vector2(-1f, 0.5f); }
            if (t < 8f) { wheelR = Mathf.Max(wheelR, car.Steer); return new Vector2(1f, 0.5f); }
            return new Vector2(0f, car.ForwardSpeed > 0.3f ? -1f : 0f);
        };
        float braking = -1f;
        while (Time.time - phase0 < 14f) { top = Mathf.Max(top, car.ForwardSpeed); if (Time.time - phase0 > 8f && braking < 0f) braking = Time.time; if (braking > 0f && float.IsNaN(stopIn) && Mathf.Abs(car.ForwardSpeed) < 0.3f) stopIn = Time.time - braking; yield return null; }
        DrivableCar.Autopilot = null;
        Check("KS-RHD-DRIVE", "it goes, steers left and right, and brakes to a stop", top > 6f && wheelL < -5f && wheelR > 5f && !float.IsNaN(stopIn),
            $"top {top:0.0} m/s in 4 s, wheels left {wheelL:0} deg / right {wheelR:0} deg, stopped {(float.IsNaN(stopIn) ? "never" : stopIn.ToString("0.0") + " s")} after the brake");
        car.Leave(); t0 = Time.realtimeSinceStartup; while (DrivableCar.Driving != null && Time.realtimeSinceStartup - t0 < 8f) yield return null; yield return Wait(1f);
        var side = car.transform.InverseTransformPoint(_m.transform.position).x; bool grounded = _m.GetComponent<CharacterController>() is var cc && cc && cc.isGrounded;
        Check("KS-RHD-OUT", "out on the right side (the driver's door), standing", DrivableCar.Driving == null && side > 0.8f && grounded, $"driving {DrivableCar.Driving != null}, {side:0.0} m right of the car's centre line, grounded {grounded}");
    }

    readonly RaycastHit[] _ahead = new RaycastHit[16];
    float GroundBelow(Vector3 at, Rigidbody self, float range = 40f)
    {
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 3f, Vector3.down, _down, range, ~0, QueryTriggerInteraction.Ignore); float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++) if (_down[i].collider.attachedRigidbody != self && _down[i].point.y > best && _down[i].point.y < at.y + 1.5f) best = _down[i].point.y;
        return best;
    }
    readonly RaycastHit[] _down = new RaycastHit[16];

    /// <summary>Drives the Kesar car along a route at a frame rate (15, 30, 60), flat out where it can, braking for the end and for turns,
    /// then stops and reverses. "shift" forces an origin shift in the middle. Passes with no fall, wheels on the ground, no hold at a tile
    /// edge (a rescue), speed and yaw continuous through a shift, and every tile entered asked for at least twice as early as its load took.</summary>
    IEnumerator Drive(string route, int fps, string extra)
    {
        string id = $"KS-DRIVE {route} {fps} fps{(extra.Length > 0 ? " " + extra : "")}";
        var car = FindAnyObjectByType<DrivableCar>(); var st = WorldStreamer.Instance;
        if (!car || !st) { Check("KS-DRIVE", id, false, car ? "no streamer" : "no car in the scene"); yield break; }
        var pts = Route(route); var rb = car.GetComponent<Rigidbody>();
        Vector3 T(Vector2 p) => new Vector3(p.x, 0, p.y);
        // stand beside the start (the save's own placing loads the ground), then the car is put on the lane and the player gets in
        float yaw0 = Mathf.Atan2(pts[1].x - pts[0].x, pts[1].y - pts[0].y) * Mathf.Rad2Deg; var side = new Vector2(Mathf.Cos(yaw0 * Mathf.Deg2Rad), -Mathf.Sin(yaw0 * Mathf.Deg2Rad));
        var e = _s.Place(T(pts[0] - side * 3f) + Vector3.up * 200f, yaw0, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        var startLocal = WorldStreamer.ToLocal(T(pts[0])); float gy = GroundBelow(startLocal + Vector3.up * 400f, rb, 800f); if (float.IsNegativeInfinity(gy)) { Check("KS-DRIVE", id, false, "no ground at the start"); yield break; }
        if (car.Seated) { car.Leave(); yield return Wait(3f); }
        rb.isKinematic = true; car.transform.SetPositionAndRotation(new Vector3(startLocal.x, gy + 0.5f, startLocal.z), Quaternion.Euler(0, yaw0, 0)); Physics.SyncTransforms();
        car.Enter(); float t0 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t0 < 6f) yield return null;
        if (!car.Seated) { Check("KS-DRIVE", id, false, "could not get in"); yield break; }
        int was = Application.targetFrameRate, vs = QualitySettings.vSyncCount; QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps;
        int holds0 = st.CarHolds, shifts0 = st.Shifts; float top = car.topSpeed, maxSpeed = 0f, air = 0f, worstAir = 0f, worstDrop = 0f, worstOff = 0f, speedJump = 0f, yawJump = 0f; int seg = 0; bool fell = false, shifted = false, done = false;
        string stage = "drive"; float stopAt = -1f, reverseFrom = 0f; Vector3 reverseStart = Vector3.zero; float reversed = 0f; var wheels = car.GetComponentsInChildren<WheelCollider>();
        Vector2 Pos() { var t = WorldStreamer.ToTrue(car.transform.position); return new Vector2(t.x, t.z); }
        float Speed() => Vector3.Dot(rb.linearVelocity, car.transform.forward);
        float total = 0f; for (int i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).magnitude;
        // the drive itself: KesarCarBrain, NPC-010's AI driver, keeping to WORLD-010's limits and giving way to people
        var brain = new KesarCarBrain(car, pts) { keepToLimits = true }; bool reverseHeld = false; int knocks0 = car.Knocks;
        var minutes = new List<float>(); float stillFor = 0f, longestStill = 0f;
        float driveEnd = -1f, driven = 0f, worstMinute = float.PositiveInfinity; Vector3 lastAt = car.transform.position; var progress = new List<(float t, float d)>();
        DrivableCar.Autopilot = () =>
        {
            var p = Pos(); float v = Speed();
            if (stage == "drive")
            {
                var m = brain.Move(); seg = Mathf.Clamp(seg, 0, pts.Count - 2);
                if (brain.Arrived) { stage = "stop"; stopAt = Time.time; driveEnd = Time.realtimeSinceStartup; }
                return m;
            }
            if (stage == "stop") { if (Mathf.Abs(v) < 0.3f && Time.time - stopAt > 0.5f) { stage = "reverse"; reverseFrom = Time.time; reverseStart = car.transform.position; } return new Vector2(0, v > 0.3f ? -1f : 0f); }
            if (stage == "reverse") { brain.Measure(); reversed = Vector3.Distance(car.transform.position, reverseStart); if (!brain.BackClear()) { reverseHeld = true; return new Vector2(0, v < -0.3f ? 1f : 0f); } if (Time.time - reverseFrom > 6f || reversed > 15f) { stage = "brake"; } return new Vector2(0, -1f); }
            if (stage == "brake") { if (Mathf.Abs(v) < 0.3f) stage = "end"; return new Vector2(0, v < -0.3f ? 1f : 0f); }
            return Vector2.zero;
        };
        float started = Time.realtimeSinceStartup, lastTrail = -99f; var trail = new List<string>();
        // frame pacing while driving (Ishaan 2026-12-25: frame rates run side by side only once their pacing is shown to match)
        int frames = 0, frameLate = 0; float frameSum = 0f, frameWorst = 0f;
        // 300 s is the drive's own limit (approved for the crowded bazaar while it progresses); the stop and the reverse after an arrival
        // get their own 20 s (job 20261224-100756: bazaar-n 30 arrived at 297 s and was cut off while reversing)
        while (stage != "end" && !brain.Blocked && (stage == "drive" ? Time.realtimeSinceStartup - started < 300f : Time.realtimeSinceStartup - driveEnd < 20f))
        {
            float v0 = Speed(), y0 = car.transform.eulerAngles.y;
            if (extra == "shift" && !shifted && (Pos() - pts[0]).magnitude > total * 0.5f) { st.ShiftOrigin(car.transform.position); shifted = true; yield return new WaitForFixedUpdate(); speedJump = Mathf.Abs(Speed() - v0); yawJump = Mathf.Abs(Mathf.DeltaAngle(car.transform.eulerAngles.y, y0)); }
            float fr0 = Time.realtimeSinceStartup; yield return null;
            if (stage == "drive") { float ft = Time.realtimeSinceStartup - fr0; frames++; frameSum += ft; frameWorst = Mathf.Max(frameWorst, ft); if (ft > 1.5f / fps) frameLate++; }
            maxSpeed = Mathf.Max(maxSpeed, Speed());
            if (stage == "drive")
            {   // distance along the way, and the least made in any 60 s (a crawl that still moves is progress; a deadlock is not)
                var at = car.transform.position; if (!shifted || (at - lastAt).magnitude < 20f) driven += Vector3.Distance(at, lastAt); lastAt = at;
                float now = Time.realtimeSinceStartup - started; progress.Add((now, driven)); while (progress.Count > 1 && progress[0].t < now - 60f) progress.RemoveAt(0);
                if (now >= 60f) worstMinute = Mathf.Min(worstMinute, driven - progress[0].d);
                while (now >= (minutes.Count + 1) * 60f) minutes.Add(driven - minutes.Sum());   // metres made in each whole minute
                if (Mathf.Abs(Speed()) < 0.3f) { stillFor += Time.deltaTime; longestStill = Mathf.Max(longestStill, stillFor); } else stillFor = 0f;
            }
            bool anyDown = false; foreach (var w in wheels) if (w.isGrounded) anyDown = true;
            air = anyDown ? 0f : air + Time.deltaTime; worstAir = Mathf.Max(worstAir, air);
            float g = GroundBelow(car.transform.position, rb); if (float.IsNegativeInfinity(g)) fell = true; else worstDrop = Mathf.Max(worstDrop, g - car.transform.position.y);
            if (stage == "drive" && seg < pts.Count - 1) { var a = pts[seg]; var d = (pts[seg + 1] - a).normalized; var o = Pos() - a; worstOff = Mathf.Max(worstOff, Mathf.Abs(o.x * d.y - o.y * d.x)); }
            if (car.transform.position.y < -500f) { fell = true; break; }
            if (Time.realtimeSinceStartup - lastTrail > 5f) { lastTrail = Time.realtimeSinceStartup; var q = Pos(); trail.Add($"{q.x:0},{q.y:0} {Speed():0.0} m/s seg {seg}"); if (trail.Count > 4) trail.RemoveAt(0); }
        }
        string stuck = "";
        if (stage != "end")
        {   // what stopped it: where, how fast, and what stands in front of the bonnet (never a pass, only the reason for a fail)
            var cp = car.transform.position; var fwd = car.transform.forward; string ahead = "nothing within 8 m";
            int nh = Physics.SphereCastNonAlloc(cp + Vector3.up * 0.8f - fwd * 1f, 0.9f, fwd, _ahead, 9f, ~0, QueryTriggerInteraction.Ignore); float best = 99f;
            for (int i = 0; i < nh; i++) { var h = _ahead[i]; if (h.rigidbody == rb || h.collider.transform.IsChildOf(car.transform) || h.distance <= 0f) continue; if (h.distance < best) { best = h.distance; var t = h.collider.transform; ahead = $"{t.root.name}/{t.name} ({h.collider.GetType().Name}, layer {LayerMask.LayerToName(t.gameObject.layer)}) {h.distance - 1f:0.0} m ahead"; } }
            stuck = $"; stopped at {cp.x:0.0},{cp.z:0.0} (true {Pos().x:0.0},{Pos().y:0.0}), segment {seg + 1} of {pts.Count - 1}, {Speed():0.0} m/s, facing {car.transform.eulerAngles.y:0} deg, driver {brain.Now} ({brain.Why}), beside the side or by the bonnet (the sphere also meets what is alongside): {ahead}; last positions: {string.Join(" | ", trail)}";
        }
        DrivableCar.Autopilot = null; Application.targetFrameRate = was; QualitySettings.vSyncCount = vs;
        bool ended = stage == "end", noHold = st.CarHolds == holds0, margin = st.MinLoadMargin >= 2f || st.CarTileEntries == 0;
        Check("KS-DRIVE", id + ": no fall, wheels down, no hold at a tile edge" + (extra == "shift" ? ", continuous through the origin shift" : ""),
            !fell && worstAir < 0.3f && worstDrop < 0.5f && noHold && (!shifted || st.Shifts > shifts0 && speedJump < 0.5f && yawJump < 1f),
            $"ended {ended} ({stage}), top {maxSpeed:0.0} of {top:0} m/s, longest all-wheels-up {worstAir:0.00} s, deepest below ground {worstDrop:0.00} m, off the lane line up to {worstOff:0.0} m, reversed {reversed:0.0} m, holds {st.CarHolds - holds0}, " +
            $"{(extra == "shift" ? $"shift: speed change {speedJump:0.000} m/s, yaw {yawJump:0.000} deg, " : "")}{Time.realtimeSinceStartup - started:0.0} s; frame {1f / Mathf.Max(1e-4f, Time.smoothDeltaTime):0} fps{stuck}");
        // Split from KS-DRIVE (road safety): whether the run got through its whole route, stop and reverse (and its origin shift); a stall says why.
        Check("KS-DRIVE-ROUTE", id + ": the whole route driven, stopped and reversed" + (extra == "shift" ? ", the origin shift on the way" : ""),
            ended && reversed > 3f && (extra != "shift" || shifted) && !brain.Blocked, $"ended {ended} ({stage}{(brain.Blocked ? ", BLOCKED: held " + brain.blockedAfter + " s at one place, " + brain.Why : "")}), reversed {reversed:0.0} m{(reverseHeld ? " (waited for someone behind)" : "")}{(extra == "shift" ? ", shifted " + shifted : "")}; " +
            $"safe stops {brain.Stops} ({brain.StoppedSeconds:0} s stopped), horns {brain.Honks}, passed round {brain.Passes}, backed off {brain.BackOffs}{stuck}");
        // NPC-010 + WORLD-010: the AI driver keeps to the limits (a whisker of 0.5 m/s, under 2 km/h, for the speed band)
        float driveSecs = (driveEnd > 0f ? driveEnd : Time.realtimeSinceStartup) - started;
        Check("KS-DRIVE-LIMITS", id + ": the AI driver keeps to the road limits (WORLD-010)", brain.LimitsKnown && brain.WorstOverLimit < 0.5f,
            $"limits {(brain.LimitsKnown ? "read from the approved rule" : "MISSING")}, most over the limit {Mathf.Max(0f, brain.WorstOverLimit) * 3.6f:0.0} km/h");
        // Ishaan 2026-12-24: per route, what a driver would see; a legitimate wait (moving on within the 75 s hold) is told from a deadlock
        int knocks = car.Knocks - knocks0;
        Check("KS-DRIVE-PROGRESS", id + ": a long drive is a crowd crawled through, not a deadlock (over 210 s: at least 10 m in every 60 s)", !brain.Blocked && (driveSecs <= 210f || worstMinute >= 10f),
            $"{driveSecs:0} s driving, least progress in any 60 s {(float.IsInfinity(worstMinute) ? "n/a" : worstMinute.ToString("0") + " m")}, longest hold {brain.LongestHold:0} s{(brain.Blocked ? ", BLOCKED" : "")}");
        Check("KS-DRIVE-KNOCKS", id + ": no knocks against walls, cars or anything but the ground", knocks == 0, $"knocks {knocks}{(knocks > 0 ? ", last " + car.LastKnock : "")}");
        Say($"INFO KS-DRIVE-STATS {id}: route {total:0} m, completed {(driveEnd > 0f ? "yes" : "NO")} in {driveSecs:0} s, average {driven / Mathf.Max(1f, driveSecs) * 3.6f:0.0} km/h, max {maxSpeed * 3.6f:0.0} km/h, " +
            $"stationary {brain.StoppedSeconds:0} s, longest hold {brain.LongestHold:0} s ({(brain.Blocked ? "DEADLOCK" : brain.LongestHold > 0f ? "a wait that ended" : "none")}), least progress in any 60 s {(float.IsInfinity(worstMinute) ? "n/a (under 60 s)" : worstMinute.ToString("0") + " m")}, " +
            $"nearest person while moving {(float.IsInfinity(brain.NearestPerson) ? "none near" : brain.NearestPerson.ToString("0.00") + " m")} (all round {(float.IsInfinity(brain.NearestPersonAllRound) ? "none near" : brain.NearestPersonAllRound.ToString("0.00") + " m")}), horns {brain.Honks}, passes {brain.Passes}, back-offs {brain.BackOffs}, " +
            $"frames {frames}, achieved {(frameSum > 0f ? frames / frameSum : 0f):0.0} fps of {fps}, worst frame {frameWorst * 1000f:0} ms, late frames (over 1.5x) {frameLate}, " +
            $"tile holds {st.CarHolds - holds0}, lowest load margin {(st.CarTileEntries == 0 ? "none entered" : st.MinLoadMargin.ToString("0.0") + "x")}, knocks {knocks}, fell {fell}, " +
            $"longest standstill {longestStill:0} s, metres per minute {(minutes.Count == 0 ? "n/a" : string.Join("/", minutes.Select(m => m.ToString("0"))))} (then {driven - minutes.Sum():0} m), short of the end {(driveEnd > 0f ? 0f : (pts[pts.Count - 1] - Pos()).magnitude):0} m (straight line)");
        // NPC-010/012: the car gave way; never drove into anyone (the nearest anyone came to its body while it moved)
        Check("KS-DRIVE-PEOPLE", id + ": nobody was driven into", brain.NearestPerson > 0.15f, $"nearest person to the body while moving {(float.IsInfinity(brain.NearestPerson) ? "none near" : brain.NearestPerson.ToString("0.00") + " m (" + brain.NearestWhat + ")")}");
        // Ishaan 2026-12-25 (option 3 safeguards): actual contact all round the car at every speed, standing still included; someone walking
        // into a car is told apart from the car striking them, and both are reported
        Check("KS-DRIVE-CONTACT", id + ": the car struck nobody at any speed (all round, the turn's swing included)", brain.ContactsStruck == 0,
            brain.ContactLine);
        Check("KS-DRIVE-MARGIN", id + ": every tile entered was asked for at least 2x its load time ahead", margin, $"lowest {(st.CarTileEntries == 0 ? "none entered" : st.MinLoadMargin.ToString("0.0") + "x at " + st.MinMarginTile)}; {st.CarTileEntries} tile entries so far; slowest load {st.LoadSecondsMax:0.00} s");
    }

    /// <summary>Lane B with TIME-005: with the Esc pause open, the sun and the hour stay where they are.</summary>
    IEnumerator SkyPause()
    {
        var k = KesarSky.Instance; if (!k) { Check("KS-SKY-PAUSE", "a sky", false, "no KesarSky"); yield break; }
        var p = _m.GetComponent<KesarPlayer>(); p.Pause(true); yield return Wait(0.5f); var f0 = k.LightForward; var h0 = k.Hour; yield return Wait(3f); var f1 = k.LightForward; var h1 = k.Hour; p.Pause(false);
        Check("KS-SKY-PAUSE", "in the Esc pause the sun and the hour stay still (TIME-005)", Vector3.Angle(f0, f1) < 0.01f && Mathf.Abs((float)(h1 - h0)) < 1e-5f, $"sun moved {Vector3.Angle(f0, f1):0.0000} deg, hour {h0:0.0000} -> {h1:0.0000}");
    }

    /// <summary>Out of the car where it stopped, back on foot (then a save and continue checks the place as for walking).</summary>
    IEnumerator DriveOut()
    {
        var car = FindAnyObjectByType<DrivableCar>(); if (car && car.Seated) car.Leave(); float t0 = Time.realtimeSinceStartup; while (DrivableCar.Driving != null && Time.realtimeSinceStartup - t0 < 8f) yield return null;
        yield return Wait(2f); Check("KS-DRIVE-OUT", "out of the car and standing", DrivableCar.Driving == null && _m.IsGrounded, $"driving {DrivableCar.Driving != null}, grounded {_m.IsGrounded}");
    }

    // ---------------------------------------------------------------- the world clock (M0: TIME-001, TIME-003, TIME-004)

    /// <summary>Over some real seconds, with the game paused half the time: the clock moves by exactly real time / day length, and never stops.</summary>
    float _pausedFor;
    IEnumerator ClockRate(float seconds)
    {
        var c = KesarClock.Instance; if (!c) { Check("KS-CLOCK-RATE", "a clock", false, "no KesarClock"); yield break; }
        double d0 = c.GameDay, r0 = c.RanSeconds; float t0 = Time.realtimeSinceStartup; var p = _m.GetComponent<KesarPlayer>();
        yield return Wait(seconds / 2f); p.Pause(true); double paused0 = c.GameDay; float ps = Time.realtimeSinceStartup; yield return Wait(seconds / 2f); double paused1 = c.GameDay; p.Pause(false); _pausedFor = Time.realtimeSinceStartup - ps;
        double real = Time.realtimeSinceStartup - t0 - _pausedFor, ran = c.RanSeconds - r0, want = real / 60.0 / c.DayMinutes, got = c.GameDay - d0;
        Check("KS-CLOCK-RATE", $"a day of {c.DayMinutes:0} real minutes: {real:0.0} s unpaused moves the clock {want * 1440:0.00} game minutes", Math.Abs(got - want) <= 0.05 * want + 1e-6 && Math.Abs(ran - real) < 0.3, $"moved {got * 1440:0.000} game minutes in {real:0.00} s real ({ran:0.00} s run); {c.Line}");
        Check("KS-CLOCK-PAUSE", "in single player the Esc pause stops the clock (TIME-005)", Math.Abs(paused1 - paused0) < 1e-12 && got > 0, $"{(paused1 - paused0) * 86400:0.000} game seconds while paused; {NetSession.PlayerCount} player(s)");
        bool rule = Math.Abs(KesarClock.DefaultMinutes - RuleParams.Number("TIME-001", "real_minutes_per_game_day")) < 1e-9 && KesarClock.Presets.Length >= 1;
        Check("KS-CLOCK-RULE", "the day length and presets come from TIME-001's parameters", rule, $"default {KesarClock.DefaultMinutes}, presets {string.Join("/", KesarClock.Presets)}");
    }

    /// <summary>Saved now, the value kept, and the clock held so the quit's own save writes the same moment.</summary>
    IEnumerator ClockKeep()
    {
        var c = KesarClock.Instance; c.Running = false; yield return null; _s.SaveNow();
        File.WriteAllText(Path.Combine(_dir, "clock.txt"), c.GameDay.ToString("R", CultureInfo.InvariantCulture) + " " + DateTime.UtcNow.ToString("o"));
        Say($"INFO KS-CLOCK kept {c.Line} (day {c.GameDay:0.000000})");
    }

    /// <summary>The next start: the same date and time exactly, however long the game was closed (TIME-004).</summary>
    IEnumerator ClockResumed()
    {
        yield return null; var c = KesarClock.Instance; var f = Path.Combine(_dir, "clock.txt");
        if (!File.Exists(f)) { Check("KS-CLOCK-RESUME", "a kept clock", false, "no clock.txt"); yield break; }
        var parts = File.ReadAllText(f).Split(' '); double kept = double.Parse(parts[0], CultureInfo.InvariantCulture); var closed = DateTime.UtcNow - DateTime.Parse(parts[1], null, DateTimeStyles.RoundtripKind);
        Check("KS-CLOCK-RESUME", $"closed {closed.TotalSeconds:0} s: resumes at the saved time exactly, no time passed while closed", c.Start == "resumed" && Math.Abs(c.ResumedAt - kept) < 1e-9, $"{c.Start} at day {c.ResumedAt:0.000000}, kept {kept:0.000000}");
    }

    /// <summary>How the clock started: new, resumed or old save (an old save starts at the first morning, never at midnight).</summary>
    IEnumerator ClockIs(string start)
    {
        yield return null; var c = KesarClock.Instance; start = start.Replace('-', ' ');
        Check("KS-CLOCK-START", $"the clock starts as {start}", c && c.Start == start && (start == "resumed" || Math.Abs(c.ResumedAt < 0 ? c.HourOfDay - c.startHour : c.ResumedAt * 24 % 24 - c.startHour) < 0.1), c ? $"{c.Start}, {c.Line}" : "no clock");
    }

    /// <summary>Kesar's action profile (M0): G grab, F throw, R put back here; bomb, item and reload unbound; the main game's keys untouched.</summary>
    IEnumerator Keys()
    {
        yield return null; var c = _m.controls; var main = Resources.FindObjectsOfTypeAll<ControlSettings>().FirstOrDefault(x => x != c && x.name == "Controls");
        Check("KS-KEYS", "Kesar binds G grab, F throw, R put back, and not the bomb, item or reload", c.grab == KeyCode.G && c.throwKey == KeyCode.F && c.putBack == KeyCode.R && c.bomb == KeyCode.None && c.useItem == KeyCode.None && c.reload == KeyCode.None,
            $"grab {c.grab}, throw {c.throwKey}, put back {c.putBack}, bomb {c.bomb}, item {c.useItem}, reload {c.reload}");
        if (main) Check("KS-KEYS-MAIN", "the main game's controls keep G bomb, F item, no Kesar keys", main.bomb == KeyCode.G && main.useItem == KeyCode.F && main.grab == KeyCode.None && main.throwKey == KeyCode.None && main.putBack == KeyCode.None, $"bomb {main.bomb}, item {main.useItem}, grab {main.grab}");
        else Say("INFO KS-KEYS-MAIN the main game's Controls asset is not loaded in Kesar (checked by VerifyControls)");
    }

    /// <summary>A door used through the player's resolver plays a door sound at that door.</summary>
    IEnumerator AudioDoor()
    {
        var a = KesarAudio.Instance; int before = a ? a.Played : 0;
        var e = UseDoors(1); while (e.MoveNext()) yield return e.Current;
        Check("KS-AUDIO-DOOR", "a door used sounds", a && a.Played > before && a.LastCue.StartsWith("door_"), a ? $"cues {before} -> {a.Played}, last {a.LastCue}" : "no KesarAudio");
    }

    IEnumerator AtHome() { yield return Wait(0.5f); var h = _s.GetComponent<KesarWorld>().places[0].at; float d = Vector3.Distance(WorldStreamer.ToTrue(_m.transform.position), h); Check("KS-START", "starts at home", d < 0.3f, $"{d * 100:0} cm from the home's start"); }

    // ---------------------------------------------------------------- places where nobody can stand

    IEnumerator Bad()
    {
        var kw = _s.GetComponent<KesarWorld>(); var tries = new List<(string what, Vector3 at)>(); var home = kw.places[0].at; var rnd = new System.Random(7);
        foreach (var name in new[] { "roof", "upstairs", "doorway" })
        {
            var sp = Find(name); var e = _s.Place(sp.at, 0, false); while (e.MoveNext()) yield return e.Current; var me = _m.transform.position; var b = _kb.Tiles.SelectMany(t => t.buildings).Where(x => x && x.design && x.design.full).OrderBy(x => x.PlotDistance(me)).First(); var full = _kb.FullOf(b.id);
            // in the walls: where a ray from the player meets one, and 12 cm into it
            for (int i = 0; i < 8; i++) if (Physics.Raycast(me + Vector3.up, Quaternion.Euler(0, 45 * i + 5, 0) * Vector3.forward, out var h, 12f, ~0, QueryTriggerInteraction.Ignore)) { var p = h.point - h.normal * 0.12f; p.y = me.y; tries.Add(("in a wall", WorldStreamer.ToTrue(p))); }
            if (full) foreach (var d in full.GetComponentsInChildren<InspectionDoor>(true).Where(d => !d.IsOpen && d.kind != InspectionDoor.Kind.Seat && !d.name.Contains("_cab_") && !d.name.Contains("drawer")).Take(5)) { var c = d.GetComponentsInChildren<Collider>(true).FirstOrDefault(); if (c) tries.Add(("in a shut door", WorldStreamer.ToTrue(new Vector3(c.bounds.center.x, c.bounds.min.y, c.bounds.center.z)))); }
            for (int i = 0; i < 6; i++) { var q = new Vector3(Mathf.Lerp(b.design.plotMin.x, b.design.plotMax.x, (float)rnd.NextDouble()), (float)rnd.NextDouble() * b.design.height, Mathf.Lerp(b.design.plotMin.y, b.design.plotMax.y, (float)rnd.NextDouble())); tries.Add(("anywhere in a building", WorldStreamer.ToTrue(b.transform.TransformPoint(q)))); }
            tries.Add(("under the floor", sp.at + Vector3.down * 25f)); tries.Add(("in the air", sp.at + Vector3.up * 30f));
        }
        tries.Add(("outside the map", new Vector3(kw.areaMin.x - 400, 140, kw.areaMin.y - 400))); tries.Add(("not a number", new Vector3(float.NaN, 0, 0))); tries.Add(("on a citizen's way", home));
        var bad = new List<string>(); int moved = 0; float longest = 0f; string far = ""; var cc = _m.GetComponent<CharacterController>(); float closest = 99f;
        foreach (var (what, at) in tries)
        {
            var e = _s.Place(at, 10f, false); while (e.MoveNext()) yield return e.Current; if (_s.Moved) moved++; var a = _m.transform.position; yield return Wait(0.35f); var p = _m.transform.position; string why = null;
            if (Vector3.Distance(a, p) > 0.12f) why = $"moved {Vector3.Distance(a, p):0.00} m by itself after being placed"; else if (!_m.IsGrounded) why = "not on the ground";
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.5f, 0.24f, ~0, QueryTriggerInteraction.Ignore)) if (!c.GetComponentInParent<PlayerMotor>()) why = $"in {c.name} ({c.GetType().Name} of {c.transform.root.name}), ended at {WorldStreamer.ToTrue(p).ToString("F2")}{(_s.Moved ? " after a move" : " where asked")}";
            foreach (var w in KesarPeople.Instance.Walkers) closest = Mathf.Min(closest, Vector3.Distance(w.local, p));
            // not shut in: some way off is free for half a metre
            float free = 0f; for (int i = 0; i < 8 && free < 0.5f; i++) { _m.Teleport(p, 10f); for (int k = 0; k < 12; k++) cc.Move(Quaternion.Euler(0, 45 * i, 0) * Vector3.forward * 0.05f); free = Mathf.Max(free, Vector3.ProjectOnPlane(_m.transform.position - p, Vector3.up).magnitude); } _m.Teleport(p, 10f); if (free < 0.5f) why ??= $"shut in: only {free:0.00} m free";
            if (float.IsFinite(at.x)) { float off = Vector3.Distance(WorldStreamer.ToTrue(p), at); if (off > longest) { longest = off; far = what; } } if (why != null) bad.Add($"{what} {at.ToString("F1")}: {why}");
        }
        Check("KS-SAFE", "put on firm ground from places where nobody can stand", bad.Count == 0 && tries.Count >= 40, $"{tries.Count} places, {moved} moved, farthest {longest:0} m ({far}), nearest citizen {closest:0.0} m; {bad.Count} wrong: {string.Join("; ", bad.Take(8))}");
        Check("KS-CITIZEN", "never in a citizen", closest > 0.6f, $"the nearest one was {closest:0.0} m away");
    }

    // ---------------------------------------------------------------- the longest frame

    IEnumerator Stutter(int pairs)
    {
        var kw = _s.GetComponent<KesarWorld>(); kw.GoTo(1); yield return Wait(6f); Application.targetFrameRate = -1; yield return Wait(2f); var with = new List<float>(); var without = new List<float>(); var extra = new List<float>(); var main = new List<float>(); var write = new List<float>(); var p = _m.GetComponent<KesarPlayer>(); var door = _kb.GetComponentsInScene().FirstOrDefault(d => !d.locked);
        float worst = 0f; string worstParts = "";
        for (int i = 0; i < pairs * 2; i++)
        {
            bool save = (i + i / 2) % 2 == 0; yield return Wait(0.4f); int n = _s.Saves; if (door) p.Use(door); yield return null; float longest = 0f, t = Time.realtimeSinceStartup; if (save) _s.Save(); while (Time.realtimeSinceStartup - t < 1f) { yield return null; longest = Mathf.Max(longest, Time.unscaledDeltaTime * 1000f); }
            (save ? with : without).Add(longest); if (save) { if (_s.LastMainMs > worst) { worst = _s.LastMainMs; worstParts = _s.LastMainParts; } main.Add(_s.LastMainMs); write.Add(_s.LastWriteMs); if (_s.Saves == n) Check("KS-STUTTER", "the save was finished within its second", false, "not finished"); }
        }
        float Mid(List<float> l) { var s = l.OrderBy(x => x).ToList(); return s[s.Count / 2]; } for (int i = 0; i < Mathf.Min(with.Count, without.Count); i++) extra.Add(with[i] - without[i]);
        Check("KS-MAIN", "the game's own thread, longest on one save, at most 2 ms", main.Max() <= 2f && _s.WorstMainMs <= 2f, $"longest {F(Mathf.Max(main.Max(), _s.WorstMainMs))} ms, middle {F(Mid(main))} ms, {main.Count} saves; the writing beside it {F(Mid(write), "0")} ms, longest {F(write.Max(), "0")} ms; worst save: {worstParts}");
        Check("KS-FRAME", "the longest frame in a second with a save, against one without, at most 2 ms more", Mid(extra) <= 2f && extra.Count >= 40, $"{extra.Count} pairs: middle difference {F(Mid(extra), "0.00")} ms; longest frame with a save, middle {F(Mid(with), "0.0")} and worst {F(with.Max(), "0.0")} ms; without, middle {F(Mid(without), "0.0")} and worst {F(without.Max(), "0.0")} ms; {KesarPeople.Instance.Walkers.Count} people, no drawing");
    }

    static void Die() { Kill(GetPid(), 9); System.Threading.Thread.Sleep(5000); }
    [DllImport("libc", EntryPoint = "kill")] static extern int Kill(int pid, int signal);
    [DllImport("libc", EntryPoint = "getpid")] static extern int GetPid();
}

static class KesarSaveStageDoors
{
    /// <summary>Every door of every full building that is out now.</summary>
    public static List<InspectionDoor> GetComponentsInScene(this KesarBuildings kb) { var l = new List<InspectionDoor>(); foreach (var t in kb.Tiles) foreach (var b in t.buildings) if (b) { var f = kb.FullOf(b.id); if (f) l.AddRange(f.GetComponentsInChildren<InspectionDoor>(false)); } return l; }
}
