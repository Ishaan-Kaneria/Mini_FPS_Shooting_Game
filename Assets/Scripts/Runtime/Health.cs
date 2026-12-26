using System;
using UnityEngine;

/// <summary>
/// Which part of a body a hit landed on. Stamped onto the hit by the <see cref="Hitbox"/>
/// it went through, so a wound, a limp, a disarm or a dropped-like-a-stone headshot can
/// all be decided from the one damage event. Anything with no hitboxes -- a blast, a
/// fall, a kill volume -- reports <see cref="Torso"/>, which is the part that changes
/// nothing about how the body carries on.
///
/// Appended to, never reordered: the values are serialized on every hitbox.
/// </summary>
public enum BodyPart
{
    /// <summary>The chest and upper back. Also anything with no hitbox.</summary>
    Torso,
    Head,
    /// <summary>The upper arm (and, on a body without finer parts, the whole arm).</summary>
    LeftArm,
    RightArm,
    /// <summary>The thigh (and, on a body without finer parts, the whole leg).</summary>
    LeftLeg,
    RightLeg,
    Neck,
    /// <summary>The belly and the hips.</summary>
    LowerTorso,
    LeftForearm,
    RightForearm,
    LeftShin,
    RightShin,
}

/// <summary>
/// What a fine body part counts as for the wound rules: a forearm is an arm, a shin is a
/// leg, the neck and the belly are the torso. The reactions read the fine part (a shot to
/// the shin buckles the knee, not the hip); the limp, the crawl and the dropped rifle read
/// the limb, so a body with twelve hitboxes and one with six play by the same rules.
/// Generic on purpose: a creature's skeleton maps its own bones onto the same parts.
/// </summary>
public static class BodyParts
{
    public static BodyPart Limb(BodyPart part) => part switch
    {
        BodyPart.Neck => BodyPart.Torso,
        BodyPart.LowerTorso => BodyPart.Torso,
        BodyPart.LeftForearm => BodyPart.LeftArm,
        BodyPart.RightForearm => BodyPart.RightArm,
        BodyPart.LeftShin => BodyPart.LeftLeg,
        BodyPart.RightShin => BodyPart.RightLeg,
        _ => part,
    };

    public static bool IsLeg(BodyPart part) { var l = Limb(part); return l == BodyPart.LeftLeg || l == BodyPart.RightLeg; }
    public static bool IsArm(BodyPart part) { var l = Limb(part); return l == BodyPart.LeftArm || l == BodyPart.RightArm; }
}

/// <summary>Decides whether and how much a blow hurts, before <see cref="Health"/> changes. False refuses it (nothing happens).</summary>
public interface IDamageGate { bool Admit(Health health, ref DamageInfo info); }

/// <summary>
/// The attacks one body has taken, so that one attack hurts it once (Ishaan 2026-12-26): keyed by the source, the attack number and
/// the body's lifetime (a reused body is someone new). Another attack, another source or another lifetime is always admitted.
/// Entries are kept <see cref="KeepSeconds"/> (an attack number is unique; the time bounds only the per-frame fallback for sources
/// that give none). Fixed size, allocates nothing per blow. Plain class: the quick tests drive it directly.
/// </summary>
public sealed class DamageLedger
{
    public const float KeepSeconds = 2f;
    struct Entry { public int source; public uint attack, lifetime; public float at; public bool used; }
    readonly Entry[] _e; int _next;
    public int Repeats { get; private set; }
    public DamageLedger(int size = 32) { _e = new Entry[System.Math.Max(4, size)]; }

    /// <summary>True the first time this (source, attack, lifetime) is offered within the keep time; false for a repeat.</summary>
    public bool Take(int source, uint attack, uint lifetime, float now)
    {
        for (int i = 0; i < _e.Length; i++)
        {
            ref var x = ref _e[i];
            if (x.used && x.attack == attack && x.source == source && x.lifetime == lifetime && now - x.at < KeepSeconds) { Repeats++; return false; }
        }
        _e[_next] = new Entry { source = source, attack = attack, lifetime = lifetime, at = now, used = true }; _next = (_next + 1) % _e.Length;
        return true;
    }

