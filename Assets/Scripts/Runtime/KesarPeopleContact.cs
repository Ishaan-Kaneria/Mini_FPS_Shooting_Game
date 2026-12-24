using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Solid people (FP1.4b stage 1, Ishaan 2026-12-21): the player and the passers-by never pass through each other. The player's own movement
/// sweeps against each citizen's capsule (the CharacterController); every step a citizen takes is swept against the player and the other
/// citizens (<see cref="Sweep"/>), so nothing depends on the frame rate. Citizens see a contact coming from the player's speed, direction and
/// time to impact (<see cref="Think"/>), give way by the space there is, and answer a touch by how fast the player ran straight into them
/// (<see cref="Touch"/>). Host only (<see cref="Authority"/>); a contact is recorded with its player, for co-op later. No moods, no memory, no
/// harm, nobody falls. Every number is WorldSettings people.contact.
/// </summary>
public sealed partial class KesarPeople
{
    public enum Give : byte { None, Aside, Back, LeadOut }
    public enum HitKind : byte { Bump, Shoulder, Stagger }

    /// <summary>One contact: from the first touch to a real separation, however many frames it lasts. Gone when the citizen is recycled.</summary>
    public struct Contact { public int player; public Vector3 direction; public float strength; public float time; public HitKind kind; }

    public sealed partial class Walker
    {
        /// <summary>The contacts this citizen had (the last eight), recorded on the host.</summary>
        public readonly List<Contact> contacts = new List<Contact>(4);
        /// <summary>In contact now; staggering or just touched (never recycled then).</summary>
        public bool touching; public float staggerUntil = -99f, engagedUntil = -99f;
        /// <summary>How it is giving way to the player now, and since when.</summary>
        public Give give; public float giveSince;
        /// <summary>For the checks only: stands exactly here, solid (measuring), or keeps this line across its route.</summary>
        public bool pinned; public float? line;
        /// <summary>One line on what it is doing, for a check's trace.</summary>
        public string Trace => $"{give} plan {planAlong:0.0}/{planSide:0.0} style {style} hor {horizon:0.0} v {speed:0.00} side {side:0.00} dir {dir} link {link} t {t:0.0} pass {(passable ? 1 : 0)} sees {(seesPlayer ? 1 : 0)} pause {Mathf.Max(0, pause):0.0} slow {slow:0.0} avoid {avoidSide:0.00} touch {(touching ? 1 : 0)}";
        /// <summary>NPC-011: what it is doing about a car now (None, Aside, Wait, Hurry, Back), and how many times it has noticed one.</summary>
        public CarMove carMove; public int carsNoticed;
        /// <summary>NPC-011, for the checks: when it last noticed a car (Time.time, -1 never), its own delay before moving then, whether it
        /// stood inside the car's path when last judged; deaf: a test's person who hears horns only, never an engine (lane A's horn case).</summary>
        public float carNoticedAt = -1f, carDelay; public bool carInside, deaf;
        /// <summary>What made it react to the car it is reacting to, and when (Time.time): seen, the engine heard, a horn when it had not
        /// noticed the car, or a car right there. carDelay is its own delay from that stimulus; carReactedAt when it actually began to move
        /// for the car (-1 not yet). A horn heard while a reaction is pending may bring it forward, never restarts it and never becomes its
        /// cause (Ishaan 2026-12-24, after the Codex review); carHornHeardAt is the last horn meant for it.</summary>
        public CarCause carCause; public float carCauseAt = -1f, carReactedAt = -1f, carHornHeardAt = -1f;
        /// <summary>Its own delay was cut short because the car came within close_m or guard_s (it then moved at once).</summary>
        public bool carCut;
        /// <summary>Placed standing (stand, face-away, face-away-deaf): it holds its place, steps aside for a car it has noticed, then stands again.</summary>
        public bool stander; internal float carTarget;
        internal float carNext, carReactAt = -1f, carCalmAt, carLookUntil = -99f, carHornUntil = -99f, carSign, carCaution; internal Vector3 carLook, carHornAt; internal DrivableCar carOf; internal bool carAware;
        /// <summary>The car it makes way for is passing it (closing faster than pass_m_s and near): only then does it slow beside it (C3k).</summary>
        internal bool carPassing; internal bool carFollowed;
        /// <summary>The spot it has claimed to stand clear of a car (true coordinates) and until when (C3g: a group picks different spots).</summary>
        public Vector3 carClaim; public float carClaimUntil = -99f;
        /// <summary>For the checks: the clear point it is going to, and what last moved it across its route (C3i traces).</summary>
        public float CarTarget => carTarget; public SideWhy sideWhy;
        /// <summary>A stop planned at a shared lane's edge (seconds, and the side to stop at), and standing there now (C3j).</summary>
        internal float edgePause, edgeSide; internal bool edgeHold;
        internal byte style; internal float horizon, awareUntil = -99f, nextLookRay, giveUntil = -99f, apart, planAlong = 1f, planSide, sideRate, lookUntil = -99f, leadSpeed, nextPass, nextPlan, held; internal bool seesPlayer, passable = true, backing; internal Vector3 shove, before; internal float touchSince, avoidShown, stepped, steppedAt = -99f; internal bool loEdge = true, hiEdge = true, holdLine;
    }

    WorldSettings.ContactDoc C => WorldSettings.People.contact;
    public event Action<Walker, Contact> OnContact;
    /// <summary>What the checks read: contacts recorded, and citizens turned round or backed up in a narrow place.</summary>
    public int Contacts, LedOut, BackedUp;

    // ------------------------------------------------------------------ the player as the citizens know them

    const int LocalPlayer = 0;   // co-op later: one track per player, by the host's id for them
    CharacterController _playerCC; readonly Vector3[] _trackAt = new Vector3[32]; readonly float[] _trackT = new float[32]; int _trackN; Vector3 _playerAt, _playerVel, _playerPrev, _push; float _pushTime = -99f, _clock; bool _anyTouch;

    /// <summary>Two bodies' centres when they touch: both radii, the controller's skin and a centimetre.</summary>
    float TouchM => _playerR + WorldSettings.PedestrianRadiusM + _playerSkin + 0.01f; float _playerR = 0.3f, _playerSkin = 0.03f;

    void Track(float dt)
    {
        if (!_playerCol) return; if (!_playerCC) { _playerCC = _playerCol as CharacterController; if (_playerCC) { _playerR = _playerCC.radius; _playerSkin = _playerCC.skinWidth; } }
        _clock += dt; var at = WorldStreamer.ToTrue(_playerCol.transform.position); if (_trackN == 0) _playerPrev = at; else _playerPrev = _trackAt[(_trackN - 1) & 31];
        if ((at - _playerPrev).magnitude > 25f * Mathf.Max(dt, 0.02f) + 0.5f) { _trackN = 0; _playerPrev = at; _push = Vector3.zero; }   // moved there, not walked
        _trackAt[_trackN & 31] = at; _trackT[_trackN & 31] = _clock; _trackN++;
        int back = _trackN - 1; while (back > 0 && _trackN - back < 32 && _clock - _trackT[back & 31] < 0.09f) back--;
        float span = _clock - _trackT[back & 31]; _playerVel = span > 1e-4f ? (at - _trackAt[back & 31]) / span : Vector3.zero; _playerVel.y = 0f; _playerAt = _playerCol.transform.position;
        // where the player is pushing: against a body the controller stands nearly still, whatever the player wants
        if (!_anyTouch && _playerVel.sqrMagnitude > 0.25f || _anyTouch && _playerVel.sqrMagnitude > 1f) { _push = _playerVel; _pushTime = _clock; }
    }

