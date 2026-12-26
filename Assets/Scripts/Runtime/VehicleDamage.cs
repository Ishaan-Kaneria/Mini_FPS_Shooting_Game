using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one authority for what a collision does to a car (PT-1a damage step, Ishaan 2026-12-26: "Approve the proposed central collision
/// processor ... Avoid double-counting the same collision through multiple independent damage scripts"). Before it, four scripts each
/// read every collision for themselves: CarDents dented by the full relative speed (a glancing scrape dented like a wall), CarWreck took
/// crash points that counted down to fire, an explosion and a car painted black, DrivableCar cracked the glass, and the Horizon skin
/// scratched the paint. Now this reads the collision once and hands each of them its share:
///  - the blow is the closing speed along the contact normal (a glance at 60 km/h is a scrape, a wall at 60 km/h a crash), scaled by
///    what was struck (a light loose object barely counts, a wall or a parked car fully), the contact region is every contact point;
///  - the car's zones and parts take damage by where the blow landed, each with its own strength, adding up crash after crash;
///  - dents (CarDents, softer in the crumple zones, stiffer round the cabin), glass (CarGlass), scratches (the <see cref="Impacted"/>
///    event, which the Horizon skin listens to), lights going out on the side that was hit and smoke from a damaged engine follow the
///    parts' damage, so what is seen matches what is broken;
///  - an ordinary collision never sets a car on fire and never blackens it: fire stays with blasts and gunfire (CarWreck), and any crash
///    fire waits for a rule. Mechanical effects of damaged parts (power, overheating, punctures, steering pull, a car that will not go)
///    are proposed rules too, recorded in the parts here and not acted on yet.
/// Its state is a small versioned record of part damage (<see cref="VehicleDamageState"/>), made to be saved with the vehicle's record
/// (ITEM-006) instead of whole meshes.
/// </summary>
[DisallowMultipleComponent]
public class VehicleDamage : MonoBehaviour
{
    public enum Part
    {
        BumperFront, BumperRear, Bonnet, Boot, FenderFL, FenderFR, FenderRL, FenderRR, DoorFL, DoorFR, DoorRL, DoorRR, Roof,
        Windscreen, RearWindow, SideGlass, HeadlightL, HeadlightR, TaillightL, TaillightR, MirrorL, MirrorR,
        WheelFL, WheelFR, WheelRL, WheelRR, TyreFL, TyreFR, TyreRL, TyreRR, SuspensionFL, SuspensionFR, SuspensionRL, SuspensionRR,
        Steering, Engine, Radiator, CrumpleFront, CrumpleRear, Cabin
    }

    /// <summary>One collision as the processor read it.</summary>
    public struct Impact
    {
        public Vector3 point, normal, relative;      // world point (middle of the contacts), normal into the car, relative velocity
        public float closing, sliding, severity, impulse, struckFactor, spread;   // m/s along the normal and across it; severity m/s; N s; region metres
        public bool scrape;                          // a slide along something, not a blow
        public string zone, struck;
        public Collider struckCollider;              // what it hit (the checks tell a passer-by from the test object by this, not by a name)
    }

    /// <summary>Every collision the car took, after it has been read (the Horizon skin scratches its paint from this).</summary>
    public event Action<Impact> Impacted;
    public VehicleDamageState State { get; private set; } = new VehicleDamageState();
    public Impact Last { get; private set; }
    public int Blows { get; private set; }
    public int Scrapes { get; private set; }

    [Tooltip("Closing speed, m/s, under which a blow does nothing but scratch.")] [Min(0f)] public float from = 3f;
    [Tooltip("Closing speed over 'from' that wrecks a part of strength 1, m/s.")] [Min(1f)] public float wrecks = 18f;

    DrivableCar _car; CarDents _dents; CarGlass _glass; CarWreck _wreck; Rigidbody _rb;
    readonly Dictionary<Collider, float> _recent = new Dictionary<Collider, float>();
    float _lastScrape = -1f; int _lightsDone; float _smoke = -1f;

    static readonly float[] Strength = BuildStrength();
    static float[] BuildStrength()
    {
        var s = new float[Enum.GetValues(typeof(Part)).Length];
        for (int i = 0; i < s.Length; i++) s[i] = 1f;
        void Set(float v, params Part[] ps) { foreach (var p in ps) s[(int)p] = v; }
        Set(0.6f, Part.BumperFront, Part.BumperRear);
        Set(0.8f, Part.Bonnet, Part.Boot, Part.FenderFL, Part.FenderFR, Part.FenderRL, Part.FenderRR, Part.Radiator);
        Set(0.4f, Part.HeadlightL, Part.HeadlightR, Part.TaillightL, Part.TaillightR, Part.MirrorL, Part.MirrorR);
        Set(1.4f, Part.Roof); Set(1.2f, Part.WheelFL, Part.WheelFR, Part.WheelRL, Part.WheelRR);
        Set(1.3f, Part.SuspensionFL, Part.SuspensionFR, Part.SuspensionRL, Part.SuspensionRR); Set(1.5f, Part.Steering);
        Set(1.6f, Part.Engine); Set(2.5f, Part.Cabin);
        return s;
    }

    void Awake()
    {
        _car = GetComponent<DrivableCar>(); _dents = GetComponent<CarDents>(); _glass = GetComponent<CarGlass>(); _wreck = GetComponent<CarWreck>(); _rb = GetComponent<Rigidbody>();
    }

    float BodyStrength => _car != null && _car.design != null ? _car.design.bodyStrength : 1f;

    void OnCollisionEnter(Collision c) => Read(c, false);
    void OnCollisionStay(Collision c) => Read(c, true);

    // Every contact against one struck collider in a physics step is gathered first, then read as one blow (FixedUpdate, the next
    // step). Read as they came, the first of the car's colliders to report stood for the whole blow and the rest were dropped as
    // repeats: a square hit was put wherever that one collider touched (KS-IMPACT 2026-12-26: a head-on blow read on the right fender).
    struct Gathered { public Vector3 sum, normal, first, rel; public int k; public float spread, impulse; public bool entered; }
    readonly Dictionary<Collider, Gathered> _step = new Dictionary<Collider, Gathered>();
    readonly List<Collider> _stepKeys = new List<Collider>();

    void Read(Collision c, bool staying)
    {
        if (c.contactCount == 0 || c.collider == null) return;
        int l = c.collider.gameObject.layer;
        if (l == LayerMask.NameToLayer("Player") || l == LayerMask.NameToLayer("Enemy") || l == LayerMask.NameToLayer("Civilian")) return;   // people: VehicleStrike
        _step.TryGetValue(c.collider, out var g);
        for (int i = 0; i < c.contactCount; i++)
        {
            var ct = c.GetContact(i); if (ct.normal.y > 0.85f) continue;    // standing on it: the road under the wheels is not a blow
            if (g.k == 0) g.first = ct.point;
            g.sum += ct.point; g.normal += ct.normal; g.k++; g.spread = Mathf.Max(g.spread, (ct.point - g.first).magnitude);
        }
        if (g.k == 0) return;
        if (c.relativeVelocity.sqrMagnitude > g.rel.sqrMagnitude) g.rel = c.relativeVelocity;
        g.impulse += c.impulse.magnitude; g.entered |= !staying;
        _step[c.collider] = g;
    }

    void FixedUpdate()
    {
        if (_step.Count == 0) return;
        _stepKeys.Clear(); _stepKeys.AddRange(_step.Keys);
        foreach (var key in _stepKeys) if (key != null) Read(key, _step[key]);
        _step.Clear();
    }

    void Read(Collider key, Gathered g)
    {
        Vector3 p = g.sum / g.k, n = g.normal.normalized;
        if (Vector3.Dot(n, transform.position + transform.up * 0.6f - p) < 0f) n = -n;    // into the car
        var rel = g.rel;
        float closing = Mathf.Abs(Vector3.Dot(rel, n)), sliding = Vector3.ProjectOnPlane(rel, n).magnitude;
        float spread = g.spread; Region(key, n, closing, ref p, ref spread);
        // what was struck: a loose light thing counts by its share of the two masses; a wall, a kinematic or very heavy thing fully
        var orb = key.attachedRigidbody; float factor = 1f;
        if (orb != null && !orb.isKinematic && _rb != null) factor = Mathf.Clamp(2f * orb.mass / (orb.mass + _rb.mass), 0.05f, 1f);
        float severity = closing * factor;
        bool staying = !g.entered;
        if (!staying)
        {
            // one blow per thing struck: contacts with the same wall over the next quarter second are the same collision
            if (_recent.TryGetValue(key, out float at) && Time.time - at < 0.25f) return;
            _recent[key] = Time.time;
            if (_recent.Count > 32) _recent.Clear();
        }
        var hit = new Impact { point = p, normal = n, relative = rel, closing = closing, sliding = sliding, severity = severity, impulse = g.impulse, struckFactor = factor, spread = spread, struck = key.name, struckCollider = key };
        if (staying || (severity < from && sliding > 1.5f))
        {
            // a scrape: paint, no structure; at most every 0.12 s
            if (sliding < 1.5f || Time.time - _lastScrape < 0.12f) return;
            _lastScrape = Time.time; hit.scrape = true; hit.zone = ZoneOf(p); Scrapes++; Last = hit; Impacted?.Invoke(hit); return;
        }
        if (severity < 1.5f) return;
        Apply(ref hit);
        Blows++; Last = hit; Impacted?.Invoke(hit);
    }

    // The region of the car that meets what it hit. The engine reports the first corner to touch: a car a fraction of a degree off
    // square met a wall at one point, its corner, and the whole blow went there (KS-IMPACT 2026-12-26). A bumper crushing into a wall
    // meets all of it that is near: points on the car's face towards the blow within a crush depth of the struck surface (more the
    // faster it closes) are the region, and its middle is the blow. A struck shape that cannot be measured keeps the engine's point.
    static readonly Vector3[] FaceAxes = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up };
    BoxCollider _body;
    void Region(Collider struck, Vector3 n, float closing, ref Vector3 p, ref float spread)
    {
        if (struck is MeshCollider mc && !mc.convex) return;
        if (struck is TerrainCollider || struck is WheelCollider) return;
        if (_body == null) { float most = 0f; foreach (var b in GetComponents<BoxCollider>()) { float vol = b.size.x * b.size.y * b.size.z; if (!b.isTrigger && vol > most) { most = vol; _body = b; } } }
        if (_body == null) return;
        var t = _body.transform; Vector3 c = _body.center, e = _body.size * 0.5f;
        // the box face whose outward normal is most against n (n points into the car)
        Vector3 axis = Vector3.forward; float best = -2f;
        foreach (var a in FaceAxes) { float d = Vector3.Dot(t.TransformDirection(a).normalized, -n); if (d > best) { best = d; axis = a; } }
        if (best < 0.5f) return;
        Vector3 u = Mathf.Abs(axis.x) > 0.5f ? Vector3.forward : Vector3.right, v = Mathf.Abs(axis.y) > 0.5f ? Vector3.forward : Vector3.up;
        float depth = 0.04f + 0.02f * closing;
        Vector3 sum = Vector3.zero; int k = 0; Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
        for (int i = 0; i < 7; i++)
            for (int j = 0; j < 3; j++)
            {
                float fu = Mathf.Lerp(-0.95f, 0.95f, i / 6f), fv = Mathf.Lerp(-0.8f, 0.8f, j / 2f);
                var local = c + Vector3.Scale(axis, e) + Vector3.Scale(u, e) * fu + Vector3.Scale(v, e) * fv;
                var w = t.TransformPoint(local); var on = struck.ClosestPoint(w);
                if ((on - w).sqrMagnitude > depth * depth) continue;    // further than the crush depth from it (a point inside it reads 0)
                sum += w; k++; lo = Vector3.Min(lo, w); hi = Vector3.Max(hi, w);
            }
        if (k == 0) return;
        p = sum / k; spread = Mathf.Max(spread, (hi - lo).magnitude);
    }

    /// <summary>Where on the car a world point is, in its own frame (rotation only: a mirrored right-hand-drive body keeps its left and right).</summary>
    Vector3 Local(Vector3 world) => Quaternion.Inverse(transform.rotation) * (world - transform.position);

    void Size(out float halfL, out float halfW, out float height)
    {
        halfL = 2.2f; halfW = 0.9f; height = 1.45f;
        if (TryGetComponent<VehicleStrike>(out var vs) && vs.halfLength > 0.5f) { halfL = vs.halfLength; halfW = vs.halfWidth; }
        if (_car != null) height = Mathf.Max(1f, _car.BodyHeight);
    }

    string ZoneOf(Vector3 world)
    {
        Size(out float hl, out float hw, out float h); var q = Local(world);
        if (q.y > h * 0.8f && Mathf.Abs(q.z) < hl * 0.45f) return "roof";
        if (q.z > hl * 0.55f) return "front"; if (q.z < -hl * 0.55f) return "rear";
        return q.x > 0f ? "right side" : "left side";
    }

    void Hurt(Part part, float severity, float share = 1f)
    {
        float d = Mathf.Max(0f, severity - from) / (wrecks * Strength[(int)part] * BodyStrength) * share;
        if (d > 0f) State.Add(part, d);
    }

    /// <summary>The parts a blow reaches, then what is seen: dents, glass, lights, smoke.</summary>
    void Apply(ref Impact hit)
    {
        Size(out float hl, out float hw, out float h); var q = Local(hit.point); float s = hit.severity; bool right = q.x > 0f;
        string zone = ZoneOf(hit.point); hit.zone = zone; float soft = 1f;
        // the wheels first: a blow within half a metre of a wheel reaches its wheel, tyre and suspension
        if (_car != null)
        {
            var ws = new[] { _car.frontLeft, _car.frontRight, _car.rearLeft, _car.rearRight };
            for (int i = 0; i < 4; i++)
            {
                if (ws[i] == null) continue; var wq = Local(ws[i].transform.position); var d = new Vector2(q.x - wq.x, q.z - wq.z);
                if (d.magnitude > 0.55f || q.y > wq.y + 0.5f) continue;
                // named by where the wheel is, as the panels are (on the mirrored right-hand-drive body the car's frontLeft field is not on the left)
                int corner = (wq.z > 0f ? 0 : 2) + (wq.x > 0f ? 1 : 0);
                Hurt(Part.WheelFL + corner, s); Hurt(Part.TyreFL + corner, s, 0.8f); Hurt(Part.SuspensionFL + corner, s, 0.7f); if (corner < 2) Hurt(Part.Steering, s, 0.4f);
                hit.zone += $", {(corner < 2 ? "front" : "rear")} {(corner % 2 == 0 ? "left" : "right")} wheel";
            }
        }
        switch (zone)
        {
            case "front":
                soft = 1.15f; Hurt(Part.BumperFront, s); Hurt(Part.CrumpleFront, s, 0.8f); Hurt(Part.Radiator, s, 0.8f); Hurt(Part.Engine, s, 0.6f);
                if (q.y > h * 0.42f || s > 8f) Hurt(Part.Bonnet, s, 0.8f);
                if (Mathf.Abs(q.x) > hw * 0.45f) Hurt(right ? Part.FenderFR : Part.FenderFL, s);
                if (Mathf.Abs(q.x) > hw * 0.3f) Hurt(right ? Part.HeadlightR : Part.HeadlightL, s); else { Hurt(Part.HeadlightL, s, 0.5f); Hurt(Part.HeadlightR, s, 0.5f); }
                if (s > 6f) Hurt(Part.Windscreen, s, 0.5f);
                break;
            case "rear":
                soft = 1.15f; Hurt(Part.BumperRear, s); Hurt(Part.CrumpleRear, s, 0.8f); if (q.y > h * 0.42f || s > 8f) Hurt(Part.Boot, s, 0.8f);
                if (Mathf.Abs(q.x) > hw * 0.45f) Hurt(right ? Part.FenderRR : Part.FenderRL, s);
                if (Mathf.Abs(q.x) > hw * 0.3f) Hurt(right ? Part.TaillightR : Part.TaillightL, s); else { Hurt(Part.TaillightL, s, 0.5f); Hurt(Part.TaillightR, s, 0.5f); }
                if (s > 6f) Hurt(Part.RearWindow, s, 0.5f);
                break;
            case "roof":
                soft = 0.9f; Hurt(Part.Roof, s); Hurt(Part.Cabin, s, 0.5f); break;
            default:
                soft = Mathf.Abs(q.z) < hl * 0.2f ? 0.7f : 0.9f;          // the middle of the side is the cabin: it gives least
                bool front = q.z > 0f; Hurt(front ? (right ? Part.DoorFR : Part.DoorFL) : (right ? Part.DoorRR : Part.DoorRL), s);
                if (q.z > hl * 0.35f) Hurt(right ? Part.FenderFR : Part.FenderFL, s, 0.7f);
                if (q.z < -hl * 0.35f) Hurt(right ? Part.FenderRR : Part.FenderRL, s, 0.7f);
                if (q.z > hl * 0.05f && q.z < hl * 0.4f && q.y > h * 0.55f) Hurt(right ? Part.MirrorR : Part.MirrorL, s);
                if (q.y > h * 0.5f) Hurt(Part.SideGlass, s, 0.6f);
                Hurt(Part.Cabin, s, 0.5f);
                break;
        }
        // what is seen follows: a dent where it hit, as deep as the blow along the normal and the zone allow
        if (_dents != null && s >= _dents.from) _dents.Dent(hit.point, hit.normal * s, s * soft);      // the normal points into the car
        if (_glass != null && s > 11f) _glass.Crash(hit.point, s);
        Lights();
        float engine = State[Part.Engine], radiator = State[Part.Radiator];
        float smoke = engine > 0.8f || radiator > 0.9f ? 20f : engine > 0.5f || radiator > 0.6f ? 7f : 0f;
        if (_wreck != null && smoke > 0f && smoke != _smoke) { _wreck.EngineSmoke(smoke); _smoke = smoke; }
    }

    bool IsMirrored => TryGetComponent<CarLook>(out var look) && look.mirrored;

    /// <summary>A broken lamp goes out on its own side: the glow's vertices on that side are folded away (this car's own copy of the mesh).</summary>
    void Lights()
    {
        int want = (State[Part.HeadlightL] >= 0.7f ? 1 : 0) | (State[Part.HeadlightR] >= 0.7f ? 2 : 0) | (State[Part.TaillightL] >= 0.7f ? 4 : 0) | (State[Part.TaillightR] >= 0.7f ? 8 : 0);
        if (want == _lightsDone || !TryGetComponent<CarLook>(out var look) || look.model == null) return;
        foreach (var f in look.model.GetComponentsInChildren<MeshFilter>(true))
        {
            bool head = f.name == "Glow_Head", tail = f.name == "Glow_Brake" || f.name == "Glow_Reverse"; if ((!head && !tail) || f.sharedMesh == null || !f.sharedMesh.isReadable) continue;
            int leftBit = head ? 1 : 4, rightBit = head ? 2 : 8; if (((want ^ _lightsDone) & (leftBit | rightBit)) == 0) continue;
            if (!_lampOriginal.ContainsKey(f)) { var copy = Instantiate(f.sharedMesh); copy.name = f.sharedMesh.name + " (lamps)"; f.sharedMesh = copy; _lampOriginal[f] = copy.vertices; }
            var v = _lampOriginal.TryGetValue(f, out var whole) ? (Vector3[])whole.Clone() : f.sharedMesh.vertices; var toWorld = f.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++)
            {
                bool r = Local(toWorld.MultiplyPoint3x4(v[i])).x > 0f;
                if ((want & (r ? rightBit : leftBit)) != 0) v[i] = Vector3.zero;     // folded to a point: not drawn
            }
            f.sharedMesh.vertices = v; f.sharedMesh.RecalculateBounds();
        }
        _lightsDone = want;
    }

    /// <summary>Repaired: every part whole, the dents out, the lamps lit, no smoke (a repair shop later; the checks between crashes now).
    /// Broken glass stays broken (CarGlass has no repair yet).</summary>
    public void Repair()
    {
        State = new VehicleDamageState(); if (_dents != null) _dents.Restore(); _carried = null;
        if (_lightsDone != 0 && TryGetComponent<CarLook>(out var look) && look.model != null)
            foreach (var f in look.model.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && _lampOriginal.TryGetValue(f, out var o)) { f.sharedMesh.vertices = o; f.sharedMesh.RecalculateBounds(); }
        _lightsDone = 0; if (_wreck != null && _smoke > 0f) _wreck.EngineSmoke(0f); _smoke = -1f;
    }
    readonly Dictionary<MeshFilter, Vector3[]> _lampOriginal = new Dictionary<MeshFilter, Vector3[]>();

    // ---------------------------------------------------------------- the saved condition (ITEM-006, approved 2026-12-27)

    List<SaveV2.KV> _carried;

    /// <summary>The condition as the save keeps it: parts by name (only those above 0, and any the save had that this car does not
    /// know, carried forward), the dents (CarDents' field), the paint's scratches, the broken glass, dirt and tyre wear.</summary>
    public SaveV2.VehicleCondition Capture(string model)
    {
        var c = new SaveV2.VehicleCondition { model = model ?? "" };
        var names = Enum.GetNames(typeof(Part));
        for (int i = 0; i < State.parts.Length; i++) if (State.parts[i] > 0f) c.parts.Add(new SaveV2.KV { key = names[i], value = State.parts[i] });
        if (_carried != null) c.parts.AddRange(_carried);
        if (_dents != null) c.dents = _dents.SaveDents();
        if (_glass != null) _glass.Broken(c.glassGone, c.glassCracked);
        if (TryGetComponent<SaloonSkin>(out var skin)) { skin.Wear(c.wear); c.paint = skin.SavePaint(); }
        return c;
    }

    /// <summary>
    /// Puts a saved condition back on a whole car (once, after loading): the parts set exactly (never added to, so loading again never
    /// makes it worse), and, when the condition was measured on this same model, its dents, scratches and glass rebuilt from the blows
    /// without physics and without recording them again; lamps and smoke follow the parts. Returns what could not be put back.
    /// </summary>
    public string Restore(SaveV2.VehicleCondition c, string model)
    {
        if (c == null) return "";
        var notes = new List<string>();
        State = new VehicleDamageState(); _carried = null;
        foreach (var kv in c.parts)
        {
            if (Enum.TryParse<Part>(kv.key, out var p) && float.IsFinite(kv.value)) State.parts[(int)p] = Mathf.Clamp01(kv.value);
            else (_carried ??= new List<SaveV2.KV>()).Add(kv);     // a part this car does not have: kept for the save, not lost
        }
        bool same = string.IsNullOrEmpty(c.model) || c.model == model;
        if (_dents != null) _dents.Prepare();                    // the dent field is built here, behind the loading cover
        if (same)
        {
            if (_dents != null) try { _dents.LoadDents(c.dents); } catch (Exception e) { notes.Add("the dents could not be read (" + e.GetType().Name + "): the body is left whole"); }
            if (TryGetComponent<SaloonSkin>(out var skin)) { if (!skin.RestorePaint(c.paint)) notes.Add("the scratches could not be read"); skin.RestoreWear(c.wear); }
            if (_glass != null) { int missing = _glass.RestoreBroken(c.glassGone, c.glassCracked); if (missing > 0) notes.Add($"{missing} panes not on this car"); }
        }
        else notes.Add($"marks were made on {c.model}, not {model}: parts kept, dents, scratches and glass not");
        if (_carried != null) notes.Add($"{_carried.Count} parts this car does not have (kept)");
        _lightsDone = 0; Lights();
        float engine = State[Part.Engine], radiator = State[Part.Radiator];
        float smoke = engine > 0.8f || radiator > 0.9f ? 20f : engine > 0.5f || radiator > 0.6f ? 7f : 0f;
        if (_wreck != null && smoke > 0f) { _wreck.EngineSmoke(smoke); _smoke = smoke; }
        return string.Join("; ", notes);
    }

    /// <summary>The whole damage, 0 to the number of parts: the sum of every part's damage (the checks compare it between crashes).</summary>
    public float Total { get { float t = 0f; foreach (var d in State.parts) t += d; return t; } }

    /// <summary>A line for the logs and checks: the worst parts and what the last collision was.</summary>
    public string Describe()
    {
        var parts = new List<string>();
        foreach (Part p in Enum.GetValues(typeof(Part))) { float d = State[p]; if (d >= 0.05f) parts.Add($"{p} {d * 100f:0}%"); }
        return $"blows {Blows}, scrapes {Scrapes}; damaged: {(parts.Count == 0 ? "nothing" : string.Join(", ", parts))}";
    }
}

/// <summary>
/// A car's damage as data: how damaged each part is (0 whole, 1 wrecked), versioned, small (one number a part), to be saved with the
/// vehicle's record (ITEM-006, after his driving review) and read back to restore the parts; the dented meshes are rebuilt from it rather
/// than stored.
/// </summary>
[Serializable]
public class VehicleDamageState
{
    public int version = 1;
    public float[] parts = new float[Enum.GetValues(typeof(VehicleDamage.Part)).Length];
    public float this[VehicleDamage.Part p] => parts[(int)p];
    public void Add(VehicleDamage.Part p, float amount) { if (float.IsNaN(amount) || amount <= 0f) return; parts[(int)p] = Mathf.Clamp01(parts[(int)p] + amount); }
}
