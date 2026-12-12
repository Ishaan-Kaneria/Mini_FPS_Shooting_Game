using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One physical, damageable prop (BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md, approved 2026-12-08), driven entirely by its
/// <see cref="PropSpecEntry"/>: mass, centre of mass, hit points, damage thresholds and the stages it passes through as damage
/// builds up (scuffed, cracked, screen distorted or dead, parts torn off, doors burst open, contents spilled, shattered).
///
/// Asleep it is kinematic and costs the physics nothing; a blow (<see cref="IWorldHit"/>: punches, kicks, rounds, blasts),
/// a push or a fall wakes it, and <see cref="PropWorld"/> puts it back to sleep once it has come to rest. It is never frozen
/// while airborne. Damage persists: <see cref="Capture"/> and <see cref="Restore"/> carry its pose, hit points, stage and every
/// torn-off part, shard or spilled item through saving, reloading and streaming. Mounted props (a television) hang kinematic
/// on their bracket until torn off. Holds no static state.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class PhysicsProp : MonoBehaviour, IWorldHit
{
    [Header("Identity")]
    [Tooltip("Stable id: saved state is matched to the prop by it (building + item in the full game).")]
    public string propId;
    [Tooltip("The prop's data, copied from the library's props.json by the builder.")]
    public PropSpecEntry spec;

    [Header("State materials (set by the builder)")]
    [Tooltip("Screen materials in order: on, distorted, cracked, dead.")]
    public Material[] screenStates;
    [Tooltip("The body's material once the glaze has cracked (vase).")]
    public Material crackedMaterial;

    // ------------------------------------------------------------------ state (saved)
    public float Hp { get; private set; }
    public int StagesApplied { get; private set; }
    public bool Broken { get; private set; }
    public bool Mounted { get; private set; }
    public bool DoorsOpen { get; private set; }
    public bool LidClosed { get; private set; }
    public bool Spilled { get; private set; }
    public string ScreenState { get; private set; } = "on";
    public float Tint { get; private set; } = 1f;

    public Rigidbody Body => _body ? _body : (_body = GetComponent<Rigidbody>());
    public bool IsAwake => !Body.isKinematic;
    public bool Held { get; set; }
    public float RestTime { get; private set; }
    public readonly List<Rigidbody> Released = new List<Rigidbody>();   // torn-off parts, shards, contents: each its own body

    Rigidbody _body;
    Transform _fragSet;
    readonly Dictionary<string, Transform> _parts = new Dictionary<string, Transform>();
    MaterialPropertyBlock _mpb;
    MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();
    float _lastSoundAt, _doorT, _lidT;
    bool _ready;

    void Start() => Init();

    public void Init()
    {
        if (_ready) return;
        _ready = true;
        foreach (Transform c in GetComponentsInChildren<Transform>(true))
        {
            string pre = $"PART_{propId}_";
            if (c.name.StartsWith(pre)) _parts[c.name.Substring(pre.Length)] = c;
            if (c.name.StartsWith("FRAGSET_")) _fragSet = c;
        }
        if (_fragSet) _fragSet.gameObject.SetActive(false);
        Hp = spec.hp;
        Mounted = spec.cls == "mounted";
        Body.mass = spec.mass;
        if (spec.com != null && spec.com.Length == 3) Body.centerOfMass = new Vector3(spec.com[0], spec.com[2], spec.com[1]);
        Body.isKinematic = true;
        Body.interpolation = RigidbodyInterpolation.None;
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;   // thin books and laptops never tunnel
        Body.maxDepenetrationVelocity = 3f;                                                 // overlaps are pushed apart gently
        Body.maxLinearVelocity = 15f;
        if (!string.IsNullOrEmpty(spec.screen)) SetScreen("on");
        PropWorld.Register(this);
    }

    void OnDestroy() => PropWorld.Unregister(this);

    // ------------------------------------------------------------------ waking and sleeping
    public void Wake()
    {
        if (Mounted || Broken && _fragSet) return;
        if (Body.isKinematic) { Body.isKinematic = false; RestTime = 0f; PropWorld.NoteAwake(this); }
    }

    public void Sleep()
    {
        if (Held) return;
        if (!Body.isKinematic) PropWorld.NoteSleep();
        Body.isKinematic = true;
        RestTime = 0f;
    }

    /// <summary>Resting: on something and barely moving. Only a resting prop is ever put to sleep.</summary>
    public bool IsResting(float dt)
    {
        if (Body.isKinematic) return true;
        bool slow = Body.linearVelocity.sqrMagnitude < 0.0025f && Body.angularVelocity.sqrMagnitude < 0.01f;
        RestTime = slow ? RestTime + dt : 0f;
        return RestTime > 0.6f;
    }

    // ------------------------------------------------------------------ blows and collisions
    public void OnWorldHit(in WorldHitInfo hit)
    {
        if (Broken && _fragSet) return;
        float damage = hit.kind == WorldHitKind.Bullet ? 15f * spec.hit_scale : Mathf.Max(0f, hit.impulse - spec.threshold) * spec.hit_scale;
        if (Mounted && hit.impulse >= spec.mount.break_impulse) Unmount();
        if (!Mounted)
        {
            Wake();
            // a blow can't move a light thing faster than the fist or foot that struck it (about 5 and 8 m/s)
            float cap = spec.mass * (hit.kind == WorldHitKind.Kick ? 8f : hit.kind == WorldHitKind.Punch ? 5f : 20f);
            Body.AddForceAtPosition(hit.direction.normalized * Mathf.Min(hit.impulse, cap), hit.point, ForceMode.Impulse);
        }
        PlayHit(Mathf.Clamp01(hit.impulse / 60f), hit.impulse > 40f);
        ApplyDamage(damage, $"{hit.kind} {hit.impulse:0} N s");
    }

    void OnCollisionEnter(Collision c)
    {
        if (Body.isKinematic)
        {   // asleep and struck by something moving: wake, so it answers the next contact instead of standing like a wall
            if (c.rigidbody && !c.rigidbody.isKinematic && c.relativeVelocity.sqrMagnitude > 0.09f) Wake();
            return;
        }
        float v = c.relativeVelocity.magnitude;
        if (c.collider.GetComponentInParent<PhysicsProp>()) PropWorld.NoteContact(v);
        if (v > 0.6f) PlayHit(Mathf.Clamp01(v / 6f), v > 3f);
        float dv = c.impulse.magnitude / Mathf.Max(Body.mass, 0.01f);      // the jolt this body itself felt, not the other's speed
        float over = dv - spec.v_safe;
        if (over > 0f) ApplyDamage(over * over * spec.mass * spec.fall_scale, $"impact {dv:0.0} m/s");
    }

    public void ApplyDamage(float amount, string why = "")
    {
        if (amount <= 0.01f || Hp <= 0f) return;
        Hp = Mathf.Max(0f, Hp - amount);
        PropWorld.Log($"{propId}: -{amount:0} hp ({why}), {Hp:0}/{spec.hp:0}");
        AdvanceStages(false);
    }

    void AdvanceStages(bool silent)
    {
        float frac = Hp / Mathf.Max(spec.hp, 0.01f);
        while (spec.stages != null && StagesApplied < spec.stages.Length && frac <= spec.stages[StagesApplied].at + 1e-4f)
        {
            Apply(spec.stages[StagesApplied], silent);
            StagesApplied++;
        }
    }

    // ------------------------------------------------------------------ stage effects
    void Apply(PropStage st, bool silent)
    {
        if (!silent) PropWorld.Log($"{propId}: {st.effect}{(string.IsNullOrEmpty(st.state) ? "" : " " + st.state)}");
        switch (st.effect)
        {
            case "scuff": SetTint(0.86f); break;
            case "tear": SetTint(st.tint > 0 ? st.tint : 0.75f); break;
            case "crack_texture":
                if (crackedMaterial && _parts.TryGetValue("body", out var b)) b.GetComponent<Renderer>().sharedMaterial = crackedMaterial;
                break;
            case "screen": SetScreen(st.state); break;
            case "detach":
                foreach (var p in st.parts) Detach(p, silent);
                break;
            case "unmount": Unmount(); break;
            case "doors_open": SetDoors(true); break;
            case "spill": Spill(silent); break;
            case "shatter": Shatter(silent); break;
        }
    }

    void SetTint(float t)
    {
        Tint = Mathf.Min(Tint, t);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(Mpb);
            var mat = r.sharedMaterial;
            Color c = mat && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            Mpb.SetColor("_BaseColor", new Color(c.r * Tint, c.g * Tint, c.b * Tint, c.a));
            r.SetPropertyBlock(Mpb);
        }
    }

    void SetScreen(string state)
    {
        ScreenState = state;
        if (screenStates == null || screenStates.Length < 4 || string.IsNullOrEmpty(spec.screen)) return;
        int i = state switch { "distorted" => 1, "cracked" => 2, "dead" => 3, _ => 0 };
        if (_parts.TryGetValue(spec.screen, out var s)) s.GetComponent<Renderer>().sharedMaterial = screenStates[i];
    }

    /// <summary>Tears a part off: it becomes its own body, keeps its collider, and is saved where it lands.</summary>
    Rigidbody Detach(string part, bool silent)
    {
        if (!_parts.TryGetValue(part, out var p) || p.parent == null || p.GetComponent<Rigidbody>()) return p ? p.GetComponent<Rigidbody>() : null;
        p.SetParent(null, true);
        var rb = p.gameObject.AddComponent<Rigidbody>();
        var col = p.GetComponent<Collider>();
        rb.mass = Mathf.Max(0.2f, spec.mass * (col ? Mathf.Clamp01(col.bounds.size.x * col.bounds.size.y * col.bounds.size.z / Mathf.Max(0.001f, Volume())) : 0.2f));
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.maxDepenetrationVelocity = 3f;
        Released.Add(rb);
        PropWorld.NoteReleased(this, rb, important: true);
        if (!silent)
        {
            rb.AddForce(Random.insideUnitSphere * 1.2f + Vector3.up * 0.8f, ForceMode.VelocityChange);
            PlayHit(0.8f, true);
        }
        else rb.isKinematic = true;
        Wake();
        return rb;
    }

    float Volume()
    {
        var b = new Bounds(transform.position, Vector3.zero);
        foreach (var c in GetComponentsInChildren<Collider>()) b.Encapsulate(c.bounds);
        return b.size.x * b.size.y * b.size.z;
    }

    void Unmount()
    {
        if (!Mounted) return;
        Mounted = false;
        if (spec.mount != null && spec.mount.keep_parts != null)
            foreach (var k in spec.mount.keep_parts)
                if (_parts.TryGetValue(k, out var kp)) kp.SetParent(null, true);          // the bracket stays on the wall
        PropWorld.Log($"{propId}: torn off its mount");
        Wake();
    }

    public void SetDoors(bool open)
    {
        if (spec.doors == null || spec.doors.parts == null) return;
        DoorsOpen = open;
        _doorT = 0f;
    }

    public void ToggleInteract()
    {
        if (spec.doors != null && spec.doors.parts != null && spec.doors.parts.Length > 0) { SetDoors(!DoorsOpen); return; }
        if (spec.hinge != null && !string.IsNullOrEmpty(spec.hinge.part)) { LidClosed = !LidClosed; _lidT = 0f; }
    }

    void Spill(bool silent)
    {
        if (Spilled || spec.contents == null) return;
        Spilled = true;
        SetDoors(true);
        foreach (var c in spec.contents) { var rb = Detach(c, silent); if (rb && !silent) rb.AddForce(transform.forward * 1.5f, ForceMode.VelocityChange); }
        if (!silent) PropWorld.Log($"{propId}: contents spilled");
    }

    void Shatter(bool silent)
    {
        if (Broken || !_fragSet) { Broken = true; return; }
        Broken = true;
        Vector3 v = Body.isKinematic ? Vector3.zero : Body.linearVelocity;
        foreach (var r in GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(_fragSet)) r.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>()) if (!c.transform.IsChildOf(_fragSet)) c.enabled = false;
        Body.isKinematic = true;
        _fragSet.gameObject.SetActive(true);
        var centre = transform.TransformPoint(Body.centerOfMass);
        var shards = new List<Transform>();
        foreach (Transform f in _fragSet) shards.Add(f);
        foreach (var f in shards)
        {
            f.SetParent(null, true);
            var rb = f.gameObject.AddComponent<Rigidbody>();
            rb.mass = spec.mass / Mathf.Max(1, shards.Count);
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative; rb.maxDepenetrationVelocity = 3f;
            Released.Add(rb);
            PropWorld.NoteReleased(this, rb, important: false);
            if (silent) { rb.isKinematic = true; continue; }
            rb.linearVelocity = v + (f.position - centre).normalized * Random.Range(0.8f, 2.2f) + Vector3.up * 0.6f;
            rb.angularVelocity = Random.insideUnitSphere * 8f;
        }
        if (!silent) PropWorld.PlayAt(transform.position, "shatter", 1f, true);
    }

    // ------------------------------------------------------------------ per-frame
    void Update()
    {
        if (spec.doors != null && spec.doors.parts != null && _doorT < 1f)
        {
            _doorT = Mathf.Min(1f, _doorT + Time.deltaTime * 2.5f);
            for (int i = 0; i < spec.doors.parts.Length; i++)
                if (_parts.TryGetValue(spec.doors.parts[i], out var d) && d.parent == transform)
                    d.localRotation = Quaternion.Slerp(d.localRotation, Quaternion.Euler(0f, DoorsOpen ? spec.doors.open_deg[i] : 0f, 0f), _doorT);
        }
        if (spec.hinge != null && !string.IsNullOrEmpty(spec.hinge.part) && _lidT < 1f && _parts.TryGetValue(spec.hinge.part, out var lid) && lid.parent == transform)
        {
            _lidT = Mathf.Min(1f, _lidT + Time.deltaTime * 2f);
            lid.localRotation = Quaternion.Slerp(lid.localRotation, LidRotation(), _lidT);
        }
        if (ScreenState == "distorted" && _parts.TryGetValue(spec.screen ?? "", out var scr))
        {
            var r = scr.GetComponent<Renderer>(); r.GetPropertyBlock(Mpb);
            Mpb.SetVector("_BaseMap_ST", new Vector4(1f, 1f, Random.Range(-0.03f, 0.03f), Mathf.Repeat(Time.time * 0.7f, 1f)));
            r.SetPropertyBlock(Mpb);
        }
    }

    Quaternion _lidOpen;
    bool _lidOpenKnown;
    Quaternion LidRotation()
    {
        var lid = _parts[spec.hinge.part];
        if (!_lidOpenKnown) { _lidOpen = lid.localRotation; _lidOpenKnown = true; }
        return LidClosed ? _lidOpen * Quaternion.AngleAxis(-100f, Vector3.right) : _lidOpen;
    }

    void FixedUpdate()
    {
        if (Body.isKinematic || Spilled || spec.contents == null || spec.contents.Length == 0) return;
        if (Vector3.Angle(transform.up, Vector3.up) > spec.spill_tilt_deg) Spill(false);       // toppled: the contents fall out
    }

    void PlayHit(float volume, bool heavy)
    {
        if (Time.time - _lastSoundAt < 0.08f) return;
        _lastSoundAt = Time.time;
        PropWorld.PlayAt(transform.position, spec.material, volume, heavy);
    }

    // ------------------------------------------------------------------ persistence
    [System.Serializable]
    public class Pose { public string name; public Vector3 p; public Quaternion r; public bool kin; }

    [System.Serializable]
    public class Saved
    {
        public string id;
        public Vector3 p; public Quaternion r;
        public float hp; public int stages; public bool broken, mounted, doors, lid, spilled; public string screen; public float tint;
        public List<Pose> released = new List<Pose>();
    }

    public Saved Capture()
    {
        var s = new Saved { id = propId, p = transform.position, r = transform.rotation, hp = Hp, stages = StagesApplied, broken = Broken,
                            mounted = Mounted, doors = DoorsOpen, lid = LidClosed, spilled = Spilled, screen = ScreenState, tint = Tint };
        foreach (var rb in Released)
            if (rb && rb.gameObject.activeInHierarchy) s.released.Add(new Pose { name = rb.name, p = rb.position, r = rb.rotation });
        return s;
    }

    /// <summary>Puts a freshly loaded prop into its saved state: pose, damage, every stage effect, torn-off parts and shards
    /// where they lay. Everything arrives asleep, so nothing pops or falls on load.</summary>
    public void Restore(Saved s)
    {
        Init();
        Body.isKinematic = true;
        transform.SetPositionAndRotation(s.p, s.r);
        Hp = s.hp;
        while (spec.stages != null && StagesApplied < s.stages && StagesApplied < spec.stages.Length)
        {
            Apply(spec.stages[StagesApplied], true);
            StagesApplied++;
        }
        if (s.tint < Tint) SetTint(s.tint);
        if (!s.mounted) Mounted = false;
        if (s.doors != DoorsOpen) SetDoors(s.doors);
        if (s.lid != LidClosed) { LidClosed = s.lid; _lidT = 0f; }
        if (!string.IsNullOrEmpty(s.screen) && s.screen != ScreenState) SetScreen(s.screen);
        foreach (var pose in s.released)
            foreach (var rb in Released)
                if (rb && rb.name == pose.name) { rb.isKinematic = true; rb.transform.SetPositionAndRotation(pose.p, pose.r); }
        Body.isKinematic = true;
    }
}