    /// <summary>The player's own speed straight along <paramref name="n"/> just before now (the most in the last fifth of a second: the frame of
    /// the touch itself is cut short by it).</summary>
    float SpeedInto(Vector3 n, out Vector3 v)
    {
        float best = 0f; v = Vector3.zero;
        for (int i = _trackN - 1; i > 0 && _trackN - i < 31 && _clock - _trackT[i & 31] < 0.2f; i--)
        {
            var step = _trackAt[i & 31] - _trackAt[(i - 1) & 31]; step.y = 0f; float t = _trackT[i & 31] - _trackT[(i - 1) & 31]; if (t < 1e-4f) continue;
            float into = Vector3.Dot(step, n) / t; if (into > best) { best = into; v = step / t; }
        }
        return best;
    }

    bool Level(Walker w) => Mathf.Abs(_playerAt.y - w.local.y) < 1.2f;   // the same floor
    public bool Engaged(Walker w) => w.touching || Time.time < w.staggerUntil || Time.time < w.engagedUntil;

    // ------------------------------------------------------------------ nobody through anybody

    /// <summary>A step from one place towards another, stopped at the first body in the way and slid along it; never into anyone.</summary>
    Vector3 Sweep(Walker w, Vector3 from, Vector3 to)
    {
        var left = to - from; left.y = 0f; var at = from; at.y = to.y; float body = 2f * WorldSettings.PedestrianRadiusM, player = TouchM;
        for (int pass = 0; pass < 3 && left.sqrMagnitude > 1e-10f; pass++)
        {
            float first = 1f; Vector3 normal = Vector3.zero; bool hit = false;
            void Body(Vector3 o, float r)
            {
                if (Mathf.Abs(o.y - w.local.y) > 1.6f) return; var d = o - at; d.y = 0f; float reach = r + left.magnitude; if (d.sqrMagnitude > reach * reach) return;
                float a = left.sqrMagnitude, b = Vector3.Dot(left, d), c = d.sqrMagnitude - r * r; if (b <= 0f) return;   // going away from it
                if (c <= 0f) { if (first > 0f || !hit) { first = 0f; normal = d.sqrMagnitude > 1e-8f ? d.normalized : left.normalized; hit = true; } return; }
                float q = b * b - a * c; if (q <= 0f) return; float s = (b - Mathf.Sqrt(q)) / a; if (s < first) { first = Mathf.Max(0f, s); var e = d - left * s; normal = e.normalized; hit = true; }
            }
            if (_playerCol) Body(_playerAt, player); foreach (var o in Walkers) if (o != w) Body(o.local, body);
            at += left * first; if (!hit) break; left *= 1f - first; left -= normal * Mathf.Max(0f, Vector3.Dot(left, normal));
        }
        at.y = to.y; return at;
    }

    /// <summary>Puts a walker's route place (along, across, and the rest as its offset) where it now stands.</summary>
    void Settle(Walker w, Vector3 local)
    {
        var dir = Graph.Dir(w.link); var perp = new Vector3(-dir.z, 0, dir.x); var goal = WorldStreamer.ToTrue(local); var gap = goal - (Graph.Point(w.link, w.t, w.side) + w.carry); gap.y = 0f;
        float t = w.t, len = Graph.links[w.link].length; w.t = Mathf.Clamp(w.t + Vector3.Dot(gap, dir), 0f, len); Graph.Band(w.link, w.t, out float lo, out float hi);
        float side = w.side + Vector3.Dot(gap, perp); w.side = hi >= lo ? Mathf.Clamp(side, Mathf.Min(lo, w.side), Mathf.Max(hi, w.side)) : w.side;
        var rest = goal - (Graph.Point(w.link, w.t, w.side) + w.carry); rest.y = 0f; w.carry += rest;
    }

    /// <summary>A door leaf (or anything) that has come into a citizen: it steps out of it, at a walking pace.</summary>
    Vector3 OutOf(Walker w, float dt)
    {
        int n = Physics.OverlapCapsuleNonAlloc(w.local + Vector3.up * 0.45f, w.local + Vector3.up * 1.6f, 0.26f, _room, ~0, QueryTriggerInteraction.Ignore); var push = Vector3.zero; var cap = w.body.capsule; var tr = cap.transform;
        for (int i = 0; i < n; i++)
        {
            var c = _room[i]; if (_ours.Contains(c) || c == _playerCol) continue;
            if (Physics.ComputePenetration(cap, tr.position, tr.rotation, c, c.transform.position, c.transform.rotation, out var d, out float depth)) { d.y = 0f; push += d * depth; }
        }
        return Vector3.ClampMagnitude(push, 1.6f * dt);
    }

    // ------------------------------------------------------------------ seeing a contact coming, and giving way

    static float Entry(Vector3 d, Vector3 v, float r)
    {   // seconds until two points d apart, closing at v, are r apart; -1 never
        float a = v.sqrMagnitude, b = Vector3.Dot(d, v), c = d.sqrMagnitude - r * r; if (c <= 0f) return 0f; if (a < 1e-6f || b >= 0f) return -1f; float q = b * b - a * c; return q <= 0f ? -1f : (-b - Mathf.Sqrt(q)) / a;
    }

    /// <summary>Free metres from a point to the first solid thing on one side, at knee and chest height (people do not count).</summary>
    float Free(Vector3 at, Vector3 side)
    {
        float best = 3f; for (float h = 0.5f; h < 1.3f; h += 0.7f) { int n = Physics.RaycastNonAlloc(at + Vector3.up * h, side, _hits, best, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) { var c = _hits[i].collider; if (_ours.Contains(c) || c == _playerCol) continue; if (_hits[i].distance < best) best = _hits[i].distance; } }
        return best;
    }

    /// <summary>Whether the player can get past someone standing against either edge here: the room left beside them, against pass_gap_m.</summary>
    public bool Passable(int link, float t, float side, float y) => Passable(link, t, side, y, out _, out _);
    public bool Passable(int link, float t, float side, float y, out bool atLo, out bool atHi)
    {
        Graph.Band(link, t, out float lo, out float hi); var dir = Graph.Dir(link); var perp = new Vector3(-dir.z, 0, dir.x); var at = WorldStreamer.ToLocal(Graph.Point(link, t, side)); at.y = y;
        atHi = Free(at, -perp) + Mathf.Max(0f, hi - side) >= C.pass_gap_m; atLo = Free(at, perp) + Mathf.Max(0f, side - lo) >= C.pass_gap_m; return atHi || atLo;
    }

    /// <summary>The clear width between solid things across a route here (people do not count), at most 6 m.</summary>
    public float ClearWidth(int link, float t, float side, float y) { var dir = Graph.Dir(link); var perp = new Vector3(-dir.z, 0, dir.x); var at = WorldStreamer.ToLocal(Graph.Point(link, t, side)); at.y = y; return Free(at, perp) + Free(at, -perp); }

