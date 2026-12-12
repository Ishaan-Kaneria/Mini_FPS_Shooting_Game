using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// The Kesar inspection walkthrough's own check, run in the built player with graphics (<c>-insTour &lt;folder&gt;</c>):
/// <list type="number">
/// <item>every directory entry: "Go to entrance" lands on the ground outside it, a short walk on the plan's own path (or
/// straight in) reaches the inside, the where-am-I line names the right board entry in its finished room, and one
/// screenshot of the entrance and one of the finished room are written;</item>
/// <item>every building's player routes from the plans (street, gates, galleries, every stair, the roofs) walked with the
/// real controller; a fall, or a point not reached in time, is recorded with the where-am-I line;</item>
/// <item>one continuous walk without any teleport: G Mill Chawl's roof, down every stair, out of the gate, along the
/// street and into the Sweet mart;</item>
/// <item>materials with no texture or a broken shader, counted per building.</item>
/// </list>
/// Writes tour.txt (PASS/FAIL lines and a summary) and the screenshots, then quits. Inactive without -insTour.
/// Holds no static state.
/// </summary>
public class InspectionTour : MonoBehaviour
{
    public InspectionWalk walk;
    public float speed = 4.0f;

    string _out;
    readonly List<string> _lines = new List<string>();
    int _pass, _fail;