    public void Clear() { System.Array.Clear(_e, 0, _e.Length); _next = 0; }
}

/// <summary>Attack numbers for <see cref="DamageInfo.attack"/>: unique for the session, never 0.</summary>
public static class DamageAttacks
{
    static uint _next;
    public static uint Next() { if (++_next == 0) _next = 1; return _next; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { _next = 0; }
}

/// <summary>
/// Everything a damage event carries. Passed by value so callers can safely
/// mutate a copy (hitboxes multiply the amount before forwarding it on).
///
/// Serializable so that a field holding one survives a mid-play domain reload.
/// Without the attribute Unity's reload backup drops it while the plain bool
/// beside it survives, which is the asymmetry CLAUDE.md warns about:
/// RagdollController kept _hasLastHit and lost _lastHit, then shoved the bone
/// nearest the world origin with a force of nothing.
/// </summary>
[Serializable]
public struct DamageInfo
{
    public float amount;
    /// <summary>
    /// Which attack this is (one trigger pull's pellet, one swing, one blast, one car's contact with one person), from
    /// <see cref="DamageAttacks.Next"/>; 0 when the source gave none. A gate (<see cref="IDamageGate"/>) uses it with the source and the
    /// target's lifetime so one attack never hurts the same body twice (Ishaan 2026-12-26). Never saved: a number for one hit only, and
    /// left out of the saved layout so a built player's scenes read as before.
    /// </summary>
    [NonSerialized] public uint attack;
    public Vector3 point;
    public Vector3 normal;
    public Vector3 direction;
    public GameObject source;
    public bool isHeadshot;

    /// <summary>
    /// A blast did this, not a bullet.
    ///
    /// Explicit rather than inferred from <see cref="source"/>, which is the *attacker* --
    /// the player either way -- so there is nothing on it to tell the two apart.
    /// </summary>
    public bool fromBlast;

    /// <summary>A fist did this. Deaths read it: a punch spins a body, a round does not.</summary>
    public bool fromMelee;

    /// <summary>A heavy round (WeaponData.DamageClass.Heavy, inside its heavy range) or a blast: what can take a limb off.</summary>
    public bool heavy;

    /// <summary>Where it landed, from the hitbox. <see cref="BodyPart.Torso"/> when no hitbox was involved.</summary>
    public BodyPart part;

    /// <summary>
    /// Set by a hitbox on an arm or a leg: the hit lands in full on the limb (wounds, pain,
    /// blood, the hit marker all see <see cref="amount"/>), but only <see cref="coreCap"/>
    /// of it comes off the shield and health. That is how a limb shot hurts without ever
    /// killing (EnemyWounds.CoreCapFor). Off for everything else, so a hit made anywhere
    /// with no hitbox is whole.
    /// </summary>
    /// <summary>A wound bleeding on (EnemyNeckWound), not a new blow: no spray, no flinch, no cry.</summary>
    public bool bleed;

    public bool coreCapped;

    /// <summary>The most this hit may take off shield and health together, when <see cref="coreCapped"/>.</summary>
    public float coreCap;

    public DamageInfo(float amount, Vector3 point, Vector3 normal, Vector3 direction, GameObject source)
    {
        this.amount = amount;
        this.attack = 0;
        this.point = point;
        this.normal = normal;
        this.direction = direction;
        this.source = source;
        this.isHeadshot = false;
        this.fromBlast = false;
        this.fromMelee = false;
        this.heavy = false;
        this.part = BodyPart.Torso;
        this.bleed = false;
        this.coreCapped = false;
        this.coreCap = 0f;
    }
}

/// <summary>
/// Hit points for anything that can be shot, in two layers: a shield that soaks
/// damage first and comes back quickly, and health underneath that comes back
/// slowly or not at all.
///
/// The two-layer split is what makes a fight readable. Shields let the player
/// trade a mistake for positioning instead of a run, and on an enemy they read
/// as armour you have to break before the kill starts counting.
/// </summary>
[DisallowMultipleComponent]
public class Health : MonoBehaviour
{
    [Header("Pool")]
    public float maxHealth = 100f;

