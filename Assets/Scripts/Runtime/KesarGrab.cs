using UnityEngine;

/// <summary>
/// The Kesar player's hand (lane E1, 2026-12-24; design Docs/OBJECT_INTERACTION_AND_STORAGE.md section 2): grab, carry, drop,
/// place, throw and put back an object instance. Ishaan's keys (Kesar's profile only; the main game keeps G bomb, F item, R reload):
/// G grabs, and with something held places it where aimed or drops it; F throws; R puts it back where it was taken from. E stays
/// the one contextual use of <see cref="KesarInteract"/>. Keys are read only through <see cref="GameInput"/> with the motor's own
/// <see cref="ControlSettings"/> copy, and only when <see cref="readInput"/> is on; every verb is a tap (his touchpad: no hold).
///
/// Never through anything: the aim ray's first solid hit must be the object, and a second line to the object's nearest point must be
/// clear as well (the approach of Kirana v3's ReachInteractor, here as this hand's own code), so walls, a closed shutter or a closed
/// cupboard or fridge door all block. Independently of colliders, an object recorded in storage, or standing inside a storage part's
/// inside box, can be taken only while that storage is open, unlocked and the player's (<see cref="KesarStorageAccess"/>): a glass
/// door without a collider still refuses. Placing and putting back have the same checks for where the object goes, plus a flat enough
/// surface and room for it. A held object snagged behind something (farther than hold_break_m from the hand) is dropped there,
/// so nothing is carried through a wall.
///
/// Every outcome is a move in <see cref="KesarObjectRegistry"/> (request ids, host authority); the body only follows it. Tunables
/// come from KesarObjects.json. <see cref="Step"/> is public so a test drives exactly what a physics step does. Holds no static state.
/// </summary>
[DefaultExecutionOrder(20)]
public class KesarGrab : MonoBehaviour
{
    [Tooltip("The camera (eye); found among the children when empty.")]
    public Transform eye;
    [Tooltip("The character id this hand belongs to (the save's player character).")]
    public string characterId = "player";
    [Tooltip("Read G, F and R through GameInput. Off: the owner calls Grab/Throw/PutBack (tests, a UI button).")]
    public bool readInput;
    [Tooltip("The bindings to read (the motor's Kesar copy); found on the PlayerMotor when empty.")]
    public ControlSettings controls;

    /// <summary>The table this hand works on; <see cref="KesarObjectRegistry.Current"/> when empty.</summary>
    public KesarObjectRegistry Registry { get => _reg ?? KesarObjectRegistry.Current; set => _reg = value; }
    KesarObjectRegistry _reg;

    public KesarObjectBody HeldBody { get; private set; }
    /// <summary>The last action's answer ("ok:..." or "refused:...") and, when refused, why in words.</summary>
    public string LastResult { get; private set; } = "";
    public string LastReason { get; private set; } = "";
    /// <summary>What a press would do now, in words (for the prompt line), and whether it would work.</summary>
    public string Prompt { get; private set; } = "";
    long _seq;
    readonly RaycastHit[] _hits = new RaycastHit[32];

    KesarHandTuning T => KesarObjectCatalog.Hand;
    float Now => KesarObjectImpacts.Clock();

    void Start()
    {
        if (!eye) { var c = GetComponentInChildren<Camera>(); eye = c ? c.transform : transform; }
        if (!controls) { var m = GetComponent<PlayerMotor>(); if (m) controls = m.controls; }
    }

    void Update()
    {
        if (!readInput || Registry == null) return;
        if (GameInput.Pressed(GameAction.Grab, controls)) Grab();
        else if (GameInput.Pressed(GameAction.Throw, controls)) Throw();
        else if (GameInput.Pressed(GameAction.PutBack, controls)) PutBack();
        Prompt = Describe();
    }

    void FixedUpdate() { if (Registry != null) Step(Time.fixedDeltaTime); }

    string Req(string verb, string id) => $"{characterId}:{verb}:{id}:{++_seq}";

    string Done(string result, string reason = "")
    {
        LastResult = result;
        LastReason = result.StartsWith("refused:") ? (reason.Length > 0 ? reason : result.Substring(8)) : "";
        return result;
    }

    // ------------------------------------------------------------------ what is aimed at