    void Start()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-insTour");
        if (i < 0 || i + 1 >= a.Length) { enabled = false; return; }
        _out = a[i + 1];
        Directory.CreateDirectory(_out);
        StartCoroutine(Run());
    }

    int _npass, _nfail;

    /// <summary>v5f: a check added in v5f, counted apart from the original 240 so the two totals can be reported separately.</summary>
    void CheckNew(string name, bool ok, string detail)
    {
        if (ok) _npass++; else _nfail++;
        var line = $"{(ok ? "PASS" : "FAIL")}  NEW {name}{(string.IsNullOrEmpty(detail) ? "" : "  |  " + detail)}";
        _lines.Add(line);
        Debug.Log("[InspectionTour] " + line);
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (var q = t; q; q = q.parent) parts.Add(q.name);
        parts.Reverse();
        return string.Join("/", parts);
    }

    void Check(string name, bool ok, string detail)
    {
        if (ok) _pass++; else _fail++;
        var line = $"{(ok ? "PASS" : "FAIL")}  {name}{(string.IsNullOrEmpty(detail) ? "" : "  |  " + detail)}";
        _lines.Add(line);
        Debug.Log("[InspectionTour] " + line);
    }

    void Note(string s) { _lines.Add("NOTE  " + s); Debug.Log("[InspectionTour] " + s); }

    Vector3 Feet => walk.controller.transform.position;

    IEnumerator Frames(int n) { for (int k = 0; k < n; k++) yield return null; }

    IEnumerator Shot(string file)
    {
        yield return Frames(6);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(_out, file));
        yield return Frames(3);
    }

    /// <summary>Walks the points in order with the real controller. Returns through <paramref name="result"/>: points
    /// reached, falls, stuck points (each teleported past unless <paramref name="continuous"/>).</summary>
    IEnumerator Walk(IList<Vector3> pts, bool continuous, int[] result, List<string> problems, bool openOnWay = false)
    {
        var ctl = walk.controller;
        for (int k = 0; k < pts.Count; k++)
        {
            var p = pts[k];
            float t0 = Time.time, lowest = Mathf.Min(p.y, k > 0 ? pts[k - 1].y : p.y);
            var flat = new Vector3(p.x - Feet.x, 0f, p.z - Feet.z);
            float limit = flat.magnitude / speed * 2.5f + 3f;
            bool reached = false, fell = false;
            while (Time.time - t0 < limit)
            {
                flat = new Vector3(p.x - Feet.x, 0f, p.z - Feet.z);
                if (flat.magnitude < 0.45f && Mathf.Abs(Feet.y - p.y) < 1.3f) { reached = true; break; }
                if (Feet.y < lowest - 1.5f) { fell = true; break; }
                ctl.SetLook(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 0f);
                var opened = openOnWay ? OpenAhead(flat) : null;
                if (opened)
                {
                    // as a player does: step back out of the leaf's swing, let it open, then walk on (v5: the walker had
                    // stood against the leaf and the opening door ended inside its capsule)
                    float back = Time.time + 0.45f;
                    while (Time.time < back) { ctl.ScriptedMove = new Vector2(0f, -1.6f); yield return null; }
                    ctl.ScriptedMove = Vector2.zero;
                    float wait = Time.time + opened.seconds + 0.15f;
                    while (Time.time < wait) yield return null;
                    t0 = Time.time;
                    continue;
                }
                ctl.ScriptedMove = new Vector2(0f, Mathf.Min(speed, 1.2f + flat.magnitude * 3f));
                yield return null;
            }
            ctl.ScriptedMove = Vector2.zero;
            if (reached) { result[0]++; continue; }
            if (fell) result[1]++; else result[2]++;
            problems.Add($"{(fell ? "fell" : "stuck")} before point {k + 1}/{pts.Count} at {walk.Describe(walk.RoomAt(Feet))} " +
                         $"(feet {Feet.x:0.0},{Feet.y:0.00},{Feet.z:0.0} -> {p.x:0.0},{p.y:0.00},{p.z:0.0})");
            if (continuous) yield break;
            walk.GoTo(p + Vector3.up * 0.05f, walk.controller.Yaw);
            yield return Frames(4);
        }
        ctl.ScriptedMove = null;
    }

    /// <summary>As a player does: a shut leaf just ahead on the walking line is opened (E) before walking into it.</summary>
    InspectionDoor OpenAhead(Vector3 flat)
    {
        if (flat.sqrMagnitude < 1e-4f) return null;
        var dir = flat.normalized;
        foreach (float h in new[] { 0.5f, 1.1f, 1.6f })
            if (Physics.Raycast(Feet + Vector3.up * h, dir, out var hit, 1.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                var d = hit.collider.GetComponentInParent<InspectionDoor>();
                if (d && !d.IsOpen && !d.locked && d.kind != InspectionDoor.Kind.Seat)
                {
                    d.Toggle(); OpenedOnWay++;
                    // a pair of leaves (HINGE_<id>_L / _R) is one opening: a player pushes both (v5: the route went through the other)
                    string n = d.name, mate = n.EndsWith("_L") ? n.Substring(0, n.Length - 2) + "_R" : n.EndsWith("_R") ? n.Substring(0, n.Length - 2) + "_L" : null;
                    if (mate != null && d.transform.parent)
                    {
                        var m = d.transform.parent.Find(mate)?.GetComponent<InspectionDoor>();
                        if (m && !m.IsOpen && !m.locked) m.Toggle();
                    }
                    return d;
                }
            }
        return null;
    }

    int OpenedOnWay;

    /// <summary>v5 (his brief: walk round the bed, out to the balcony): at every double bed (interiors loaded) a player
    /// capsule (radius 0.35 m) stands at three points along each long side and at the foot, just clear of the frame
    /// (a 0.70 m strip); a side is clear when all its points are free of solid colliders. A bed passes with both long sides
    /// clear, or one long side and the foot.</summary>
    /// <summary>v5d: every fridge, cooler, cupboard and almirah door and every toilet seat and lid answers E at arm's
    /// length (aimed at from 1 m, line of sight), opens through more than 60 degrees on the shared hinge script, and shuts
    /// again.</summary>
    IEnumerator Movers()
    {
        // v5f (his brief): every fridge, cupboard and toilet lid/seat is reached and worked the way a player does it: the
        // player's capsule stands on a free floor spot (nearest 1 m first, 0.8 to 1.8 m, 16 directions), the eye at its
        // normal height aims at the leaf through the game's own aim (Aimed: 2.2 m reach, walls block), and E toggles it
        // through the game's own interaction. A seat under a shut lid: lid up, seat up, seat down, lid down. Reach and
        // animation are counted apart; every miss is listed with its building, room, path, the spot tried and the first
        // thing hit.
        if (walk.streamer) { walk.streamer.enabled = false; foreach (var i in walk.streamer.interiors) walk.streamer.LoadNear(i.bounds.center); }
        yield return Frames(5);
        var all = FindObjectsByType<InspectionDoor>(FindObjectsSortMode.None)
            .Where(d => d.name.Contains("_cab_") || d.name.StartsWith("TLID_") || d.name.StartsWith("TSEAT_")).ToList();
        foreach (var d in all) d.CloseNow();
        Physics.SyncTransforms();
        var cc = walk.cc; float rad = cc.radius, hgt = cc.height;
        walk.GoTo(Feet, 0f, 0f); yield return null;
        float eyeH = walk.eye.position.y - Feet.y;
        int cabs = 0, lids = 0, seats = 0, reached = 0, at1m = 0, opened = 0, shut = 0, tried = 0;
        var miss = new List<string>(); var anim = new List<string>(); var through = new List<string>(); int throughTried = 0;
        bool shotToilet = false;
        var playerCols = new HashSet<Collider>(walk.controller.GetComponentsInChildren<Collider>());

        Vector3 Aim(InspectionDoor d) { var cs = d.GetComponentsInChildren<Collider>(); var b = cs[0].bounds; foreach (var q in cs) b.Encapsulate(q.bounds); return b.center; }
        List<(Vector3 feet, float dist)> Spots(InspectionDoor d, Vector3 c)
        {
            var own = new HashSet<Collider>(d.GetComponentsInChildren<Collider>());
            var outL = new List<(Vector3, float)>();
            foreach (float dist in new[] { 1.0f, 0.8f, 1.2f, 1.5f, 1.8f })
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    var p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist;
                    var hits = Physics.RaycastAll(new Vector3(p.x, c.y + 0.7f, p.z), Vector3.down, 3.2f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !own.Contains(h.collider) && !playerCols.Contains(h.collider)).OrderBy(h => h.distance).ToList();
                    if (hits.Count == 0) continue;
                    var feet = hits[0].point;
                    if (hits[0].normal.y < 0.8f || feet.y > c.y + 0.1f || feet.y < c.y - 2.2f) continue;     // a floor, below the leaf's centre
                    bool blocked = Physics.OverlapCapsule(feet + Vector3.up * (rad + 0.06f), feet + Vector3.up * (hgt - rad), rad, ~0, QueryTriggerInteraction.Ignore)
                        .Any(q => !playerCols.Contains(q));
                    if (!blocked) outL.Add((feet, dist));
                }
            return outL;
        }
        void Look(Vector3 feet, Vector3 at)
        {
            var eyeP = feet + Vector3.up * eyeH; var v = at - eyeP;
            float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
            walk.GoTo(feet, yaw, pitch);
        }
        string FirstHit(Vector3 feet, Vector3 at)
        {
            var eyeP = feet + Vector3.up * eyeH;
            var h = Physics.RaycastAll(eyeP, (at - eyeP).normalized, 5f, ~0, QueryTriggerInteraction.Ignore)
                .Where(x => !playerCols.Contains(x.collider)).OrderBy(x => x.distance).FirstOrDefault();     // never the player's own body
            return h.collider ? $"{PathOf(h.collider.transform)} at {h.distance:0.00} m" : "nothing";
        }
        IEnumerator Press(InspectionDoor expect, Vector3 at, System.Action<bool> done)
        {
            // aim with the game's own rule, then E through the game's own interaction
            yield return null;
            walk.Interaction(out var act);
            var got = walk.Aimed(out _, out _) as InspectionDoor;
            if (got != expect || act == null) { done(false); yield break; }
            act();
            yield return new WaitForSeconds(Mathf.Max(0.3f, expect.seconds) + 0.25f);
            done(true);
        }

        foreach (var d in all)
        {
            if (d.name.StartsWith("TSEAT_")) continue;                         // worked with its lid
            bool isLid = d.name.StartsWith("TLID_");
            if (isLid) lids++; else cabs++;
            InspectionDoor seat = null;
            if (isLid) { string sn = "TSEAT_" + d.name.Substring(5); seat = all.FirstOrDefault(q => q.name == sn); if (seat) seats++; }
            Vector3 c = Aim(d);
            var spots = Spots(d, c);
            if (!isLid)
            {
                // the accessible side: in front of the leaf's own face (its thin axis, away from the cabinet body)
                var lb = d.GetComponentsInChildren<Collider>()[0].bounds;
                Vector3 nrm = lb.size.x < lb.size.z ? Vector3.right : Vector3.forward;
                var body = d.transform.parent ? d.transform.parent : null;
                Vector3 bodyC = c;
                // the cabinet body in THIS building only: names like GF_almirah_steel_17 repeat across the set, and a body found
                // in another building flipped the front to the back of the doors (the "wall first" misses, found 2026-12-11)
                foreach (var rr in d.transform.root.GetComponentsInChildren<Renderer>(true))
                    if (d.name.Length > 10 && rr.name == d.name.Substring(10, d.name.LastIndexOf('_') - 10)) { bodyC = rr.bounds.center; break; }
                if (Vector3.Dot(c - bodyC, nrm) < 0f) nrm = -nrm;
                c = lb.center + nrm * (Mathf.Min(lb.size.x, lb.size.z) * 0.5f - 0.005f);       // the face itself
                var front = new List<(Vector3, float)>();
                foreach (var sp in spots)
                {
                    var v = sp.feet - c; v.y = 0f;
                    if (Vector3.Dot(v.normalized, nrm) > 0.7f) front.Add(sp);
                }
                if (front.Count > 0) spots = front.OrderBy(sp => Mathf.Abs(sp.Item2 - 1f)).ThenBy(sp => -Vector3.Dot((sp.Item1 - c).normalized, nrm)).ToList();
            }
            var room = walk.RoomAt(c);
            string where = $"{(room != null ? walk.Describe(room) : "no room")} | {PathOf(d.transform)}";
            if (spots.Count == 0)
            {
                miss.Add($"{where} | no free floor spot for the player within 1.8 m (at 1 m in front: " +
                         $"{string.Join(", ", Physics.OverlapSphere(c + Vector3.down * 0.3f, 1.0f, ~0, QueryTriggerInteraction.Ignore).Where(q => !q.transform.IsChildOf(d.transform)).Take(3).Select(q => q.name))})");
                continue;
            }
            (Vector3 feet, float dist) used = default; bool hit = false; int n = 0;
            foreach (var sp in spots)
            {
                if (++n > 10) break;
                tried++;
                Look(sp.feet, c);
                bool ok = false;
                yield return null;
                walk.Interaction(out var act0);
                var got = walk.Aimed(out _, out _) as InspectionDoor;
                ok = got == d && act0 != null;
                if (ok) { hit = true; used = sp; break; }
            }
            if (!hit)
            {
                // v5f trace (his brief: stand, aim, open, close): what the GAME saw at the first spot tried
                {
                    var s0 = spots[0]; Look(s0.feet, c); yield return null;
                    string prompt = walk.Interaction(out var a0);
                    var aimed = walk.Aimed(out var rh, out bool rs);
                    var rt = walk.reach != null ? walk.reach.Target : null;
                    var e = walk.eye;
                    Note($"mover trace {PathOf(d.transform)} | eye {e.position.x:0.00},{e.position.y:0.00},{e.position.z:0.00} fwd {e.forward.x:0.00},{e.forward.y:0.00},{e.forward.z:0.00}" +
                         $" (feet {walk.controller.transform.position.x:0.00},{walk.controller.transform.position.y:0.00},{walk.controller.transform.position.z:0.00}, asked {s0.feet.x:0.00},{s0.feet.y:0.00},{s0.feet.z:0.00})" +
                         $" | raw hit {(rs ? PathOf(rh.collider.transform) + $" at {rh.distance:0.00}" : "none")} | aimed {(aimed ? PathOf(aimed.transform) : "null")}" +
                         $" | shop target {(rt ? rt.name : "none")} | prompt '{prompt}' act {(a0 != null)}");
                }
                var sp = spots[0];
                miss.Add($"{where} | stood at {sp.feet.x:0.00},{sp.feet.y:0.00},{sp.feet.z:0.00} ({sp.dist:0.0} m, {Mathf.Min(n, 10)} spots tried) | first hit {FirstHit(sp.feet, c)}");
                continue;
            }
            reached++; if (Mathf.Abs(used.dist - 1.0f) < 0.01f) at1m++;
            bool snap = isLid && !shotToilet;
            if (snap) { Directory.CreateDirectory(Path.Combine(_out, "toilet")); yield return Shot("toilet/1_shut.png"); }
            // open with E, then (a lid) the seat under it, then shut them again: every step through the game's prompt
            bool r1 = false; Look(used.feet, c); yield return Press(d, c, v => r1 = v);
            bool up1 = r1 && d.IsOpen;
            if (snap) yield return Shot("toilet/2_lid_up.png");
            bool seatUp = true, seatDown = true;
            if (seat)
            {
                var sc = Aim(seat); bool r2 = false; Look(used.feet, sc); yield return Press(seat, sc, v => r2 = v);
                seatUp = r2 && seat.IsOpen;
                if (snap) yield return Shot("toilet/3_seat_up.png");
                sc = Aim(seat); bool r3 = false; Look(used.feet, sc); yield return Press(seat, sc, v => r3 = v);
                seatDown = r3 && !seat.IsOpen;
                if (snap) yield return Shot("toilet/4_seat_down.png");
            }
            var c2 = Aim(d); bool r4 = false;
            foreach (var sp in new[] { used }.Concat(spots.Take(12)))
            {
                Look(sp.feet, c2); yield return Press(d, c2, v => r4 = v);
                if (r4) break;
            }
            bool down1 = r4 && !d.IsOpen;
            if (snap) { yield return Shot("toilet/5_lid_down.png"); shotToilet = true; Note($"toilet interaction captured: {where}"); }
            if (!isLid && !d.IsOpen)
            {
                // his rule (2026-12-10): the solid sides and back still block interaction THROUGH the cabinet. From any
                // free spot behind or beside the piece (not in front of its doors), aiming at the leaf must not reach it.
                var lb = d.GetComponentsInChildren<Collider>()[0].bounds;
                Vector3 fn = lb.size.x < lb.size.z ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(used.feet - c, fn) < 0f) fn = -fn;                    // the side the player opened it from
                foreach (var sp in Spots(d, c).Where(q => Vector3.Dot((q.feet - c).normalized, fn) < -0.2f).Take(4))
                {
                    throughTried++;
                    Look(sp.feet, c); yield return null;
                    if (walk.Aimed(out _, out _) as InspectionDoor == d) { through.Add($"{where} | answered from behind at {sp.feet.x:0.00},{sp.feet.z:0.00}"); break; }
                }
            }
            if (up1 && seatUp) opened++; else anim.Add($"{where} | did not open (lid/door {up1}, seat {seatUp})");
            if (down1 && seatDown) shut++; else anim.Add($"{where} | did not shut (lid/door {down1}, seat {seatDown})");
        }
        foreach (var m in miss) Note("mover miss  " + m);
        foreach (var m in anim) Note("mover anim  " + m);
        if (walk.streamer) walk.streamer.enabled = true;
        int pieces = cabs + lids;
        Check("movers: every fridge, cupboard and toilet lid opens with E", pieces > 0 && miss.Count == 0 && anim.Count == 0,
              $"{cabs} cabinet doors, {lids} lids (+{seats} seats under them); reached {reached}/{pieces} ({at1m} from 1 m); opened {opened}/{pieces}, shut {shut}/{pieces}; " +
              $"{miss.Count} not reached, {anim.Count} animation faults (all listed above)");
        foreach (var m in through) Note("mover through " + m);
        CheckNew("movers: a cabinet's sides and back block interaction through it", through.Count == 0,
                 $"{throughTried} aims from behind or beside closed cabinets; {through.Count} reached a leaf through the carcass");
        CheckNew("movers: reach and animation counted apart", miss.Count == 0 && anim.Count == 0,
                 $"reach {reached}/{pieces}; animation open {opened}/{reached}, shut {shut}/{reached}; spots tried {tried}");
    }

    /// <summary>v5d: every garment hangs from its own line (top within 0.25 m of its slot), touches no wall, parapet or
    /// tank, has an aiming trigger, and can be picked up and hung back.</summary>
    IEnumerator Garments()
    {
        var gs = FindObjectsByType<InspectionGarment>(FindObjectsSortMode.None);
        int ok = 0; var bad = new List<string>();
        foreach (var g in gs)
        {
            var r = g.GetComponent<Renderer>();
            bool trig = g.GetComponents<BoxCollider>().Any(c => c.isTrigger);
            bool onLine = g.homeSlot && r && Mathf.Abs(r.bounds.max.y - g.homeSlot.position.y) < 0.25f
                          && new Vector2(r.bounds.center.x - g.homeSlot.position.x, r.bounds.center.z - g.homeSlot.position.z).magnitude < 0.4f;
            var b = r ? r.bounds : new Bounds(g.transform.position, Vector3.one * 0.1f);
            var clip = Physics.OverlapBox(b.center, b.extents * 0.85f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => !c.transform.IsChildOf(g.transform) && !c.transform.IsChildOf(walk.controller.transform)).Select(c => c.name).FirstOrDefault();
            g.PickUp(walk.eye);
            bool held = g.state == InspectionGarment.State.Held;
            if (g.homeSlot) g.Hang(g.homeSlot);
            bool hung = g.state == InspectionGarment.State.Hanging;
            if (trig && onLine && clip == null && held && hung) ok++;
            else bad.Add($"{g.name} (trigger {trig}, on line {onLine}, clips {clip ?? "-"}, picks {held}, hangs back {hung})");
        }
        yield return null;
        Check("garments: every one hangs clear on its line and can be picked up", gs.Length > 0 && bad.Count == 0, $"{ok}/{gs.Length}; {string.Join("; ", bad.Take(6))}");
    }

    IEnumerator BedClearance()
    {
        // every interior in at once; the streamer paused so its 14 m unload does not take beds away mid-check (v5c: 9 of 13)
        if (walk.streamer) { walk.streamer.enabled = false; foreach (var i in walk.streamer.interiors) walk.streamer.LoadNear(i.bounds.center); }
        for (int k = 0; k < 10; k++) yield return null;
        // v5f (his brief): a bed passes only with ONE usable side AND its foot at least 0.71 m clear, both reachable from
        // the room's door by the 0.70 m player. Sides are measured where a person stands (0.15 m in from the foot to
        // 0.55 m short of the head); the foot as its best 0.70 m wide stretch (the full width is reported).
        const float NEED = 0.71f, RAD = 0.345f, G = 0.025f;
        int beds = 0, ok = 0; var bad = new List<string>();
        var doors = FindObjectsByType<InspectionDoor>(FindObjectsSortMode.None).Where(d => d.kind == InspectionDoor.Kind.Hinge || d.kind == InspectionDoor.Kind.Slide).ToList();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.name.IndexOf("bed_double", StringComparison.OrdinalIgnoreCase) < 0 || r.name.StartsWith("COL_")) continue;
            beds++;
            var t = r.transform; var B = r.bounds;
            float floorY = B.min.y;
            Vector3 head = t.TransformDirection(Vector3.up); if (Mathf.Abs(head.y) > 0.5f) head = t.TransformDirection(Vector3.forward);
            head.y = 0f; head = Mathf.Abs(head.x) > Mathf.Abs(head.z) ? new Vector3(Mathf.Sign(head.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(head.z));
            {   // the import may flip the model's axis: the head is the end whose headboard stands against a wall
                float ex = Mathf.Abs(Vector3.Dot(B.extents, head));
                float Gap(Vector3 dir) => Physics.Raycast(new Vector3(B.center.x, floorY + 0.9f, B.center.z) + dir * (ex - 0.02f), dir, out var gh, 3f, ~0, QueryTriggerInteraction.Ignore) ? gh.distance : 3f;
                if (Gap(-head) < Gap(head)) head = -head;
            }
            Vector3 foot = -head, side = Vector3.Cross(Vector3.up, foot);          // side: one of the two long sides
            float halfLen = Mathf.Abs(Vector3.Dot(B.extents, foot)), halfW = Mathf.Abs(Vector3.Dot(B.extents, side));
            Vector3 c = new Vector3(B.center.x, floorY, B.center.z);
            var own = new HashSet<Collider>(Physics.OverlapBox(B.center, B.extents * 0.98f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                .Where(q => q.bounds.size.x < B.size.x + 0.12f && q.bounds.size.z < B.size.z + 0.12f && q.bounds.center.y < B.max.y));
            (float d, string by) Ray1(Vector3 o, Vector3 dir)
            {
                float best = 9f; string who = null;
                foreach (float hgt in new[] { 0.45f, 0.9f, 1.3f })
                    foreach (var h in Physics.RaycastAll(o + Vector3.up * hgt, dir, 9f, ~0, QueryTriggerInteraction.Ignore))
                        if (!own.Contains(h.collider) && h.distance < best) { best = h.distance; who = PathOf(h.collider.transform); }
                return (best + 0.01f, who);
            }
            (float d, string by) SideW(Vector3 n)
            {
                float best = 9f; string who = null;
                for (int k = 0; k <= 10; k++)
                {
                    float u = Mathf.Lerp(-halfLen + 0.15f, halfLen - 0.55f, k / 10f);          // foot (-) to near the head (+)
                    var o = c + foot * (-u) + n * (halfW + 0.01f);
                    var q = Ray1(o, n); if (q.d < best) { best = q.d; who = q.by; }
                }
                return (best, who);
            }
            var sa = SideW(side); var sb = SideW(-side);
            var cols = new List<(float d, string by)>();
            for (float u = -halfW + 0.025f; u < halfW; u += 0.05f) cols.Add(Ray1(c + side * u + foot * (halfLen + 0.01f), foot));
            int win = 14; float footBest = 0f, footFull = cols.Count > 0 ? cols.Min(q => q.d) : 0f; string footBy = null;
            for (int k = 0; k + win <= cols.Count || (k == 0 && cols.Count > 0); k++)
            {
                var w = cols.Skip(k).Take(win).ToList(); float m = w.Min(q => q.d);
                if (m > footBest) { footBest = m; footBy = w.OrderBy(q => q.d).First().by; }
                if (k + win > cols.Count) break;
            }
            // reach: a flood of the player's centre over the room, from inside its doors
            var room = walk.RoomAt(c + Vector3.up * 0.1f);
            Bounds rb = room != null ? room.bounds : new Bounds(B.center, B.size + new Vector3(4f, 0f, 4f));
            float x0 = rb.min.x + RAD, z0 = rb.min.z + RAD;
            int nx = Mathf.Max(1, (int)((rb.size.x - 2 * RAD) / G) + 1), nz = Mathf.Max(1, (int)((rb.size.z - 2 * RAD) / G) + 1);
            var freeC = new Dictionary<long, bool>();
            bool Free(int i, int j)
            {
                long key = ((long)i << 20) | (uint)j;
                if (freeC.TryGetValue(key, out var v)) return v;
                var p = new Vector3(x0 + i * G, floorY, z0 + j * G);
                v = !Physics.CheckCapsule(p + Vector3.up * (RAD + 0.06f), p + Vector3.up * 1.6f, RAD, ~0, QueryTriggerInteraction.Ignore);
                freeC[key] = v; return v;
            }
            var seen = new HashSet<long>(); var stack = new Stack<(int, int)>();
            foreach (var d in doors)
            {
                var dc = d.GetComponentsInChildren<Collider>().Select(q => q.bounds).DefaultIfEmpty(new Bounds(d.transform.position, Vector3.zero)).First();
                var e = rb; e.Expand(new Vector3(0.6f, 4f, 0.6f));
                if (!e.Contains(new Vector3(d.transform.position.x, rb.center.y, d.transform.position.z)) || Mathf.Abs(d.transform.position.y - floorY) > 0.6f) continue;
                var inside = new Vector3(Mathf.Clamp(d.transform.position.x, rb.min.x + 0.5f, rb.max.x - 0.5f), floorY, Mathf.Clamp(d.transform.position.z, rb.min.z + 0.5f, rb.max.z - 0.5f));
                for (int di = -4; di <= 4; di++)
                    for (int dj = -4; dj <= 4; dj++)
                    {
                        int i = Mathf.RoundToInt((inside.x - x0) / G) + di, j = Mathf.RoundToInt((inside.z - z0) / G) + dj;
                        if (i < 0 || j < 0 || i >= nx || j >= nz || !Free(i, j)) continue;
                        long key = ((long)i << 20) | (uint)j; if (seen.Add(key)) stack.Push((i, j));
                    }
            }
            // a doorway with no door leaf (an open arch): an edge cell of the room whose space carries on outside it
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    if (i > 1 && j > 1 && i < nx - 2 && j < nz - 2) continue;
                    if (!Free(i, j)) continue;
                    var p = new Vector3(x0 + i * G, floorY, z0 + j * G);
                    var outward = new Vector3(i <= 1 ? -1 : i >= nx - 2 ? 1 : 0, 0, j <= 1 ? -1 : j >= nz - 2 ? 1 : 0);
                    var q = p + outward * 0.6f;
                    if (Physics.CheckCapsule(q + Vector3.up * (RAD + 0.06f), q + Vector3.up * 1.6f, RAD, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(p + Vector3.up * 0.9f, q + Vector3.up * 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(q + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;   // a floor out there
                    long key = ((long)i << 20) | (uint)j; if (seen.Add(key)) stack.Push((i, j));
                }
            while (stack.Count > 0)
            {
                var (i, j) = stack.Pop();
                foreach (var (a2, b2) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                {
                    if (a2 < 0 || b2 < 0 || a2 >= nx || b2 >= nz) continue;
                    long key = ((long)a2 << 20) | (uint)b2;
                    if (seen.Contains(key) || !Free(a2, b2)) continue;
                    seen.Add(key); stack.Push((a2, b2));
                }
            }
            bool ra = false, rbk = false, rf = false;
            foreach (var key in seen)
            {
                int i = (int)(key >> 20), j = (int)(key & 0xFFFFF);
                var p = new Vector3(x0 + i * G, floorY, z0 + j * G) - c;
                float along = Vector3.Dot(p, -foot), across = Vector3.Dot(p, side);
                if (along >= -halfLen + 0.15f && along <= halfLen - 0.55f) { if (across > halfW) ra = true; if (across < -halfW) rbk = true; }
                if (along < -halfLen && Mathf.Abs(across) < halfW - 0.15f) rf = true;
            }
            bool pass = ((sa.d >= NEED && ra) || (sb.d >= NEED && rbk)) && footBest >= NEED && rf;
            string where = room != null ? walk.Describe(room) : "no room";
            string line = $"{where} | {PathOf(t)} | side A {sa.d:0.000} m by {sa.by ?? "-"} reach {ra}; side B {sb.d:0.000} m by {sb.by ?? "-"} reach {rbk}; " +
                          $"foot {footBest:0.000} m (full width {footFull:0.000}) by {footBy ?? "-"} reach {rf}; doors flooded {seen.Count > 0}";
            Note((pass ? "bed ok   " : "bed FAIL ") + line);
            if (pass) ok++; else bad.Add(line);
        }
        if (walk.streamer) walk.streamer.enabled = true;
        Check("clearance: every double bed has one usable side and its foot 0.71 m clear, reachable from the door", beds > 0 && bad.Count == 0,
              $"{ok}/{beds} pass" + (bad.Count > 0 ? "; failing: " + string.Join(" || ", bad) : ""));
    }

    /// <summary>v5: no leaf answers from farther than arm's length. Every door, gate, shutter and seat is aimed at from 3, 6,
    /// 12 and 25 m in eight directions (eye height); any answer beyond the gate reach (2.8 m) is a leak.</summary>
    void ReachLeaks()
    {
        int aims = 0, leaks = 0, near = 0; string first = "";
        foreach (var d in FindObjectsByType<InspectionDoor>(FindObjectsSortMode.None))
        {
            var cs = d.GetComponentsInChildren<Collider>();
            if (cs.Length == 0) continue;
            Vector3 c = cs[0].bounds.center;
            foreach (float r in new[] { 1.4f, 3f, 6f, 12f, 25f })
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var from = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    from.y = Mathf.Max(c.y, from.y);
                    var ray = new Ray(from, (c - from).normalized);
                    aims++;
                    var got = walk.AimedAlong(ray, out var hit, out bool solid);
                    if (got is InspectionDoor gd)
                    {
                        float dist = solid ? hit.distance : 0f;
                        if (dist > walk.gateReach + 0.01f) { leaks++; if (first == "") first = $"{gd.name} at {dist:0.0} m"; }
                        else near++;
                    }
                }
        }
        Check("reach: no leaf answers beyond 2.8 m", leaks == 0, $"{aims} aims, {near} answered within reach, {leaks} leaks {first}");
        Check("reach: leaves answer at arm's length", near > 0, $"{near}");
    }

    /// <summary>One purchase in every open shop (pick up, pay by card) and the bills kept apart: goods taken in one shop are
    /// still owed there after paying in another (his brief v4).</summary>
    static class WalkInspector
    {
        /// <summary>A free standing spot near <paramref name="p"/> on the shop floor, or the till spot if there is none.</summary>
        public static Vector3 SafeSpotOr(Vector3 p, float floorY, InspectionWalk w) => InspectionWalk.SafeSpot(p, floorY, out var s) ? s : p;
    }

    IEnumerator Shops()
    {
        var game = FindFirstObjectByType<KiranaProtoGame>();
        if (!game) { Check("shops: kirana game present", false, ""); yield break; }
        var L = game.Ledger;
        L.AddCash(5000);                                   // the test profile's float (F6 in play), enough for every shop
        var shops = new List<string> { game.HomeShopId };
        shops.AddRange(game.extraShopIds);
        string prevShop = null;
        foreach (var shop in shops)
        {
            var slot = game.Targets.FirstOrDefault(t => t.kind == ShopTarget.Kind.ShelfSlot && t.shopId == shop && (L.SlotOf(t.targetId)?.count ?? 0) > 0);
            var till = game.Targets.FirstOrDefault(t => t.kind == ShopTarget.Kind.Checkout && t.shopId == shop);
            string name = L.ShopOf(shop)?.name ?? shop;
            if (!slot || !till) { Check($"shop {name}: goods and a self-checkout", false, $"slot {(bool)slot}, checkout {(bool)till}"); continue; }
            Vector3 feet = slot.access.center; feet.y = slot.access.min.y + 0.15f;
            var look = slot.Col.bounds.center - feet; look.y = 0f;
            walk.GoTo(feet, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
            yield return Frames(15);
            Check($"shop {name}: inside it on the ledger", game.PlayerInside && game.shopInsideId == shop, $"inside {game.PlayerInside}, as {game.shopInsideId}");
            int before = L.SlotOf(slot.targetId).count;
            string took = L.TakeFromSlot(Guid.NewGuid().ToString("N"), slot.targetId);
            game.SyncShown();
            Check($"shop {name}: pick up {slot.label} ({slot.price} credits)", took.StartsWith("ok") && L.SlotOf(slot.targetId).count == before - 1, took);
            int prevOwed = prevShop != null ? L.Unpaid(prevShop).Count : 0;
            // the bill: only this shop's goods are due here
            var due = L.Unpaid(shop);
            Check($"shop {name}: its bill holds only its own goods", due.Count > 0 && due.All(l => l.shopId == shop), $"{due.Count} line(s)");
            Vector3 tf = till.access.center; tf.y = till.access.min.y + 0.15f;
            var tl = till.Col.bounds.center - tf; tl.y = 0f;
            walk.GoTo(tf, Mathf.Atan2(tl.x, tl.z) * Mathf.Rad2Deg);
            yield return Frames(10);
            if (!Directory.Exists(Path.Combine(_out, "shops"))) Directory.CreateDirectory(Path.Combine(_out, "shops"));
            // v5e (his brief: the plate whole in frame): the capture stands 0.9 m back and looks up 14 degrees, then returns
            Vector3 back = tf - tl.normalized * 0.9f;
            walk.GoTo(back, Mathf.Atan2(tl.x, tl.z) * Mathf.Rad2Deg, -14f);
            yield return Frames(6);
            yield return Shot($"shops/{shop.Replace('.', '_')}_checkout.png");
            walk.GoTo(tf, Mathf.Atan2(tl.x, tl.z) * Mathf.Rad2Deg);
            yield return Frames(3);
            // v5d: the PAY HERE sign seen from the till spot (nothing solid in the way), and every shelf slot of the shop
            // pickable (a collider to aim at)
            // the board the game prints on the wall over every kiosk (v5d), the nearest to this till
            var sign = FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(x => x.name == "Sign_SelfCheckout")
                .OrderBy(x => (x.position - till.Col.bounds.center).sqrMagnitude).FirstOrDefault();
            Vector3 eyeP = tf + Vector3.up * 1.55f;
            bool seen = sign && (sign.position - till.Col.bounds.center).magnitude < 3f
                        && !Physics.Linecast(eyeP, sign.position + (eyeP - sign.position).normalized * 0.05f, ~0, QueryTriggerInteraction.Ignore);
            var slots = game.Targets.Where(t => t.kind == ShopTarget.Kind.ShelfSlot && t.shopId == shop).ToList();
            Check($"shop {name}: PAY HERE sign in sight, {slots.Count} shelf lines all pickable", seen && slots.Count > 0 && slots.All(t => t.Col), $"sign {(sign ? sign.name : "none")} seen {seen}");
            // v5f (his brief): the whole SELF-CHECKOUT · PAY HERE board readable from the payment position and from the
            // customer approach: its four corners project inside the view, and nothing covers it (a solid in the line of
            // sight, or any other drawn thing in a 12 cm slab in front of it, such as a rate board)
            if (sign)
            {
                Vector3 nOut = till.Out; nOut.y = 0f; nOut.Normalize();
                Vector3 pay = tf, near = tf + nOut * 2.0f;
                Vector3 appr = WalkInspector.SafeSpotOr(near, tf.y, walk);
                foreach (var (tag, at) in new[] { ("payment position", pay), ("customer approach", appr) })
                {
                    var eyeAt = at + Vector3.up * (walk.eye.position.y - Feet.y);
                    var v = sign.position - eyeAt;
                    walk.GoTo(at, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, -Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg);
                    yield return Frames(4);
                    var cam = walk.eye.GetComponent<Camera>(); if (!cam) cam = Camera.main;
                    var corners = new Vector3[4]; sign.GetWorldCorners(corners);
                    bool inView = cam && corners.All(q => { var vp = cam.WorldToViewportPoint(q); return vp.z > 0.05f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f; });
                    string blockedBy = null;
                    Vector3 e = walk.eye.position;
                    for (int gu = 0; gu < 5 && blockedBy == null; gu++)
                        for (int gv = 0; gv < 3 && blockedBy == null; gv++)
                        {
                            var pt = Vector3.Lerp(Vector3.Lerp(corners[0], corners[3], (gu + 0.5f) / 5f), Vector3.Lerp(corners[1], corners[2], (gu + 0.5f) / 5f), (gv + 0.5f) / 3f);
                            if (Physics.Linecast(e, pt + (e - pt).normalized * 0.02f, out var bh, ~0, QueryTriggerInteraction.Ignore)) blockedBy = PathOf(bh.collider.transform);
                        }
                    if (blockedBy == null)
                    {
                        var cen = (corners[0] + corners[2]) / 2f;
                        var w = (corners[3] - corners[0]).magnitude; var h = (corners[1] - corners[0]).magnitude;
                        var rot = Quaternion.LookRotation(nOut, Vector3.up);
                        var slab = new Bounds(cen + nOut * 0.065f, Vector3.zero);
                        foreach (var q in corners) { slab.Encapsulate(q + nOut * 0.005f); slab.Encapsulate(q + nOut * 0.125f); }
                        float plane = Vector3.Dot(cen, nOut);
                        var occ = FindObjectsByType<Renderer>(FindObjectsSortMode.None).FirstOrDefault(rr => rr.enabled && rr.gameObject.activeInHierarchy && rr.bounds.Intersects(slab)
                            && rr.bounds.size.x < 2.5f && rr.bounds.size.z < 2.5f && rr.bounds.size.y < 2.5f            // a piece, not a wall's whole mesh
                            && Vector3.Dot(rr.bounds.center, nOut) + Mathf.Abs(Vector3.Dot(rr.bounds.extents, nOut)) > plane + 0.004f   // proud of the board
                            && Vector3.Dot(rr.bounds.center, nOut) - Mathf.Abs(Vector3.Dot(rr.bounds.extents, nOut)) < plane + 0.125f
                            && !rr.name.StartsWith("SIGN_paybar") && !rr.transform.IsChildOf(sign) && !(rr is ParticleSystemRenderer) && rr.GetComponentInParent<Canvas>() == null
                            && !rr.transform.IsChildOf(walk.controller.transform));
                        if (occ) blockedBy = "drawn in front: " + PathOf(occ.transform);
                    }
                    CheckNew($"shop {name}: SELF-CHECKOUT · PAY HERE whole and unobstructed from the {tag}", inView && blockedBy == null,
                             $"{(inView ? "all 4 corners in view" : "corners outside the view")}; {(blockedBy == null ? "nothing in front" : blockedBy)}; stood {Vector3.Distance(at, till.Col.bounds.center):0.0} m from the kiosk");
                    if (shop.Contains("chai_a") || shop.Contains("chai_b") || shop.Contains("stationery"))
                        yield return Shot($"shops/{shop.Replace('.', '_')}_{(tag.StartsWith("pay") ? "pay" : "approach")}.png");
                }
            }
            string paid = L.Pay(Guid.NewGuid().ToString("N"), shop, ShopLedger.Method.Cash);
            Check($"shop {name}: pay at its self-checkout", paid.StartsWith("ok") && L.Unpaid(shop).Count == 0, paid);
            if (prevShop != null)
                Check($"shop {name}: paying here leaves {L.ShopOf(prevShop)?.name}'s bill alone", L.Unpaid(prevShop).Count == prevOwed, $"{prevOwed} -> {L.Unpaid(prevShop).Count}");
            prevShop = shop;
        }
        // isolation the other way round: goods taken in shop A, then paying in shop B must not settle A
        if (shops.Count >= 2)
        {
            string a = shops[1], b = shops[2 % shops.Count];
            var sa = game.Targets.FirstOrDefault(t => t.kind == ShopTarget.Kind.ShelfSlot && t.shopId == a && (L.SlotOf(t.targetId)?.count ?? 0) > 0);
            var sb = game.Targets.FirstOrDefault(t => t.kind == ShopTarget.Kind.ShelfSlot && t.shopId == b && (L.SlotOf(t.targetId)?.count ?? 0) > 0);
            if (sa && sb)
            {
                L.TakeFromSlot(Guid.NewGuid().ToString("N"), sa.targetId);
                L.TakeFromSlot(Guid.NewGuid().ToString("N"), sb.targetId);
                int owedA = L.Unpaid(a).Count;
                string pb = L.Pay(Guid.NewGuid().ToString("N"), b, ShopLedger.Method.Cash);
                Check($"bills apart: paying {L.ShopOf(b)?.name} leaves {L.ShopOf(a)?.name} owed", pb.StartsWith("ok") && L.Unpaid(a).Count == owedA && owedA > 0, $"{owedA} owed at A, B {pb}");
                L.Pay(Guid.NewGuid().ToString("N"), a, ShopLedger.Method.Cash);
            }
        }
        walk.controller.transform.position = walk.entries[0].spawn;
        yield return Frames(10);
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(2f);
        if (walk.DirectoryOpen) walk.SetDirectory(false);
        walk.controller.enabled = true;
        float started = Time.realtimeSinceStartup;
        Note($"{walk.entries.Count} entries, {walk.buildings.Count} buildings, {walk.rooms.Count} rooms; screen {Screen.width}x{Screen.height}");

        // 4: materials
        foreach (var b in walk.buildings)
        {
            var mats = b.root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList();
            var broken = mats.Where(m => !m.shader || m.shader.name.Contains("InternalError")).Select(m => m.name).ToList();
            var bare = mats.Where(m => m.HasProperty("_BaseMap") && !m.GetTexture("_BaseMap") && !m.name.Contains("Glass") && !m.name.StartsWith("INS_")).Select(m => m.name).ToList();
            Check($"materials {b.key}", broken.Count == 0, $"{mats.Count} materials, {broken.Count} broken shader, {bare.Count} without a texture" +
                  (bare.Count > 0 ? ": " + string.Join(", ", bare.Take(8)) : ""));
        }

        // 1: every directory entry
        int n = 0;
        foreach (var e in walk.entries)
        {
            n++;
            string tag = $"{n:00}_{e.id}";
            walk.GoToEntry(e);
            yield return new WaitForSeconds(0.8f);
            bool grounded = walk.cc.isGrounded || Physics.Raycast(Feet + Vector3.up * 0.2f, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore);
            Check($"{e.id}: entrance spawn on the ground", grounded && Mathf.Abs(Feet.y - e.spawn.y) < 0.6f,
                  $"spawn y {e.spawn.y:0.00}, feet {Feet.y:0.00}, {walk.Describe(walk.RoomAt(Feet))}");
            yield return Shot($"{tag}_entrance.png");

            var path = EntryPath(e);
            var res = new int[3];
            var probs = new List<string>();
            yield return Walk(path, true, res, probs);
            bool closed = e.id == "D_ShopHouse_closed_a";
            if (closed) Check($"{e.id}: shutter keeps the player out (approved: shutter down)", res[0] < path.Count, $"{res[0]}/{path.Count} points");
            else Check($"{e.id}: walk in from the street", res[0] == path.Count, $"{res[0]}/{path.Count} points; " + string.Join("; ", probs) +
                       $"; ends at {walk.Describe(walk.RoomAt(Feet))}");

            if (e.rooms.Count > 0)
            {
                var s = e.rooms[0];
                walk.GoTo(s.pos, s.yaw);
                yield return new WaitForSeconds(0.6f);
                var r = walk.RoomAt(Feet);
                string want = s.room;
                Check($"{e.id}: finished room loads ({s.label})", r != null && r.boardId == e.roomsOf && r.id == want,
                      walk.Describe(r));
                yield return Shot($"{tag}.png");
            }
        }

        // 2: every building's routes, twice (v4): first with every door, gate and shutter shut, opened on the way as a player
        // does (E on the leaf ahead), then with all of them open (the plans route through doors that start shut)
        foreach (bool shut in new[] { true, false })
        {
            foreach (var d in FindObjectsByType<InspectionDoor>(FindObjectsInactive.Exclude))
            {
                if (d.locked) continue;
                bool furniture = d.kind == InspectionDoor.Kind.Seat || d.name.Contains("_cab_");      // v5d: cupboards stay as they are
                if (furniture) continue;
                if (shut) d.CloseNow(); else d.OpenNow();
            }
            Physics.SyncTransforms();
            OpenedOnWay = 0;
            foreach (var b in walk.buildings)
            {
                int ri = 0;
                foreach (var route in b.routes)
                {
                    ri++;
                    if (route.points.Count < 2) continue;
                    walk.GoTo(route.points[0] + Vector3.up * 0.05f, 0f);
                    yield return Frames(10);
                    var res = new int[3];
                    var probs = new List<string>();
                    yield return Walk(route.points, false, res, probs, shut);
                    Check($"route {b.key} #{ri} ({(shut ? "doors shut, opened on the way" : "doors open")}): {route.label}", res[1] == 0 && res[2] == 0,
                          $"{res[0]}/{route.points.Count} reached, {res[1]} falls, {res[2]} stuck" + (probs.Count > 0 ? "; " + string.Join("; ", probs.Take(4)) : ""));
                }
            }
            if (shut) Note($"routes with doors shut: {OpenedOnWay} leaves opened on the way");
        }

        // 2b: shops (v4)
        ReachLeaks();
        yield return BedClearance();
        yield return Movers();
        yield return Garments();
        yield return Shops();

        // 3: one continuous walk, home -> street -> shop
        var g = walk.buildings.FirstOrDefault(b => b.key == "G_home_chawl_three");
        var sw = walk.buildings.FirstOrDefault(b => b.key == "D_ShopHouse_sweets_a");
        if (g != null && sw != null && g.routes.Count > 0 && sw.routes.Count > 0)
        {
            var down = Enumerable.Reverse(g.routes[0].points).ToList();
            bool InShop(Vector3 p) { var r = walk.RoomAt(p); return r != null && r.boardId == sw.key && r.id == "shop"; }
            var into = sw.routes.FirstOrDefault(r => r.points.Any(InShop))?.points ?? sw.routes[0].points;
            var all = new List<Vector3>(down);
            foreach (var p in into)                                  // up to the first point inside the shop itself
            {
                all.Add(p);
                if (InShop(p)) break;
            }
            walk.GoTo(down[0] + Vector3.up * 0.05f, 0f);
            yield return Frames(10);
            var res = new int[3];
            var probs = new List<string>();
            float t0 = Time.time;
            yield return Walk(all, true, res, probs);
            Check("continuous walk: G Mill Chawl roof -> every stair -> gate -> street -> Sweet mart", res[0] == all.Count,
                  $"{res[0]}/{all.Count} points in {Time.time - t0:0} s, ends at {walk.Describe(walk.RoomAt(Feet))}" + (probs.Count > 0 ? "; " + probs[0] : ""));
            yield return Shot("99_continuous_walk_end.png");
        }
        else Check("continuous walk", false, "G Mill Chawl or Sweet mart routes missing");

        Note($"tour took {Time.realtimeSinceStartup - started:0} s");
        _lines.Add($"SUMMARY  original: {_pass}/{_pass + _fail} passed, {_fail} failed;  new (v5f): {_npass}/{_npass + _nfail} passed, {_nfail} failed");
        File.WriteAllText(Path.Combine(_out, "tour.txt"), string.Join("\n", _lines) + "\n", new UTF8Encoding(false));
        yield return Frames(5);
        Application.Quit(_fail == 0 && _nfail == 0 ? 0 : 3);
    }

    /// <summary>From the entrance spawn: the building's plan route from the street when it starts near this entrance
    /// (its first 14 m), else straight to the point just inside the door.</summary>
    List<Vector3> EntryPath(InspectionEntry e)
    {
        var b = walk.buildings.FirstOrDefault(x => x.key == e.buildingKey);
        if (b != null)
            foreach (var r in b.routes)
            {
                if (r.points.Count < 2) continue;
                var p0 = r.points[0];
                if (new Vector2(p0.x - e.spawn.x, p0.z - e.spawn.z).magnitude > 2.5f) continue;
                var outp = new List<Vector3>();
                float len = 0f;
                for (int k = 0; k < r.points.Count && len < 14f; k++)
                {
                    if (k > 0) len += Vector3.Distance(r.points[k - 1], r.points[k]);
                    outp.Add(r.points[k]);
                }
                return outp;
            }
        return new List<Vector3> { e.doorInside };
    }
}
