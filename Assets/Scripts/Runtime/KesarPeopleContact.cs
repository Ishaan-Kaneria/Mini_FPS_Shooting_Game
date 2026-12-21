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

    /// <summary>A new passer-by's own way of giving way, from its seed.</summary>
    void Manners(Walker w) { uint h = Hash(w.seed ^ 0x3C6EF372u); w.style = (byte)(h % 3); float k = (h >> 8 & 255) / 255f; w.horizon = Mathf.Lerp(C.notice_s[0], C.notice_s[1], w.style == 0 ? 0.6f + 0.4f * k : w.style == 1 ? 0.3f + 0.3f * k : 0.2f * k); }
}
