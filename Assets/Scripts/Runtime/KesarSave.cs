using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Saving and continuing in Kesar (FP1.5, Docs/FP15_SAVE.md): the player's place and facing and every door used, kept by placement id and part
/// name (WORLD-007) in a Save v2 world of Kesar's own. Saves by itself every minute, shortly after a door, on pause and on quit. This thread only
/// copies the numbers; a second one writes them (<see cref="SaveV2.WriteSafe"/>), so no frame waits for the disk. Only the authority writes
/// (IDENTITY-004). It never touches the main game's save, coins or settings. Added by <see cref="KesarWorld"/> in the built game only: in the
/// editor Kesar always starts at home, and a tour never saves.
/// </summary>
[DefaultExecutionOrder(40)]
public sealed partial class KesarSave : MonoBehaviour
{
    public const string WorldId = "W-kesar", District = "kesar";

    /// <summary>A used door as it was left: the placement, the part of its design's contract, the storage region of the placement.</summary>
    public struct DoorState { public string slot, part, region; public bool open; }
    struct Snap { public bool stands; public double x, y, z, day, dayMinutes; public float yaw; public List<DoorState> doors; public string jobs, vehicles; public int change; }

    public static KesarSave Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Instance = null;

    /// <summary>Whether this run of the game saves at all.</summary>
    public static bool Wanted => !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarTour") < 0;
    public static string Root => Path.Combine(KesarWorld.SaveFolder, SaveV2.Folder);
    public static string Backups => Path.Combine(KesarWorld.SaveFolder, "backups");

    /// <summary>True while the player is being put where they left off: the street stays covered until it is over.</summary>
    public static bool Placing => Instance && Instance._placing;
    public SaveV2.Found Found { get; private set; }
    /// <summary>The one plain line about this start (empty: nothing to say).</summary>
    public string Message { get; private set; } = "";
    /// <summary>Whether the last placing had to choose another spot than the saved one.</summary>
    public bool Moved { get; private set; }
    public int Saves { get; private set; }
    public int Failures { get; private set; }
    /// <summary>Milliseconds the game's own thread spent on the last save and the longest so far; milliseconds the writing took.</summary>
    public float LastMainMs { get; private set; } public float WorstMainMs { get; private set; } public float LastWriteMs { get; private set; }
    public bool Writing => _writing;
    /// <summary>Tests only: the timed and door saves wait, so a test knows exactly which save it is stopping.</summary>
    public bool HoldAuto { get; set; }
    /// <summary>Raised by the owners of the money and the jobs on every change, so a save copies them only when they changed.</summary>
    public int MoneyChanged { get; set; }
    /// <summary>The last <see cref="MoneyChanged"/> that is on the disk: a payment is confirmed on screen only once it is (his order 2026-12-23).</summary>
    public int SavedChange { get; private set; }
    /// <summary>The last save's main-thread time in parts, and whether the garbage collector ran inside it (for the stutter check).</summary>
    public string LastMainParts { get; private set; } = "";
    /// <summary>Kesar's money (owned by <see cref="KesarCredits"/>) and job progress (owned by the job system, LIFE-008), on the main thread.
    /// They are copied into the save with the place and the doors, so one save holds all of them or none.</summary>
    public SaveV2.Jobs Jobs { get; private set; } = new SaveV2.Jobs();
    /// <summary>One line for the pause menu.</summary>
    public string Status => _world.readOnly ? "This save is from a newer version. Nothing is saved now." : _error != null ? "Could not save: " + _error : Saves == 0 ? "Saves by itself every minute, on pause and on quit" : "Saved";

    KesarWorld _kesar; KesarPlayer _player; PlayerMotor _motor; CharacterController _cc;
    SaveV2.World _world; bool _writing; Writer _w; string _error, _root; bool _placing, _again, _stands, _quit, _authority; double _x, _y, _z; float _yaw, _nextTimed, _doorDue = -1f, _writeMs;
    Snap _last; int _doorsSaved = -1, _moneySaved = -1, _flight = -1; double _playedSaved; readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
    readonly Collider[] _touch = new Collider[24]; readonly RaycastHit[] _hits = new RaycastHit[24];

