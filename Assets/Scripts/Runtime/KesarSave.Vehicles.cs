using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The player's vehicles in Kesar's save (ITEM-006 rev 4, approved by Ishaan 2026-12-27; Docs/proposals/ITEM006_VEHICLE_SAVE.md).
/// <see cref="KesarSave"/> stays the only Kesar save owner: this part copies each persistent vehicle's record (<see cref="KesarVehicle"/>:
/// id, model, owner, condition from its <see cref="VehicleDamage"/>) and its parked place into the "vehicles" section, and on opening puts
/// the record back on the car's body. Ids are never reused (<see cref="SaveV2.Vehicles.Allocate"/>); a record with no body in this
/// build is kept as it is. An existing save without the section is backed up and the backup verified before the first save that adds it;
/// a damaged section is taken from the save before (Save v2), and only if both are damaged does the car return, whole, to its bay, and
/// the player is told. Damage is only ever added to until a repair system exists (his ruling 2026-12-27).
/// </summary>
public sealed partial class KesarSave
{
    /// <summary>What happened to the vehicles on opening, for the logs and checks.</summary>
    public string VehiclesReport { get; private set; } = "";
    /// <summary>Where the backup made before the first vehicles save went (null until made).</summary>
    public string VehiclesBackup { get; private set; }
    /// <summary>What the player was told about the vehicles on opening ("" if nothing).</summary>
    public string VehiclesNote => _vehNote;
    /// <summary>The vehicles were put back (place and condition): the checks wait for this.</summary>
    public bool VehiclesPlaced { get; private set; }
    /// <summary>Every saved car is placed and its place checked (nothing will move it now).</summary>
    public bool VehiclesSettled => VehiclesPlaced && _carsPlacing == 0;
    int _carsPlacing;

    bool _vehBackupNeeded, _vehBackupFailedTold; string _vehSaved; string _vehNote = "";
    // the game's thread's own vehicle list (the writer's thread has the world's, replaced from a copy on each save: never shared)
    SaveV2.Vehicles _vehicles;
    /// <summary>The vehicle records as this session holds them (the checks read them).</summary>
    public SaveV2.Vehicles Vehicles => _vehicles;

    void OpenVehicles(SaveV2.Opened o)
    {
        // a save made before the section existed (FP1.5, M0, PT-1a builds): backed up before the first save that adds it
        _vehicles = JsonUtility.FromJson<SaveV2.Vehicles>(JsonUtility.ToJson(_world.vehicles));
        _vehBackupNeeded = !_world.vehicles.Used && Found != SaveV2.Found.None && !_world.readOnly;
        if (o.fromPrevious.Contains("vehicles")) _vehNote = "Your car's record was damaged. It was taken from the save before.";
        else if (o.lost.Contains("vehicles") || _world.badSections.Contains("vehicles") && !_world.vehicles.Used)
            _vehNote = "Your car's record was damaged and could not be read. Your car is back at its bay, and the damaged file is kept.";
        StartCoroutine(PlaceVehicles());
    }

