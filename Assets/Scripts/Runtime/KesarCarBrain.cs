using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An AI driver for one Kesar car (NPC-010, proposed 2026-12-23, Ishaan's Option A): it follows a route in its lane, keeps to the road's
/// limit (WORLD-010), and gives way to people. It predicts where each person ahead will be when the car gets there; slows behind someone
/// in the lane and follows at their pace; stops for a crossing; honks only after a wait and gives time to move; edges round a person who
/// stays put when the road has the room and nothing comes the other way; otherwise backs off a little and waits again. It never drives
/// into anyone: the brake is always earlier than the gap, and a stop is a safe temporary stop, not a failure. Only a wait past
/// <see cref="blockedAfter"/> at one place is a blocked route, and it says so (<see cref="Blocked"/>).
/// </summary>
/// <remarks>
/// It gives the car's pedals and wheel as <see cref="DrivableCar.aiDriver"/> (a car nobody sits in) or the test's
/// <see cref="DrivableCar.Autopilot"/> (the player's car driven for him). People are found by their KesarCitizen capsule and tracked
/// here (their velocity from their last positions), so nothing in workstream C has to change for the car to see them; cars by
/// <see cref="KesarVehicles"/>. Route points are true (basin) metres in the left-hand lane (WORLD-008).
/// </remarks>
[System.Serializable]
public sealed class KesarCarBrain
{
    public enum State { Driving, Following, Stopped, Honking, Passing, Reversing, Arrived, Blocked }

    [Header("Speed")]
    [Tooltip("Comfortable braking, m/s2: how early it starts slowing for someone ahead.")] public float decel = 3.5f;
    [Tooltip("Corner speed at a bend, m/s, before the road's limit.")] public float cornerSpeed = 4f;
    [Tooltip("Keep to the road's limit (an AI car, NPC-010). Off: drive as a player may (NPC-012), up to the car's own top speed, still giving way to people.")] public bool keepToLimits = true;
    [Tooltip("Speed when WORLD-010's limits are not in the game's data (the rule not yet approved): a careful crawl, m/s, never a limit.")] public float unknownLimit = 4f;
    [Header("People")]
    [Tooltip("Metres to stop short of a person ahead, bumper to body.")] public float stopGap = 3.5f;
    [Tooltip("Clear width either side of the car's body that a person must be outside of, m, for the car to pass at speed.")] public float sideClear = 0.8f;
    [Tooltip("Passing someone who stays put: the clear width kept from them, m, at walking pace.")] public float passClear = 1.2f;
    [Tooltip("Passing speed, m/s.")] public float passSpeed = 2.2f;
    [Tooltip("Speed past someone within half a metre of the body, m/s (a narrow lane, a wall).")] public float besideSpeed = 1.2f;
    [Tooltip("Speed past someone walking within about a metre of the car's side path, m/s: a driver slows to pass close to a person on the road edge, so a step towards the car meets a car it can stop.")] public float closePassSpeed = 3f;
    [Tooltip("Seconds stopped behind someone before the first horn.")] public float hornAfter = 3f;
    [Tooltip("Seconds between horns while still held up; at most three.")] public float hornEvery = 5f;
    [Tooltip("Seconds stopped behind someone who does not move before it tries to edge round.")] public float passAfter = 6f;
    [Tooltip("Seconds stopped with no way round before it backs off a little to give room.")] public float backOffAfter = 18f;
    [Tooltip("Metres it backs off, at most.")] public float backOffMetres = 4f;
    [Tooltip("Seconds held at one place (within 3 m) after which the route counts as blocked (it still waits safely).")] public float blockedAfter = 75f;

    public State Now { get; private set; } = State.Driving;
    public bool Arrived => Now == State.Arrived;
    public bool Blocked { get; private set; }
    // what happened, for the proof
    public int Stops { get; private set; }
    /// <summary>What each stop was for (the hazard's description when it began), in order: the checks tell a stop for the people a case
    /// placed from a stop for the town's own walkers crossing.</summary>
    [System.NonSerialized] public readonly System.Collections.Generic.List<string> StopFor = new System.Collections.Generic.List<string>();
    /// <summary>What each stop was for, as the object itself (a person's collider, a car), beside StopFor's description: the checks
    /// attribute stops by identity, never by parsing names (Ishaan 2026-12-26). Null for a stop with nothing ahead (the route's end).</summary>
    [System.NonSerialized] public readonly System.Collections.Generic.List<Object> StopForWho = new System.Collections.Generic.List<Object>();
    Object _hazardWho;
    public float StoppedSeconds { get; private set; }
    public int Honks { get; private set; }
    public int Passes { get; private set; }
    public int BackOffs { get; private set; }
    /// <summary>The nearest any person came to the car's body while it moved, m.</summary>
    public float NearestPerson { get; private set; } = float.PositiveInfinity;
    /// <summary>Ishaan 2026-12-25 (option 3 safeguards, and Codex's review of a002b79a): actual contact with anyone around the WHOLE car
    /// at every speed, standing still included. A touch is a person's body (0.3 m half width) touching or inside the car's footprint. Each
    /// touch is followed for as long as it lasts, frame by frame: how far the car's own motion at that point (speed and turn: the rear
    /// swinging out counts, however slow, below 0.05 m/s too) pushed into them, and how far they moved into it. Once the car has pushed
    /// 1.5 cm into someone during a touch it is a strike, counted then, also when the touch began with a car standing still or with a faster
    /// walker coming in (then it is <b>mutual closing</b>, a strike too). A touch that ends without a strike is <b>walked into</b> (they moved
    /// 1 cm or more into it) or <b>resting</b> (neither did). Counted once per touch.</summary>
    public int ContactsStruck { get; private set; }
    public int ContactsMutual { get; private set; }
    public int ContactsApproached { get; private set; }
    public int ContactsResting { get; private set; }
    public float DeepestContact { get; private set; }
    /// <summary>The most the car's own motion pushed into anyone in one touch, metres (0 when it never pushed).</summary>
    public float MostCarPush { get; private set; }
    public string FirstStruck { get; private set; } = "";
    public string ContactLine => $"struck {ContactsStruck} (mutual closing {ContactsMutual}){(FirstStruck.Length > 0 ? " (first: " + FirstStruck + ")" : "")}, walked into it {ContactsApproached}, resting {ContactsResting}, deepest {DeepestContact:0.00} m, most pushed by the car {MostCarPush * 100f:0.0} cm";
    /// <summary>One touch, followed until it ends. <see cref="Step"/> is the whole classification, so a check can feed it exact motion.</summary>
    public class Touch
    {
        public Vector3 at; public float carPush, theyPush, t, carNet, carSmooth; public bool struck;
        /// <summary>Diagnostics (2026-12-27, the intermittent deadlock strike): how deep they were when the touch began, when, and who.</summary>
        public float startDepth, startTime; public string startWho = "";
        // 1.5 cm of the car's own net motion into someone during a touch is a strike. It was 1 cm: a parked car rocking +-1 cm on its
        // springs sits about 1 cm in from where a touch began (the swing's middle), so 1 cm called rocking a strike (KCS-05)
        public const float Push = 0.015f;
        /// <summary>Adds one frame: the car's speed into them at that point (m/s, any sign) for dt, and how far they moved into it (m).
        /// True the frame it becomes a strike.</summary>
        public bool Step(float carInSpeed, float theyIn, float dt)
        {
            // the car's NET travel into them, so a parked car rocking on its springs (in and out by turns) adds nothing: summing only the
            // inward halves made 1 cm of "push" out of a car standing at 0.00 m/s while a walker came 34 cm into its side (job
            // 20261225-053640, reverse and deadlock); a car that really creeps or swings in still adds up, however slowly
            // (the speed smoothed over half a second first: a 1.5 Hz rock of +-5 mm averages out, a steady creep of 0.01 m/s does not)
            carSmooth = Mathf.Lerp(carSmooth, carInSpeed, Mathf.Clamp01(Mathf.Max(0f, dt) / 0.5f));
            carNet += carSmooth * Mathf.Max(0f, dt); carPush = Mathf.Max(carPush, carNet); theyPush += Mathf.Max(0f, theyIn);
            if (struck || carPush < Push) return false;
            return struck = true;
        }
        public bool Mutual => theyPush >= Push;
        public string Kind => struck ? (Mutual ? "mutual closing" : "car into them") : theyPush >= Push ? "walked into the car" : "resting";
    }
    readonly Dictionary<Collider, Touch> _touching = new Dictionary<Collider, Touch>();
    readonly List<Collider> _touchGone = new List<Collider>();
    /// <summary>The clearance with 0.6 m at both bumpers in either direction (the stricter reading), and who it was.</summary>
    public float NearestPersonAllRound { get; private set; } = float.PositiveInfinity; public string NearestWhatAllRound { get; private set; } = "";
    public string Why { get; private set; } = "";
    /// <summary>The longest single hold at one place, seconds (a legitimate wait or the start of a deadlock).</summary>
    public float LongestHold { get; private set; }
    /// <summary>The most the car went over the road's limit while keeping to limits, m/s (NPC-010: AI drivers obey WORLD-010).</summary>
    public float WorstOverLimit { get; private set; }
    /// <summary>Seconds driven with limits applied, and the time-weighted limit sum (for the average limit on the route).</summary>
    public float LimitSeconds { get; private set; }
    /// <summary>Who came nearest while the car moved, where and how (for a failed check).</summary>
    public string NearestWhat { get; private set; } = "";
    public bool LimitsKnown { get; private set; }

    DrivableCar _car; List<Vector2> _pts; int _seg; float _offset, _offsetGoal, _shiftNow;
    float _heldSince = -1f, _lastHorn = -99f, _backFrom = -1f; Vector3 _backStart, _heldAt; int _hornsThisHold;
    readonly Dictionary<Collider, (Vector3 p, float t, Vector3 v)> _track = new Dictionary<Collider, (Vector3, float, Vector3)>();
    // Everyone in the world, refreshed twice a second (a physics search filled up with shop goods and walls in the bazaar before it
    // reached the people: job 20261224-024012, standing people found 0.3 m from the bumper). Read from KesarPeople.Live.
    static readonly List<Collider> _people = new List<Collider>(); static float _peopleAt = -1f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetPeople() { _people.Clear(); _peopleAt = -1f; }
    static List<Collider> People()
    {
        if (Time.time - _peopleAt < 0.5f && _peopleAt <= Time.time) return _people;
        _peopleAt = Time.time; _people.Clear();
        var live = KesarPeople.Live;                                    // C's live list (C3c), kept as people appear and go
        for (int j = 0; j < live.Count; j++)
        {
            var k = live[j]; if (k == null) continue;
            Collider best = null;
            foreach (var c in k.GetComponentsInChildren<Collider>()) if (c.enabled && !c.isTrigger && (best == null || c is CapsuleCollider)) best = c;
            if (best != null) _people.Add(best);
        }
        return _people;
    }
    bool _justBacked; float _waitBehind = -1f;   // a back-off just ended; the gap ahead when it did (-1: not waiting after one)
    bool _wasStopped, _closeBeside, _closePass; float _besideGap = float.PositiveInfinity;

    public KesarCarBrain(DrivableCar car, List<Vector2> route) { _car = car; _pts = route; }

    Vector2 Pos() { var t = WorldStreamer.ToTrue(_car.transform.position); return new Vector2(t.x, t.z); }
    Vector2 Fwd() { var f = _car.transform.forward; return new Vector2(f.x, f.z).normalized; }

    /// <summary>Only the clearance measure (NearestPerson), for a manoeuvre driven by someone else's pedals (the reverse after arriving).</summary>
    public void Measure() { if (_car != null) Hazard(_car.ForwardSpeed, out _, out _, out _); }

    /// <summary>The wheel and pedals for this frame: x steer -1..1, y throttle (+) or brake/reverse (-).</summary>
    public Vector2 Move()
    {
        if (_car == null || _pts == null || _pts.Count < 2) return Vector2.zero;
        var p = Pos(); float v = _car.ForwardSpeed;
        if (Now == State.Arrived) return new Vector2(0f, Mathf.Abs(v) > 0.3f ? -Mathf.Sign(v) : 0f);
        if (Now == State.Reversing) { Hazard(v, out _, out _, out _); return BackOff(v); }   // measured while backing off too (the rear leads)

        // ---- the route: pure pursuit on the lane line, shifted by the passing offset
        while (_seg < _pts.Count - 2 && Vector2.Dot(p - _pts[_seg + 1], _pts[_seg + 1] - _pts[_seg]) > -4f) _seg++;
        Vector2 a = _pts[_seg], b = _pts[_seg + 1], d = (b - a).normalized, right = new Vector2(d.y, -d.x);
        float along = Vector2.Dot(p - a, d), left = (b - p).magnitude; _shiftNow = Vector2.Dot(p - a, right);
        _offset = Mathf.MoveTowards(_offset, _offsetGoal, 0.8f * Time.deltaTime);
        var aim = a + d * Mathf.Min(along + Mathf.Max(4f, v * 0.6f), (b - a).magnitude) + right * _offset;
        if (_seg < _pts.Count - 2 && left < 4f) aim = _pts[_seg + 1] + (_pts[_seg + 2] - _pts[_seg + 1]).normalized * 4f;
        float steer = Mathf.Clamp(Vector2.SignedAngle((aim - p).normalized, Fwd()) / 25f, -1f, 1f);
        bool last = _seg == _pts.Count - 2;
        if (last && (left < 6f || Vector2.Dot(p - b, d) > 0f)) { Now = State.Arrived; return new Vector2(0f, -1f); }

        // ---- how fast: the road's limit (WORLD-010), the bend, the end of the route
        float limit = KesarRoads.LimitAt(p, Fwd()); LimitsKnown = KesarRoads.LimitsKnown; if (float.IsNaN(limit)) limit = unknownLimit;
        if (!keepToLimits) limit = _car.topSpeed;
        float want = limit;
        if (keepToLimits && LimitsKnown) { WorstOverLimit = Mathf.Max(WorstOverLimit, v - limit); LimitSeconds += Time.deltaTime; }
        if (!last) want = Mathf.Min(want, Mathf.Sqrt(2f * decel * Mathf.Max(0f, left - 10f)) + cornerSpeed);
        else want = Mathf.Min(want, Mathf.Max(2f, Mathf.Sqrt(2f * decel * Mathf.Max(0f, left - 4f))));

        // ---- people and cars ahead: the speed that stops short of the first one in the way
        float hazard = Hazard(v, out float followPace, out bool personStill, out string what);
        if (_closePass) want = Mathf.Min(want, closePassSpeed);   // slowing in time for someone close to its side path
        if (_closeBeside) want = Mathf.Min(want, _besideGap < 0.35f ? 0f : besideSpeed);   // someone close beside the body: a walking pace past them, a stop when they are (or are about to be) at its side
        if (!float.IsInfinity(hazard)) want = Mathf.Min(want, Mathf.Max(0f, Mathf.Min(Mathf.Sqrt(2f * decel * Mathf.Max(0f, hazard - stopGap)), followPace + Mathf.Max(0f, hazard - stopGap) * 0.5f)));
        // close behind someone who is not walking on ahead: hold still rather than creep and brake in turns (with the creep band each
        // cycle was a new stop and a new hold: job 20261224-075828 KS-CAR-deadlock 7 stops, bazaar-n 15 fps 8 back-offs)
        // and once stopped there it stays stopped until they are 2.5 m past the gap or walk on (one hold, not a stop at every edge of the band:
        // job 20261224-100756 KS-CAR-deadlock 9 stops at the 4.5 m edge)
        // (whatever their pace: a standing person shuffling read as walking on and the car crept again; job 20261224-141932 deadlock 9 stops)
        if (_offsetGoal == 0f && ((followPace < 0.2f && hazard < stopGap + 1f) || (_wasStopped && hazard < stopGap + 2.5f))) want = 0f;
        if (_offsetGoal != 0f) want = Mathf.Min(want, passSpeed);
        // after a back-off, wait there for the blocker to go: driving straight back up to the same standing people made a new stop each
        // time (2026-12-25 laptop A/B: deadlock 7-8 stops whatever the close-pass speed, 2-3 back-offs each). It waits until the one ahead is
        // 2.5 m further off than when it stopped backing (they walked on) or nobody is ahead; then it drives as usual.
        if (_justBacked) { _justBacked = false; _waitBehind = hazard; }
        if (_waitBehind > 0f) { if (hazard > _waitBehind + 2.5f || float.IsInfinity(hazard)) _waitBehind = -1f; else want = 0f; }

        // ---- stopped behind someone: wait, honk after a while, edge round, back off; never through
        bool stopped = Mathf.Abs(v) < 0.4f && want < 0.5f;
        if (stopped && !_wasStopped) { Stops++; if (StopFor.Count < 200) { StopFor.Add(what); StopForWho.Add(_hazardWho); } if (_heldSince < 0f || (_car.transform.position - _heldAt).sqrMagnitude > 9f) { _heldSince = Time.time; _heldAt = _car.transform.position; _hornsThisHold = 0; } }
        if (!stopped && Mathf.Abs(v) > 1.5f && (_car.transform.position - _heldAt).sqrMagnitude > 9f) _heldSince = -1f;
        _wasStopped = stopped;
        if (stopped)
        {
            StoppedSeconds += Time.deltaTime; float held = Time.time - _heldSince; Why = what; LongestHold = Mathf.Max(LongestHold, held);
            Now = State.Stopped;
            if (held > hornAfter && _hornsThisHold < 3 && Time.time - _lastHorn > hornEvery && what.StartsWith("person")) { KesarVehicles.Honk(_car); Honks++; _hornsThisHold++; _lastHorn = Time.time; Now = State.Honking; }
            if (held > passAfter && personStill && _offsetGoal == 0f && TryPass(p, d, right)) { Passes++; Now = State.Passing; }
            else if (held > backOffAfter && _backFrom < 0f && _waitBehind < 0f && BackClear()) { _backFrom = Time.time; _backStart = _car.transform.position; BackOffs++; Now = State.Reversing; }
            if (held > blockedAfter) { Blocked = true; Now = State.Blocked; }
            // brake against the way it rolls: -1 while rolling backwards is reverse power in DrivableCar (move.y < 0 under 0.8 m/s is
            // throttle), so a car settling back after a back-off reversed on, re-stopped in turns and once backed 0.6 m from someone
            // behind (job 20261224-161007: deadlock 8 stops, wall and bazaar-n 30 at -0.5 m/s)
            return new Vector2(steer, Mathf.Abs(v) > 0.2f ? -Mathf.Sign(v) : 0f);
        }
        if (_offsetGoal != 0f && PassedBlocker(p, d)) _offsetGoal = 0f;
        Now = _offsetGoal != 0f ? State.Passing : hazard < 30f ? State.Following : State.Driving;
        // the band's low edge is at most half the wanted speed: with a fixed 0.6 m/s a wanted creep of 0.5-0.6 m/s from a standstill gave
        // no throttle and no stop either, so the car sat behind someone for minutes, never honking (job 20261224-040542: away, horn, bazaar-n 30)
        float pedal = v < want - Mathf.Min(0.6f, want * 0.5f) ? 1f : v > want + (keepToLimits ? 0.2f : 0.8f) ? -1f : 0f;   // under a limit the band closes: no more than a whisker over
        if (_closeBeside && _besideGap < 0.35f && v > 0.2f) pedal = -1f;   // someone at its side: the full brake
        if (hazard < stopGap + 0.5f && v > 0.2f) pedal = -1f;     // inside the gap: the full brake, whatever the speed band says
        return new Vector2(steer, pedal);
    }

    /// <summary>
    /// Metres from the front bumper to the first person or car that is, or will be when the car gets there, inside its corridor;
    /// infinity when the way is clear. <paramref name="followPace"/>: that one's own speed along the car's way (0 for a crossing or
    /// someone standing), so the car can follow a walker at their pace.
    /// </summary>
    /// <summary>The whole-car contact measure (every speed, all round, each touch followed until it ends); measurement only, the driving
    /// does not read it.</summary>
    void Contacts(List<Collider> people, Vector3 fwd, Vector3 side, float halfW, float halfL)
    {
        var centre = KesarVehicles.CentreOf(_car); var rb = _car.Body; float near2 = (halfL + 2.5f) * (halfL + 2.5f), now = Time.time;
        for (int i = 0; i < people.Count; i++)
        {
            var c = people[i]; if (c == null) continue;
            var cp = c.bounds.center; var o = cp - centre; o.y = 0f;
            bool inside = false;
            if (c.enabled && o.sqrMagnitude < near2)
            {
                float along = Vector3.Dot(o, fwd), lat = Vector3.Dot(o, side);
                float dl = halfL + 0.3f - Mathf.Abs(along), dw = halfW + 0.3f - Mathf.Abs(lat);
                if (dl > 0f && dw > 0f)
                {
                    inside = true; float depth = Mathf.Min(dl, dw); DeepestContact = Mathf.Max(DeepestContact, depth);
                    Vector3 n = dl < dw ? fwd * Mathf.Sign(along) : side * Mathf.Sign(lat);   // the outward face nearest them
                    if (!_touching.TryGetValue(c, out var tc)) _touching[c] = tc = new Touch { at = cp, t = now, startDepth = depth, startTime = now, startWho = WhoIs(c) };
                    else
                    {
                        float dt = Mathf.Max(0f, now - tc.t);
                        Vector3 pv = rb ? rb.GetPointVelocity(cp) : fwd * _car.ForwardSpeed; pv.y = 0f;
                        Vector3 moved = cp - tc.at; moved.y = 0f;
                        bool now_struck = tc.Step(Vector3.Dot(pv, n), -Vector3.Dot(moved, n), dt);   // the car's own motion into them, however slow
                        tc.at = cp; tc.t = now; MostCarPush = Mathf.Max(MostCarPush, tc.carPush);
                        if (now_struck)
                        {
                            ContactsStruck++; bool mutual = tc.Mutual; if (mutual) ContactsMutual++;
                            if (FirstStruck.Length == 0) FirstStruck = $"{c.transform.root.name} at {WorldStreamer.ToTrue(cp).x:0},{WorldStreamer.ToTrue(cp).z:0}, car {_car.ForwardSpeed:0.00} m/s, {(dl < dw ? (along > 0f ? "at the front" : "at the rear") : "at the side")}, the car pushed {tc.carPush * 100f:0.0} cm into them{(mutual ? $", they came {tc.theyPush * 100f:0.0} cm (mutual closing)" : "")}, {depth:0.00} m in; the touch began {tc.startDepth:0.00} m in, {now - tc.startTime:0.0} s before, {tc.startWho}";
                        }
                    }
                }
            }
            if (!inside && _touching.TryGetValue(c, out var gone)) { End(gone); _touching.Remove(c); }
        }
        // anyone no longer listed (released, streamed out) ends their touch too
        _touchGone.Clear(); foreach (var kv in _touching) if (kv.Key == null || now - kv.Value.t > 0.5f) _touchGone.Add(kv.Key);
        foreach (var k in _touchGone) { End(_touching[k]); _touching.Remove(k); }
    }

    // the walker's state for the contact record: where it came from, held, down, staggering, collider just enabled
    static string WhoIs(Collider c)
    {
        var body = c ? c.GetComponentInParent<KesarCitizen>() : null; var w = body && KesarPeople.Instance ? KesarPeople.Instance.WalkerOf(body) : null;
        if (w == null) return body ? "not a walker" : "not a person";
        return $"origin {w.origin}, {(w.hold ? "held" : "free")}{(w.down ? ", down" : "")}, speed {w.speed:0.0} m/s, car move {w.carMove}";
    }

    void End(Touch tc) { if (tc.struck) return; if (tc.theyPush >= Touch.Push) ContactsApproached++; else ContactsResting++; }

    float Hazard(float v, out float followPace, out bool still, out string what)
    {
        followPace = 0f; still = false; what = ""; _hazardWho = null; _closeBeside = false; _closePass = false; _besideGap = float.PositiveInfinity;
        var t = _car.transform; var size = KesarVehicles.SizeOf(_car); float halfW = size.x, halfL = size.y;
        Vector3 fwd = t.forward; fwd.y = 0f; fwd.Normalize(); var side = Vector3.Cross(Vector3.up, fwd);
        float look = Mathf.Max(14f, v * v / (2f * decel) + stopGap + 8f), best = float.PositiveInfinity, now = Time.time;
        var people = People(); var reachFrom = t.position + fwd * (look * 0.5f); float reach2 = (look * 0.5f + 3f) * (look * 0.5f + 3f);
        Contacts(people, fwd, side, halfW, halfL);
        for (int i = 0; i < people.Count; i++)
        {
            var c = people[i]; if (c == null || !c.enabled || (c.bounds.center - reachFrom).sqrMagnitude > reach2) continue;
            var cp = c.bounds.center;
            Vector3 vel = Vector3.zero;
            if (_track.TryGetValue(c, out var tr) && now - tr.t > 0.05f) { vel = Vector3.Lerp(tr.v, (cp - tr.p) / (now - tr.t), 0.5f); _track[c] = (cp, now, vel); }
            else if (!_track.ContainsKey(c)) _track[c] = (cp, now, Vector3.zero); else vel = tr.v;
            var o = cp - KesarVehicles.CentreOf(_car); float ahead = Vector3.Dot(o, fwd) - halfL, lat = Vector3.Dot(o, side);
            // the clearance from the car's body to the person's (0.3 m their half width): counted only while the car itself moves, so a
            // person walking into the side of a car standing still is not the car driving into them
            // (someone in front of the bumper counts only while the car goes forwards: backing away from a person who walks up to its
            // bonnet is not driving into them; job 20261224-100756 bazaar-n 30, car -0.5 m/s, walker 0.3 m in front)
            // the leading bumper in the direction of travel gets the 0.6 m margin (the front going forwards, the rear going backwards);
            // the trailing bumper none: someone behind a car going forwards is not driven into (161007 along: 0.3 m behind the rear,
            // the car pulling away at 4.7 m/s)
            // the same with 0.6 m at both bumpers whatever the direction, reported beside it until Ishaan decides the trailing margin
            // (keeper 2026-12-25: neither measure may hide a result)
            if (Mathf.Abs(v) > 0.5f && ahead < 0.6f && ahead > -2f * halfL - 0.6f)
            { float b0 = Mathf.Max(0f, Mathf.Abs(lat) - halfW - 0.3f); if (b0 < NearestPersonAllRound) { NearestPersonAllRound = b0; NearestWhatAllRound = $"{c.transform.root.name}, car {v:0.0} m/s, {(ahead > 0f ? $"{ahead:0.0} m ahead of the front bumper" : ahead < -2f * halfL ? $"{-2f * halfL - ahead:0.0} m behind the rear bumper" : "beside the body")}"; } }
            if (Mathf.Abs(v) > 0.5f && ahead < (v > 0f ? 0.6f : 0f) && ahead > -2f * halfL - (v > 0f ? 0f : 0.6f))
            {
                float body = Mathf.Max(0f, Mathf.Abs(lat) - halfW - 0.3f);
                if (body < NearestPerson) { NearestPerson = body; NearestWhat = $"{c.transform.root.name} at {WorldStreamer.ToTrue(cp).x:0},{WorldStreamer.ToTrue(cp).z:0}, car {v:0.0} m/s, {(ahead > 0f ? $"{ahead:0.0} m ahead of the bumper" : ahead < -2f * halfL ? $"{-2f * halfL - ahead:0.0} m behind the rear bumper" : "beside the body")}, {Mathf.Abs(lat):0.0} m from the centre line, them moving {vel.magnitude:0.0} m/s"; }
            }
            // beside the body: the gap now, less what they close in the next 1.0 s walking towards its side (0.6 s let a walker reach the front corner of a car at 1 m/s: 161007 bazaar-s 60) (a walker stepping into a
            // car still rolling at walking pace: job 20261224-040542, wall and bazaar-s 15, 0.00 m)
            float closing = Mathf.Max(0f, -Mathf.Sign(lat) * Vector3.Dot(vel, side)), gapNow = Mathf.Abs(lat) - halfW - 0.3f, gapSoon = gapNow - closing * 1.0f;
            // seen from its stopping distance, not 2 m: at 4.4 m/s a walker 0.4 m from the side path was reached before the car slowed
            // (job 20261225-035920, along: 0.11 m beside the body, them 2.6 m/s); within about a metre, a slower pass
            float sideAhead = Mathf.Max(2f, v * v / (2f * decel) + v * 0.5f + 1f);
            // (the stop and the full brake keep their 2 m: further ahead it is a slower approach, never a brake for someone not there yet)
            if (ahead < 2f && ahead > -2f * halfL - 0.3f && gapSoon < 0.5f) { _closeBeside = true; _besideGap = Mathf.Min(_besideGap, gapSoon); }
            if (ahead < sideAhead && ahead > -2f * halfL - 0.3f && gapSoon < 1.1f) _closePass = true;
            if (ahead < -0.5f) continue;
            float vAlong = Vector3.Dot(vel, fwd), vLat = Vector3.Dot(vel, side);
            float arrive = ahead / Mathf.Max(1f, v);                                   // when the car's front would be there
            float latThen = lat + vLat * Mathf.Min(arrive, 3f);
            // lat is measured from where the car's body is now, so the corridor is around the body itself: subtracting the passing offset
            // (where it means to be) counted someone dead ahead as clear while it edged round (job 20261223-165145: 0.3 m from a standing person)
            // While edging round someone the car is judged twice: where it will be once over (the rest of its shift still to come), and,
            // whatever the plan, its body as it is now: nobody within 1.5 m of the bumper in line with it, ever.
            float corridor = halfW + sideClear, remain = _offsetGoal - _shiftNow;
            bool passing = _offsetGoal != 0f, backstop = ahead < 1.5f && Mathf.Abs(lat) < halfW + 0.35f;
            bool inNow = Mathf.Abs(passing ? lat - remain : lat) < corridor, inThen = Mathf.Abs(latThen - (passing ? remain : 0f)) < corridor;
            if (backstop) { inNow = true; inThen = true; }
            // someone crossing who will be in the way, or is now; someone walking out of the way is let go once clear at arrival
            if (!(inNow || inThen)) continue;
            if (!backstop && inNow && !inThen && Mathf.Abs(vLat) > 0.4f && arrive > 1.5f) continue;     // stepping aside in time
            if (ahead < best) { best = ahead; followPace = inNow && vAlong > 0.2f && Mathf.Abs(vLat) < 0.5f ? vAlong : 0f; still = vel.magnitude < 0.3f; _hazardWho = c; what = $"person {c.transform.root.name} {ahead:0.0} m ahead"; }
        }
        for (int i = 0; i < KesarVehicles.Count; i++)
        {
            var o = KesarVehicles.Get(i); if (o.car == _car) continue;
            var rel = o.position - KesarVehicles.CentreOf(_car); float ahead = Vector3.Dot(rel, fwd) - halfL - o.halfLength, lat = Vector3.Dot(rel, side);
            if (ahead < -0.5f || ahead > look) continue;
            float latThen = lat + Vector3.Dot(o.velocity, side) * Mathf.Min(ahead / Mathf.Max(1f, v), 3f);
            float corridor = halfW + o.halfWidth + 0.4f;
            float rem = _offsetGoal != 0f ? _offsetGoal - _shiftNow : 0f;
            if (Mathf.Abs(lat - rem) > corridor && Mathf.Abs(latThen - rem) > corridor && !(ahead < 1.5f && Mathf.Abs(lat) < corridor)) continue;
            if (ahead < best) { best = ahead; float va = Vector3.Dot(o.velocity, fwd); followPace = va > 0.3f ? va : 0f; still = false; _hazardWho = o.car; what = $"car {o.car.name} {ahead:0.0} m ahead"; }
        }
        return best;
    }

    /// <summary>Whether there is room to edge round someone who stays put: the road's width, nobody in the pass line, nothing oncoming for 40 m.</summary>
    bool TryPass(Vector2 p, Vector2 d, Vector2 right)
    {
        var road = KesarRoads.At(p, d); if (road == null) return false;
        var size = KesarVehicles.SizeOf(_car);
        // the lane line is a quarter of the width in from the left kerb; the far kerb is three quarters away
        float room = road.width * 0.75f - size.x - 0.4f;           // the most it can move right before its body meets the far kerb
        float need = size.x * 2f + passClear;                       // its body clear of someone on the lane line
        if (room < need) return false;
        var t = _car.transform; Vector3 fwd = t.forward; fwd.y = 0f; fwd.Normalize(); var side = Vector3.Cross(Vector3.up, fwd);
        var people = People();
        for (int i = 0; i < people.Count; i++)
        {
            var c = people[i]; if (c == null || !c.enabled || (c.bounds.center - (t.position + fwd * 12f)).sqrMagnitude > 14f * 14f) continue;
            var o = c.bounds.center - t.position; float ahead = Vector3.Dot(o, fwd), lat = Vector3.Dot(o, side);
            if (ahead > 0f && Mathf.Abs(lat - need) < size.x + passClear) return false;        // someone in the pass line itself
        }
        for (int i = 0; i < KesarVehicles.Count; i++)
        {
            var o = KesarVehicles.Get(i); if (o.car == _car) continue;
            var rel = o.position - t.position; if (Vector3.Dot(rel, fwd) > -5f && rel.magnitude < 40f && Vector3.Dot(o.velocity, fwd) < 0.5f && Mathf.Abs(Vector3.Dot(rel, side)) < road.width) return false;
        }
        _offsetGoal = need; return true;
    }

    bool PassedBlocker(Vector2 p, Vector2 d) => float.IsInfinity(Hazard(_car.ForwardSpeed, out _, out _, out _)) && _offset >= _offsetGoal - 0.05f && Time.time - _heldSince > passAfter + 6f;

    /// <summary>Whether nobody (and no other car) is in the few metres behind the car: it backs up only into a clear space.</summary>
    public bool BackClear()
    {
        var t = _car.transform; var size = KesarVehicles.SizeOf(_car);
        // the box behind the body, in the car's own frame: everyone from the live list, every other car from the registry
        var centre = KesarVehicles.CentreOf(_car); float back = size.y + backOffMetres + 1f, wide = size.x + 0.5f;
        bool Behind(Vector3 at, float r) { var l = t.InverseTransformDirection(at - centre); return l.z < -size.y + r && l.z > -back - r && Mathf.Abs(l.x) < wide + r && Mathf.Abs(l.y) < 2.5f; }
        var people = People();
        for (int i = 0; i < people.Count; i++) { var c = people[i]; if (c != null && c.enabled && (Behind(c.bounds.center, 0.3f) || !ReverseSweepClear(t.InverseTransformDirection(c.bounds.center - centre), t.InverseTransformDirection(_track.TryGetValue(c, out var tr) ? tr.v : Vector3.zero), size.x, size.y, Mathf.Max(1.2f, -Vector3.Dot(_car.Velocity, t.forward)), decel))) return false; }
        for (int i = 0; i < KesarVehicles.Count; i++) { var o = KesarVehicles.Get(i); if (o.car != _car && Behind(o.position, o.halfLength)) return false; }
        return true;
    }

    /// <summary>The swept reversing path (Ishaan 2026-12-25: "checks the actual swept reversing path and available escape space"; clearance
    /// option 3). In the car's frame (centre at 0, +z forwards), a person at <paramref name="local"/> moving at <paramref name="vel"/> is
    /// projected over the time the car needs to stop from <paramref name="backSpeed"/> (plus a reaction). The way is not clear if at any
    /// moment they would be in the path behind the rear bumper (its stopping distance plus option 3's 0.6 m, the body's width plus 0.3 m
    /// each side), or within 0.3 m of either flank. A person standing well to the side never stops a back-off (the 2026-12-25 flank rule of
    /// 0.9 m did, and the deadlock case then never got through); someone crossing behind, or walking into the side, does. Lane B's walkers
    /// still give way by themselves; this is the car's own share.</summary>
    public static bool ReverseSweepClear(Vector3 local, Vector3 vel, float halfW, float halfL, float backSpeed, float decel)
    {
        if (Mathf.Abs(local.y) > 2.5f) return true;
        float s = Mathf.Max(0f, backSpeed), stop = s * s / (2f * Mathf.Max(0.5f, decel)) + s * ReverseReact, T = s / Mathf.Max(0.5f, decel) + ReverseReact + 0.3f;
        float rearFar = -halfL - 0.6f - stop, rearNear = -halfL + 0.3f, wide = halfW + 0.3f;
        for (float u = 0f; u <= T + 1e-4f; u += 0.1f)
        {
            float x = local.x + vel.x * u, z = local.z + vel.z * u;
            if (z <= rearNear && z >= rearFar && Mathf.Abs(x) < wide) return false;      // in the path behind
            if (Mathf.Abs(z) <= halfL && Mathf.Abs(x) < wide) return false;             // at the side, within 0.3 m of the body
        }
        return true;
    }
    /// <summary>Seconds between seeing someone and the brakes working, while reversing.</summary>
    public const float ReverseReact = 0.4f;

    Vector2 BackOff(float v)
    {
        float moved = Vector3.Distance(_car.transform.position, _backStart);
        if (moved > backOffMetres || Time.time - _backFrom > 6f || !BackClear()) { _backFrom = -1f; _justBacked = true; _heldSince = Time.time - passAfter; Now = State.Stopped; return new Vector2(0f, v < -0.2f ? 1f : 0f); }
        return new Vector2(0f, v < -1.2f ? 0f : -0.5f);
    }
}