    void Awake()
    {
        Instance = this; _kesar = GetComponent<KesarWorld>(); _player = FindAnyObjectByType<KesarPlayer>(); _motor = _player.GetComponent<PlayerMotor>(); _cc = _player.GetComponent<CharacterController>(); _root = Root;
        var o = SaveV2.Open(_root, WorldId); Found = o.found; _world = o.world ?? NewWorld(); SaveV2.Character me = Me(_world);
        if (KesarBuildings.Instance) KesarBuildings.Instance.TakeDoors(Doors(_world)); TakeMoney(); if (KesarClock.Instance) KesarClock.Instance.Resume(_world.meta);   // TIME-004: the saved date and time
        // the first save starts the thread pool and compiles its own code: done here, while the player is held, not in play
        W.Run(() => { }); W.Wait(); Take(true);
        Message = Found switch
        {
            SaveV2.Found.Repaired when o.lost.Count > 0 => "Part of your save was damaged and is lost. The rest is loaded, and the damaged file is kept.",
            SaveV2.Found.Repaired => "Part of your save was damaged. It was taken from the save before, and the damaged file is kept.",
            SaveV2.Found.Previous => "Your last save was damaged. The save before it is loaded, and the damaged one is kept.",
            SaveV2.Found.Unreadable => "Your save is damaged and could not be read. You start from home, and the damaged save is kept.",
            SaveV2.Found.Newer => "This save was made by a newer version of Kesar. You can play, but nothing is saved.",
            _ => "",
        };
        Debug.Log($"[Kesar] save: {Found}, {(me.hasPosition ? "a place" : "no place")}, {Doors(_world).Count} doors{(o.fromPrevious.Count > 0 ? "; from the save before: " + string.Join(", ", o.fromPrevious) : "")}{(o.lost.Count > 0 ? "; lost: " + string.Join(", ", o.lost) : "")}{(o.keptIn != null ? "; damaged files kept in " + o.keptIn : "")}");
        _nextTimed = Time.unscaledTime + WorldSettings.KesarSave.every_s;
        KesarTestHooks.RaiseSaveReady(gameObject);     // the automated checks attach here (only with -kesarSaveTest)
        // the first use of this code costs the most: here it is behind the cover, not in a street
        Take(true); Task.Run(() => { }).Wait();
        if (me.hasPosition) StartCoroutine(Place(new Vector3((float)me.x, (float)me.y, (float)me.z), me.yaw, true)); else if (Message.Length > 0) StartCoroutine(Tell(Message));
        OpenVehicles(o);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>The save's own thread, started once: handing it a save is a signal, not a new task, so the frame never waits on a thread pool.</summary>
    Writer W => _w ??= new Writer();

    sealed class Writer
    {
        // the game's thread only sets two fields: no event, no system call, so it is never made to wait for the scheduler; the writer looks every 20 ms
        volatile Action _work; volatile bool _busy; volatile Exception _error;
        public Exception Error => _error;
        public bool Busy => _busy;
        public Writer() { new System.Threading.Thread(Loop) { IsBackground = true, Name = "Kesar save", Priority = System.Threading.ThreadPriority.BelowNormal }.Start(); }
        void Loop() { while (true) { var w = _work; if (w == null) { System.Threading.Thread.Sleep(20); continue; } try { w(); _error = null; } catch (Exception e) { _error = e; } _work = null; _busy = false; } }
        public void Run(Action a) { _error = null; _busy = true; _work = a; }
        public void Wait() { while (_busy) System.Threading.Thread.Sleep(1); }
    }

    /// <summary>The main thread's own copies of the money and the jobs (the save's second thread only ever reads copies).</summary>
    void TakeMoney() { Jobs = JsonUtility.FromJson<SaveV2.Jobs>(JsonUtility.ToJson(_world.jobs)); _moneySaved = MoneyChanged; SavedChange = MoneyChanged; _playedSaved = Jobs.playedSeconds; }

    static SaveV2.World NewWorld() { var w = new SaveV2.World { worldId = WorldId }; w.meta.createdUtc = DateTime.UtcNow.ToString("o"); return w; }

    /// <summary>This computer's own player. More players are more entries here and in the roster; nothing else changes.</summary>
    static SaveV2.Character Me(SaveV2.World w)
    {
        if (!w.roster.players.Exists(p => p.playerId == SaveV2Migration.LocalPlayer)) w.roster.players.Add(new SaveV2.RosterEntry { playerId = SaveV2Migration.LocalPlayer, characterId = SaveV2Migration.LocalCharacter });
        string id = w.roster.players.Find(p => p.playerId == SaveV2Migration.LocalPlayer).characterId;
        if (!w.characters.TryGetValue(id, out var c)) w.characters[id] = c = new SaveV2.Character { id = id, district = District }; return c;
    }

    static List<DoorState> Doors(SaveV2.World w) { var l = new List<DoorState>(); foreach (var r in w.regions.Values) foreach (var d in r.doors) l.Add(new DoorState { slot = d.slot, part = d.part, region = r.region, open = d.open }); return l; }

    // ---------------------------------------------------------------- when

    void Update()
    {
        if (_writing && !W.Busy)
        {
            _writing = false; LastWriteMs = _writeMs;
            if (W.Error != null) Failed(W.Error); else { Saves++; _error = null; if (_flight > SavedChange) SavedChange = _flight; }
            if (_again) { _again = false; Save(); }
        }
        if (_toastLater != null && _player) { _player.Toast(_toastLater, 8f); _toastLater = null; }
        if (_placing) return;
        // where they last stood on something: a save in the middle of a jump or a fall keeps that
        if (_motor.IsGrounded && !(WorldStreamer.Instance && WorldStreamer.Instance.Holding)) Stand();
        float now = Time.unscaledTime; if (HoldAuto) return; if (_doorDue >= 0f && now >= _doorDue) Save(); else if (now >= _nextTimed) Save(true);
    }

    void Stand()
    {
        var o = WorldStreamer.Instance ? WorldStreamer.Instance.Origin : Vector3.zero; var p = _motor.transform.position;
        _x = (double)p.x + o.x; _y = (double)p.y + o.y; _z = (double)p.z + o.z; _yaw = _motor.transform.eulerAngles.y; _stands = true;
    }

    /// <summary>Money moved or a job changed: saved now, without waiting.</summary>
    public void Soon() { if (!HoldAuto) Save(); }

    /// <summary>A door was used: saved shortly after, once, however many follow.</summary>
    public void DoorUsed() => _doorDue = Time.unscaledTime + WorldSettings.KesarSave.after_door_s;

    void OnApplicationPause(bool paused) { if (paused && Application.isMobilePlatform) SaveNow(); }
    void OnApplicationQuit() { _quit = true; SaveNow(); }

    // ---------------------------------------------------------------- saving

    bool May => !_placing && !_world.readOnly && NetSession.IsAuthority;

    Snap Take(bool all)
    {
        var s = new Snap { stands = _stands, x = _x, y = _y, z = _z, yaw = _motor ? _motor.transform.eulerAngles.y : _yaw, day = KesarClock.Instance ? KesarClock.Instance.GameDay : -1, dayMinutes = KesarClock.Instance ? KesarClock.Instance.DayMinutes : 0 }; var kb = KesarBuildings.Instance;
        if (kb && (all || kb.DoorsChanged != _doorsSaved)) { s.doors = kb.UsedDoors(); _doorsSaved = all ? _doorsSaved : kb.DoorsChanged; }
        // the jobs and the credits (one section): copied when they changed, and every few seconds for the time played
        if (all || MoneyChanged != _moneySaved || Math.Abs(Jobs.playedSeconds - _playedSaved) >= 5.0) { s.jobs = JsonUtility.ToJson(Jobs); s.change = MoneyChanged; if (!all) { _moneySaved = MoneyChanged; _playedSaved = Jobs.playedSeconds; } }
        TakeVehicles(ref s, all);
        return s;
    }

    /// <summary>The local player's look, on their own character record (PT-1b: "body:MaleA;seed:1234"; clothing will add its own keys).
    /// Empty until a body is chosen; a new game (<see cref="StartFromHome"/>) starts a new record, and so a new body.</summary>
    public string Appearance
    {
        get => _world != null ? Me(_world).appearance ?? "" : "";
        // kept with the next save, not written at once: a new game wrote a save in its first second only for this, before the game's own
        // first save (KS-KILLED "the very first save" found one already there; the persistence session, 2026-12-27). A game closed before
        // its first save is a new game again anyway, body included.
        set { if (_world == null || Me(_world).appearance == (value ?? "")) return; Me(_world).appearance = value ?? ""; }
    }

    /// <summary>Saves without a frame waiting for the disk. timed: the minute's save, left out when nothing has changed.</summary>
    public void Save(bool timed = false)
    {
        _nextTimed = Time.unscaledTime + WorldSettings.KesarSave.every_s; _doorDue = -1f; if (!May) return; if (_writing) { _again = true; return; }
        int gc = GC.CollectionCount(0); _clock.Restart(); var s = Take(false); double took = _clock.Elapsed.TotalMilliseconds;
        bool same = Saves > 0 && s.doors == null && s.jobs == null && s.vehicles == null && _error == null && s.stands == _last.stands && Math.Abs(s.x - _last.x) + Math.Abs(s.y - _last.y) + Math.Abs(s.z - _last.z) < 0.01 && Mathf.Abs(Mathf.DeltaAngle(s.yaw, _last.yaw)) < 0.25f && Math.Abs(s.day - _last.day) < 1.0 / 1440;   // a game minute passed: the clock is a change too
        if (!(timed && same)) { _last = s; _authority = NetSession.IsAuthority; _flight = s.jobs != null ? s.change : -1; W.Run(() => Write(s)); _writing = true; LastMainMs = (float)_clock.Elapsed.TotalMilliseconds; WorstMainMs = Mathf.Max(WorstMainMs, LastMainMs); LastMainParts = $"copy {took:0.000} ms, start {LastMainMs - took:0.000} ms{(GC.CollectionCount(0) != gc ? ", garbage collected" : "")}"; }
    }

    /// <summary>Saves and waits until it is on the disk (leaving the game).</summary>
    public bool SaveNow()
    {
        if (_writing) { W.Wait(); if (W.Error != null) Failed(W.Error); _writing = false; } _again = false; _doorDue = -1f;
        if (!May) return false; _authority = NetSession.IsAuthority; var s = Take(false); _last = s;
        try { Write(s); Saves++; _error = null; LastWriteMs = _writeMs; if (s.jobs != null && s.change > SavedChange) SavedChange = s.change; return true; } catch (Exception e) { Failed(e); return false; }
    }

    void Failed(Exception e)
    {
        Failures++; _doorsSaved = -1; _moneySaved = -1; _error = e is IOException || e is UnauthorizedAccessException ? "the disk refused it" : e.GetType().Name; Debug.LogError("[Kesar] save failed: " + e);
        if (!_quit && _player) _player.Toast("Could not save. The last good save is kept, and it is tried again in a minute.", 8f);
    }

    /// <summary>On the second thread, one at a time: the only place that changes the world once the game runs.</summary>
    void Write(Snap s)
    {
        var w = System.Diagnostics.Stopwatch.StartNew(); var me = Me(_world); me.district = District; if (s.stands) { me.hasPosition = true; me.x = s.x; me.y = s.y; me.z = s.z; } if (me.hasPosition) me.yaw = s.yaw;
        if (s.doors != null)
        {
            var at = new Dictionary<string, SaveV2.Door>(StringComparer.Ordinal); foreach (var r in _world.regions.Values) foreach (var d in r.doors) at[d.slot + "/" + d.part] = d;
            foreach (var d in s.doors) if (at.TryGetValue(d.slot + "/" + d.part, out var was)) was.open = d.open; else _world.RegionFor(d.region).doors.Add(new SaveV2.Door { slot = d.slot, part = d.part, open = d.open });
        }
        if (s.jobs != null) _world.jobs = JsonUtility.FromJson<SaveV2.Jobs>(s.jobs);
        WriteVehicles(s);
        if (s.day >= 0) { _world.meta.gameDay = s.day; _world.meta.clockSet = true; _world.meta.dayMinutes = s.dayMinutes; _world.meta.lastSeenUtc = DateTime.UtcNow.ToString("o"); }   // TIME-001, TIME-004
        SaveV2.WriteSafe(_root, _world, _authority); _writeMs = (float)w.Elapsed.TotalMilliseconds;
    }

    /// <summary>Begins again at home with every door as built. The save as it is now is set aside whole first; if that fails, nothing changes.</summary>
    public bool StartFromHome()
    {
        if (_placing) return false; SaveNow();
        try { string kept = SaveV2.SetAside(_root, WorldId, Backups); Debug.Log("[Kesar] started from home; the old save is in " + kept); }
        catch (Exception e) { Debug.LogError("[Kesar] the old save could not be set aside: " + e); _player.Toast("The old save could not be kept, so nothing was changed.", 8f); return false; }
        _world = NewWorld(); Found = SaveV2.Found.None; Message = ""; _stands = false; _last = default; _doorsSaved = -1; TakeMoney(); if (KesarBuildings.Instance) KesarBuildings.Instance.TakeDoors(null);
        NewGameVehicles();
        var home = _kesar.places[0]; StartCoroutine(Place(home.at, home.yaw, false)); return true;
    }

    // ---------------------------------------------------------------- standing them there again

    IEnumerator Tell(string line) { while (_placing || Time.timeSinceLevelLoad < 1f) yield return null; _player.Toast(line, 12f); Debug.Log("[Kesar] told: " + line); }

    /// <summary>Puts the player at a true place, or as near to it as they can safely stand. They are held still until the ground, the building and
    /// its doors are there.</summary>
    public IEnumerator Place(Vector3 at, float yaw, bool tell)
    {
        _placing = true; Moved = false; _motor.AutoForward = false; _motor.enabled = false; bool sane = float.IsFinite(at.x + at.y + at.z + yaw) && Mathf.Abs(at.y) < 3000f;
        var spot = at; bool found = false;
        if (sane && Inside(at))
        {
            yield return Bring(at, yaw); Physics.SyncTransforms(); var l = WorldStreamer.ToLocal(at);
            if (Good(l)) { found = true; var g = l; Rest(ref g); if (Mathf.Abs(g.y - l.y) > 0.05f) { spot = WorldStreamer.ToTrue(g); Moved = true; } }
            else { found = Around(l, out var n); if (found) { spot = WorldStreamer.ToTrue(n); Moved = true; } }
        }
        if (!found)
        {
            Moved = true; foreach (var p in Pavement(sane ? at : _kesar.places[0].at))
            {
                if (!Loaded(p, 1f)) { yield return Bring(p, yaw); Physics.SyncTransforms(); } var l = WorldStreamer.ToLocal(p); if (Rest(ref l) && Good(l, true)) { spot = WorldStreamer.ToTrue(l); found = true; break; }
            }
        }
        if (!found) { spot = _kesar.places[0].at + Vector3.up * 0.05f; yaw = _kesar.places[0].yaw; }
        if (Moved || !sane) { if (!sane) yaw = _kesar.places[0].yaw; yield return Bring(spot, yaw); }
        _kesar.Stand(spot, yaw); _motor.enabled = true; _placing = false; _stands = false; _nextTimed = Time.unscaledTime + WorldSettings.KesarSave.every_s;
        Debug.Log($"[Kesar] placed at {spot.ToString("F3")}{(Moved ? $", not at {at.ToString("F2")}: no safe place to stand there" : "")}");
        if (!tell) { _doorDue = Time.unscaledTime + WorldSettings.KesarSave.after_door_s; yield break; } string line = Message.Length > 0 ? Message : Moved ? "You could not stand where you left off, so you are at the nearest safe place." : "You are where you left off."; StartCoroutine(Tell(line));
    }

    bool Inside(Vector3 t) => t.x > _kesar.areaMin.x + 0.5f && t.x < _kesar.areaMax.x - 0.5f && t.z > _kesar.areaMin.y + 0.5f && t.z < _kesar.areaMax.y - 0.5f;
    static bool Loaded(Vector3 t, float within) { var s = WorldStreamer.Instance; if (!s) return true; foreach (var x in s.tiles) if (x.DistanceTo(t) <= within && !s.IsLoaded(x.scene)) return false; return true; }

    /// <summary>Holds the player at a true place until its tiles are loaded and the building beside it is out with its doors as they were left.</summary>
    IEnumerator Bring(Vector3 at, float yaw)
    {
        _kesar.Stand(at, yaw); float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 90f && !Loaded(at, 8f)) yield return null;
        yield return null; _kesar.Stand(at, yaw); t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 8f && KesarBuildings.Instance && !KesarBuildings.Instance.ReadyAt(WorldStreamer.ToLocal(at))) yield return null;
        yield return null; Physics.SyncTransforms();
    }

    static bool Solid(Collider c) => c && !c.GetComponentInParent<PlayerMotor>() && !c.GetComponentInParent<KesarCitizen>();

    /// <summary>Can the player stand with their feet here: ground under them, room for the whole body, and not shut in something solid.</summary>
    public bool Good(Vector3 feet, bool level = false)
    {
        var g = feet; if (!Rest(ref g) || Mathf.Abs(g.y - feet.y) > 0.3f) return false; feet = g;
        // level ground under the whole body: not a stair, a step's edge or a slope it would slide off after being put down
        // (only for a spot chosen instead: the player's own saved place on a stair stays theirs)
        if (level) for (int i = 0; i < 4; i++) { var q = feet + Quaternion.Euler(0, 90 * i + 45, 0) * Vector3.forward * _cc.radius; var qq = q; if (!Rest(ref qq) || Mathf.Abs(qq.y - feet.y) > 0.1f) return false; }
        // the whole body as the controller sees it (its radius and skin), from just over a step to the head, where it will rest
        float r = _cc.radius + _cc.skinWidth, h = Mathf.Max(_motor.standHeight, _cc.height) + 0.1f /* the tallest the body gets, and a hand above it */; Vector3 lo = feet + Vector3.up * (Mathf.Min(_cc.stepOffset, 0.3f) + r), hi = feet + Vector3.up * (h - r);
        int n = Physics.OverlapCapsuleNonAlloc(lo, hi, r, _touch, ~0, QueryTriggerInteraction.Ignore);
        if (n >= _touch.Length) return false; for (int i = 0; i < n; i++) if (Solid(_touch[i])) return false;
        // not shut in: half a metre free in at least one of eight ways
        bool room = false; for (int i = 0; i < 8 && !room; i++) { var dir = Quaternion.Euler(0, 45 * i, 0) * Vector3.forward; room = !Blocked(lo, hi, r, dir, 0.5f); } if (!room) return false;
        // a body wholly within a wall or a block touches none of its faces: from in there the first thing seen is the back of a face
        int back = 0; var chest = feet + Vector3.up * 1.1f; for (int i = 0; i < 5; i++) if (BackFirst(chest, i == 4 ? Vector3.up : Quaternion.Euler(0, 90 * i + 11, 0) * Vector3.forward)) back++; return back < 3;
    }

    bool Blocked(Vector3 lo, Vector3 hi, float r, Vector3 dir, float dist)
    {
        int n = Physics.CapsuleCastNonAlloc(lo, hi, r * 0.95f, dir, _hits, dist, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (Solid(_hits[i].collider)) return true; return false;
    }

    bool BackFirst(Vector3 from, Vector3 dir)
    {
        bool was = Physics.queriesHitBackfaces; try { Physics.queriesHitBackfaces = false; float front = First(from, dir); Physics.queriesHitBackfaces = true; return First(from, dir) < front - 0.002f; } finally { Physics.queriesHitBackfaces = was; }
    }

    float First(Vector3 from, Vector3 dir) { int n = Physics.RaycastNonAlloc(from, dir, _hits, 30f, ~0, QueryTriggerInteraction.Ignore); float d = 31f; for (int i = 0; i < n; i++) if (_hits[i].distance < d && Solid(_hits[i].collider)) d = _hits[i].distance; return d; }

    /// <summary>Brings a point down onto what is under it: the feet of a round body standing there (a step's edge holds it as it does in play).</summary>
    bool Rest(ref Vector3 feet)
    {
        float r = _cc.radius * 0.8f; int n = Physics.SphereCastNonAlloc(feet + Vector3.up * (0.6f + r), r, Vector3.down, _hits, 1.3f, ~0, QueryTriggerInteraction.Ignore); float best = float.MaxValue; bool ok = false;
        for (int i = 0; i < n; i++) { var h = _hits[i]; if (h.distance <= 0f || h.distance >= best || !Solid(h.collider)) continue; best = h.distance; ok = h.normal.y > 0.5f; }
        if (ok) feet.y += 0.6f - best; return ok;
    }

    /// <summary>The nearest good place on the same storey, up to 6 m off.</summary>
    bool Around(Vector3 feet, out Vector3 spot)
    {
        for (float d = 0f; d <= 6f; d += 0.2f)
        {
            int n = d <= 0f ? 1 : Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * d / 0.35f));
            for (int i = 0; i < n; i++) { spot = feet + Quaternion.Euler(0, 360f * i / n, 0) * Vector3.forward * d; if (Inside(WorldStreamer.ToTrue(spot)) && Rest(ref spot) && Good(spot, true)) { spot.y += 0.02f; return true; } }
        }
        spot = feet; return false;
    }

    /// <summary>Places on the pavements and lanes, the nearest to a true point first.</summary>
    static IEnumerable<Vector3> Pavement(Vector3 at)
    {
        var g = KesarPeople.Instance ? KesarPeople.Instance.Graph : null; if (g == null) yield break; var l = new List<(float d, Vector3 p)>();
        for (int i = 0; i < g.links.Length; i++) for (float t = Mathf.Min(1f, g.links[i].length / 2f); t < g.links[i].length; t += 2f) { g.Band(i, t, out float lo, out float hi); if (hi < lo || g.links[i].kind == KesarWalkGraph.Zebra) continue; var p = g.Point(i, t, (lo + hi) / 2f); l.Add(((p - at).sqrMagnitude, p)); }
        l.Sort((a, b) => a.d.CompareTo(b.d)); for (int i = 0; i < l.Count && i < 200; i++) yield return l[i].p;
    }
}