    /// <summary>Puts each saved vehicle back on its body: condition first (it needs no ground), then its place once the road under it is there.</summary>
    IEnumerator PlaceVehicles()
    {
        yield return null; yield return null;                       // the player and the starter car's skin start first
        var starter = KesarVehicle.ClaimStarter();
        var list = _vehicles; var lines = new List<string>();
        if (starter != null && list.Find(starter.Id.value) == null)
        {
            // no record yet (a new game, or a save from before the section): the starter car as it was built, VEH-000001
            if (list.nextNumber <= 1) list.nextNumber = 2;
            var r = starter.Recovery;
            list.vehicles.Add(new SaveV2.Vehicle { id = starter.Id.value, model = starter.Model, owner = starter.Owner.value ?? "", x = r.x, y = r.y, z = r.z, yaw = r.yaw, recovery = r, condition = new SaveV2.VehicleCondition { model = starter.Model } });
            lines.Add($"{starter.Id.value} new record at its bay");
        }
        foreach (var rec in list.vehicles)
        {
            if (rec.retired) continue;
            var v = starter != null && rec.id == starter.Id.value ? starter : null;
            if (v == null) { lines.Add($"{rec.id} has no body in this build: kept as saved"); continue; }
            if (rec.recovery != null && (rec.recovery.x != 0 || rec.recovery.z != 0)) v.Recovery = rec.recovery;
            if (!string.IsNullOrEmpty(rec.model) && rec.model != v.Model) lines.Add($"{rec.id} saved as {rec.model}, this build has {v.Model}");
            v.SetOwner(new EntityId { value = rec.owner ?? "" });
            // the condition: wait for the Horizon skin (its meshes replace the body's), then put it back once
            var skin = v.GetComponent<SaloonSkin>(); float t0 = Time.realtimeSinceStartup;
            while (skin != null && !skin.Ready && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            // the older car checks expect a whole car in each process (-kesarWholeCar, test runs only): the place is still restored
            var dmg = v.Damage; string notes = KesarTestHooks.WholeCar ? "kept whole for a check that needs a whole car" : dmg != null ? dmg.Restore(rec.condition, v.Model) : "no damage authority";
            lines.Add($"{rec.id} condition {rec.condition.parts.Count} parts, {(rec.condition.dents?.data?.Length ?? 0)} characters of dents, {(rec.condition.paint?.Length ?? 0)} of scratches, {rec.condition.glassGone.Count} panes gone{(notes.Length > 0 ? " (" + notes + ")" : "")}");
            StartCoroutine(PlaceVehicle(v, rec));
        }
        VehiclesReport = string.Join("; ", lines); Debug.Log("[Kesar] vehicles: " + VehiclesReport);
        _vehSaved = null;                                           // the first save after opening writes the section
        if (_vehNote.Length > 0) StartCoroutine(Tell(_vehNote));
    }

    IEnumerator PlaceVehicle(KesarVehicle v, SaveV2.Vehicle rec)
    {
        var car = v.Car; if (car == null) yield break;
        _carsPlacing++;
        try
        {
        var at = new Vector3((float)rec.x, (float)rec.y, (float)rec.z); bool sane = float.IsFinite(at.x + at.y + at.z + rec.yaw) && Mathf.Abs(at.y) < 3000f && Inside(at);
        var bay = new Vector3((float)v.Recovery.x, (float)v.Recovery.y, (float)v.Recovery.z);
        // the car is placed after its skin is ready (up to 20 s): a car the player has already got into, or that has been moved from where
        // the game stood it, is left where it is (2026-12-27: the KS-CRASH rear check had driven it off and the late place pulled it back)
        var stood = WorldStreamer.ToTrue(car.transform.position);
        if (car.Seated || new Vector2(stood.x - bay.x, stood.z - bay.z).sqrMagnitude > 1f) { VehiclesPlaced = true; Debug.Log($"[Kesar] vehicles: {rec.id} already {(car.Seated ? "taken by its driver" : "moved")}: left where it is"); yield break; }
        bool atBay = (at - bay).sqrMagnitude < 0.01f;
        if (!sane) { at = bay; rec.yaw = v.Recovery.yaw; atBay = true; Tell2($"{rec.id}: its saved place was not a place; back at its bay"); }
        car.PlaceParked(WorldStreamer.ToLocal(at), Quaternion.Euler(0f, rec.yaw, 0f));
        VehiclesPlaced = true;
        // a saved place is checked once the ground and the buildings round it are there: inside a building or with nothing under it,
        // the car goes to its recovery spot and the player is told; a valid place is never moved
        while (!Loaded(at, 8f) || KesarBuildings.Instance && !KesarBuildings.Instance.ReadyAt(WorldStreamer.ToLocal(at))) yield return new WaitForSeconds(0.5f);
        float t0 = Time.time; while (!car.Settled && Time.time - t0 < 6f) yield return null;
        if (atBay || CarPlaceGood(car)) yield break;
        var now = WorldStreamer.ToTrue(car.transform.position);
        if (car.Seated || new Vector2(now.x - at.x, now.z - at.z).sqrMagnitude > 1f) yield break;     // taken or moved meanwhile: never pulled back
        car.PlaceParked(WorldStreamer.ToLocal(bay), Quaternion.Euler(0f, v.Recovery.yaw, 0f));
        Tell2("Your car could not stay where it was left, so it is back at its bay.");
        }
        finally { _carsPlacing--; }
    }

    void Tell2(string line) { Debug.Log("[Kesar] vehicles: " + line); StartCoroutine(Tell(line)); }

    /// <summary>A parked car's place is good: ground under it, and its body not inside anything solid but the ground it stands on.</summary>
    static bool CarPlaceGood(DrivableCar car)
    {
        var t = car.transform; var box = car.GetComponent<BoxCollider>(); if (box == null) return true;
        var centre = t.TransformPoint(box.center + Vector3.up * 0.15f); var half = Vector3.Scale(box.size * 0.5f, t.lossyScale) - new Vector3(0.05f, 0.2f, 0.05f);
        var hits = Physics.OverlapBox(centre, Vector3.Max(half, Vector3.one * 0.05f), t.rotation, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.transform.IsChildOf(t) || h is TerrainCollider || h is WheelCollider) continue;
            if (h.GetComponentInParent<KesarCitizen>() || h.GetComponentInParent<PlayerMotor>() || h.GetComponentInParent<DrivableCar>()) continue;
            return false;
        }
        return Physics.Raycast(t.position + Vector3.up * 1f, Vector3.down, 3f, ~LayerMask.GetMask("Vehicle", "Player", "Civilian"), QueryTriggerInteraction.Ignore);
    }

