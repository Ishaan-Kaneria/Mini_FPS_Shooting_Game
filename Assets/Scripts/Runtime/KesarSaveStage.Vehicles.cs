using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// KS-VEHSAVE (ITEM-006 vehicle persistence, approved by Ishaan 2026-12-27): each step is one moment of a multi-process journey that
/// Tools/Cloud/remote/kesar-save.sh part "vehsave" strings together (save, quit, continue): parked outside a shop with its damage, an
/// origin shift, quitting while stopped and while moving, damaged sections, an old save gaining the car, and loading again and again.
/// What a step expects is written to the run's folder by the step before the quit (veh-&lt;name&gt;.json).
/// </summary>
public sealed partial class KesarSaveStage
{
    [System.Serializable] class VehSeen
    {
        public double x, y, z; public float yaw; public string parts = "", dents = "", paint = "", glass = "", wear = "", owner = "", model = "";
        public float most; public double px, py, pz; public int bodies, records; public long next;
    }

    static string PartsLine(SaveV2.VehicleCondition c) => string.Join(",", c.parts.OrderBy(p => p.key).Select(p => $"{p.key}={p.value:0.0000}"));
    static string WearLine(SaveV2.VehicleCondition c) => string.Join(",", c.wear.OrderBy(p => p.key).Select(p => $"{p.key}={p.value:0.000}"));
    static string Hash(string s) { if (string.IsNullOrEmpty(s)) return ""; using var h = System.Security.Cryptography.SHA256.Create(); return System.BitConverter.ToString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 16) + $"/{s.Length}"; }

    VehSeen SeeVehicle(KesarVehicle v)
    {
        var car = v.Car; var c = v.Damage != null ? v.Damage.Capture(v.Model) : new SaveV2.VehicleCondition(); var p = WorldStreamer.ToTrue(car.transform.position); var me = WorldStreamer.ToTrue(_m.transform.position);
        var dents = car.GetComponent<CarDents>(); float most = dents ? dents.MostDisplaced(out _, out _) : 0f;
        return new VehSeen
        {
            x = p.x, y = p.y, z = p.z, yaw = car.transform.eulerAngles.y, parts = PartsLine(c), dents = Hash(c.dents?.data), paint = Hash(c.paint),
            glass = string.Join(",", c.glassGone.OrderBy(g => g)) + "|" + string.Join(",", c.glassCracked.OrderBy(g => g.key).Select(g => g.key + "=" + g.value)), wear = WearLine(c),
            owner = v.Owner.value ?? "", model = v.Model, most = most, px = me.x, py = me.y, pz = me.z,
            bodies = FindObjectsByType<KesarVehicle>(FindObjectsSortMode.None).Count(k => k.Id == KesarVehicle.StarterId),
            records = _s.Vehicles != null ? _s.Vehicles.vehicles.Count(r => r.id == KesarVehicle.StarterId.value && !r.retired) : -1, next = _s.Vehicles != null ? _s.Vehicles.nextNumber : -1,
        };
    }

    string VehFile(string name) => Path.Combine(_dir, $"veh-{name}.json");

    /// <summary>Waits until the saved vehicles are back on their bodies and the starter car has come to rest.</summary>
    IEnumerator VehReady()
    {
        float t0 = Time.realtimeSinceStartup; while (!_s.VehiclesSettled && Time.realtimeSinceStartup - t0 < 30f) yield return null;
        var v = KesarVehicle.Starter; t0 = Time.realtimeSinceStartup; while (v && !v.Car.Settled && !v.Car.Seated && Time.realtimeSinceStartup - t0 < 30f) yield return null; yield return Wait(0.5f);
    }

    /// <summary>veh-is: one starter car, one record, VEH-000001, the player's, Saloon, the next id 2 (and, for "bay", at its bay; "whole": no damage).</summary>
    IEnumerator VehIs(string what)
    {
        yield return VehReady(); var v = KesarVehicle.Starter; if (!v) { Check("KS-VEHSAVE-" + what, "the starter car", false, "no starter car"); yield break; }
        var s = SeeVehicle(v); var bay = new Vector3((float)v.Recovery.x, (float)v.Recovery.y, (float)v.Recovery.z); float fromBay = Vector2.Distance(new Vector2((float)s.x, (float)s.z), new Vector2(bay.x, bay.z));
        bool ok = s.bodies == 1 && s.records == 1 && s.owner == KesarEntity.Player.value && s.model == "Saloon" && s.next == 2;
        if (what.Contains("bay") && fromBay > 0.3f) ok = false;
        if (what.Contains("whole") && (s.parts.Length > 0 || s.dents.Length > 0 || s.most > 0.001f)) ok = false;
        Check("KS-VEHSAVE-" + what, $"one starter car and one record: VEH-000001, the player's, Saloon, next id 2{(what.Contains("bay") ? ", at its bay" : "")}{(what.Contains("whole") ? ", whole" : "")}", ok,
            $"bodies {s.bodies}, records {s.records}, owner {s.owner}, model {s.model}, next {s.next}, {fromBay:0.00} m from the bay, parts [{s.parts}], dents {s.dents}, most dented {s.most * 100f:0.0} cm; {_s.VehiclesReport}; note '{_s.VehiclesNote}'");
    }

    /// <summary>veh-park: the starter car parked on Station Road by the shops, left to come to rest.</summary>
    IEnumerator VehPark()
    {
        var v = KesarVehicle.Starter; var car = v.Car; if (car.Seated) { car.Leave(); yield return Wait(3f); }
        var pts = Stretch("station", false, -4430, -4300, out var d, out var left); var spot = new Vector3(pts[0].x, 0f, pts[0].y) + new Vector3(left.x, 0f, left.y) * 1.5f;
        var e = _s.Place(spot - new Vector3(left.x, 0f, left.y) * 3f + Vector3.up * 200f, 0f, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        var local = WorldStreamer.ToLocal(spot); float gy = GroundBelow(local + Vector3.up * 400f, car.Body, 800f);
        car.PlaceParked(new Vector3(local.x, gy + 0.7f, local.z), Quaternion.Euler(0f, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 7f, 0f));
        float t0 = Time.realtimeSinceStartup; while (!car.Settled && Time.realtimeSinceStartup - t0 < 15f) yield return null; yield return Wait(0.5f);
        Check("KS-VEHSAVE-park", "the car parks by the shops and comes to rest", car.Settled, car.SettleReport);
    }

    /// <summary>veh-mark: what the car is now, for the next process to compare (after a save on the way out).</summary>
    IEnumerator VehMark(string name)
    {
        yield return Wait(0.5f); var v = KesarVehicle.Starter; var s = SeeVehicle(v); File.WriteAllText(VehFile(name), JsonUtility.ToJson(s, true));
        Say($"INFO KS-VEHSAVE-mark {name}: at ({s.x:0.00}, {s.y:0.00}, {s.z:0.00}) facing {s.yaw:0.0}, parts [{s.parts}], dents {s.dents}, paint {s.paint}, glass {s.glass}, wear [{s.wear}], most dented {s.most * 100f:0.0} cm");
    }

    /// <summary>veh-check: after a continue, the car is where and as it was: place within 5 cm (10 cm up and down: it settles again),
    /// heading within 1 degree, every part, dent, scratch, pane and tyre exactly, the body's deepest dent within 1 mm; one car, one record.</summary>
    IEnumerator VehCheck(string name)
    {
        yield return VehReady(); string id = "KS-VEHSAVE-" + name;
        if (!File.Exists(VehFile(name))) { Check(id, "the car as it was left", false, "nothing marked as " + name); yield break; }
        var was = JsonUtility.FromJson<VehSeen>(File.ReadAllText(VehFile(name))); var now = SeeVehicle(KesarVehicle.Starter);
        float flat = Vector2.Distance(new Vector2((float)was.x, (float)was.z), new Vector2((float)now.x, (float)now.z)), up = Mathf.Abs((float)(was.y - now.y)), turn = Mathf.Abs(Mathf.DeltaAngle(was.yaw, now.yaw));
        var bad = new System.Collections.Generic.List<string>();
        if (flat > 0.05f) bad.Add($"MOVED {flat * 100f:0.0} cm"); if (up > 0.10f) bad.Add($"height {up * 100f:0.0} cm off"); if (turn > 1f) bad.Add($"turned {turn:0.0} deg");
        if (was.parts != now.parts) bad.Add($"PARTS [{was.parts}] -> [{now.parts}]"); if (was.dents != now.dents) bad.Add($"DENTS {was.dents} -> {now.dents}");
        if (was.paint != now.paint) bad.Add($"SCRATCHES {was.paint} -> {now.paint}"); if (was.glass != now.glass) bad.Add($"GLASS {was.glass} -> {now.glass}");
        if (was.wear != now.wear) bad.Add($"WEAR [{was.wear}] -> [{now.wear}]"); if (Mathf.Abs(was.most - now.most) > 0.001f) bad.Add($"deepest dent {was.most * 100f:0.00} -> {now.most * 100f:0.00} cm");
        if (now.bodies != 1 || now.records != 1) bad.Add($"{now.bodies} cars and {now.records} records with the id");
        Check(id, "the car is where and as it was left: place, heading, parts, dents, scratches, glass, tyres; one car, one record", bad.Count == 0,
            (bad.Count == 0 ? $"{flat * 100f:0.0} cm and {turn:0.0} deg from where it was left, deepest dent {now.most * 100f:0.0} cm, dents {now.dents}, scratches {now.paint}" : string.Join("; ", bad)) + $"; {_s.VehiclesReport}");
    }

    /// <summary>veh-drive stop|moving: in the car, a few seconds' drive along Station Road, then stopped with the brakes on (or still
    /// going), and the process quits there, still in the car. The expectation is written for veh-drove.</summary>
    IEnumerator VehDrive(string how)
    {
        var v = KesarVehicle.Starter; var car = v.Car; var rb = car.Body;
        var right = car.transform.right; right.y = 0f; var at = WorldStreamer.ToTrue(car.transform.position);
        var e = _s.Place(at - right.normalized * 2.6f + Vector3.up * 200f, car.transform.eulerAngles.y, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f);
        car.Enter(); float t0 = Time.realtimeSinceStartup; while (!car.Seated && Time.realtimeSinceStartup - t0 < 6f) yield return null;
        if (!car.Seated) { Check("KS-VEHSAVE-drive-" + how, "in the car", false, "could not get in"); yield break; }
        Vector2 cmd = new Vector2(0f, 0.6f); DrivableCar.Autopilot = () => cmd;
        t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 4f) yield return null;
        if (how == "stop") { cmd = new Vector2(0f, -1f); t0 = Time.realtimeSinceStartup; while (Mathf.Abs(car.ForwardSpeed) > 0.05f && Time.realtimeSinceStartup - t0 < 8f) yield return null; cmd = Vector2.zero; yield return Wait(1.5f); }
        var p = WorldStreamer.ToTrue(car.transform.position); car.FindExit(out var door); var dt = WorldStreamer.ToTrue(door);
        var exp = new VehSeen { x = how == "stop" ? p.x : v.Recovery.x, y = how == "stop" ? p.y : v.Recovery.y, z = how == "stop" ? p.z : v.Recovery.z, yaw = how == "stop" ? car.transform.eulerAngles.y : v.Recovery.yaw, px = dt.x, py = dt.y, pz = dt.z };
        File.WriteAllText(VehFile("drive-" + how), JsonUtility.ToJson(exp, true));
        Say($"INFO KS-VEHSAVE-drive-{how}: quitting in the car at {car.ForwardSpeed * 3.6f:0.0} km/h at ({p.x:0.0}, {p.z:0.0}); expected the car at ({exp.x:0.0}, {exp.z:0.0}) and the player by the door ({dt.x:0.0}, {dt.z:0.0})");
        // the process quits next, still in the car (moving: still under throttle)
    }

    /// <summary>veh-drove stop|moving: after a quit in the car, the car is parked where it stopped (moving: at its recovery spot, the
    /// approved rule), and the player stands out of it, by where its door was.</summary>
    IEnumerator VehDrove(string how)
    {
        yield return VehReady(); string id = "KS-VEHSAVE-quit-" + how; DrivableCar.Autopilot = null;
        if (!File.Exists(VehFile("drive-" + how))) { Check(id, "after quitting in the car", false, "no drive was marked"); yield break; }
        var exp = JsonUtility.FromJson<VehSeen>(File.ReadAllText(VehFile("drive-" + how))); var car = KesarVehicle.Starter.Car;
        var p = WorldStreamer.ToTrue(car.transform.position); var me = WorldStreamer.ToTrue(_m.transform.position);
        float carOff = Vector2.Distance(new Vector2(p.x, p.z), new Vector2((float)exp.x, (float)exp.z)), meOff = Vector2.Distance(new Vector2(me.x, me.z), new Vector2((float)exp.px, (float)exp.pz));
        bool ok = carOff <= (how == "stop" ? 0.3f : 0.3f) && meOff <= (how == "stop" ? 1.5f : 25f) && !car.Seated && car.Settled;
        Check(id, how == "stop" ? "quit stopped in the car: the car parked where it stopped, the player by its door" : "quit while moving: the car back at its recovery spot, the player out by where the door was", ok,
            $"car {carOff:0.00} m from where expected, player {meOff:0.00} m from the door, {(car.Seated ? "SEATED" : "out")}, {(car.Settled ? "settled" : "NOT settled")}");
    }

    /// <summary>veh-migrated: an older save without the section continued: the backup was made before the first save with it, and opens whole.</summary>
    IEnumerator VehMigrated()
    {
        yield return VehReady(); _s.Save(); float t0 = Time.realtimeSinceStartup; while ((_s.Writing || _s.Saves == 0) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
        var b = _s.VehiclesBackup; bool ok = b != null && Directory.Exists(Path.Combine(b, KesarSave.WorldId));
        var opened = ok ? SaveV2.Open(b, KesarSave.WorldId) : null; ok = ok && opened.world != null && opened.found == SaveV2.Found.Whole && !opened.world.vehicles.Used;
        File.WriteAllText(Path.Combine(_dir, "veh-backup.txt"), b ?? "");
        Check("KS-VEHSAVE-migrate", "an older save gains the car once, after a verified backup of it as it was", ok, $"backup {(b ?? "NONE")}, opens {(opened != null ? opened.found.ToString() : "-")}, saves {_s.Saves}");
    }

    /// <summary>veh-note taken|lost: the player was told what happened to a damaged vehicles section.</summary>
    IEnumerator VehNote(string what)
    {
        yield return VehReady(); string n = _s.VehiclesNote;
        bool ok = what == "taken" ? n.Contains("taken from the save before") : what == "lost" ? n.Contains("back at its bay") : n.Length == 0;
        Check("KS-VEHSAVE-note-" + what, "the player is told plainly what happened to the car's record", ok, $"'{n}'");
    }
}
