using UnityEngine;

/// <summary>Where a blow came from, seen from the body struck.</summary>
public enum KesarHitDirection : byte { Front, Back, Left, Right }

/// <summary>How hard a body takes a blow. Ordered: a stronger reaction replaces a weaker one, never the other way.</summary>
public enum KesarHitSeverity : byte { None, Notice, Flinch, Stagger, Fall, Defeated }

/// <summary>What a body is doing about the last blow, from the first frame to standing again.</summary>
public enum KesarReactionPhase : byte { Standing, Flinching, Staggering, Falling, Down, GettingUp, Recovering, Defeated }

/// <summary>
/// The pure part of a hit reaction (lane G): which side a blow came from, how hard it lands, and the timeline from the blow to
/// standing again (flinch; stagger; fall, down, get up, recover; or defeated). No Unity objects, an explicit clock, so the
/// checks drive it frame by frame. Every number is KesarCombat.json "reaction".
/// </summary>
public static class KesarHitReaction
{
    /// <summary>The side a blow came from. <paramref name="travel"/> is the blow's direction (attacker into the body).</summary>
    public static KesarHitDirection DirectionOf(Vector3 bodyForward, Vector3 travel)
    {
        Vector3 f = new Vector3(bodyForward.x, 0f, bodyForward.z), t = new Vector3(-travel.x, 0f, -travel.z);   // t: towards the source
        if (f.sqrMagnitude < 1e-6f || t.sqrMagnitude < 1e-6f) return KesarHitDirection.Front;
        f.Normalize(); t.Normalize();
        float ahead = Vector3.Dot(f, t), right = Vector3.Dot(Vector3.Cross(Vector3.up, f), t);
        if (Mathf.Abs(ahead) >= Mathf.Abs(right)) return ahead >= 0f ? KesarHitDirection.Front : KesarHitDirection.Back;
        return right >= 0f ? KesarHitDirection.Right : KesarHitDirection.Left;
    }

    /// <summary>
    /// How hard a blow lands (NPC-009 blows only; a contact's severity is lane B's own, NPC-008). Anything that took health at least flinches; the push and the share of the pool it took raise it to a stagger or a
    /// fall. A defeat is always Defeated. The player falls only if the data allows it (their camera is lane A's).
    /// </summary>
    public static KesarHitSeverity SeverityOf(in KesarHitEvent e, in KesarHitResult r, float maxHealth, KesarBodyRole role)
    {
        var p = KesarCombatRules.Current.reaction;
        if (r.defeated) return KesarHitSeverity.Defeated;
        float share = maxHealth > 0f ? r.dealt / maxHealth : 0f;
        var s = e.impulse >= p.fall_n_s || share >= p.fall_damage_share || e.kind == KesarHitKind.Blast && r.harmful ? KesarHitSeverity.Fall
              : e.impulse >= p.stagger_n_s || share >= p.stagger_damage_share || e.heavy && r.harmful ? KesarHitSeverity.Stagger
              : e.impulse >= p.flinch_n_s || r.harmful ? KesarHitSeverity.Flinch
              : KesarHitSeverity.Notice;
        if (role == KesarBodyRole.Player && s == KesarHitSeverity.Fall && !p.player_can_fall) s = KesarHitSeverity.Stagger;
        return s;
    }

    /// <summary>Whether a body in this phase walks on its own (its owner moves it): only standing or recovering.</summary>
    public static bool CanMove(KesarReactionPhase phase) => phase == KesarReactionPhase.Standing || phase == KesarReactionPhase.Recovering;
}

/// <summary>
/// One body's reaction timeline (lane G). <see cref="Hit"/> starts or strengthens a reaction; <see cref="Tick"/> moves it on:
/// Flinching -> Standing; Staggering -> Recovering -> Standing; Falling -> Down -> GettingUp -> Recovering -> Standing;
/// Defeated stays until <see cref="Revive"/>. A weaker blow during a stronger reaction does not cut it short.
/// </summary>
public sealed class KesarReactionState
{
    public KesarReactionPhase Phase { get; private set; } = KesarReactionPhase.Standing;
    public KesarHitSeverity Severity { get; private set; }
    public KesarHitDirection From { get; private set; }
    /// <summary>When the current phase began and ends (KesarHits.Now seconds); End is +inf for Standing and Defeated.</summary>
    public float Since { get; private set; }
    public float Until { get; private set; } = float.PositiveInfinity;
    /// <summary>Falls taken, and get-ups completed (the checks).</summary>
    public int Falls, GetUps;