    [Header("Shield")]
    [Tooltip("Soaks damage before health does. Leave at 0 for a plain health bar. " +
             "On the player this is the recoverable layer; on an elite it is armour.")]
    public float maxShield;

    [Tooltip("Quiet seconds before the shield starts refilling. Keep this shorter " +
             "than the health delay -- the shield is the layer you are meant to get back.")]
    public float shieldRegenDelay = 3.5f;
    public float shieldRegenPerSecond = 24f;

    [Header("Regeneration")]
    public bool regenerates;
    public float regenDelay = 5f;
    public float regenPerSecond = 15f;

    [Header("Damage Rules")]
    [Tooltip("Seconds of immunity after a hit lands. A crowd of melee enemies would " +
             "otherwise chain-hit you to death in one second with no window to react. " +
             "Leave at 0 on enemies so shooting fast is never wasted.")]
    [Min(0f)] public float invulnerabilityWindow;

    [Header("Death")]
    public bool destroyOnDeath = true;
    public float destroyDelay;

    public float Current { get; private set; }
    public float Shield { get; private set; }
    public bool IsDead { get; private set; }

    public float Normalized => maxHealth <= 0f ? 0f : Mathf.Clamp01(Current / maxHealth);
    public float ShieldNormalized => maxShield <= 0f ? 0f : Mathf.Clamp01(Shield / maxShield);

    /// <summary>Health plus shield over the same total. What a single combined bar should show.</summary>
    public float TotalNormalized
    {
        get
        {
            float total = maxHealth + maxShield;
            return total <= 0f ? 0f : Mathf.Clamp01((Current + Shield) / total);
        }
    }

    public bool IsFull => Current >= maxHealth && Shield >= maxShield;
    public float LastDamageTime { get; private set; } = -9999f;

    /// <summary>
    /// The hit that landed most recently. Read it from a Died handler to find out
    /// what actually finished this thing off -- headshot, source, direction.
    /// </summary>
    public DamageInfo LastDamage { get; private set; }

    public bool IsInvulnerable => invulnerabilityWindow > 0f &&
                                  Time.time - LastDamageTime < invulnerabilityWindow;

    /// <summary>Raised before death is evaluated. Second arg is the post-multiplier hit.</summary>
    public event Action<Health, DamageInfo> Damaged;

    /// <summary>The damage decision for this body, consulted before every change to its health; null for arena bodies.</summary>
    [NonSerialized] public IDamageGate gate;
    public event Action<Health> Died;
    public event Action<Health> Changed;

    /// <summary>Fires the frame the shield hits zero. Worth a distinct sound and flash.</summary>
    public event Action<Health> ShieldBroken;

    public event Action<Health, float> Healed;

    void Awake() => ResetHealth();

    void Update()
    {
        if (IsDead) return;

        bool changed = false;
        float quiet = Time.time - LastDamageTime;

        if (maxShield > 0f && Shield < maxShield && quiet >= shieldRegenDelay)
        {
            Shield = Mathf.Min(maxShield, Shield + shieldRegenPerSecond * Time.deltaTime);
            changed = true;
        }

        if (regenerates && Current < maxHealth && quiet >= regenDelay)
        {
            Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
            changed = true;
        }

        if (changed) Changed?.Invoke(this);
    }

    /// <summary>Physical impacts received after death, used by corpse visuals.</summary>
    public event System.Action<Health, DamageInfo> CorpseHit;

