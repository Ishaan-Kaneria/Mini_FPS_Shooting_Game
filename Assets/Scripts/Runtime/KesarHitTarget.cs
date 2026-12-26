using System;
using UnityEngine;

/// <summary>
/// A Kesar body that can be struck (lane G): the player, a citizen or an officer. It binds the body's desert <see cref="Health"/>
/// (the one pool, unchanged), answers the world's blows (<see cref="IWorldHit"/>: the unchanged <see cref="MeleeStrike"/> punches
/// and kicks whatever is under the crosshair through it), turns damage that reached the Health some other way (a gun's round, a
/// blast) into the same <see cref="KesarHitEvent"/>, and keeps the body's reaction (<see cref="KesarReactionState"/>).
///
/// It moves and animates nothing itself: the body's owner (the walkers for a citizen, lane B; the player's motor and camera,
/// lane A) reads <see cref="CanMove"/>, <see cref="Phase"/> and <see cref="Clip"/>, or listens to <see cref="Reacted"/>.
/// Add with <see cref="Attach"/> so the pool is sized from data and never destroys a pooled body.
/// </summary>
[DisallowMultipleComponent]
public sealed class KesarHitTarget : MonoBehaviour, IWorldHit
{
    [Tooltip("Who this body is: civilian, police or player (FEAR-003: only civilians flee).")]
    public KesarBodyRole role = KesarBodyRole.Civilian;

    /// <summary>The desert Health on this body.</summary>
    public Health Health { get; private set; }

    KesarReactionState _state;
    /// <summary>The reaction timeline (created on demand: plain classes are never field-initialised, CLAUDE.md).</summary>
    public KesarReactionState State => _state ??= new KesarReactionState();
    public KesarReactionPhase Phase => State.Phase;
    public bool CanMove => State.CanMove;
    /// <summary>The existing clip for what the body is doing now; null: its own locomotion.</summary>
    public string Clip => State.Clip();

    /// <summary>The last blow and what it came to.</summary>
    public KesarHitEvent LastHit { get; private set; }
    public KesarHitResult LastResult { get; private set; }
    /// <summary>Blows taken (all kinds), and blows that hurt.</summary>
    public int Blows, Hurts;

    /// <summary>Raised when a blow changed what the body does (a new reaction), and when its phase moves on.</summary>
    public event Action<KesarHitTarget> Reacted, PhaseChanged;

    Action<Health, DamageInfo> _onDamaged;
    bool _bound;

    /// <summary>Adds (or finds) the target and its Health on <paramref name="body"/>, the pool sized from KesarCombat.json.</summary>
    public static KesarHitTarget Attach(GameObject body, KesarBodyRole role)
    {
        var h = body.GetComponent<Health>(); if (h == null) h = body.AddComponent<Health>();   // never ?? on a Unity object (the editor's fake null)
        h.destroyOnDeath = false;   // pooled walkers and the player are never destroyed by a defeat
        var hp = KesarCombatRules.Current.health;
        if (role == KesarBodyRole.Player) { h.regenerates = hp.player_regenerates; h.regenDelay = hp.player_regen_delay_s; h.regenPerSecond = hp.player_regen_per_s; }
        else h.regenerates = false;
        h.SetMaxHealth(KesarCombatRules.MaxHealthFor(role), true);
        var t = body.GetComponent<KesarHitTarget>(); if (t == null) t = body.AddComponent<KesarHitTarget>();
        t.role = role; t.Bind();
        return t;
    }

    void OnEnable() => Bind();
    void OnDisable() => Unbind();

    /// <summary>Hooks the Health and registers for fear. Idempotent (Attach calls it; edit-mode checks have no OnEnable).</summary>
    public void Bind()
    {
        if (_bound) return;
        Health = GetComponent<Health>();
        if (Health != null) { _onDamaged ??= OnDamaged; Health.Damaged += _onDamaged; }
        KesarCombatFear.Register(this);
        _bound = true;
    }

    public void Unbind()
    {
        if (!_bound) return;
        if (Health != null && _onDamaged != null) Health.Damaged -= _onDamaged;
        KesarCombatFear.Unregister(this);
        _bound = false;
    }

    void Update() { if (State.Tick(KesarHits.Now)) PhaseChanged?.Invoke(this); }

