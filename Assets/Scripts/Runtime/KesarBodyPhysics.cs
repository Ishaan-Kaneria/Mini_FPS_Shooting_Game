using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Kesar person's body under blows (PT-1b Build A, Ishaan 2026-12-27: "NPCs must no longer behave like immovable rocks"). It follows
/// lane G's reaction timeline on its <see cref="KesarHitTarget"/> and decides nothing itself:
/// - flinching: the body sways away from the blow;
/// - staggering: pushed along the blow's way through the people system's own stagger (the one an ordinary bump uses);
/// - falling, down: limp, a ragdoll of rigid bodies on the model's own bones (the sixteen wound links are its shapes), thrown by the
///   blow (a car's throw is <see cref="VehicleStrike.Throw"/>, the same as the arenas');
/// - getting up: from where the body lies, the animated pose blended in over the get-up time, the walker rejoining its walk graph from
///   there (the last metres walked off, not jumped);
/// - defeated: limp, and it stays.
/// The ragdoll is made the first time someone goes limp (nothing for the crowd that is never hit) and is put away on reuse. Collision
/// layers are not changed. The numbers are <see cref="Bones"/> (mass and joint swing per bone).
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarBodyPhysics : MonoBehaviour
{
    /// <summary>Per bone of the ragdoll: share of the body's mass, and the joint's twist and swing limits (degrees).</summary>
    public struct Bone { public string name; public float mass, twistLow, twistHigh, swing1, swing2; }
    public static readonly Bone[] Bones =
    {
        new Bone { name = "Hips", mass = 15f },
        new Bone { name = "Spine1", mass = 20f, twistLow = -20f, twistHigh = 20f, swing1 = 25f, swing2 = 15f },
        new Bone { name = "Head", mass = 5f, twistLow = -40f, twistHigh = 40f, swing1 = 35f, swing2 = 30f },
        new Bone { name = "LeftArm", mass = 2.5f, twistLow = -70f, twistHigh = 70f, swing1 = 80f, swing2 = 60f },
        new Bone { name = "RightArm", mass = 2.5f, twistLow = -70f, twistHigh = 70f, swing1 = 80f, swing2 = 60f },
        new Bone { name = "LeftForeArm", mass = 2f, twistLow = -90f, twistHigh = 5f, swing1 = 10f, swing2 = 10f },
        new Bone { name = "RightForeArm", mass = 2f, twistLow = -90f, twistHigh = 5f, swing1 = 10f, swing2 = 10f },
        new Bone { name = "LeftUpLeg", mass = 8f, twistLow = -30f, twistHigh = 80f, swing1 = 35f, swing2 = 20f },
        new Bone { name = "RightUpLeg", mass = 8f, twistLow = -30f, twistHigh = 80f, swing1 = 35f, swing2 = 20f },
        new Bone { name = "LeftLeg", mass = 5f, twistLow = -110f, twistHigh = 0f, swing1 = 5f, swing2 = 5f },
        new Bone { name = "RightLeg", mass = 5f, twistLow = -110f, twistHigh = 0f, swing1 = 5f, swing2 = 5f },
    };

    KesarCitizen _body; KesarHitTarget _target; Rigidbody[] _rbs; Collider[] _shapes; Transform[] _all; Quaternion[] _fromRot; Vector3 _fromHips;
    Transform _hips; float _blendFrom = -1f, _blendFor = 0.8f, _offsetFrom = -1f; Vector3 _offset;

    /// <summary>The body lies as a ragdoll now.</summary>
    public bool Limp { get; private set; }
    /// <summary>Times it went limp and stood again (the checks).</summary>
    public int Falls { get; private set; }
    public int Standings { get; private set; }

    /// <summary>The body physics of a Kesar person, made once and bound to their hit target.</summary>
    public static KesarBodyPhysics For(KesarCitizen body, KesarHitTarget target)
    {
        if (body == null || target == null) return null;
        var p = body.GetComponent<KesarBodyPhysics>() ?? body.gameObject.AddComponent<KesarBodyPhysics>();
        p.Bind(body, target); return p;
    }

    void Bind(KesarCitizen body, KesarHitTarget target)
    {
        if (_target == target) return;
        if (_target != null) { _target.Reacted -= OnReacted; _target.PhaseChanged -= OnPhase; }
        _body = body; _target = target; _target.Reacted += OnReacted; _target.PhaseChanged += OnPhase;
        var e = KesarEntity.Of(body, true); if (e != null) e.Renewed += _ => PutAway();
    }

    void OnDestroy() { if (_target != null) { _target.Reacted -= OnReacted; _target.PhaseChanged -= OnPhase; } }

    void OnReacted(KesarHitTarget t)
    {
        var hit = t.LastHit; var dir = hit.direction; dir.y = 0f; if (dir.sqrMagnitude < 1e-6f) dir = -transform.forward; dir.Normalize();
        switch (t.Phase)
        {
            case KesarReactionPhase.Flinching: _body.Sway(dir, 10f); break;
            case KesarReactionPhase.Staggering: if (KesarPeople.Instance) KesarPeople.Instance.Stagger(_body, dir, 1.8f, 0.45f, 20f); break;
            case KesarReactionPhase.Falling: case KesarReactionPhase.Defeated: GoLimp(in hit, dir); break;
        }
    }

    void OnPhase(KesarHitTarget t)
    {
        switch (t.Phase)
        {
            case KesarReactionPhase.GettingUp: if (Limp) StandUp(KesarCombatRules.Current.reaction.get_up_s); break;
            case KesarReactionPhase.Standing: if (Limp) PutAway(); break;      // a revive (respawn, reuse): standing at once
        }
    }

    // ------------------------------------------------------------------ the ragdoll

    bool Make()
    {
        if (_rbs != null) return _rbs.Length > 0;
        var made = new List<Rigidbody>(); var shapes = new List<Collider>();
        var byName = new Dictionary<string, Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) { var key = t.name.Substring(t.name.LastIndexOf(':') + 1); if (!byName.ContainsKey(key)) byName[key] = t; }   // "mixamorig:Hips"
        foreach (var c in _body.woundLinks) if (c != null) shapes.Add(c);
        float total = 0f; foreach (var b in Bones) total += b.mass;
        foreach (var b in Bones)
        {
            if (!byName.TryGetValue(b.name, out var bone)) continue;
            var rb = bone.GetComponent<Rigidbody>() ?? bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = 70f * b.mass / total; rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            made.Add(rb); if (b.name == "Hips") _hips = bone;
        }
        // each bone's joint to the nearest ragdoll bone above it
        for (int i = 0; i < made.Count; i++)
        {
            var rb = made[i]; if (rb.transform == _hips) continue; Rigidbody up = null;
            for (var p = rb.transform.parent; p != null && up == null; p = p.parent) up = p.GetComponent<Rigidbody>();
            if (up == null) continue;
            var bn = rb.name.Substring(rb.name.LastIndexOf(':') + 1); var b = System.Array.Find(Bones, x => x.name == bn);
            var j = rb.GetComponent<CharacterJoint>() ?? rb.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = up; j.enableProjection = true; j.enablePreprocessing = false;
            j.lowTwistLimit = new SoftJointLimit { limit = b.twistLow }; j.highTwistLimit = new SoftJointLimit { limit = b.twistHigh };
            j.swing1Limit = new SoftJointLimit { limit = b.swing1 }; j.swing2Limit = new SoftJointLimit { limit = b.swing2 };
        }
        _rbs = made.ToArray(); _shapes = shapes.ToArray(); _all = GetComponentsInChildren<Transform>(true);
        return _rbs.Length > 0 && _hips != null;
    }

    void GoLimp(in KesarHitEvent hit, Vector3 dir)
    {
        if (Limp || !Make()) return;
        Limp = true; Falls++; _blendFrom = _offsetFrom = -1f;
        if (KesarPeople.Instance) KesarPeople.Instance.Down(_body, true, transform.position);
        if (_body.animator) _body.animator.enabled = false;
        if (_body.capsule) _body.capsule.enabled = false;
        foreach (var c in _shapes) c.enabled = true;
        foreach (var rb in _rbs) { rb.isKinematic = false; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        float speed = Mathf.Max(hit.speed, 2f);
        if (hit.kind == KesarHitKind.Vehicle)
            VehicleStrike.Throw(_rbs, dir * speed * 0.9f, Mathf.Min(speed * 0.3f, 5f));        // the arenas' throw: legs swept, tipped over the bonnet
        else
        {
            // a blow on one place: that part pushed hardest, the rest carried a little
            Rigidbody near = _rbs[0]; float best = float.MaxValue;
            foreach (var rb in _rbs) { float d = (rb.worldCenterOfMass - hit.point).sqrMagnitude; if (d < best) { best = d; near = rb; } }
            foreach (var rb in _rbs) rb.AddForce(dir * Mathf.Min(speed, 6f) * 0.25f, ForceMode.VelocityChange);
            near.AddForce(dir * Mathf.Min(speed, 12f), ForceMode.VelocityChange);
        }
    }

    void StandUp(float seconds)
    {
        if (!Limp || _hips == null) return;
        // where the body lies: the root stands under the hips, facing the way the body points, then every bone is put back where it lay
        int n = _all.Length; var wpos = new Vector3[n]; var wrot = new Quaternion[n];
        for (int i = 0; i < n; i++) { wpos[i] = _all[i].position; wrot[i] = _all[i].rotation; }
        var at = _hips.position; float ground = at.y - 1f;
        if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) ground = h.point.y;
        var face = Vector3.ProjectOnPlane(_hips.up, Vector3.up); if (face.sqrMagnitude < 1e-4f) face = transform.forward;
        foreach (var rb in _rbs) rb.isKinematic = true;
        foreach (var c in _shapes) c.enabled = false;
        transform.SetPositionAndRotation(new Vector3(at.x, ground + _body.soleLift, at.z), Quaternion.LookRotation(face.normalized, Vector3.up));
        for (int i = 0; i < n; i++) if (_all[i] != transform) _all[i].SetPositionAndRotation(wpos[i], wrot[i]);
        _fromRot = new Quaternion[n]; for (int i = 0; i < n; i++) _fromRot[i] = _all[i].localRotation; _fromHips = _hips.localPosition;
        if (_body.animator) _body.animator.enabled = true;
        if (_body.capsule) _body.capsule.enabled = true;
        Limp = false; Standings++; _blendFrom = Time.time; _blendFor = Mathf.Max(0.3f, seconds);
        // the walker rejoins its graph; the body walks off the difference
        _offset = KesarPeople.Instance ? KesarPeople.Instance.Down(_body, false, transform.position) : Vector3.zero; _offsetFrom = Time.time;
    }

    /// <summary>Back to an ordinary standing body at once (a reuse, a revive): nothing limp, nothing blending.</summary>
    public void PutAway()
    {
        if (_rbs != null) { foreach (var rb in _rbs) if (rb) rb.isKinematic = true; foreach (var c in _shapes) if (c) c.enabled = false; }
        if (Limp && KesarPeople.Instance) KesarPeople.Instance.Down(_body, false, transform.position);
        if (_body && _body.animator) _body.animator.enabled = true;
        if (_body && _body.capsule) _body.capsule.enabled = true;
        Limp = false; _blendFrom = _offsetFrom = -1f;
    }

    void LateUpdate()
    {
        if (_blendFrom >= 0f && _all != null && _fromRot != null)
        {
            float k = Mathf.Clamp01((Time.time - _blendFrom) / _blendFor); k = k * k * (3f - 2f * k);
            for (int i = 0; i < _all.Length; i++) if (_all[i] != transform) _all[i].localRotation = Quaternion.Slerp(_fromRot[i], _all[i].localRotation, k);
            if (_hips) _hips.localPosition = Vector3.Lerp(_fromHips, _hips.localPosition, k);
            if (k >= 1f) _blendFrom = -1f;
        }
        if (_offsetFrom >= 0f)
        {
            float k = Mathf.Clamp01((Time.time - _offsetFrom) / 1.6f);
            transform.position += _offset * (1f - k);
            if (k >= 1f) _offsetFrom = -1f;
        }
    }
}
