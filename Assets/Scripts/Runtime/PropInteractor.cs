using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The physics prototype's hands and feet, on the stand-in player (<see cref="WalkthroughController"/>). Every blow goes
/// through <see cref="WorldHit.Send"/> with the game's own punch and kick impulses, so props answer exactly as they will to
/// the real melee and to rounds. Keyboard alternatives for everything (his touchpad: no hold-and-move): J or a click
/// punches, K kicks (low), G grabs a light prop and drops it, F throws what is held, E opens doors or a laptop lid.
/// Walking into a prop pushes it, by the player's speed and against its mass. Holds no static state.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PropInteractor : MonoBehaviour
{
    [Header("Reach")]
    [Tooltip("How far a punch, grab or interaction reaches from the eye, metres.")]
    public float reach = 2.2f;
    [Tooltip("Seconds between blows.")]
    public float cooldown = 0.35f;

    [Header("Push and carry")]
    [Tooltip("Push force when walking into a prop, newtons; heavy props barely move.")]
    public float pushForce = 260f;
    [Tooltip("Heaviest prop that can be carried, kg.")]
    public float carryMax = 6f;
    [Tooltip("Throw speed, metres a second.")]
    public float throwSpeed = 7f;

    [Tooltip("The camera (eye); found among the children when empty.")]
    public Transform eye;

    // An inspection scene can drive the same hands with its own UI and bindings.
    [System.NonSerialized] public bool externalInput;
    public PhysicsProp HeldProp => _held;
    public void ToggleCarry()
    {
        if (_held) Drop(Vector3.zero);
        else Grab();
    }
    public void ReleaseHeld(bool toss = false)
    {
        if (_held) Drop(toss ? eye.forward * throwSpeed : Vector3.zero);
    }

    PhysicsProp _held;
    float _nextBlow;
    CharacterController _cc;

    void Start()
    {
        _cc = GetComponent<CharacterController>();
        if (!eye) { var c = GetComponentInChildren<Camera>(); eye = c ? c.transform : transform; }
    }

    void Update()
    {
        if (externalInput) return;
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (kb == null) return;
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        if (Time.time >= _nextBlow)
        {
            if (kb.jKey.wasPressedThisFrame || (locked && mouse != null && mouse.leftButton.wasPressedThisFrame)) Blow(WorldHitKind.Punch, WorldHit.PunchImpulse, 0f);
            else if (kb.kKey.wasPressedThisFrame || (locked && mouse != null && mouse.rightButton.wasPressedThisFrame)) Blow(WorldHitKind.Kick, WorldHit.KickImpulse, 25f);
        }
        if (kb.gKey.wasPressedThisFrame) ToggleCarry();
        if (kb.fKey.wasPressedThisFrame) ReleaseHeld(true);
        if (kb.eKey.wasPressedThisFrame && Ray(out var hit) && hit.collider.GetComponentInParent<PhysicsProp>() is PhysicsProp p) p.ToggleInteract();
    }

    void FixedUpdate()
    {
        if (!_held) return;
        if (_held.Broken) { Drop(Vector3.zero); return; }
        var target = eye.position + eye.forward * 0.9f - eye.up * 0.15f;
        _held.Body.linearVelocity = (target - _held.Body.worldCenterOfMass) * 12f;
        _held.Body.angularVelocity *= 0.8f;
    }

    bool Ray(out RaycastHit hit, float down = 0f)
    {
        var dir = Quaternion.AngleAxis(down, eye.right) * eye.forward;
        foreach (var h in Physics.RaycastAll(eye.position, dir, reach, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            hit = h;
            foreach (var o in Physics.RaycastAll(eye.position, dir, h.distance, ~0, QueryTriggerInteraction.Ignore))
                if (o.distance < hit.distance && !o.collider.transform.IsChildOf(transform)) hit = o;
            return true;
        }
        hit = default; return false;
    }

    void Blow(WorldHitKind kind, float impulse, float down)
    {
        if (!Ray(out var hit, down)) return;
        _nextBlow = Time.time + cooldown;
        var dir = (hit.point - eye.position).normalized;
        WorldHit.Send(hit.collider, new WorldHitInfo { kind = kind, point = hit.point, normal = hit.normal, direction = dir, impulse = impulse, source = gameObject });
    }

    void Grab()
    {
        if (!Ray(out var hit) || !(hit.collider.GetComponentInParent<PhysicsProp>() is PhysicsProp p)) return;
        if (p.Mounted || p.Broken || p.spec.mass > carryMax) { PropWorld.Log($"{p.propId}: too heavy or fixed to carry"); return; }
        p.Wake();
        if (!p.IsAwake) return;
        _held = p; p.Held = true; p.Body.useGravity = false;
    }

    void Drop(Vector3 velocity)
    {
        if (!_held) return;
        _held.Held = false; _held.Body.useGravity = true;
        if (velocity != Vector3.zero) _held.Body.linearVelocity = velocity;
        _held = null;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var p = hit.collider.GetComponentInParent<PhysicsProp>();
        if (!p || p == _held || p.Mounted) return;
        float speed = new Vector3(_cc.velocity.x, 0f, _cc.velocity.z).magnitude;
        if (speed < 0.3f) return;
        p.Wake();
        if (p.IsAwake) p.Body.AddForceAtPosition(new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z) * pushForce * Mathf.Clamp01(speed / 4f), hit.point, ForceMode.Force);
    }
}
