using UnityEngine;

/// <summary>What struck a body in Kesar (NPC-009 only: combat, thrown objects, vehicles, blasts, falls). Appended to, never reordered.</summary>
/// Ordinary body contact (NPC-008: bumps, shoulders, a sprint's stagger or fall) is not here: it is lane B's (KesarPeopleContact), which
/// shares only the reaction timeline through <see cref="KesarHitTarget.PlayContactReaction"/> (keeper ruling 2026-12-24).
public enum KesarHitKind : byte
{
    Bullet,
    Punch,
    Kick,
    /// <summary>A swung object or a melee weapon.</summary>
    MeleeWeapon,
    /// <summary>A thrown physical object (lane E1): damage only above the force threshold (NPC-009).</summary>
    Thrown,
    /// <summary>A vehicle (lane F, lane A's car): damage by impact speed (NPC-009).</summary>
    Vehicle,
    Blast,
    /// <summary>Landing hard after a fall or a throw.</summary>
    Fall,
}

/// <summary>Who a body is, for the rules that differ (FEAR-003: police and players never flee).</summary>
public enum KesarBodyRole : byte { Civilian, Police, Player }

/// <summary>
/// One blow to a body, the same for every source (lane G's shared impact event; lanes E1 and F raise it too, see
/// Docs/direction/g/OVERLAP_WITH_A.md). The caller fills what it knows; <see cref="KesarCombatRules.Decide"/> fills
/// <see cref="damage"/> and <see cref="deliberate"/> (a caller's damage is kept only for Bullet and Blast).
/// </summary>
public struct KesarHitEvent
{
    public KesarHitKind kind;
    /// <summary>Who did it: the player, an NPC, a vehicle's driver or the vehicle; null for the world.</summary>
    public GameObject instigator;
    /// <summary>The collider struck (a hitbox, a citizen's capsule, a prop). Either this or <see cref="target"/>.</summary>
    public Collider collider;
    /// <summary>The body struck, when the caller already knows it.</summary>
    public KesarHitTarget target;
    public Vector3 point;
    /// <summary>Which way the blow travels (from the attacker into the body).</summary>
    public Vector3 direction;
    /// <summary>The push, N s.</summary>
    public float impulse;
    /// <summary>Closing speed, m/s (vehicles, falls, thrown).</summary>
    public float speed;
    /// <summary>The thrown object's mass, kg.</summary>
    public float mass;
    public float damage;
    /// <summary>Which attack (<see cref="DamageAttacks.Next"/>): given by the router when the caller has none. One attack hurts a body once.</summary>
    public uint attack;
    public BodyPart part;
    public bool heavy;
    /// <summary>Filled by the rules: deliberate combat or an injury with an instigator, which the crime owner may record (LAW rules).</summary>
    public bool deliberate;
}

/// <summary>What a blow came to.</summary>
public struct KesarHitResult
{
    /// <summary>Health actually taken (0 for a slow nudge, a light throw, a corpse).</summary>
    public float dealt;
    public bool harmful, defeated, reachedBody, reachedWorld;
    public KesarHitDirection from;
    public KesarHitSeverity severity;
}

/// <summary>
/// The one way a blow reaches a Kesar body (lane G). Stages, each with one owner: the rules (<see cref="KesarCombatRules"/>,
/// NPC-008/NPC-009), the world (<see cref="WorldHit"/> for anything that is not a body), health (the desert
/// <see cref="Hitbox"/>/<see cref="Health"/>, unchanged: a limb hit never kills), the body's reaction
/// (<see cref="KesarHitTarget"/>), then the listeners (<see cref="Raised"/>: fear, the crime owner, persistence, sound).
/// Gunfire and blasts that reach <see cref="Health"/> through the desert code arrive at the same stages through the target's
/// <see cref="Health.Damaged"/> handler, so every blow is one event. Host only (<see cref="NetSession.IsAuthority"/>).
/// Allocates nothing per blow.
/// </summary>
public static class KesarHits
{
    public delegate void RaisedHandler(in KesarHitEvent hit, in KesarHitResult result);

    /// <summary>Every blow that reached a body, after its reaction. Listeners never change it.</summary>
    public static event RaisedHandler Raised;