    static readonly float[] Along = { 1f, 0.5f, 0f, -0.7f, 1.7f }, Across = { 0f, 0.5f, -0.5f, 1.6f, -1.6f };

    /// <summary>
    /// What a citizen does about the player this frame. A contact is predicted from both movements (time to impact); each person notices in
    /// their own time (their seed: early, slowing, or late). Far away only a slight change of course or pace; close to impact a real side step.
    /// The movement is picked from a few by how near each comes to the player and to other people. Where nobody can pass, it backs up to a wider
    /// spot close by, or turns round and walks out ahead. Only for a player it sees, hears running up close behind, or was just touched by;
    /// never through a wall or a floor.
    /// </summary>
    void Think(Walker w, float dt)
    {
        var d = _playerAt - w.local; d.y = 0f; float dist = d.magnitude;
        if (!_playerCol || w.pinned || w.entering || w.fear > 0.5f || dist > 24f || !Level(w)) { w.give = Give.None; w.planAlong = 1f; w.planSide = 0f; return; }
        var c = C; var g = Graph; float now = Time.time; bool touching = w.touching && dist < TouchM + 0.25f;
        // having stepped aside, it does not drift back into the way of someone still ahead of it
        w.holdLine = false; var v = touching && _clock - _pushTime < 1f ? _push : _playerVel; float run = v.magnitude;
        var travel = g.Dir(w.link) * w.dir; var perp = new Vector3(-g.Dir(w.link).z, 0, g.Dir(w.link).x);
        float pace = w.pause > 0f ? 0f : w.walkSpeed; var mine = w.give == Give.LeadOut ? travel * w.speed : travel * pace; var close = v - mine; float clear = TouchM + c.berth_m;
        if (w.seesPlayer && dist < 10f && Vector3.Dot(d, travel) > 0f) { float to = Vector3.Dot(d, perp), line = Mathf.Clamp(w.keep * w.dir + w.avoidShown, Mathf.Min(w.side, 0f) - 9f, 9f) - w.side; w.holdLine = Mathf.Min(0f, line) - clear < to && to < Mathf.Max(0f, line) + clear; }
        float eta = touching ? 0f : Entry(d, close, clear), horizon = w.horizon * (1f + c.sooner_when_running * Mathf.Clamp01((run - 5.1f) / 2.5f));
        if (dist < clear + 0.3f && Vector3.Dot(d, close) < 0f && eta < 0f) eta = 0.3f;
        bool coming = eta >= 0f && eta < horizon;
        if (coming || w.give != Give.None)
        {
            if (now >= w.nextLookRay)
            {
                w.nextLookRay = now + 0.1f; var eye = w.local + Vector3.up * 1.6f; bool front = Vector3.Angle(Quaternion.Euler(0, w.yaw, 0) * Vector3.forward, d) <= P.fear_view_deg / 2f, heard = run >= c.sprint_m_s && dist <= c.hear_run_m;
                w.seesPlayer = (front || heard) && Clear(eye, _playerAt + Vector3.up * 1.5f, null);
            }
            if (w.seesPlayer) w.awareUntil = now + 0.6f;
        }
        if (now >= w.awareUntil && !touching && !Followed(w)) { w.give = Give.None; w.planAlong = 1f; w.planSide = 0f; return; }

        // someone giving way is coming back towards them in a place too narrow for two: they go out ahead of both
        if (w.give != Give.LeadOut) foreach (var o in Walkers)
        {
            if (o == w || o.give != Give.LeadOut && o.give != Give.Back) continue; var e = w.local - o.local; e.y = 0f; if (e.sqrMagnitude > 6.25f || Vector3.Dot(e, d) > 0f) continue;
            if (Passable(w.link, w.t, w.side, w.local.y, out w.loEdge, out w.hiEdge) && w.loEdge && w.hiEdge) break;
            Lead(w, d, run); w.awareUntil = w.giveUntil = now + 1f; return;
        }

        // past, or going away: a moment more, then on along the route
        bool approaching = touching || Vector3.Dot(d, close) < 0f && dist < horizon * Mathf.Max(1.5f, close.magnitude) + 1f;
        if (approaching && (coming || w.give != Give.None)) w.giveUntil = now + 0.35f;
        if (w.give == Give.LeadOut && dist < 1.5f + run * 0.8f && (run > 0.3f || dist < 2f)) w.giveUntil = now + 0.6f;
        if (now >= w.giveUntil) { w.give = Give.None; w.planAlong = 1f; w.planSide = 0f; return; }
        if (w.give == Give.None) { if (!coming) return; w.give = Give.Aside; w.giveSince = now; w.nextPlan = w.nextPass = 0f; }
        if (eta >= 0f && eta < 1.2f) w.lookUntil = Mathf.Max(w.lookUntil, now + 0.6f);

        if (now >= w.nextPass) { w.nextPass = now + 0.2f; w.passable = Passable(w.link, w.t, w.side, w.local.y, out w.loEdge, out w.hiEdge); }
        if (w.passable && w.loEdge && w.hiEdge && w.give != Give.Aside) { w.give = Give.Aside; w.nextPlan = 0f; }   // wide enough again: step aside here
        if (w.give == Give.LeadOut) { w.leadSpeed = Mathf.Clamp(run * 1.05f, w.walkSpeed, c.hurry_m_s); if (Vector3.Dot(travel, d) > 0f && now > w.held) { w.dir = -w.dir; w.held = now + 0.5f; } return; }
        if (w.give == Give.Back) { if (Vector3.Dot(travel, d) < 0f) Lead(w, d, run); return; }   // the player is past it: on its way, not back into them
        if (!coming && !touching) { w.planAlong = 1f; w.planSide = 0f; return; }   // out of the way now: holds this line until the player is past
        if (now < w.nextPlan) return; w.nextPlan = now + (eta < 0.5f ? 0.1f : 0.2f);

        g.Band(w.link, w.t, out float lo, out float hi); if (w.side < lo) lo = w.side; if (w.side > hi) hi = w.side; bool near = touching || eta < c.strong_s, tight = !(w.loEdge && w.hiEdge), ahead = Vector3.Dot(d, travel) > 0f; float best = float.MaxValue, bestIn = 0f; float bA = 1f, bS = 0f; float look = Mathf.Min(horizon, 1.6f * horizon / Mathf.Max(0.1f, w.horizon)); bool turned = now - w.steppedAt < 1f;   // planned farther ahead too for someone running
        float cSide = w.style == 0 ? 0.12f : w.style == 1 ? 0.30f : 0.18f, cPace = w.style == 0 ? 0.40f : w.style == 1 ? 0.10f : 0.25f;
        for (int i = 0; i < Along.Length; i++) for (int j = 0; j < Across.Length; j++)
        {
            float a = Along[i], s = Across[j]; if (!near && (a < 0.4f || a > 1f || Mathf.Abs(s) > 0.6f)) continue; if (tight && touching && ahead && a > 0f) continue; bool flip = turned && s * w.stepped < 0f; if (flip && touching) continue;
            float inside = 0f; bool still = run < 0.7f; float sEnd = Mathf.Clamp(w.side + s * look, lo, hi); var p0 = d; float walk = a * Mathf.Max(pace, a == 1f ? 0f : 1f);
            for (int k = 1; k <= 8; k++)
            {
                float t = look * k / 8f; var q = w.local + travel * (walk * t) + perp * (Mathf.Clamp(w.side + s * t, lo, hi) - w.side);
                var e = _playerAt + v * t - q; e.y = 0f; var sg = e - p0; float u = sg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(-Vector3.Dot(p0, sg) / sg.sqrMagnitude) : 0f; float gap = clear - (p0 + sg * u).magnitude; p0 = e; if (gap > 0f) inside += gap * gap;
                foreach (var o in Walkers) { if (o == w || (o.local - w.local).sqrMagnitude > 12f) continue; var f = o.local + g.Dir(o.link) * (o.dir * o.speed * t) - q; f.y = 0f; gap = 0.66f - f.magnitude; if (gap > 0f) inside += gap * gap * 0.5f; }
            }
            // someone who only stands there is walked round, not waited for
            float round = 0f; if (still && Vector3.Dot(d, travel) > -0.2f) { float off = Mathf.Abs(Vector3.Dot(d, perp) - (sEnd - w.side)); round = 1.2f * Mathf.Max(0f, clear - off) / clear + (a <= 0f ? 0.3f : 0f); }
            // where only one edge leaves the player room, that edge
            if (w.loEdge != w.hiEdge) round += 1.5f * Mathf.Abs(sEnd - (w.hiEdge ? hi : lo));
            float cost = inside * 40f + round + Mathf.Abs(s) * cSide + Mathf.Abs(1f - a) * cPace + (a != w.planAlong || s != w.planSide ? 0.12f : 0f) + (flip ? 1f : 0f);   // not to one side and then the other
            if (cost < best) { best = cost; bestIn = inside; bA = a; bS = s; }
        }
        w.planAlong = bA; w.planSide = bS; if (bS != 0f) { w.stepped = Mathf.Sign(bS); w.steppedAt = now; } if (Mathf.Abs(bA - 1f) > 0.01f || bS != 0f) w.pause = 0f;

        // nobody can pass here: back to a wider spot close behind, or round and out ahead of the player
        // (only one edge leaves room and it is not at it in time, or they already stand against each other there: the same)
        bool atRoom = w.hiEdge && w.side > hi - 0.1f || w.loEdge && w.side < lo + 0.1f; bool stuck = tight && dist < 4f && (touching ? now - w.touchSince > 0.15f * (1 + w.style) : !atRoom && eta < 0.5f);
        if (stuck || !w.passable && bestIn > 0.02f && eta < Mathf.Max(1f, c.strong_s))
        {
            int away = Vector3.Dot(g.Dir(w.link), d) > 0f ? -1 : 1; float reach = w.style == 1 ? c.back_up_m : c.back_up_m * 0.6f, len = g.links[w.link].length; bool spot = false;
            if (away == -w.dir) for (float m = 0.5f; m <= reach + 0.01f && !spot; m += 0.5f) { float t = w.t + away * m; if (t < 0f || t > len) break; g.Band(w.link, t, out float l2, out float h2); spot = h2 >= l2 && Passable(w.link, t, Mathf.Clamp(w.side, l2, h2), w.local.y); }
            w.pause = 0f; if (spot) { w.give = Give.Back; w.planAlong = -1f; w.planSide = 0f; BackedUp++; }
            else Lead(w, d, run);
        }
    }

