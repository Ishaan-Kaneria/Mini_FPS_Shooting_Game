#if UNITY_EDITOR
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The one-blow-one-hurt rule (Ishaan 2026-12-26) on the production <see cref="DamageLedger"/>, and the damage decision
    /// (<see cref="KesarCombatRules.Decide"/>) for the cases his regression list names. Pure logic only: that Health consults the gate,
    /// and that every source reaches it, is the in-game KS-DAMAGE check.
    /// </summary>
    [QuickTestGroup("damage")]
    public static class DamageQuickTests
    {
        public static void Tests(QuickTestKit.Case report)
        {
            const int car = 11, gun = 12; const uint life = 7;

            var l = new DamageLedger();
            bool first = l.Take(car, 100, life, 0f), again = l.Take(car, 100, life, 0.01f);
            report("DMG-01", "one impact hurts exactly once", first && !again, $"first {first}, the same impact again {again}");

            l = new DamageLedger(); int admitted = 0;
            for (int f = 0; f < 90; f++) if (l.Take(car, 200, life, f / 60f)) admitted++;     // steady contact: the same impact every frame for 1.5 s
            report("DMG-02", "continuous contact cannot repeat the same impact", admitted == 1, $"{admitted} of 90 frames admitted");

            l = new DamageLedger(); int separate = 0;
            for (uint a = 300; a < 305; a++) if (l.Take(car, a, life, (a - 300) * 0.5f)) separate++;
            report("DMG-03", "separate impacts remain valid", separate == 5, $"{separate} of 5 separate impacts admitted");

            l = new DamageLedger(); int pellets = 0;
            for (uint a = 400; a < 409; a++) if (l.Take(gun, a, life, 1f)) pellets++;      // nine pellets of one shot, one frame
            report("DMG-04", "each pellet of a shot is its own hit", pellets == 9, $"{pellets} of 9 pellets admitted");

            var victims = new[] { new DamageLedger(), new DamageLedger(), new DamageLedger() }; int hurt = 0;
            foreach (var v in victims) if (v.Take(gun, 500, life, 2f)) hurt++;             // one blast, three bodies
            report("DMG-05", "one attack hurts every victim once", hurt == 3, $"{hurt} of 3 victims hurt");

            l = new DamageLedger(); l.Take(car, 600, life, 0f);
            bool newPerson = l.Take(car, 600, life + 1, 0.1f);                             // the same pooled body, a new lifetime
            l.Clear(); bool afterClear = l.Take(car, 600, life, 0.2f);
            report("DMG-06", "a reused body inherits nothing", newPerson && afterClear, $"new lifetime admitted {newPerson}, after the clear {afterClear}");

            l = new DamageLedger(); l.Take(car, 700, life, 0f); bool other = l.Take(gun, 700, life, 0f);
            report("DMG-07", "the same number from another source is another attack", other, $"admitted {other}");

            l = new DamageLedger(8); for (uint a = 800; a < 840; a++) l.Take(car, a, life, 3f);
            bool latestRefused = !l.Take(car, 839, life, 3.1f);
            report("DMG-08", "a full ledger still refuses the latest repeat", latestRefused, $"refused {latestRefused} after 40 attacks in 8 entries");

            // the decision: ordinary contact and a slow nudge do nothing; a real blow does
            var was = KesarCombatRules.Override; KesarCombatRules.Override = new KesarCombatRules.Doc();
            try
            {
                var d = KesarCombatRules.Current.damage;
                var walk = new KesarHitEvent { kind = KesarHitKind.Vehicle, speed = 1.4f }; KesarCombatRules.Decide(ref walk, false);
                var nudge = new KesarHitEvent { kind = KesarHitKind.Vehicle, speed = d.vehicle_min_speed_m_s * 0.9f }; KesarCombatRules.Decide(ref nudge, false);
                var hit = new KesarHitEvent { kind = KesarHitKind.Vehicle, speed = 8f }; KesarCombatRules.Decide(ref hit, false);
                var hitP = new KesarHitEvent { kind = KesarHitKind.Vehicle, speed = 8f }; KesarCombatRules.Decide(ref hitP, true);
                report("DMG-09", "walking-pace contact with a car is harmless", walk.damage == 0f && nudge.damage == 0f, $"1.4 m/s {walk.damage}, {nudge.speed:0.0} m/s {nudge.damage}");
                report("DMG-10", "a car at 8 m/s hurts, the player by the data's share", hit.damage > 0f && Mathf.Abs(hitP.damage - hit.damage * d.vehicle_player_share) < 0.01f, $"{hit.damage:0.0} / player {hitP.damage:0.0}");
                var light = new KesarHitEvent { kind = KesarHitKind.Thrown, mass = 0.5f, speed = 3f }; KesarCombatRules.Decide(ref light, false);
                report("DMG-11", "a light thrown object below the force threshold is harmless", light.damage == 0f, $"{light.impulse:0.0} N s -> {light.damage}");
                var shot = new KesarHitEvent { kind = KesarHitKind.Bullet, damage = 34f }; KesarCombatRules.Decide(ref shot, false);
                report("DMG-12", "a round keeps its weapon's damage", Mathf.Abs(shot.damage - 34f) < 0.001f, $"{shot.damage}");
            }
            finally { KesarCombatRules.Override = was; }
        }
    }
}
#endif