    /// <summary>The clock the reactions run on: Time.time, or a check's own.</summary>
    public static float Now => NowOverride >= 0f ? NowOverride : Time.time;
    /// <summary>For the checks: a fixed clock while not negative.</summary>
    public static float NowOverride = -1f;
    /// <summary>For the checks: run as the host without a network (the default).</summary>
    public static bool ForceAuthority;
    /// <summary>Blows raised, and blows refused (not the host, nothing struck).</summary>
    public static int Count, Refused;

    /// <summary>The blow in flight, while its damage passes through <see cref="Health"/> (so the target's Damaged handler knows it).</summary>
    internal static bool Routing;
    internal static KesarHitEvent Current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Raised = null; NowOverride = -1f; ForceAuthority = false; Count = Refused = 0; Routing = false; Current = default; }

    /// <summary>Raises a blow. The event is completed in place (damage, deliberate). Returns what it came to.</summary>
    public static KesarHitResult Raise(ref KesarHitEvent e)
    {
        var result = new KesarHitResult();
        if (!ForceAuthority && !NetSession.IsAuthority) { Refused++; return result; }
        var target = e.target != null ? e.target : e.collider != null ? e.collider.GetComponentInParent<KesarHitTarget>() : null;
        if (e.direction.sqrMagnitude < 1e-6f && target != null && e.instigator != null) e.direction = target.transform.position - e.instigator.transform.position;
        if (e.direction.sqrMagnitude > 1e-6f) e.direction.Normalize();
        if (e.attack == 0) e.attack = DamageAttacks.Next();

        if (target == null)
        {
            // Not a body: the world answers as it always has (doors, glass, bins, loose props).
            if (e.collider != null)
            {
                KesarCombatRules.Decide(ref e, false);
                result.reachedWorld = WorldHit.Send(e.collider, new WorldHitInfo { kind = WorldKind(e.kind), point = e.point, normal = -e.direction, direction = e.direction, impulse = e.impulse, source = e.instigator });
            }
            if (!result.reachedWorld) Refused++;
            return result;
        }
        e.target = target;
        KesarCombatRules.Decide(ref e, target.role == KesarBodyRole.Player);
        Count++;
        result.reachedBody = true;

        var health = target.Health;
        if (e.damage > 0f && health != null && !health.IsDead)
        {
            var info = new DamageInfo(e.damage, e.point, -e.direction, e.direction, e.instigator)
            {
                fromMelee = e.kind == KesarHitKind.Punch || e.kind == KesarHitKind.Kick || e.kind == KesarHitKind.MeleeWeapon || e.kind == KesarHitKind.Vehicle || e.kind == KesarHitKind.Thrown,
                fromBlast = e.kind == KesarHitKind.Blast,
                heavy = e.heavy,
                part = e.part,
                attack = e.attack,
            };
            Routing = true; Current = e;
            try
            {
                // Through the hitbox when there is one: its part, its multiplier and the limb cap (a limb hit never kills).
                Hitbox hitbox = null;   // TryGetComponent: GetComponent of a missing component allocates in the editor
                if (e.collider != null && e.collider.TryGetComponent(out hitbox) && hitbox.owner == health) { var r = hitbox.Receive(info); result.dealt = r.amount; e.part = r.part; }
                else result.dealt = health.ApplyDamage(info);
            }
            finally { Routing = false; }
        }
        result.harmful = result.dealt > 0f;
        result.defeated = health != null && health.IsDead;
        target.React(in e, ref result);
        Finish(in e, in result);
        return result;
    }

    /// <summary>The listeners' stage, shared with the target's own path for desert damage (bullets, blasts).</summary>
    internal static void Finish(in KesarHitEvent e, in KesarHitResult result)
    {
        // A deliberate harmful blow is heard (a cry, a body falling): NoiseKind.Violence. A shot already made its own Gunfire.
        if (result.harmful && e.deliberate && e.kind != KesarHitKind.Bullet && e.kind != KesarHitKind.Blast)
            NoiseSystem.Emit(e.point, KesarCombatRules.Current.damage.violence_noise_m, NoiseKind.Violence, e.instigator);
        Raised?.Invoke(in e, in result);
    }

    static WorldHitKind WorldKind(KesarHitKind k) => k switch
    {
        KesarHitKind.Bullet => WorldHitKind.Bullet,
        KesarHitKind.Punch => WorldHitKind.Punch,
        KesarHitKind.Kick or KesarHitKind.MeleeWeapon => WorldHitKind.Kick,
        KesarHitKind.Blast => WorldHitKind.Blast,
        _ => WorldHitKind.Body,
    };
}