    /// <summary>Turns round (or goes on) and walks out ahead of the player, until there is room.</summary>
    void Lead(Walker w, Vector3 d, float run)
    {
        int away = Vector3.Dot(Graph.Dir(w.link), d) > 0f ? -1 : 1; if (w.give == Give.None) w.giveSince = Time.time; w.pause = 0f; w.give = Give.LeadOut; w.dir = away; w.held = Time.time + 0.5f; w.leadSpeed = Mathf.Clamp(run * 1.05f, w.walkSpeed, C.hurry_m_s); w.planAlong = 1f; w.planSide = 0f; LedOut++;
    }
    bool Followed(Walker w) { foreach (var o in Walkers) if (o != w && (o.give == Give.LeadOut || o.give == Give.Back) && (o.local - w.local).sqrMagnitude < 6.25f) return true; return false; }

    // ------------------------------------------------------------------ the touch

    /// <summary>After everyone has moved: who the player touches. One contact runs from the first touch until they have been apart
    /// (apart_m for apart_s); its strength is the player's own speed straight into the person, never the closing speed.</summary>
    void Touch(Walker w, float dt)
    {
        if (!_playerCol) return; var c = C; var d = w.local - _playerAt; d.y = 0f; float dist = d.magnitude, dy = _playerAt.y - w.local.y;
        // on somebody's head (a jump): both move apart until the feet are on the ground
        if (dy > 0.5f && dy < 2.6f && dist < TouchM && _playerCC && _playerCC.enabled) { var off = dist > 0.02f ? d / dist : w.body.transform.right; w.shove = off * 2.4f; _playerCC.Move(-off * (3f * dt)); w.engagedUntil = Time.time + 0.5f; return; }
        if (dist > 3f && !w.touching) return;
        // the nearest they came during the frame, so a fast shoulder counts at 15 frames a second as at 60
        // (the player moved against where the citizen stood before its own step)
        var r1 = WorldStreamer.ToTrue(_playerAt) - w.before; r1.y = 0f; var r0 = _playerPrev - w.before; r0.y = 0f; var seg = r1 - r0; float k = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(-Vector3.Dot(r0, seg) / seg.sqrMagnitude) : 1f; float nearest = (r0 + seg * k).magnitude;
        bool touch = Mathf.Abs(dy) < 1.6f && Mathf.Min(nearest, dist) < TouchM + 0.03f;
        if (!touch)
        {
            if (w.touching) { w.apart = dist > TouchM + c.apart_m || Mathf.Abs(dy) >= 1.6f ? w.apart + dt : 0f; if (w.apart >= c.apart_s) w.touching = false; }
            return;
        }
        w.apart = 0f; w.engagedUntil = Time.time + 1f; w.awareUntil = Mathf.Max(w.awareUntil, Time.time + 4f); _touched = true;
        if (dist < TouchM - 0.06f) w.shove = (dist > 1e-3f ? d / dist : w.body.transform.right) * 1.6f;   // put on top of each other (a door, a map jump): apart again
        if (w.touching) return; w.touching = true; w.touchSince = Time.time;
        // where on the body: the point the player's line first met it
        var n = dist > 1e-3f ? d / dist : w.body.transform.forward; SpeedInto(n, out var v); if (v.sqrMagnitude > 0.01f) { float at = Entry(r0, v, TouchM); if (at >= 0f && at < 0.25f) { var e = r0 + v * at; if (e.sqrMagnitude > 1e-6f) n = -e.normalized; } }
        float into = SpeedInto(n, out v), mine = Vector3.Dot(Quaternion.Euler(0, w.yaw, 0) * Vector3.forward, -n) * w.speed; if (into < 0.3f && mine < 0.3f) return;   // no impact, they only stand together
        var kind = into >= c.sprint_m_s ? HitKind.Stagger : v.magnitude >= c.sprint_m_s ? HitKind.Shoulder : HitKind.Bump;
        var hit = new Contact { player = LocalPlayer, direction = n, strength = into, time = Time.time, kind = kind }; if (w.contacts.Count >= 8) w.contacts.RemoveAt(0); w.contacts.Add(hit); Contacts++;
        w.lookUntil = Time.time + c.look_s; var side = v.sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(n, v.normalized) : n; side = side.sqrMagnitude > 1e-4f ? side.normalized : n;
        switch (kind)
        {
            case HitKind.Stagger: w.shove = n * c.stagger_m_s; w.staggerUntil = Time.time + c.stagger_s; w.speed = 0f; w.body.Sway(n, c.sway_deg[2]); break;
            case HitKind.Shoulder: w.shove = side * c.shoulder_m_s; w.body.Sway(side, c.sway_deg[1]); break;
            default: w.shove = n * Mathf.Min(c.bump_m_s, into * 0.2f); w.body.Sway(n, c.sway_deg[0] * Mathf.Clamp01(0.4f + into / 5f)); break;
        }
        w.nextPlan = w.nextPass = 0f; OnContact?.Invoke(w, hit);
    }
    bool _touched;