    public bool CanMove => KesarHitReaction.CanMove(Phase);
    public bool IsDown => Phase == KesarReactionPhase.Falling || Phase == KesarReactionPhase.Down || Phase == KesarReactionPhase.GettingUp;

    /// <summary>Starts a reaction. Returns true when it changed what the body does (a new clip to play).</summary>
    public bool Hit(KesarHitSeverity severity, KesarHitDirection from, float now)
    {
        if (Phase == KesarReactionPhase.Defeated || severity <= KesarHitSeverity.Notice) return false;
        if (severity == KesarHitSeverity.Defeated) { Set(KesarReactionPhase.Defeated, now, float.PositiveInfinity); Severity = severity; From = from; return true; }
        // On the ground: a further blow keeps it down a little longer, no new fall.
        if (IsDown) { if (Phase == KesarReactionPhase.Down) Until = Mathf.Max(Until, now + P.down_s * 0.5f); return false; }
        if (Phase != KesarReactionPhase.Standing && Phase != KesarReactionPhase.Recovering && severity < Severity) return false;
        Severity = severity; From = from;
        switch (severity)
        {
            case KesarHitSeverity.Flinch: Set(KesarReactionPhase.Flinching, now, now + P.flinch_s); break;
            case KesarHitSeverity.Stagger: Set(KesarReactionPhase.Staggering, now, now + P.stagger_s); break;
            case KesarHitSeverity.Fall: Falls++; Set(KesarReactionPhase.Falling, now, now + Mathf.Max(0.2f, P.stagger_s * 0.6f)); break;
        }
        return true;
    }

    /// <summary>Moves the timeline on to <paramref name="now"/>. Returns true when the phase changed.</summary>
    public bool Tick(float now)
    {
        bool changed = false;
        for (int guard = 0; guard < 6 && now >= Until; guard++)
        {
            changed = true;
            switch (Phase)
            {
                case KesarReactionPhase.Flinching: Stand(Until); break;
                case KesarReactionPhase.Staggering: Set(KesarReactionPhase.Recovering, Until, Until + P.recover_s); break;
                case KesarReactionPhase.Falling: Set(KesarReactionPhase.Down, Until, Until + P.down_s); break;
                case KesarReactionPhase.Down: Set(KesarReactionPhase.GettingUp, Until, Until + P.get_up_s); break;
                case KesarReactionPhase.GettingUp: GetUps++; Set(KesarReactionPhase.Recovering, Until, Until + P.recover_s); break;
                case KesarReactionPhase.Recovering: Stand(Until); break;
                default: return changed;
            }
        }
        return changed;
    }

    /// <summary>Back on its feet at once (a respawn, a recycled walker).</summary>
    public void Revive(float now) { Stand(now); Falls = GetUps = 0; }

    void Stand(float at) { Set(KesarReactionPhase.Standing, at, float.PositiveInfinity); Severity = KesarHitSeverity.None; }
    void Set(KesarReactionPhase phase, float since, float until) { Phase = phase; Since = since; Until = until; }
    static KesarCombatRules.ReactionDoc P => KesarCombatRules.Current.reaction;

    /// <summary>The existing clip for this phase and side (KesarCombat.json "clips"); null where the body plays its own locomotion.</summary>
    public string Clip()
    {
        var c = KesarCombatRules.Current.clips;
        bool side = From == KesarHitDirection.Left || From == KesarHitDirection.Right, back = From == KesarHitDirection.Back;
        switch (Phase)
        {
            case KesarReactionPhase.Flinching: return side ? c.flinch_side : back ? c.flinch_back : c.flinch_front;
            case KesarReactionPhase.Staggering: return side ? c.stagger_side : back ? c.stagger_back : c.stagger_front;
            case KesarReactionPhase.Falling: case KesarReactionPhase.Down: return side ? c.fall_side : back ? c.fall_back : c.fall_front;
            case KesarReactionPhase.GettingUp: return back ? c.get_up_stomach : c.get_up_back;   // hit from behind falls forward, onto the stomach
            case KesarReactionPhase.Defeated: return side ? c.defeat_side : back ? c.defeat_back : c.defeat_front;
            default: return null;
        }
    }
}
