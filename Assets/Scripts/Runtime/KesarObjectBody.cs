using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The physical body of one object instance: a rigidbody and its colliders, nothing else. The truth about the object (its id, where
/// it is, who owns it) is in <see cref="KesarObjectRegistry"/>; how it looks is a separate child made by <see cref="VisualFactory"/>
/// (none in headless runs), whose colliders are removed, so physics never depends on rendering and rendering can be swapped, culled
/// or streamed on its own. At rest it is kinematic and costs the physics nothing (as LooseProp and PhysicsProp); a hand, a throw,
/// a knock wakes it, and once it has settled it rests again and writes its pose to the registry (true coordinates, so an origin
/// shift changes nothing recorded). A PhysicsProp on the same object keeps its own damage; this only adds identity and the hand.
/// The body lookup used by the impact events is cleared on subsystem registration.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class KesarObjectBody : MonoBehaviour
{
    [Tooltip("The instance id (I-<world>-<n>); the registry's record is the truth.")]
    public string instanceId;
    [Tooltip("The definition id (KesarObjects.json).")]
    public string defId;

    /// <summary>Makes the look of an object (a child with renderers only), or null for none. Set by the scene; tests leave it empty.</summary>
    public static System.Func<KesarObjectDef, GameObject> VisualFactory;

    static readonly Dictionary<EntityId, KesarObjectBody> _byBody = new Dictionary<EntityId, KesarObjectBody>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _byBody.Clear(); VisualFactory = null; }

    /// <summary>The body behind a rigidbody's entity id (impact events), or null.</summary>
    public static KesarObjectBody ByBodyId(EntityId id) => _byBody.TryGetValue(id, out var b) && b ? b : null;

    Rigidbody _body;
    public Rigidbody Body => _body ? _body : (_body = GetComponent<Rigidbody>());
    public KesarObjectDef Def => KesarObjectCatalog.Def(defId);
    PhysicsProp _prop; bool _propLooked;
    PhysicsProp Prop { get { if (!_propLooked) { _prop = GetComponent<PhysicsProp>(); _propLooked = true; } return _prop; } }

    public bool Held { get; private set; }
    /// <summary>Who threw or dropped it, while that still counts (impact events name them).</summary>
    public string ReleasedBy { get; private set; } = "";
    public bool Thrown { get; private set; }
    public float ReleasedAt { get; private set; } = -100f;
    public float LastImpactAt { get; set; } = -100f;
    public bool Resting => Body.isKinematic && !Held;
    float _slowFor;

    /// <summary>A body for an instance, with no renderer: a box of the definition's size and mass, at a Unity position. The look,
    /// when a factory is set, is a child without colliders.</summary>
    public static KesarObjectBody Spawn(string instanceId, KesarObjectDef def, Vector3 position, Quaternion rotation, Transform parent = null)
    {
        var go = new GameObject($"OBJ_{instanceId}");
        if (parent) go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(position, rotation);
        var box = go.AddComponent<BoxCollider>(); box.size = def.Size;
        go.AddComponent<Rigidbody>();
        var b = go.AddComponent<KesarObjectBody>();
        b.instanceId = instanceId; b.defId = def.id;
        b.Configure();
        var look = VisualFactory != null ? VisualFactory(def) : null;
        if (look)
        {
            foreach (var c in look.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            look.transform.SetParent(go.transform, false);
        }
        return b;
    }

    /// <summary>Mass from the definition, contacts reported (for <see cref="KesarObjectImpacts"/>), asleep.</summary>
    public void Configure()
    {
        var d = Def;
        if (d != null && !Prop) Body.mass = Mathf.Max(0.01f, d.mass_kg);
        foreach (var c in GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) c.providesContacts = true;
        Body.interpolation = RigidbodyInterpolation.None;
        Body.isKinematic = true;
        Body.useGravity = true;
        _byBody[Body.GetEntityId()] = this;
        KesarObjectImpacts.Hook();
    }

    void OnDestroy() { if (_body) _byBody.Remove(_body.GetEntityId()); }

    public void Wake()
    {
        if (!Body.isKinematic) return;
        Body.isKinematic = false;
        Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        Body.interpolation = Application.isPlaying ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
        Body.WakeUp();
        _slowFor = 0f;
        if (Prop) Prop.Wake();
    }

    public void Rest()
    {
        if (Held) return;
        if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
        Body.interpolation = RigidbodyInterpolation.None;
        Body.isKinematic = true;
        Thrown = false; ReleasedBy = "";
    }

    /// <summary>Taken into a hand: awake, weightless, steered by the hand.</summary>
    public void BeginHold()
    {
        Wake();
        Held = true; Body.useGravity = false;
        Thrown = false; ReleasedBy = "";
        if (Prop) Prop.Held = true;
    }

    /// <summary>Let go with a velocity (zero: dropped), by whom, thrown or not.</summary>
    public void Release(Vector3 velocity, string by, bool thrown, float now)
    {
        Held = false; Body.useGravity = true;
        if (Prop) Prop.Held = false;
        Wake();
        Body.linearVelocity = velocity; Body.angularVelocity = Vector3.zero;
        ReleasedBy = by ?? ""; Thrown = thrown; ReleasedAt = now;
    }

    /// <summary>Set down at a pose and rested at once (placed, put back, put in storage).</summary>
    public void SetDown(Vector3 position, Quaternion rotation)
    {
        Held = false; Body.useGravity = true;
        if (Prop) Prop.Held = false;
        if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
        Body.isKinematic = true;
        transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
        Thrown = false; ReleasedBy = "";
    }

    /// <summary>Steers a held body toward a point (the hand's step). Returns how far it is from the point.</summary>
    public float Steer(Vector3 target, float gain)
    {
        var miss = target - Body.worldCenterOfMass;
        Body.linearVelocity = miss * gain;
        Body.angularVelocity *= 0.8f;
        return miss.magnitude;
    }

    /// <summary>One physics step's bookkeeping: a loose body that has been slow for the settle time rests and writes its pose (and
    /// region) to the registry. A thrown or dropped one stops counting as thrown after the tuning's time. True when it came to rest.</summary>
    public bool StepRest(float dt, float now, KesarObjectRegistry r)
    {
        if (Held || Body.isKinematic) return false;
        var h = KesarObjectCatalog.Hand; var imp = KesarObjectCatalog.Impact;
        if (now - ReleasedAt > imp.thrown_seconds) { Thrown = false; ReleasedBy = ""; }
        bool slow = Body.linearVelocity.magnitude < h.settle_speed_m_s && Body.angularVelocity.magnitude < h.settle_speed_m_s * 4f;
        _slowFor = slow ? _slowFor + dt : 0f;
        if (_slowFor < h.settle_seconds) return false;
        Rest();
        r?.NoteRest(instanceId, KesarObjectLocation.Ground(transform.position, transform.rotation));
        return true;
    }

    /// <summary>Its tile is about to unload: whatever it is doing, it stops where it is and the registry gets that pose, so nothing
    /// falls through a floor that is no longer there (design section 6).</summary>
    public void PrepareForUnload(KesarObjectRegistry r)
    {
        if (Held) return;
        Rest();
        r?.NoteRest(instanceId, KesarObjectLocation.Ground(transform.position, transform.rotation));
    }

    /// <summary>Whether a collider belongs to this body.</summary>
    public bool Owns(Collider c) => c && c.attachedRigidbody == Body;
}