    // ------------------------------------------------------------------ cars (NPC-011, proposed: pedestrians keep out of the way of vehicles)

    public enum CarMove : byte { None, Aside, Wait, Hurry, Back }
    public enum CarCause : byte { None, Sight, Engine, Horn, Close }
    /// <summary>What last moved a walker across its route (Move; for the checks' traces, C3i): its own line, stepping aside for another
    /// walker, for a car, back into the band, giving way to the player, a push, out of a wall, the sweep round a body, a room refusal.</summary>
    public enum SideWhy : byte { None, Line, Avoid, Car, Band, Give, Push, Wall, Sweep, Room }

    /// <summary>WorldSettings people.cars (read with the density block; WorldSettings.cs is not changed). Neutral defaults: off.</summary>
    [Serializable] public sealed class CarsDoc
    {
        [Tooltip("Off: walkers pay cars no attention (as before C3).")] public bool on;
        [Tooltip("A car is seen within this, inside view_deg and with a clear line.")] public float notice_m = 40f; public float view_deg = 200f;
        [Tooltip("A moving car outside the view is heard within hear_slow_m at walking pace, rising to hear_m at hear_full_m_s and over (an engine in a narrow street is heard close only).")] public float hear_m = 25f, hear_slow_m = 5f, hear_full_m_s = 10f;
        [Tooltip("A car whose body comes within close_m of them, or reaches them within guard_s, is noticed at once and they act at once (a person starts at a car that close). Inside guard_s nobody walks on towards its path.")] public float close_m = 3f, guard_s = 2f;
        [Tooltip("Side step pace, m/s, while inside a car's path (0.9 m/s otherwise, the giving-way pace).")] public float aside_m_s = 1.5f;
        [Tooltip("Seconds from noticing to moving: a car seen, a car only heard, a horn meant for them (each walker's own, between the two).")] public float[] react_s = { 0.35f, 1f }, react_heard_s = { 0.8f, 1.6f }, react_horn_s = { 0.25f, 0.7f };
        [Tooltip("A car whose front reaches the walker (or the crossing ahead of them) within this many seconds is a danger, times the walker's own caution (caution_range).")] public float danger_s = 3.5f; public float[] caution_range = { 0.8f, 1.3f };
        [Tooltip("The gap, beyond the car's half width and the body's radius, felt safe beside a passing car.")] public float clear_m = 0.6f;
        [Tooltip("On a zebra crossing, this near the kerb it came from it waits there for the car.")] public float kerb_wait_m = 1.5f;
        [Tooltip("The crossing is checked at these distances ahead along it, metres.")] public float[] ahead_m = { 2f, 4f };
        [Tooltip("Pace on a crossing while a car comes (times the walk), and beside a car passing close.")] public float hurry = 1.5f, slow_beside = 0.25f;
        [Tooltip("Seconds with no danger before walking on as before.")] public float calm_s = 0.8f;
        [Tooltip("A horn meant for them (KesarVehicles.Meant) makes the car a danger for this long, wherever it points, if they stand within its half width plus clear_m plus this.")] public float horn_s = 2.5f, horn_side_m = 1f;
        [Tooltip("Each walker looks at the cars this often, seconds (staggered); a car slower than min_m_s is no danger unless it honks.")] public float every_s = 0.15f, min_m_s = 0.2f;
        [Tooltip("Seconds it looks at the car once noticed.")] public float look_s = 1.5f;
        [Tooltip("C3k (Ishaan 2026-12-24, for after PT-1a). predict_both: a car's time to reach someone counts their own walking too. follow_on: a car coming up behind the same way, heard (hear_* by its speed) or already made way for within follow_m, makes them keep to one side at follow_tt_s; they stay aside until it has passed or stopped. slow_only_passing: beside a car they slow (slow_beside) only while it passes, closing faster than pass_m_s within pass_near_m of its front.")]
        public bool predict_both = true, follow_on = true, slow_only_passing = true; public float follow_m = 12f, follow_tt_s = 2.5f, pass_m_s = 0.5f, pass_near_m = 6f;
        [Tooltip("A stop to look about on a shared lane cars use is made at the band's edge only, at least this far from the road's middle line (a car's half width 0.9, a body 0.3 and clear_m 0.6), stepping over at edge_step_m_s while walking on (C3j).")] public float edge_pause_m = 1.8f, edge_step_m_s = 0.6f;
        [Tooltip("Spots claimed to stand clear (C3g): two claims are never nearer than claim_gap_m (two bodies and a little room); a claim lasts claim_s past the walker's last look at the car, and goes at once when it calms or leaves.")] public float claim_gap_m = 0.7f, claim_s = 1f;
        public string status = "";
    }
    [Serializable] sealed class CarsFile { public CarsPeople people; }
    [Serializable] sealed class CarsPeople { public CarsDoc cars; }
    static CarsDoc _cars;
    static int _carsStamp = -1;
    /// <summary>people.cars, with an experimental profile's reaction overrides when one is chosen for the run (C3l; approved: the setting).</summary>
    public static CarsDoc CarRules { get { var p = Profile; if (_cars == null || _carsStamp != ProfileStamp) { _cars = ReadCars(); if (p != null) p.ApplyTo(_cars); _carsStamp = ProfileStamp; } return _cars; } }
    static CarsDoc ReadCars() { var f = Resources.Load<TextAsset>("WorldSettings"); return (f ? JsonUtility.FromJson<CarsFile>(f.text)?.people?.cars : null) ?? new CarsDoc(); }
    /// <summary>Tests: the cars the walkers see instead of <see cref="KesarVehicles"/> (null = the real ones); and the NPC-011 switch (null = the setting's).</summary>
    public static List<KesarVehicles.Vehicle> CarsOverride; public static bool? CarsOn;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCarStatics() { _cars = null; _carsStamp = -1; CarsOverride = null; CarsOn = null; }

    /// <summary>What the checks count: cars noticed, horns heard as meant, and the moves made (aside, waiting at the kerb, hurrying or going
    /// back over a crossing), and times there was no room in the band to stand clear (the car then has to give way, NPC-010).</summary>
    public int CarNoticed, CarHorns, CarAside, CarWaited, CarHurried, CarNoRoom, CarClaimWait, CarClaimTaken;
    readonly List<KesarVehicles.Vehicle> _carNow = new List<KesarVehicles.Vehicle>(16);
    KesarVehicles.HornHandler _onHorn; bool _hornOn;

