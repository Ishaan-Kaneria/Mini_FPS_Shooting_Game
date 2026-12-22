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
public sealed class KesarSaveStage : MonoBehaviour
{
    [Serializable] public class DoorRef { public string id, part; public bool open; }
    /// <summary>Where the player was and how every door near them and every used one stood.</summary>
    [Serializable] public class Ref { public string name = ""; public double x, y, z; public float yaw; public long credits; public string job = ""; public List<DoorRef> near = new List<DoorRef>(), used = new List<DoorRef>(); }
    [Serializable] public class Pair { public Ref before = new Ref(), after = new Ref(); public bool killed, expectNew, none; public string at = ""; }
    [Serializable] public class Spot { public string name = ""; public Vector3 at; public float yaw; [Tooltip("Open the doors this near first.")] public float open; }
    [Serializable] public class Spots { public Spot[] spots = new Spot[0]; }

    public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarSaveTest") >= 0;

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
        foreach (var step in steps)
        {
            var w = step.Trim().Split(' '); if (w[0] == "") continue; IEnumerator e = w[0] switch
            {
                "check" => CheckRef(w[1]), "go" => Go(w[1]), "doors" => UseDoors(int.Parse(w[1])), "shift" => Shift(), "far" => Far(), "bad" => Bad(), "stutter" => Stutter(int.Parse(w[1])), "killat" => KillAt(string.Join(" ", w.Skip(1))), "whole" => WholeCheck(), "home" => Home(), "wait" => Wait(float.Parse(w[1], CultureInfo.InvariantCulture)), "pause" => PauseThenDie(), "door-die" => DoorThenDie(), "minute-die" => MinuteThenDie(), "at-home" => AtHome(), "job-at" => JobAt(w[1]), "job-use" => JobUse(), "job-is" => JobIs(w[1], int.Parse(w[2]), long.Parse(w[3])), "job-not" => JobNot(), "money" => Money(), "once" => Once(), _ => null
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
        var o = WorldStreamer.Instance.Origin; var p = _m.transform.position; var r = new Ref { name = name, x = (double)p.x + o.x, y = (double)p.y + o.y, z = (double)p.z + o.z, yaw = _m.transform.eulerAngles.y, credits = KesarCredits.Balance, job = _s.Jobs.current + "/" + _s.Jobs.stage };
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
        bool money = n.credits == r.credits && n.job == r.job;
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
    Ref Loaded() { var c = SaveV2.Open(KesarSave.Root, KesarSave.WorldId); var r = new Ref(); if (c.world == null) return r; var me = c.world.characters.Values.First(); r.x = me.x; r.y = me.y; r.z = me.z; r.yaw = me.yaw; r.credits = c.world.ledger.AccountFor(KesarCredits.Account, "").balance; r.job = c.world.jobs.current + "/" + c.world.jobs.stage; foreach (var g in c.world.regions.Values) foreach (var d in g.doors) r.used.Add(new DoorRef { id = d.slot, part = d.part, open = d.open }); return r; }

    /// <summary>After a kill: the save is the one before or the new one, whole, and the one that the killed step should have left.</summary>
    IEnumerator WholeCheck()
    {
        var pair = JsonUtility.FromJson<Pair>(File.ReadAllText(Path.Combine(_dir, "pair.json"))); var l = Loaded();
        bool Is(Ref r) => Math.Abs(l.x - r.x) + Math.Abs(l.z - r.z) < 0.02 && Math.Abs(l.y - r.y) < 0.05 && Mathf.Abs(Mathf.DeltaAngle(l.yaw, r.yaw)) < 0.1f && l.credits == r.credits && l.job == r.job && l.used.Count == r.used.Count && DoorsDiffer(r.used, l.used, true) == "";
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
        Check("KS-HOME", "Start from home: at home, doors as built, the old save kept whole", ok && Vector3.Distance(new Vector3((float)n.x, (float)n.y, (float)n.z), h) < 0.3f && n.used.Count == 0 && b?.found == SaveV2.Found.Whole && inBackup == used && used > 0 && _s.Saves > 0 && KesarCredits.Balance == (long)RuleParams.Number("ECON-004", "start_credits") && _s.Jobs.current == "", $"{KesarCredits.Balance} credits and job '{_s.Jobs.current}' now; {used} used doors before, {n.used.Count} now, {inBackup} in the backup ({b?.found})"); Mark("home");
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

    // ---------------------------------------------------------------- delivery jobs (LIFE-008, ECON-004)

    KesarJobs.Point JobPoint(string what)
    {
        var j = KesarJobs.Instance; var c = j.Current;
        return what switch { "pickup" => c?.pickup.point, "dropoff" => c?.dropoff.point, "home" => j.D.ending.point, "chai" => j.D.shop_item.point, _ => j.Target() };
    }

    static Vector3 V(KesarJobs.Point p) => new Vector3((float)p.at[0], p.floor_y, (float)p.at[2]);

    /// <summary>Stand at a job point facing in, as a player does: its prompt shows in place of a door's.</summary>
    IEnumerator JobAt(string what)
    {
        var j = KesarJobs.Instance; if (!j) { Check("KS-JOB-AT", "a job design is loaded", false, "no KesarJobs"); yield break; }
        var p = JobPoint(what); var e = _s.Place(V(p), p.facing_deg, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        float off = Vector3.Distance(WorldStreamer.ToTrue(_m.transform.position), V(p));
        Check("KS-JOB-AT", $"at the {what} point of {j.Current?.id ?? "the ending"} the job prompt shows", j.Prompt.Length > 0 && FindAnyObjectByType<KesarPlayer>().PromptText.Contains(j.Prompt), $"'{j.Prompt}', {off:0.00} m from the point, {p.where}{(j.Prompt.Length == 0 ? "; " + j.Why(p) : "")}");
    }

    IEnumerator JobUse() { KesarJobs.Instance.Press(); yield return Wait(1.5f); }

    IEnumerator JobIs(string stage, int done, long credits)
    {
        yield return null; var j = _s.Jobs;
        Check("KS-JOB-IS", $"job stage {stage}, {done} delivered, {credits} credits", j.stage == stage && j.done.Count == done && KesarCredits.Balance == credits, $"{j.current}/{j.stage}, {j.done.Count} delivered, {KesarCredits.Balance} credits");
    }

    /// <summary>LIFE-008's limits: facing away, or 2 m off the point, gives no job prompt.</summary>
    IEnumerator JobNot()
    {
        var j = KesarJobs.Instance; var p = j.Target(); var at = V(p);
        var e = _s.Place(at, p.facing_deg + 180f, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f); bool away = j.Prompt.Length == 0;
        var back = Quaternion.Euler(0, p.facing_deg, 0) * Vector3.back * 2.2f;
        e = _s.Place(at + back, p.facing_deg, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f); bool far = j.Prompt.Length == 0;
        Check("KS-JOB-NOT", "no job prompt facing away from the point or 2 m outside it", away && far, $"facing away {(away ? "none" : "SHOWN")}, 2.2 m out {(far ? "none" : "SHOWN")}");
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