    /// <summary>The nearest solid thing on the aim ray within reach, not the player and not the held object.</summary>
    bool AimHit(out RaycastHit hit)
    {
        hit = default; float best = float.MaxValue; bool any = false;
        int n = Physics.RaycastNonAlloc(eye.position, eye.forward, _hits, T.reach_m, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (HeldBody && HeldBody.Owns(h.collider)) continue;
            if (h.distance < best) { best = h.distance; hit = h; any = true; }
        }
        return any;
    }

    /// <summary>The object the aim ray meets first, or null (a wall in front means none).</summary>
    public KesarObjectBody Aimed()
    {
        if (!AimHit(out var hit)) return null;
        var b = hit.collider.attachedRigidbody ? hit.collider.attachedRigidbody.GetComponent<KesarObjectBody>() : null;
        return b && b != HeldBody ? b : null;
    }

    /// <summary>Anything solid on the line from the eye to a point, other than the player, the held object and <paramref name="target"/>.</summary>
    public bool Blocked(Vector3 to, KesarObjectBody target)
    {
        Vector3 d = to - eye.position; float dist = d.magnitude;
        if (dist < 1e-4f) return false;
        int n = Physics.RaycastNonAlloc(eye.position, d / dist, _hits, dist, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = _hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (target && target.Owns(h.collider)) continue;
            if (HeldBody && HeldBody.Owns(h.collider)) continue;
            if (h.distance < dist - T.clear_path_tolerance_m) return true;
        }
        return false;
    }

    /// <summary>The storage an object is in or stands inside (record or inside box), synced with its doors, or null.</summary>
    string StorageOf(KesarObjectBody b, KesarObjectRegistry.Instance rec, out string reason)
    {
        reason = "";
        var r = Registry;
        var around = KesarContainer.Around(b.Body.worldCenterOfMass);
        if (around) around.Sync(r);
        string id = rec != null && rec.at.place == KesarPlace.Container ? rec.at.holder : around ? around.StorageId : null;
        if (id == null) return null;
        reason = r.WhyNotReach(id, characterId);
        if (around && around.StorageId != id) { string w2 = r.WhyNotReach(around.StorageId, characterId); if (w2.Length > 0 && reason.Length == 0) reason = w2; }
        return id;
    }

    // ------------------------------------------------------------------ grab

    /// <summary>Why the aimed object cannot be grabbed now; empty when it can.</summary>
    public string WhyNotGrab(KesarObjectBody b)
    {
        var r = Registry;
        if (r == null) return "no object table";
        if (!r.Authority()) return "waiting for the host";
        if (HeldBody) return "hands full";
        if (!b) return "nothing to pick up";
        var rec = r.Get(b.instanceId); var d = b.Def;
        if (rec == null || d == null) return "unknown object";
        if (!d.grabbable || b.Body.mass > T.carry_max_kg) return $"The {d.name} is too heavy to carry.";
        Vector3 near = ClosestPoint(b);
        if (Vector3.Distance(eye.position, near) > T.reach_m) return "out of reach";
        if (Blocked(near, b) || Blocked(b.Body.worldCenterOfMass, b)) return "blocked";
        StorageOf(b, rec, out string why);
        return why;
    }