    void OnEnable() { _onHorn ??= Heard; if (!_hornOn) { KesarVehicles.Honked += _onHorn; _hornOn = true; } }
    void OnDisable() { if (_hornOn) { KesarVehicles.Honked -= _onHorn; _hornOn = false; } }

    /// <summary>A horn: everyone it is meant for (KesarVehicles.Meant) reacts after their own short moment. Public for the checks.</summary>
    public void Heard(in KesarVehicles.Horn h)
    {
        var r = CarRules; if (!(CarsOn ?? r.on)) return;
        foreach (var w in Walkers)
        {
            if (!KesarVehicles.Meant(h, w.local)) continue; CarHorns++;
            float now = Time.time, d = w.Range(r.react_horn_s), at = now + d; w.carHornHeardAt = now;
            if (!w.carAware)
            {   // it had not noticed the car: the horn is the stimulus, its delay runs from now
                w.carAware = true; w.carCause = CarCause.Horn; w.carCauseAt = w.carNoticedAt = now; w.carDelay = d; w.carReactAt = at; w.carReactedAt = -1f; w.carCut = false; w.carsNoticed++; CarNoticed++;
            }
            else if (w.carReactAt > now) w.carReactAt = Mathf.Min(w.carReactAt, at);   // already noticed, reaction pending: the horn may bring it forward, never restarts it, and the cause stays the first stimulus
            // already reacting: nothing new (repeated horns make no new step, KV-19)
            w.carHornUntil = Time.time + r.horn_s; w.carOf = h.car; w.carHornAt = h.position; w.carLook = h.position + Vector3.up; w.carNext = 0f;
        }
    }

    /// <summary>
    /// NPC-011 (proposed): every walker watches the cars (<see cref="KesarVehicles"/>: where, how fast, which way, how big) a few times a
    /// second. A car seen, heard close behind, or a horn meant for them is noticed after a natural moment (react_s); a car that will reach
    /// them, or the crossing just ahead of them, within danger_s is a danger. Then: beside the road they step to the side of the band away
    /// from the car's line and slow while it passes; on a zebra crossing they wait at the kerb, or hurry to whichever end is out of its path.
    /// Only through the walking itself (the band, the room check, the sweep): never a jump, never through a wall or a car. Runs after Avoid
    /// (which clears the side step and pace every frame), so the move holds until the danger is past and calm_s more.
    /// </summary>
    void Cars()
    {
        var r = CarRules; if (!(CarsOn ?? r.on)) return;
        _carNow.Clear(); if (CarsOverride != null) _carNow.AddRange(CarsOverride); else for (int i = 0; i < KesarVehicles.Count; i++) _carNow.Add(KesarVehicles.Get(i));
        float now = Time.time, body = WorldSettings.PedestrianRadiusM;
        foreach (var w in Walkers)
        {
            if (w.pinned || w.entering) continue;
            if (now >= w.carNext) { w.carNext = now + r.every_s * (0.75f + 0.5f * w.Next()); Watch(w, r, now, body); }
            if (w.carMove == CarMove.None || now < w.carReactAt) continue;
            if (w.carReactedAt < w.carCauseAt) w.carReactedAt = now;   // the moment it actually begins to move for this car
            if (now < w.carLookUntil) w.lookUntil = Mathf.Max(w.lookUntil, now + 0.1f);
            switch (w.carMove)
            {
                case CarMove.Aside: w.avoidSide = w.carTarget - w.keep * w.dir; if (!w.carInside && (w.carPassing || !r.slow_only_passing)) w.slow = Mathf.Min(w.slow, r.slow_beside); break;   // to just clear of the path (Move keeps it inside the band); slows only once out of it, and only for a car passing it (C3k (c): it walked at a quarter pace beside a car that was only following)
                case CarMove.Wait: w.slow = 0f; break;
                case CarMove.Hurry: case CarMove.Back: w.pause = 0f; if (w.slow >= 1f) w.slow = r.hurry; break;   // someone standing in the path walks out of it
            }
        }
    }

