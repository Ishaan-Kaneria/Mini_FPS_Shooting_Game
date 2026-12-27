using System;
using UnityEngine;

/// <summary>
/// Every number Kesar's combat uses, read from Resources/KesarCombat.json (lane G, Ishaan's brief 2026-12-24). The code keeps
/// the same values as defaults so a missing file still plays, and the check (FPSKitKesarCombat) proves the file was read.
/// Cached; cleared on play (domain reload is off). <see cref="Override"/> is for the checks.
/// </summary>
public static class KesarCombatRules
{
    [Serializable] public class HealthDoc { public float player_max = 100, civilian_max = 100, police_max = 140; public bool player_regenerates = true; public float player_regen_delay_s = 6, player_regen_per_s = 8; }
    [Serializable] public class DamageDoc
    {
        public float punch = 18, kick = 26, melee_weapon = 40, melee_reach_m = 1.6f, melee_radius_m = 0.25f;
        public float thrown_threshold_n_s = 12, thrown_damage_per_n_s = 1.2f;
        public float vehicle_min_speed_m_s = 2.5f, vehicle_damage_at_10_m_s = 220, vehicle_player_share = 0.4f, vehicle_impulse_per_m_s = 45;
        public float fall_min_speed_m_s = 7, fall_damage_per_m_s = 9, violence_noise_m = 30;
    }
    [Serializable] public class ReactionDoc
    {
        public float flinch_n_s = 8, stagger_n_s = 45, fall_n_s = 120, stagger_damage_share = 0.3f, fall_damage_share = 0.6f;
        public float flinch_s = 0.35f, stagger_s = 0.9f, down_s = 2.2f, get_up_s = 1.6f, recover_s = 1f;
        public bool player_can_fall;
    }
    [Serializable] public class FearDoc { public float radius_m = 18, victim_strength = 1f, edge_strength = 0.3f; }
    [Serializable] public class DefeatDoc { public float respawn_delay_s = 4; public int cost_credits; }
    [Serializable] public class ClipsDoc
    {
        public string flinch_front, flinch_back, flinch_side, stagger_front, stagger_back, stagger_side, fall_front, fall_back, fall_side;
        public string get_up_back, get_up_stomach, defeat_front, defeat_back, defeat_side, cower;
    }
    [Serializable] public class Doc
    {
        public HealthDoc health = new HealthDoc(); public DamageDoc damage = new DamageDoc(); public ReactionDoc reaction = new ReactionDoc();
        public FearDoc fear = new FearDoc(); public DefeatDoc defeat = new DefeatDoc(); public ClipsDoc clips = new ClipsDoc();
        /// <summary>Kesar's people and player can be hurt (PT-1b's injuries). On since Ishaan approved PT-1b (2026-12-27: "Approve integrating
        /// lane G after correcting KS-DAMAGE"); the checks can still set it for themselves through <see cref="Override"/>.</summary>
        public bool active = true;
        [NonSerialized] public string from = "defaults";
    }

    static Doc _doc;
    /// <summary>For the checks: used instead of the file while set.</summary>
    public static Doc Override;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _doc = null; Override = null; }

    public static Doc Current => Override ?? (_doc ??= Read());

    static Doc Read()
    {
        var f = Resources.Load<TextAsset>("KesarCombat");
        if (f == null) return new Doc();
        var d = JsonUtility.FromJson<Doc>(f.text) ?? new Doc();
        d.health ??= new HealthDoc(); d.damage ??= new DamageDoc(); d.reaction ??= new ReactionDoc(); d.fear ??= new FearDoc(); d.defeat ??= new DefeatDoc(); d.clips ??= new ClipsDoc();
        d.from = "Resources/KesarCombat.json";
        return d;
    }

    /// <summary>Re-reads the file (the checks, after editing it).</summary>
    public static void Reload() => _doc = null;

    public static float MaxHealthFor(KesarBodyRole role)
    {
        var h = Current.health;
        return role == KesarBodyRole.Player ? h.player_max : role == KesarBodyRole.Police ? h.police_max : h.civilian_max;
    }

    /// <summary>
    /// What a blow does to a body's health, by its kind: the one place NPC-009 is decided for Kesar. Deliberate combat, a thrown
    /// object hard enough and a vehicle fast enough injure (NPC-009). Ordinary body contact (NPC-008) never comes here: it is lane B's. Fills <see cref="KesarHitEvent.damage"/> and
    /// <see cref="KesarHitEvent.deliberate"/>; a caller's own damage is kept only for Bullet and Blast (the weapon's number).
    /// </summary>
    public static void Decide(ref KesarHitEvent e, bool targetIsPlayer)
    {
        var d = Current.damage;
        switch (e.kind)
        {
            case KesarHitKind.Punch:                        // NPC-009: deliberate combat
                e.damage = d.punch; e.deliberate = true; if (e.impulse <= 0f) e.impulse = WorldHit.PunchImpulse;
                break;
            case KesarHitKind.Kick:
                e.damage = d.kick; e.deliberate = true; if (e.impulse <= 0f) e.impulse = WorldHit.KickImpulse;
                break;
            case KesarHitKind.MeleeWeapon:
                e.damage = d.melee_weapon; e.deliberate = true; if (e.impulse <= 0f) e.impulse = WorldHit.KickImpulse;
                break;
            case KesarHitKind.Bullet:
                e.damage = Mathf.Max(0f, e.damage); e.deliberate = true; if (e.impulse <= 0f) e.impulse = WorldHit.BulletImpulse;
                break;
            case KesarHitKind.Blast:
                e.damage = Mathf.Max(0f, e.damage); e.deliberate = e.instigator != null; e.heavy = true;
                break;
            case KesarHitKind.Thrown:                       // NPC-009: only "with enough force" (the threshold is a placeholder: his question)
                if (e.impulse <= 0f) e.impulse = Mathf.Max(0f, e.mass) * Mathf.Max(0f, e.speed);
                e.damage = Mathf.Max(0f, e.impulse - d.thrown_threshold_n_s) * d.thrown_damage_per_n_s;
                e.deliberate = e.damage > 0f && e.instigator != null;
                break;
            case KesarHitKind.Vehicle:                      // NPC-009: by impact speed; a slow nudge is contact (placeholder: his question)
            {
                float v = Mathf.Max(0f, e.speed);
                if (e.impulse <= 0f) e.impulse = v * d.vehicle_impulse_per_m_s;
                if (v < d.vehicle_min_speed_m_s) e.damage = 0f;
                else { float over = v - d.vehicle_min_speed_m_s * 0.6f; e.damage = d.vehicle_damage_at_10_m_s * over * over / 100f * (targetIsPlayer ? d.vehicle_player_share : 1f); }
                e.heavy = e.damage > 0f; e.deliberate = e.damage > 0f && e.instigator != null;
                break;
            }
            case KesarHitKind.Fall:                         // landing hard: hurts, never a crime
            {
                float v = Mathf.Max(0f, e.speed);
                e.damage = v < d.fall_min_speed_m_s ? 0f : (v - d.fall_min_speed_m_s) * d.fall_damage_per_m_s;
                e.deliberate = false;
                break;
            }
        }
        if (e.damage < 0f || float.IsNaN(e.damage)) e.damage = 0f;
    }
}