    Vector3 ClosestPoint(KesarObjectBody b)
    {
        Vector3 best = b.Body.worldCenterOfMass; float bd = float.MaxValue;
        foreach (var c in b.GetComponentsInChildren<Collider>())
        {
            if (c.isTrigger) continue;
            var p = c.ClosestPoint(eye.position); float d = (p - eye.position).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        return best;
    }

    /// <summary>G: with nothing held, takes the aimed object into the hand; with something held, places it where aimed or drops it.</summary>
    public string Grab()
    {
        if (HeldBody) return PlaceOrDrop();
        var b = Aimed();
        string why = WhyNotGrab(b);
        if (why.Length > 0) return Done("refused:" + why, why);
        var rec = Registry.Get(b.instanceId);
        string res = Registry.Move(Req("grab", b.instanceId), b.instanceId, rec.at, KesarObjectLocation.Hand(characterId), characterId, "grabbed");
        if (res.StartsWith("ok")) { HeldBody = b; b.BeginHold(); }
        return Done(res);
    }

    // ------------------------------------------------------------------ place, drop

    /// <summary>Where a held object would go if placed now: a slot in an open storage, or a flat clear surface. Refused with why.</summary>
    public bool PlaceTarget(out KesarObjectLocation to, out Vector3 pos, out Quaternion rot, out string why)
    {
        to = KesarObjectLocation.Nowhere; pos = default; rot = Quaternion.identity; why = "";
        var b = HeldBody; var r = Registry;
        if (!b) { why = "nothing held"; return false; }
        if (!AimHit(out var hit)) { why = "nothing to put it on"; return false; }
        float height = b.Def != null ? b.Def.Size.y : 0.1f;
        if (Blocked(hit.point, null)) { why = "blocked"; return false; }
        var c = KesarContainer.Around(hit.point + hit.normal * 0.02f) ?? KesarContainer.Around(hit.point + Vector3.up * (height * 0.5f));
        var behind = c ? null : KesarContainer.Around(hit.point - hit.normal * 0.05f);   // a closed door: the storage is just behind it
        if (behind)
        {
            behind.Sync(r);
            why = r.WhyNotReach(behind.StorageId, characterId);
            if (why.Length == 0) why = "blocked";
            return false;
        }
        if (c)
        {
            c.Sync(r);
            why = r.WhyNotStore(b.instanceId, c.StorageId, -1, characterId);
            if (why.Length > 0) return false;
            int slot = r.FreeSlot(c.StorageId);
            pos = c.SlotPosition(slot, height); rot = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            if (Blocked(pos, null)) { why = "blocked"; return false; }
            to = KesarObjectLocation.InStorage(c.StorageId, slot).WithPose(pos, rot);
            return true;
        }
        if (Vector3.Angle(hit.normal, Vector3.up) > T.place_max_slope_deg) { why = "not flat enough"; return false; }
        rot = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
        pos = hit.point + Vector3.up * (height * 0.5f + 0.002f);
        if (!Room(b, pos, rot)) { why = "no room there"; return false; }
        to = KesarObjectLocation.Ground(pos, rot);
        return true;
    }

    /// <summary>Whether the object's box fits at a pose without touching anything solid but itself and the player.</summary>
    bool Room(KesarObjectBody b, Vector3 pos, Quaternion rot)
    {
        Vector3 half = (b.Def != null ? b.Def.Size : Vector3.one * 0.1f) * 0.5f - Vector3.one * T.place_clearance_m;
        half = Vector3.Max(half, Vector3.one * 0.005f);
        foreach (var c in Physics.OverlapBox(pos, half, rot, ~0, QueryTriggerInteraction.Ignore))
        {
            if (b.Owns(c) || c.transform.IsChildOf(transform)) continue;
            return false;
        }
        return true;
    }

    string PlaceOrDrop()
    {
        var b = HeldBody; var r = Registry;
        if (!r.Authority()) return Done("refused:waiting for the host", "waiting for the host");
        if (PlaceTarget(out var to, out var pos, out var rot, out string why))
        {
            string res = r.Move(Req("place", b.instanceId), b.instanceId, KesarObjectLocation.Hand(characterId), to, characterId, "placed");
            if (res.StartsWith("ok")) { HeldBody = null; b.SetDown(pos, rot); }
            return Done(res);
        }
        // aiming at a surface that refuses (closed fridge, no room, a wall in between): say why, keep holding
        if (AimHit(out _)) return Done("refused:" + why, why);
        return Drop();
    }

    /// <summary>Lets go where the hand is: it falls, and its rest pose is written when it settles.</summary>
    public string Drop()
    {
        var b = HeldBody; var r = Registry;
        if (!b) return Done("refused:nothing held", "nothing held");
        string res = r.Move(Req("drop", b.instanceId), b.instanceId, KesarObjectLocation.Hand(characterId), KesarObjectLocation.Ground(b.transform.position, b.transform.rotation), characterId, "dropped");
        if (res.StartsWith("ok")) { HeldBody = null; b.Release(Vector3.zero, characterId, false, Now); }
        return Done(res);
    }

    // ------------------------------------------------------------------ throw

    /// <summary>F: throws what is held along the view, no faster than the tuning's speed or its impulse over the object's mass.</summary>
    public string Throw()
    {
        var b = HeldBody; var r = Registry;
        if (!b) return Done("refused:nothing held", "nothing held");
        if (!r.Authority()) return Done("refused:waiting for the host", "waiting for the host");
        var d = b.Def;
        if (d != null && !d.throwable) return Done("refused:can't throw that", $"The {d.name} can't be thrown.");
        float speed = Mathf.Min(T.throw_speed_m_s, T.throw_impulse_max_ns / Mathf.Max(0.05f, b.Body.mass));
        string res = r.Move(Req("throw", b.instanceId), b.instanceId, KesarObjectLocation.Hand(characterId), KesarObjectLocation.Ground(b.transform.position, b.transform.rotation), characterId, "thrown");
        if (res.StartsWith("ok")) { HeldBody = null; b.Release(eye.forward * speed, characterId, true, Now); }
        return Done(res);
    }

    // ------------------------------------------------------------------ put back

    /// <summary>R: returns what is held to the place it was taken from (its storage slot or its spot on the ground), with the same
    /// checks as placing there: within reach, nothing in between, storage open and the player's, the spot free.</summary>
    public string PutBack()
    {
        var b = HeldBody; var r = Registry;
        if (!b) return Done("refused:nothing held", "nothing held");
        if (!r.Authority()) return Done("refused:waiting for the host", "waiting for the host");
        var rec = r.Get(b.instanceId);
        var from = rec.from;
        if (from.place != KesarPlace.Ground && from.place != KesarPlace.Container) return Done("refused:nowhere to put it back", "It has nowhere to go back to here.");
        Vector3 pos = from.UnityPosition; Quaternion rot = from.Rotation;
        if (from.place == KesarPlace.Container)
        {
            string w = r.WhyNotStore(b.instanceId, from.holder, from.slot, characterId);
            // the doors in the scene decide whether it is open: sync the one around the spot first
            var c = KesarContainer.Around(pos);
            if (c && c.StorageId == from.holder) { c.Sync(r); w = r.WhyNotStore(b.instanceId, from.holder, from.slot, characterId); pos = c.SlotPosition(from.slot, b.Def != null ? b.Def.Size.y : 0.1f); }
            if (w.Length > 0) return Done("refused:" + w, w);
        }
        else if (!Room(b, pos, rot)) return Done("refused:its place is taken", "Its place is taken.");
        if (Vector3.Distance(eye.position, pos) > T.reach_m) return Done("refused:out of reach", "Too far from where it was.");
        if (Blocked(pos, null)) return Done("refused:blocked", "blocked");
        var to = from.place == KesarPlace.Container ? KesarObjectLocation.InStorage(from.holder, from.slot).WithPose(pos, rot) : KesarObjectLocation.Ground(pos, rot);
        string res = r.Move(Req("putback", b.instanceId), b.instanceId, KesarObjectLocation.Hand(characterId), to, characterId, "put back");
        if (res.StartsWith("ok")) { HeldBody = null; b.SetDown(pos, rot); }
        return Done(res);
    }

    // ------------------------------------------------------------------ the step

    /// <summary>One physics step: the held object follows the hand point; snagged too far behind (a wall between), it is dropped.</summary>
    public void Step(float dt)
    {
        var b = HeldBody;
        if (!b) return;
        if (Registry.Get(b.instanceId)?.at.place != KesarPlace.Hand) { HeldBody = null; return; }   // the authority moved it elsewhere
        var target = eye.position + eye.forward * T.hold_distance_m - eye.up * T.hold_drop_m;
        float miss = b.Steer(target, T.hold_gain);
        if (miss > T.hold_break_m || Blocked(b.Body.worldCenterOfMass, null) && miss > T.hold_break_m * 0.5f) Drop();
    }

    /// <summary>The prompt line's words for what G would do now.</summary>
    public string Describe()
    {
        if (HeldBody)
        {
            string n = HeldBody.Def?.name ?? "it";
            return PlaceTarget(out var to, out _, out _, out string why) ? (to.place == KesarPlace.Container ? $"Put {n} in the {Registry.Storage(to.holder)?.Noun}" : $"Place {n}") : AimHit(out _) ? why : $"Drop {n}";
        }
        var b = Aimed();
        if (!b) return "";
        string w = WhyNotGrab(b);
        return w.Length == 0 ? $"Pick up {b.Def?.name}" : w;
    }
}