    /// <summary>
    /// One walker's look at the cars (every ~every_s). C3 fix after job 20261223-155326 (4 close contacts with people standing, KV-07):
    /// the side to go to is judged from where the walker stands, never from the crossing ahead (a point past the car's line turned "away"
    /// into the road); a point ahead in the path counts even when it is reached as soon as the walker (on a crossing square to the road all
    /// points are, and the strict test let KV-07's walker walk 7 m out); a walker outside the path never walks on towards it while the car
    /// is within guard_s; a walker inside it never stands or slows there: it goes out the quickest way, across the band or along its route
    /// (forward or back), at once when the car is within close_m.
    /// </summary>
    static bool was0Aside(Walker w) => w.carMove == CarMove.Aside;
    void Watch(Walker w, CarsDoc r, float now, float body)
    {
        var g = Graph; var link = g.links[w.link]; var travel = g.Dir(w.link) * w.dir; var perp = new Vector3(-g.Dir(w.link).z, 0, g.Dir(w.link).x);
        if (w.carCaution == 0f) w.carCaution = Mathf.Lerp(r.caution_range[0], r.caution_range[1], w.Next());
        float best = float.PositiveInfinity, ownLat = 0f, reachOf = 0f, gapOf = 99f; int pick = -1; bool pickStill = false;
        float hold = w.carMove != CarMove.None ? 0.5f : 0f;   // once moving for a car, it keeps clear by half a metre more until it has passed
        for (int i = 0; i < _carNow.Count; i++)
        {
            var v = _carNow[i]; var off = w.local - v.position; off.y = 0f; float dist = off.magnitude; if (dist > r.notice_m + 10f) continue;
            bool horn = now < w.carHornUntil && (v.car != null ? v.car == w.carOf : (v.position - w.carHornAt).sqrMagnitude < 9f);   // the car that honked (a test's car has no DrivableCar: by where it stood)
            if (Mathf.Abs(v.speed) < r.min_m_s && !horn) continue;   // parked or standing: no danger unless it honks
            float reach = v.halfWidth + body + r.clear_m + hold + (horn ? r.horn_side_m : 0f), tt = KesarVehicles.TimeToReach(v, w.local, out float lat), own = lat;
            var fw = v.speed < -0.2f ? -v.forward : v.forward; fw.y = 0f; fw.Normalize(); float front = Vector3.Dot(off, fw) - v.halfLength;
            float mine = Vector3.Dot(travel, fw) * w.speed * (w.backing ? -1f : 1f), closing = Mathf.Abs(v.speed) - mine;   // its own pace along the car's way
            if (r.predict_both && front > 0f && !float.IsInfinity(tt)) tt = closing > 0.05f ? front / closing : float.PositiveInfinity;   // C3k (a): from both movements (walking away from a car takes it longer, towards it sooner)
            bool follows = false;
            if (r.follow_on && !w.deaf && front >= 0f && Mathf.Abs(v.speed) >= r.min_m_s && Mathf.Abs(lat) < reach && (Vector3.Dot(travel, fw) > 0.5f || w.speed < 0.1f))
            {   // C3k (b): a car coming up behind them the same way, its engine heard (closer for a slow one), or one they already make way for
                // still within follow_m: they keep to one side while it follows, at follow_tt_s (inside danger_s, outside guard_s: no start)
                float hearR = Mathf.Lerp(r.hear_slow_m, r.hear_m, Mathf.Clamp01(Mathf.Abs(v.speed) / Mathf.Max(0.1f, r.hear_full_m_s)));
                if (front <= hearR || w.carMove != CarMove.None && front <= r.follow_m) { follows = true; tt = Mathf.Min(tt, r.follow_tt_s); }
            }
            if (horn && Mathf.Abs(lat) < reach) tt = Mathf.Min(tt, 0.5f);   // a car behind them honking means them, standing or creeping (C3h: only a standing one did, so a car
            // creeping at 0.6 m/s 4.5 m behind, 7.5 s away, was no danger and 24 horns moved nobody: job 20261224-075828 drive bazaar-n 15 fps)
            float left = w.dir > 0 ? link.length - w.t : w.t;
            foreach (float a in r.ahead_m)
            {   // the next steps along its way: a walker just outside the path is clear, the steps ahead may not be
                if (a > left + 1f || r.predict_both && Mathf.Abs(Vector3.Dot(travel, fw)) > 0.7f) break;   // along the car's way its own time (above) says it; the steps ahead are for crossing it
                var q = w.local + travel * a; float t2 = KesarVehicles.TimeToReach(v, q, out float l2);
                if (Mathf.Abs(l2) < reach && (Mathf.Abs(lat) >= reach || t2 < tt)) { tt = Mathf.Min(tt, t2); lat = l2; }
            }
            if (Mathf.Abs(lat) >= reach || tt > r.danger_s * w.carCaution) continue;
            if (tt < best) { best = tt; ownLat = own; reachOf = reach - hold; pick = i; gapOf = dist - v.halfLength; pickStill = Mathf.Abs(v.speed) < r.min_m_s; w.carFollowed = follows; w.carPassing = closing > r.pass_m_s && front < r.pass_near_m; }
        }
        if (pick < 0)
        {   // nothing coming: calm again after a moment
            if (w.carMove != CarMove.None && now >= w.carCalmAt)
            {
                w.carMove = CarMove.None; w.carAware = false; w.carReactAt = -1f; w.carInside = false; Unclaim(w);
                if (w.stander) { w.pause = float.PositiveInfinity; w.speed = 0f; w.line = w.side * w.dir; w.avoidShown = 0f; }   // a placed test stander (PlaceAt only) stands again where it stepped to, no drift back
            }
            return;
        }
        var car = _carNow[pick]; w.carCalmAt = now + r.calm_s; w.carLook = car.position + Vector3.up; w.carOf = car.car;
        if (w.carClaimUntil > -99f) w.carClaimUntil = Mathf.Max(w.carClaimUntil, now + r.claim_s);   // a claim lasts while the car matters (C3i)
        // a moving car right there (a standing one that honks is not "close": its horn has its own delay, KV-09 read 0.07 s)
        bool close = !pickStill && (gapOf < r.close_m || best < r.guard_s);
        if (!w.carAware)
        {   // noticing: seen ahead or to the side with a clear line, heard (closer for a slow engine), or a car right there
            var to = car.position - w.local; to.y = 0f; float dist = to.magnitude; var fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward;
            bool seen = dist <= r.notice_m && Vector3.Angle(fwd, to) <= r.view_deg / 2f && Clear(w.local + Vector3.up * 1.6f, car.position + Vector3.up * 0.8f, car.car ? car.car.gameObject : null);
            float hearR = Mathf.Lerp(r.hear_slow_m, r.hear_m, Mathf.Clamp01(Mathf.Abs(car.speed) / Mathf.Max(0.1f, r.hear_full_m_s)));
            bool heard = !w.deaf && dist <= hearR, startled = !w.deaf && close;   // a car within close_m or guard_s is noticed whatever the view; a deaf test person facing away only by the horn
            if (!seen && !heard && !startled) return;   // not noticed: it goes on as it was (job 20261223-165145: this return had slipped into the comment above, so everyone, the deaf too, acted on every car)
            w.carAware = true; w.carCause = startled ? CarCause.Close : seen ? CarCause.Sight : CarCause.Engine; w.carCauseAt = w.carNoticedAt = now; w.carReactedAt = -1f; w.carCut = false;
            w.carDelay = startled ? 0f : w.Range(seen ? r.react_s : r.react_heard_s); w.carReactAt = now + w.carDelay; w.carsNoticed++; CarNoticed++;
        }
        if (w.carReactAt < 0f) w.carReactAt = now;
        if (close && w.carReactAt > now && !w.deaf) { w.carReactAt = now; w.carCut = true; }   // that close it moves now, whatever it was about to do
        w.carLookUntil = now + r.look_s;
        var f = car.speed < -0.2f ? -car.forward : car.forward; f.y = 0f; f.Normalize(); var right = Vector3.Cross(Vector3.up, f);
        KeptBand(w, out float lo, out float hi);   // the band Move keeps to (C3f: a clear point past the narrowed band was pulled back, a turn back)
        // away from the car's line, from where the walker stands; on the line itself, to the side of the band with more room
        Vector3 away; if (was0Aside(w)) away = Vector3.Dot(perp * w.carSign, right) >= 0f ? right : -right;   // one side per car: chosen once, never changed while it lasts (KV-19/20 turned back)
        else if (Mathf.Abs(ownLat) > 0.1f) away = ownLat > 0f ? right : -right; else { float sg = (hi - w.side) >= (w.side - lo) ? 1f : -1f; away = Vector3.Dot(perp * sg, right) >= 0f ? right : -right; }
        bool inside = Mathf.Abs(ownLat) < reachOf; w.carInside = inside; var was = w.carMove; float acrossG = Mathf.Max(0.2f, Mathf.Abs(Vector3.Dot(perp, right)));
        if (!inside)
        {   // clear of the path where it stands: never on towards it while the car comes; otherwise it keeps this side until it has passed
            bool towards = Vector3.Dot(travel, away) < -0.3f && w.speed > 0.05f || Vector3.Dot(travel, away) < -0.3f && w.carMove == CarMove.Wait;
            if (towards) { w.carMove = CarMove.Wait; Claim(w, w.side, now, r); }
            else { if (was != CarMove.Aside) { w.carSign = Vector3.Dot(away, perp) >= 0f ? 1f : -1f; w.carTarget = w.side; } w.carMove = CarMove.Aside; Claim(w, w.carTarget, now, r); }   // holds where it stands now (its spot claimed, C3g)
        }
        else
        {   // in the path: out the quickest way, across the band or along the route, never standing still in it
            float need = reachOf - Mathf.Abs(ownLat), acrossGain = Mathf.Abs(Vector3.Dot(perp, right)), alongGain = Mathf.Abs(Vector3.Dot(travel, right));
            float sgn = Vector3.Dot(away, perp) >= 0f ? 1f : -1f, room = (sgn > 0f ? hi - w.side : w.side - lo) * acrossGain;
            float acrossS = acrossGain > 0.2f && room >= need ? need / acrossGain / r.aside_m_s : float.PositiveInfinity;
            float alongS = alongGain > 0.2f ? need / alongGain / Mathf.Max(0.5f, w.walkSpeed * r.hurry) : float.PositiveInfinity;
            if (w.stander && acrossGain > 0.2f && room > 0.3f) acrossS = Mathf.Min(acrossS, need / acrossGain / r.aside_m_s);   // a stander steps aside rather than walk off
            if (acrossS <= alongS || float.IsInfinity(alongS))
            {   // to just clear of the path (10 cm more), not on to the band's edge (KV-09 went 4.29 m off the line)
                float t2 = Mathf.Clamp(w.side + sgn * (need + 0.1f) / acrossG, lo, hi);
                if (was == CarMove.Aside && w.carClaimUntil >= now)
                {   // it has its spot for this car: kept until calm, moved on only into free room, never to another's (C3i: KV-22's claims were
                    // re-chosen every look, and two 0.7 m apart, a hair inside claim_gap_m, took each other's in turn, 744 times)
                    float on = sgn > 0f ? Mathf.Max(w.carTarget, t2) : Mathf.Min(w.carTarget, t2);
                    if (on != w.carTarget && Open(w, on, now, r)) w.carTarget = on; Claim(w, w.carTarget, now, r);
                }
                else w.carTarget = Free(w, was == CarMove.Aside ? (sgn > 0f ? Mathf.Max(w.carTarget, t2) : Mathf.Min(w.carTarget, t2)) : t2, sgn, now, r);   // a spot nobody else has claimed (C3g), never back past where it stands; the clear point only ever moves on (C3e)
                w.carSign = sgn;
                w.carSign = sgn; w.carMove = CarMove.Aside; if (float.IsInfinity(acrossS) && was != CarMove.Aside) CarNoRoom++;
            }   // with no room either way it goes to the band's edge; the driver gives way (NPC-010)
            else if (Vector3.Dot(travel, away) > 0f) w.carMove = CarMove.Hurry;
            else { if (was != CarMove.Back) w.dir = -w.dir; w.carMove = CarMove.Back; }   // back the way it came, out of the path
        }
        if (w.carMove != was) { if (w.carMove == CarMove.Aside) CarAside++; else if (w.carMove == CarMove.Wait) CarWaited++; else CarHurried++; }
    }