    /// <summary>On the game's thread: the vehicles section's text when anything in it changed (place when parked, condition, owner).</summary>
    void TakeVehicles(ref Snap s, bool all)
    {
        if (!VehiclesPlaced) return;                                 // before the records are back on their bodies, the saved ones stand
        var list = _vehicles; if (list == null) return;
        var copy = JsonUtility.FromJson<SaveV2.Vehicles>(JsonUtility.ToJson(list));    // the writer's thread only ever sees a copy
        foreach (var rec in copy.vehicles)
        {
            if (rec.retired) continue;
            var v = KesarVehicle.Starter != null && KesarVehicle.Starter.Id.value == rec.id ? KesarVehicle.Starter : null; if (v == null) continue;
            var car = v.Car; if (car == null) continue;
            rec.model = v.Model; rec.owner = v.Owner.value ?? ""; rec.recovery = v.Recovery;
            if (v.Damage != null) rec.condition = v.Damage.Capture(v.Model);
            // the place: only a parked car that has come to rest; while it is driven, the last parked place stands (a car is never saved
            // moving or half in the air). Quitting while driving: the place it stopped at, else its recovery spot (the approved rule).
            bool driven = car.Seated || DrivableCar.Driving == car;
            bool stopped = Mathf.Abs(car.ForwardSpeed) < 0.5f && car.Body != null && car.Body.linearVelocity.sqrMagnitude < 0.25f && OnFourWheels(car);
            if (!driven && car.Settled || driven && _quit && stopped) { var p = WorldStreamer.ToTrue(car.transform.position); rec.x = p.x; rec.y = p.y; rec.z = p.z; rec.yaw = car.transform.eulerAngles.y; }
            else if (driven && _quit) { rec.x = v.Recovery.x; rec.y = v.Recovery.y; rec.z = v.Recovery.z; rec.yaw = v.Recovery.yaw; }
            if (driven && _quit && car.FindExit(out var door)) { var d = WorldStreamer.ToTrue(door); s.stands = true; s.x = d.x; s.y = d.y; s.z = d.z; s.yaw = car.transform.eulerAngles.y; }   // beside the driver's door
        }
        string json = JsonUtility.ToJson(copy);
        if (all || json != _vehSaved) { s.vehicles = json; if (!all) _vehSaved = json; }
    }

    static bool OnFourWheels(DrivableCar car) { int on = 0; foreach (var w in new[] { car.frontLeft, car.frontRight, car.rearLeft, car.rearRight }) if (w != null && w.isGrounded) on++; return on == 4; }

    /// <summary>On the writer's thread: the section goes into the world, after the verified backup the first time an older save gains it.</summary>
    void WriteVehicles(Snap s)
    {
        if (s.vehicles == null) return;
        if (_vehBackupNeeded)
        {
            try { VehiclesBackup = BackupBeforeVehicles(); _vehBackupNeeded = false; Debug.Log("[Kesar] vehicles: the save before the vehicles section is backed up and checked in " + VehiclesBackup); }
            catch (Exception e)
            {
                // never migrate without the backup: this save goes without the section (the car keeps its place in memory) and it is tried again
                Debug.LogError("[Kesar] vehicles: the backup before adding the vehicles section failed, so the section is not written yet: " + e.Message);
                _vehSaved = null; if (!_vehBackupFailedTold) { _vehBackupFailedTold = true; _toastLater = "Your car's place could not be saved yet. The rest of the game is saved."; }
                return;
            }
        }
        _world.vehicles = JsonUtility.FromJson<SaveV2.Vehicles>(s.vehicles);
    }
    volatile string _toastLater;

    /// <summary>Copies the whole save as it is on the disk aside and checks the copy opens whole with the same contents. Throws if not.</summary>
    string BackupBeforeVehicles()
    {
        string from = Path.Combine(_root, WorldId); if (!Directory.Exists(from)) return null;
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), into = Path.Combine(Backups, "before-vehicles-" + stamp);
        for (int i = 2; Directory.Exists(into); i++) into = Path.Combine(Backups, $"before-vehicles-{stamp}_{i}");
        string world = Path.Combine(into, WorldId);
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string to = Path.Combine(world, f.Substring(from.Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to, false);
        }
        var a = SaveV2.Open(_root, WorldId); var b = SaveV2.Open(into, WorldId);
        if (b.world == null || b.found != a.found || SaveV2.Fingerprint(a.world) != SaveV2.Fingerprint(b.world))
            throw new IOException($"the backup does not match the save ({b.found} against {a.found})");
        return into;
    }

    /// <summary>Starting again from home: the vehicles start again too, each whole at its recovery spot (a new game, his choice).</summary>
    void NewGameVehicles()
    {
        VehiclesPlaced = false; _vehBackupNeeded = false; _vehSaved = null; _vehicles = new SaveV2.Vehicles(); StartCoroutine(PlaceVehiclesNew());
    }

    IEnumerator PlaceVehiclesNew()
    {
        var v = KesarVehicle.Starter; if (v != null && v.Damage != null) v.Damage.Repair();
        yield return PlaceVehicles();
    }
}