    /// <summary>
    /// Applies a hit across shield then health. Returns the damage dealt -- the full
    /// amount when it lands (a shield absorbs damage, it does not reduce it) and zero
    /// when immunity or death swallowed the hit entirely. A capped hit (a limb shot, see
    /// <see cref="DamageInfo.coreCapped"/>) still reports and raises Damaged with its full
    /// amount; only the share it is allowed comes off the pools.
    /// </summary>
    public float ApplyDamage(DamageInfo info)
    {
        if (info.amount <= 0f) return 0f;
        if (IsDead)
        {
            if (!info.bleed) CorpseHit?.Invoke(this, info);
            return 0f;
        }
        if (IsInvulnerable) return 0f;
        // The one decision before health changes, where a body has one (Kesar's, KesarHitTarget): it may refuse a repeat of an attack
        // already taken and sets the amount by its rules. No gate (every arena body): exactly as before.
        if (gate != null && !gate.Admit(this, ref info)) return 0f;
        if (info.amount <= 0f) return 0f;

        float remaining = info.coreCapped ? Mathf.Clamp(info.coreCap, 0f, info.amount) : info.amount;
        bool hadShield = Shield > 0f;

        if (Shield > 0f)
        {
            float absorbed = Mathf.Min(Shield, remaining);
            Shield -= absorbed;
            remaining -= absorbed;
        }

        Current -= remaining;

        LastDamageTime = Time.time;
        LastDamage = info;

        if (hadShield && Shield <= 0f) ShieldBroken?.Invoke(this);

        Damaged?.Invoke(this, info);
        Changed?.Invoke(this);

        if (Current <= 0f) Kill(info);
        return info.amount;
    }

    /// <summary>Convenience for melee / environmental damage with no hit geometry.</summary>
    public float ApplyDamage(float amount, GameObject source = null)
        => ApplyDamage(new DamageInfo(amount, transform.position, Vector3.up, Vector3.zero, source));

    /// <summary>Returns the health actually restored, so a pickup can refuse to be wasted.</summary>
    public float Heal(float amount)
    {
        if (IsDead || amount <= 0f) return 0f;

        float before = Current;
        Current = Mathf.Min(maxHealth, Current + amount);

        float gained = Current - before;
        if (gained <= 0f) return 0f;

        Changed?.Invoke(this);
        Healed?.Invoke(this, gained);
        return gained;
    }

    /// <summary>Tops the shield straight back up, bypassing the regen delay.</summary>
    public float RestoreShield(float amount)
    {
        if (IsDead || amount <= 0f || maxShield <= 0f) return 0f;

        float before = Shield;
        Shield = Mathf.Min(maxShield, Shield + amount);

        float gained = Shield - before;
        if (gained > 0f) Changed?.Invoke(this);
        return gained;
    }

    public void Kill(DamageInfo info = default)
    {
        if (IsDead) return;

        IsDead = true;
        Current = 0f;
        Shield = 0f;

        if (info.amount > 0f) LastDamage = info;

        Changed?.Invoke(this);
        Died?.Invoke(this);

        if (destroyOnDeath) Destroy(gameObject, destroyDelay);
    }

    /// <summary>
    /// Resizes the pool and optionally refills it. The LevelManager uses this to make
    /// later levels tougher: Awake has already run on a freshly spawned enemy, so
    /// raising maxHealth alone would leave it sitting at the old value.
    /// </summary>
    public void SetMaxHealth(float value, bool refill = true)
    {
        maxHealth = Mathf.Max(1f, value);
        if (refill) Current = maxHealth;
        else Current = Mathf.Min(Current, maxHealth);

        Changed?.Invoke(this);
    }

    public void SetMaxShield(float value, bool refill = true)
    {
        maxShield = Mathf.Max(0f, value);
        if (refill) Shield = maxShield;
        else Shield = Mathf.Min(Shield, maxShield);

        Changed?.Invoke(this);
    }

    /// <summary>Back to full, alive, with the damage clock cleared.</summary>
    public void ResetHealth()
    {
        IsDead = false;
        Current = maxHealth;
        Shield = maxShield;
        LastDamageTime = -9999f;
        Changed?.Invoke(this);
    }
}