    // ------------------------------------------------------------------ claimed spots (C3g)
    // A group making way for a car must not all head for the same free space. Each walker claims the spot it goes to; the next one takes
    // the next free spot. The table is the walkers that hold a claim (at most everyone making way for a car, so a few at a time, 64 at
    // the very most): a look checks it once (every every_s, staggered), never a search per frame. Claims are in true coordinates, so an
    // origin shift moves nothing; they go on calm, on recycling (Unclaim) and after claim_s without a look.
    List<Walker> _claims; List<Walker> Claims => _claims ??= new List<Walker>(16);

    /// <summary>Claims the spot at <paramref name="side"/> on the walker's route place.</summary>
    void Claim(Walker w, float side, float now, CarsDoc r)
    {
        w.carClaim = Graph.Point(w.link, w.t, side); w.carClaimUntil = now + r.claim_s; if (!Claims.Contains(w)) Claims.Add(w);
    }

    /// <summary>Gives up a walker's claim (calm, recycled, cleared).</summary>
    void Unclaim(Walker w) { w.carClaimUntil = -99f; Claims.Remove(w); }

    /// <summary>
    /// The clear point it will go to: <paramref name="want"/> if nobody nearer has claimed it, else the next free spot back towards where
    /// it stands, claim_gap_m at a time; with none free it stays where it is and waits there along the band (the driver gives way,
    /// NPC-010), never pushed further out by someone else. Of two after one spot the one nearer to it keeps it (the one further in would
    /// have to pass through the other), the other looks again at once. Each spot is also off every car's path (a second car, the next
    /// lane): one that would be inside a car's reach within danger_s is not free.
    /// </summary>
    float Free(Walker w, float want, float sgn, float now, CarsDoc r)
    {
        var list = Claims; for (int i = list.Count - 1; i >= 0; i--) if (list[i].carClaimUntil < now || list[i].body == null) { list[i].carClaimUntil = -99f; list.RemoveAt(i); }
        float gap = r.claim_gap_m - 0.02f, body = WorldSettings.PedestrianRadiusM; var me = WorldStreamer.ToTrue(w.local); me.y = 0f;
        for (int k = 0; k < 12; k++)
        {
            float s = want - sgn * k * gap; bool last = sgn > 0f ? s <= w.side : s >= w.side; if (last) s = w.side;
            var at = Graph.Point(w.link, w.t, s); var flat = at; flat.y = 0f; float mine = (flat - me).magnitude; bool free = true; Walker lose = null;
            foreach (var o in list)
            {
                if (o == w) continue; var d = o.carClaim - at; d.y = 0f; if (d.sqrMagnitude >= gap * gap) continue;
                var oAt = WorldStreamer.ToTrue(o.local); oAt.y = 0f; float theirs = (flat - oAt).magnitude;
                bool nearer = mine + 0.05f < theirs || Mathf.Abs(mine - theirs) <= 0.05f && w.seed < o.seed;
                if (nearer && now < o.carReactAt && lose == null) { lose = o; continue; }   // nearer, and the other has not set off for it yet: this one has it (once it moves a claim is its own, C3i)
                free = false; break;
            }
            if (free && !last)
            {   // and off every other car's path
                var local = WorldStreamer.ToLocal(at);
                foreach (var v in _carNow)
                {
                    if (Mathf.Abs(v.speed) < r.min_m_s) continue; float tt = KesarVehicles.TimeToReach(v, local, out float lat);
                    if (Mathf.Abs(lat) < v.halfWidth + body + r.clear_m && tt < r.danger_s) { free = false; break; }
                }
            }
            if (free || last)
            {
                if (lose != null && free) { Unclaim(lose); lose.carNext = 0f; CarClaimTaken++; }
                if (!free || k > 0) CarClaimWait++;
                Claim(w, s, now, r); return s;
            }
        }
        Claim(w, w.side, now, r); return w.side;
    }

    /// <summary>Whether a spot is unclaimed by anyone else (a hair of tolerance under claim_gap_m) and off every other moving car's path.</summary>
    bool Open(Walker w, float side, float now, CarsDoc r)
    {
        float gap = r.claim_gap_m - 0.02f, body = WorldSettings.PedestrianRadiusM; var at = Graph.Point(w.link, w.t, side);
        foreach (var o in Claims) { if (o == w || o.carClaimUntil < now) continue; var d = o.carClaim - at; d.y = 0f; if (d.sqrMagnitude < gap * gap) return false; }
        var local = WorldStreamer.ToLocal(at);
        foreach (var v in _carNow) { if (Mathf.Abs(v.speed) < r.min_m_s) continue; float tt = KesarVehicles.TimeToReach(v, local, out float lat); if (Mathf.Abs(lat) < v.halfWidth + body + r.clear_m && tt < r.danger_s) return false; }
        return true;
    }

    /// <summary>A new passer-by's own way of giving way, from its seed.</summary>
    void Manners(Walker w) { uint h = Hash(w.seed ^ 0x3C6EF372u); w.style = (byte)(h % 3); float k = (h >> 8 & 255) / 255f; w.horizon = Mathf.Lerp(C.notice_s[0], C.notice_s[1], w.style == 0 ? 0.6f + 0.4f * k : w.style == 1 ? 0.3f + 0.3f * k : 0.2f * k); }
}