    /// <summary>For the checks and for owners that tick bodies themselves: moves the reaction on.</summary>
    public bool Tick(float now) { bool c = State.Tick(now); if (c) PhaseChanged?.Invoke(this); return c; }

    /// <summary>
    /// The one shared reaction timeline for ordinary contact (keeper ruling 2026-12-24): lane B's KesarPeopleContact decides the
    /// severity of a bump, a shoulder or a sprint's stagger or fall by its own rules (NPC-008) and calls this to play it, so the
    /// stagger and fall clips and the get-up timing are one function for both. No damage, no event, no fear, no noise, no crime:
    /// nothing but the body's reaction. <paramref name="travel"/> is the way the contact pushes the body. Defeat cannot come from here.
    /// </summary>
    public bool PlayContactReaction(KesarHitSeverity severity, Vector3 travel)
    {
        if (severity >= KesarHitSeverity.Defeated) severity = KesarHitSeverity.Fall;
        if (role == KesarBodyRole.Player && severity == KesarHitSeverity.Fall && !KesarCombatRules.Current.reaction.player_can_fall) severity = KesarHitSeverity.Stagger;
        bool changed = State.Hit(severity, KesarHitReaction.DirectionOf(transform.forward, travel), KesarHits.Now);
        if (changed) Reacted?.Invoke(this);
        return changed;
    }

    /// <summary>Back to full health, standing (a respawn, or a walker recycled by its owner).</summary>
    public void ResetForReuse()
    {
        if (Health != null) Health.ResetHealth();
        State.Revive(KesarHits.Now);
        Blows = Hurts = 0; LastHit = default; LastResult = default;
    }

    /// <summary>The reaction stage of the router (and of desert damage below). Fills the result's side and severity.</summary>
    internal void React(in KesarHitEvent e, ref KesarHitResult r)
    {
        Blows++; if (r.harmful) Hurts++;
        r.from = KesarHitReaction.DirectionOf(transform.forward, e.direction);
        r.severity = KesarHitReaction.SeverityOf(in e, in r, Health != null ? Health.maxHealth : 0f, role);
        LastHit = e; LastResult = r;
        if (State.Hit(r.severity, r.from, KesarHits.Now)) Reacted?.Invoke(this);
    }

    /// <summary>A gun's round or a blast reached the Health without the router (Weapon, Explosion): the same event, once.</summary>
    void OnDamaged(Health h, DamageInfo info)
    {
        if (KesarHits.Routing || info.bleed) return;
        if (!KesarHits.ForceAuthority && !NetSession.IsAuthority) return;
        var e = new KesarHitEvent
        {
            kind = info.fromBlast ? KesarHitKind.Blast : info.fromMelee ? KesarHitKind.MeleeWeapon : KesarHitKind.Bullet,
            instigator = info.source, target = this, point = info.point,
            direction = info.direction.sqrMagnitude > 1e-6f ? info.direction.normalized : -info.normal,
            damage = info.amount, part = info.part, heavy = info.heavy,
        };
        KesarCombatRules.Decide(ref e, role == KesarBodyRole.Player); e.damage = info.amount;   // what the weapon actually dealt
        KesarHits.Count++;
        var r = new KesarHitResult { dealt = info.amount, harmful = info.amount > 0f, defeated = h.IsDead || h.Current <= 0f, reachedBody = true };
        React(in e, ref r);
        KesarHits.Finish(in e, in r);
    }

    /// <summary>
    /// The world's blows (WorldHit.Send): a punch or kick from the unchanged MeleeStrike or PropInteractor goes through the router as
    /// deliberate combat. A body blow (WorldHitKind.Body) is ordinary contact, lane B's (NPC-008), and ignored here. Rounds and blasts are ignored too: they reach the Health on their own and
    /// come back through <see cref="OnDamaged"/>, so nothing is counted twice.
    /// </summary>
    public void OnWorldHit(in WorldHitInfo hit)
    {
        KesarHitKind kind;
        switch (hit.kind)
        {
            case WorldHitKind.Punch: kind = KesarHitKind.Punch; break;
            case WorldHitKind.Kick: kind = KesarHitKind.Kick; break;
            default: return;
        }
        var e = new KesarHitEvent { kind = kind, instigator = hit.source, target = this, point = hit.point, direction = hit.direction, impulse = hit.impulse };
        KesarHits.Raise(ref e);
    }
}
