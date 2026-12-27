#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Lane G's headless check of Kesar's combat foundations (no scene, no play mode, no graphics): the shared impact event, NPC-008
    /// (contact is lane B's: no contact kind, the shared timeline only), NPC-009 (combat, thrown objects and vehicles injure), the limb cap through the desert Hitbox, one event per
    /// blow whatever the path (router, a gun's Health damage, the desert melee's WorldHit), directional reactions and the recovery
    /// timeline, fear (FEAR-003), defeat and respawn (cost as data, never Wallet), the existing clips, data read from the file, and no
    /// allocation per blow. Report Build/Kesar/kesar-combat.txt. Batch: <c>Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarCombat.Batch</c>.
    /// </summary>
    public static class FPSKitKesarCombat
    {
        static readonly List<string> _lines = new List<string>();
        static readonly List<Object> _made = new List<Object>();
        static int _failed;
        static float _now;

        static void Check(string id, string what, bool ok, string detail)
        {
            if (!ok) _failed++;
            string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s);
            if (ok) Debug.Log("[KesarCombat] " + s); else Debug.LogError("[KesarCombat] " + s);
        }

        public static void Batch() => EditorApplication.Exit(Verify() ? 0 : 1);

        [MenuItem("FPSKit/Kesar/Verify Combat (lane G)")]
        public static void Menu() => Verify();

        public static bool Verify()
        {
            _lines.Clear(); _failed = 0; _now = 100f;
            KesarHits.ForceAuthority = true; KesarHits.NowOverride = _now; KesarCombatRules.Override = null; KesarCombatRules.Reload();
            try
            {
                Data(); Contact(); Combat(); Thrown(); Vehicles(); LimbCap(); OnePath(); Directions(); Recovery(); Fear(); Defeat(); Clips(); NoAllocation();
            }
            catch (Exception e) { Check("KC-RUN", "ran to the end", false, e.ToString()); }
            finally
            {
                foreach (var o in _made) if (o) Object.DestroyImmediate(o);
                _made.Clear();
                KesarHits.ForceAuthority = false; KesarHits.NowOverride = -1f; KesarCombatRules.Override = null;
            }
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Build", "Kesar"); Directory.CreateDirectory(dir);
            _lines.Insert(0, $"Kesar combat foundations (lane G): {_lines.Count - _failed} passed, {_failed} failed, {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC");
            File.WriteAllLines(Path.Combine(dir, "kesar-combat.txt"), _lines);
            Debug.Log($"[KesarCombat] {_lines.Count - 1 - _failed} passed, {_failed} failed");
            return _failed == 0;
        }

        // ------------------------------------------------------------------ helpers

        static KesarHitTarget Body(string name, KesarBodyRole role, Vector3 at, float yaw = 0f)
        {
            var go = new GameObject("KC_" + name) { hideFlags = HideFlags.DontSave };
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var cap = go.AddComponent<CapsuleCollider>(); cap.height = 1.75f; cap.radius = 0.3f; cap.center = Vector3.up * 0.875f;
            _made.Add(go);
            return KesarHitTarget.Attach(go, role);
        }

        static GameObject Attacker(Vector3 at)
        {
            var go = new GameObject("KC_Attacker") { hideFlags = HideFlags.DontSave }; go.transform.position = at; _made.Add(go); return go;
        }

        static KesarHitResult Hit(KesarHitTarget t, KesarHitKind kind, GameObject by, float speed = 0f, float mass = 0f, float damage = 0f, Collider col = null)
        {
            var e = new KesarHitEvent { kind = kind, instigator = by, target = col == null ? t : null, collider = col, point = t.transform.position + Vector3.up, speed = speed, mass = mass, damage = damage };
            return KesarHits.Raise(ref e);
        }

        static float Tick(KesarHitTarget t, float seconds, float step = 1f / 30f)
        {
            for (float s = 0f; s < seconds; s += step) { _now += step; KesarHits.NowOverride = _now; t.Tick(_now); }
            return _now;
        }

        // ------------------------------------------------------------------ cases

        static void Data()
        {
            var c = KesarCombatRules.Current;
            Check("KC-01", "the numbers come from Resources/KesarCombat.json", c.from == "Resources/KesarCombat.json" && c.damage.punch > 0f && c.clips.get_up_back != null,
                $"from {c.from}; punch {c.damage.punch}, kick {c.damage.kick}, defeat cost {c.defeat.cost_credits}");
        }

        /// <summary>
        /// NPC-008 stays lane B's (keeper ruling 2026-12-24): G's router has no contact kind. A body blow from the world (WorldHitKind.Body)
        /// is ignored by the target: no health, no event, no noise. B's contact code shares only the timeline (PlayContactReaction):
        /// a stagger and a fall play and recover with no damage, no event and no fright, and never defeat.
        /// </summary>
        static void Contact()
        {
            bool noKind = Array.TrueForAll(Enum.GetNames(typeof(KesarHitKind)), n => n != "Bump" && n != "Shoulder" && n != "Contact");
            var by = Attacker(new Vector3(300, 1, 299));
            var t = Body("Contact", KesarBodyRole.Civilian, new Vector3(300, 0, 300));
            int raised = 0, frights = 0, noise = NoiseCount(); float hp = t.Health.Current;
            KesarHits.RaisedHandler h = (in KesarHitEvent e, in KesarHitResult r) => raised++; KesarCombatFear.FrightenedHandler f = (w, from, st) => frights++;
            KesarHits.Raised += h; KesarCombatFear.Frightened += f;
            try
            {
                WorldHit.Send(t.GetComponent<Collider>(), new WorldHitInfo { kind = WorldHitKind.Body, point = t.transform.position, direction = Vector3.forward, impulse = 300f, source = by });
                bool ignored = raised == 0 && t.Health.Current == hp && t.Blows == 0 && t.Phase == KesarReactionPhase.Standing;
                bool stag = t.PlayContactReaction(KesarHitSeverity.Stagger, Vector3.forward) && t.Phase == KesarReactionPhase.Staggering;
                Tick(t, 3f);
                bool fall = t.PlayContactReaction(KesarHitSeverity.Defeated, Vector3.forward) && t.Phase == KesarReactionPhase.Falling;
                Tick(t, 8f);
                bool clean = raised == 0 && frights == 0 && NoiseCount() == noise && t.Health.Current == hp && !t.Health.IsDead && t.Phase == KesarReactionPhase.Standing && t.State.GetUps == 1;
                Check("KC-02", "NPC-008 is lane B's: no contact kind in the router; a world body blow is ignored; B's contact plays G's stagger/fall timeline with no damage, event, noise or fright, never a defeat",
                    noKind && ignored && stag && fall && clean, $"no kind {noKind}, ignored {ignored}, stagger {stag}, fall (asked Defeated) {fall}, events {raised}, frights {frights}, health {t.Health.Current}, phase {t.Phase}");
            }
            finally { KesarHits.Raised -= h; KesarCombatFear.Frightened -= f; }
        }

        /// <summary>NPC-009: a punch, a kick and a melee weapon hurt a civilian, deliberately; enough of them defeat without destroying the pooled body.</summary>
        static void Combat()
        {
            var d = KesarCombatRules.Current.damage;
            var by = Attacker(new Vector3(0, 1, -1));
            var t = Body("Punched", KesarBodyRole.Civilian, Vector3.zero);
            var r = Hit(t, KesarHitKind.Punch, by);
            bool punch = r.harmful && Mathf.Approximately(r.dealt, d.punch) && t.LastHit.deliberate && r.severity >= KesarHitSeverity.Flinch;
            var k = Body("Kicked", KesarBodyRole.Civilian, Vector3.right * 3);
            var rk = Hit(k, KesarHitKind.Kick, by);
            bool kick = rk.harmful && Mathf.Approximately(rk.dealt, d.kick) && rk.severity >= KesarHitSeverity.Stagger;
            int blows = 0; while (!t.Health.IsDead && blows < 50) { _now += 2f; KesarHits.NowOverride = _now; Hit(t, KesarHitKind.Punch, by); blows++; }
            bool defeated = t.Health.IsDead && t.Phase == KesarReactionPhase.Defeated && t != null && t.gameObject != null;
            Check("KC-03", "NPC-009: a punch hurts and is deliberate (flinch or more)", punch, $"dealt {r.dealt}, severity {r.severity}, deliberate {t.LastHit.deliberate}");
            Check("KC-04", "a kick hurts more and staggers", kick, $"dealt {rk.dealt}, severity {rk.severity}");
            Check("KC-05", "repeated punches defeat; the body is kept (destroyOnDeath off)", defeated, $"{blows + 1} punches, phase {t.Phase}, health {t.Health.Current}");
        }

        /// <summary>NPC-009: a thrown object hurts only above the force threshold.</summary>
        static void Thrown()
        {
            var d = KesarCombatRules.Current.damage;
            var by = Attacker(new Vector3(0, 1, -3));
            var soft = Body("ThrownSoft", KesarBodyRole.Civilian, Vector3.zero); var rs = Hit(soft, KesarHitKind.Thrown, by, 3f, 0.3f);            // a fruit, 0.9 N s
            var hard = Body("ThrownHard", KesarBodyRole.Civilian, Vector3.right * 3); var rh = Hit(hard, KesarHitKind.Thrown, by, 12f, 4f);   // a brick, 48 N s
            Check("KC-06", "a light throw is contact; a heavy one injures", !rs.harmful && rh.harmful && Mathf.Approximately(rh.dealt, (48f - d.thrown_threshold_n_s) * d.thrown_damage_per_n_s),
                $"0.9 N s dealt {rs.dealt}; 48 N s dealt {rh.dealt:0.0} (threshold {d.thrown_threshold_n_s})");
        }

        /// <summary>NPC-009: a vehicle hurts by speed; a slow nudge is contact; town speed hurts a lot; fast defeats; the player takes the data's share.</summary>
        static void Vehicles()
        {
            var d = KesarCombatRules.Current.damage;
            var car = Attacker(new Vector3(0, 1, -3));
            var nudge = Body("Nudge", KesarBodyRole.Civilian, Vector3.zero); var rn = Hit(nudge, KesarHitKind.Vehicle, car, d.vehicle_min_speed_m_s * 0.6f);
            var slow = Body("Slow", KesarBodyRole.Civilian, Vector3.right * 3); var r5 = Hit(slow, KesarHitKind.Vehicle, car, 5f);
            var fast = Body("Fast", KesarBodyRole.Civilian, Vector3.right * 6); var r15 = Hit(fast, KesarHitKind.Vehicle, car, 15f);
            var me = Body("PlayerCar", KesarBodyRole.Player, Vector3.right * 9); var rp = Hit(me, KesarHitKind.Vehicle, car, 5f);
            float expect5 = d.vehicle_damage_at_10_m_s * Mathf.Pow(5f - d.vehicle_min_speed_m_s * 0.6f, 2) / 100f;
            Check("KC-07", "vehicles: a slow nudge is contact, 5 m/s hurts and fells, 15 m/s defeats, the player takes their share",
                !rn.harmful && r5.harmful && Mathf.Abs(r5.dealt - expect5) < 0.01f && r5.severity >= KesarHitSeverity.Stagger && r15.defeated && Mathf.Abs(rp.dealt - expect5 * d.vehicle_player_share) < 0.01f,
                $"nudge {rn.dealt}, 5 m/s {r5.dealt:0.0} ({r5.severity}), 15 m/s defeated {r15.defeated}, player at 5 m/s {rp.dealt:0.0}");
        }

        /// <summary>A limb hit never kills (COMBAT_AND_BODY.md): a round through a limb hitbox on a body near the end leaves it alive.</summary>
        static void LimbCap()
        {
            var t = Body("Limb", KesarBodyRole.Civilian, Vector3.zero);
            var profile = ScriptableObject.CreateInstance<BodyDamageProfile>(); profile.hideFlags = HideFlags.DontSave; _made.Add(profile);
            var leg = new GameObject("KC_Leg") { hideFlags = HideFlags.DontSave }; leg.transform.SetParent(t.transform, false); leg.transform.localPosition = Vector3.up * 0.5f;
            var legCol = leg.AddComponent<BoxCollider>(); var hb = leg.AddComponent<Hitbox>(); hb.owner = t.Health; hb.profile = profile; hb.part = BodyPart.LeftLeg;
            t.Health.SetMaxHealth(t.Health.maxHealth, true);
            var by = Attacker(new Vector3(0, 1, -5));
            for (int i = 0; i < 20; i++) { _now += 1f; KesarHits.NowOverride = _now; Hit(t, KesarHitKind.Bullet, by, damage: 400f, col: legCol); }
            Check("KC-08", "a limb hit never kills: 20 heavy rounds to a leg hitbox through the router leave the body alive", !t.Health.IsDead && t.LastHit.part == BodyPart.LeftLeg,
                $"health {t.Health.Current:0.0} of {t.Health.maxHealth} (floor {profile.limbCoreFloor * t.Health.maxHealth:0.0}), part {t.LastHit.part}");
            var head = Hit(t, KesarHitKind.Bullet, by, damage: 400f);
            Check("KC-09", "a round to the body (no limb) still defeats", head.defeated, $"defeated {head.defeated}");
        }

        /// <summary>Every path makes one event: the router, a gun's Health damage (Weapon), the desert melee's WorldHit; a round through WorldHit is not counted twice.</summary>
        static void OnePath()
        {
            int raised = 0; KesarHits.RaisedHandler h = (in KesarHitEvent e, in KesarHitResult r) => raised++;
            KesarHits.Raised += h;
            try
            {
                var by = Attacker(new Vector3(0, 1, -5));
                var t = Body("Paths", KesarBodyRole.Civilian, new Vector3(200, 0, 200)); by.transform.position = new Vector3(200, 1, 195);   // alone, for the melee cast
                // a gun's round as Weapon.cs does it
                raised = 0; float hp = t.Health.Current; t.Health.ApplyDamage(new DamageInfo(20f, t.transform.position + Vector3.up, Vector3.back, Vector3.forward, by));
                bool gun = raised == 1 && t.LastHit.kind == KesarHitKind.Bullet && t.Health.Current == hp - 20f && t.Blows == 1;
                // the same round's impact through WorldHit (FPSImpactManager): no second event, no second damage
                raised = 0; hp = t.Health.Current; var col = t.GetComponent<Collider>();
                WorldHit.Send(col, new WorldHitInfo { kind = WorldHitKind.Bullet, point = t.transform.position, direction = Vector3.forward, impulse = WorldHit.BulletImpulse, source = by });
                bool noDouble = raised == 0 && t.Health.Current == hp;
                // the desert melee's "no enemy in reach" path: MeleeStrike sends WorldHit Punch to whatever is under the crosshair
                raised = 0; hp = t.Health.Current;
                WorldHit.Send(col, new WorldHitInfo { kind = WorldHitKind.Punch, point = t.transform.position + Vector3.up, direction = Vector3.forward, impulse = WorldHit.PunchImpulse, source = by });
                bool melee = raised == 1 && t.LastHit.kind == KesarHitKind.Punch && t.Health.Current < hp;
                // a blast through Explosion's path
                raised = 0; t.Health.ApplyDamage(new DamageInfo(10f, t.transform.position, Vector3.up, Vector3.forward, by) { fromBlast = true });
                bool blast = raised == 1 && t.LastHit.kind == KesarHitKind.Blast;
                // the melee adapter's own cast from an eye in front of the body
                Physics.SyncTransforms(); raised = 0;
                var eye = t.transform.position + new Vector3(0f, 1.5f, -1.2f);
                var mr = KesarCombatAdapters.Melee(by, eye, Vector3.forward, KesarHitKind.Kick);
                bool cast = mr.reachedBody && raised == 1 && t.LastHit.kind == KesarHitKind.Kick;
                Check("KC-10", "a gun's damage through Health is one Bullet event", gun, $"raised {raised}, kind {t.LastHit.kind}");
                Check("KC-11", "the round's WorldHit is not a second blow", noDouble, "");
                Check("KC-12", "the desert MeleeStrike's WorldHit punch reaches a citizen as one Punch event", melee, "");
                Check("KC-13", "a blast through Health is one Blast event", blast, "");
                Check("KC-14", "the melee adapter's cast strikes the body in front", cast, $"reached body {mr.reachedBody}, dealt {mr.dealt}");
                // not the host: nothing happens
                KesarHits.ForceAuthority = false; int refused = KesarHits.Refused;
                var rc = Hit(t, KesarHitKind.Punch, by);
                KesarHits.ForceAuthority = true;
                Check("KC-15", "with no network the solo player is the host (NetSession.IsAuthority)", rc.reachedBody && KesarHits.Refused == refused, $"reached {rc.reachedBody}");
            }
            finally { KesarHits.Raised -= h; }
        }

        static void Directions()
        {
            var by = Attacker(Vector3.zero);
            string seen = ""; bool ok = true;
            foreach (var (yaw, expect) in new[] { (180f, KesarHitDirection.Front), (0f, KesarHitDirection.Back), (90f, KesarHitDirection.Right), (-90f, KesarHitDirection.Left) })
            {
                // attacker at the origin, body 1 m north: the blow travels north. Facing east, south (where it came from) is on the right.
                var t = Body("Dir" + yaw, KesarBodyRole.Civilian, Vector3.forward, yaw);
                var r = Hit(t, KesarHitKind.Punch, by);
                seen += $"facing {yaw}: {r.from}; "; ok &= r.from == expect;
            }
            Check("KC-16", "directional reactions: front, back, left and right of the body", ok, seen);
        }

        /// <summary>Fall, down, get up, recover, stand, on the data's times; no walking while down; a weak blow does not cut a stagger short.</summary>
        static void Recovery()
        {
            var p = KesarCombatRules.Current.reaction;
            var t = Body("Fall", KesarBodyRole.Civilian, Vector3.zero);
            var car = Attacker(new Vector3(0, 1, -3));
            var r = Hit(t, KesarHitKind.Vehicle, car, 5f);
            float start = _now; var phases = new List<string> { t.Phase.ToString() }; bool movedWhileDown = false;
            t.PhaseChanged += x => phases.Add(x.Phase.ToString());
            float total = Mathf.Max(0.2f, p.stagger_s * 0.6f) + p.down_s + p.get_up_s + p.recover_s;
            for (float s = 0f; s < total + 0.5f; s += 1f / 30f) { _now += 1f / 30f; KesarHits.NowOverride = _now; t.Tick(_now); if (t.State.IsDown && t.CanMove) movedWhileDown = true; }
            Check("KC-17", "a fall goes down, gets up (back or stomach clip), recovers and stands on the data's times",
                r.severity == KesarHitSeverity.Fall && string.Join(">", phases) == "Falling>Down>GettingUp>Recovering>Standing" && t.State.GetUps == 1 && !movedWhileDown,
                $"{string.Join(" > ", phases)} in {_now - start:0.00} s (expected {total:0.00} s)");
            var s2 = Body("Stagger", KesarBodyRole.Civilian, Vector3.right * 3);
            Hit(s2, KesarHitKind.Kick, car); var phase = s2.Phase; _now += 0.1f; KesarHits.NowOverride = _now;
            s2.PlayContactReaction(KesarHitSeverity.Flinch, Vector3.forward);
            Check("KC-18", "a weaker blow during a stagger does not cut it short", phase == KesarReactionPhase.Staggering && s2.Phase == KesarReactionPhase.Staggering, $"{phase} then {s2.Phase}");
            var pl = Body("PlayerFall", KesarBodyRole.Player, Vector3.right * 6);
            var rp = Hit(pl, KesarHitKind.Vehicle, car, 6f);
            Check("KC-19", "the player is not knocked down unless the data allows it (their camera is lane A's)", p.player_can_fall || rp.severity != KesarHitSeverity.Fall, $"severity {rp.severity}");
        }

        /// <summary>FEAR-003: a harmful blow frightens civilians near it, never police or players; nobody beyond the radius; a bump frightens nobody.</summary>
        static void Fear()
        {
            var f = KesarCombatRules.Current.fear;
            var frightened = new List<string>(); KesarCombatFear.FrightenedHandler h = (w, from, s) => frightened.Add($"{w.name.Substring(3)}:{s:0.00}");
            KesarCombatFear.Frightened += h;
            try
            {
                var at = new Vector3(500, 0, 500);
                var victim = Body("Victim", KesarBodyRole.Civilian, at);
                Body("Near", KesarBodyRole.Civilian, at + Vector3.right * (f.radius_m * 0.5f));
                Body("Far", KesarBodyRole.Civilian, at + Vector3.right * (f.radius_m + 5f));
                Body("Officer", KesarBodyRole.Police, at + Vector3.left * 3f);
                Body("OtherPlayer", KesarBodyRole.Player, at + Vector3.back * 3f);
                var by = Attacker(at + Vector3.back);
                victim.PlayContactReaction(KesarHitSeverity.Fall, Vector3.forward);   // lane B's contact
                bool bumpQuiet = frightened.Count == 0;
                Hit(victim, KesarHitKind.Punch, by);
                string got = string.Join(" ", frightened);
                Check("KC-20", "FEAR-003: a punch frightens the victim and civilians in range, never police or players or anyone beyond; a contact frightens nobody",
                    bumpQuiet && frightened.Count == 2 && got.Contains("Victim:1.00") && got.Contains("Near:") && !got.Contains("Far") && !got.Contains("Officer") && !got.Contains("OtherPlayer"),
                    $"after a contact {(bumpQuiet ? "none" : "some")}; after a punch: {got}");
            }
            finally { KesarCombatFear.Frightened -= h; }
        }

        /// <summary>Defeat and respawn: the player wakes at lane A's place after the data's delay, full and standing; cost 0 charges nothing; a cost is charged once; Wallet untouched.</summary>
        static void Defeat()
        {
            int wallet = Wallet.Balance;
            var go = new GameObject("KC_Player") { hideFlags = HideFlags.DontSave }; go.transform.position = new Vector3(10, 0, 10); _made.Add(go);
            go.AddComponent<CapsuleCollider>();
            var d = KesarDefeat.Attach(go);
            var clinic = new Vector3(-40, 0, 25); int charges = 0, asked = 0;
            d.FindRespawn = fell => (clinic, 90f);
            d.Charge = amount => { charges++; asked = amount; return true; };
            var car = Attacker(new Vector3(10, 1, 7));
            var r = Hit(d.Target, KesarHitKind.Vehicle, car, 30f);
            bool down = r.defeated && d.IsDefeated && d.Defeats == 1;
            float delay = KesarCombatRules.Current.defeat.respawn_delay_s;
            bool early = d.Tick(_now + delay * 0.5f);
            bool woke = d.Tick(_now + delay + 0.01f);
            bool ok = down && !early && woke && go.transform.position == clinic && !d.Target.Health.IsDead && d.Target.Health.Current == d.Target.Health.maxHealth && d.Target.Phase == KesarReactionPhase.Standing;
            int cost = KesarCombatRules.Current.defeat.cost_credits;
            Check("KC-21", "defeat then respawn at lane A's place after the delay, full health, standing", ok, $"defeated {down}, early {early}, woke {woke} at {go.transform.position}, health {d.Target.Health.Current}");
            Check("KC-22", "the defeat cost is the data's (0 now: nothing charged); Wallet untouched (ECON-004)", (cost == 0 ? charges == 0 : charges == 1 && asked == cost) && Wallet.Balance == wallet, $"cost {cost}, charges {charges}, wallet {wallet} -> {Wallet.Balance}");
            // a cost set in data is charged once per defeat
            var doc = JsonUtility.FromJson<KesarCombatRules.Doc>(JsonUtility.ToJson(KesarCombatRules.Current)); doc.defeat.cost_credits = 25; KesarCombatRules.Override = doc;
            try
            {
                charges = 0; _now += 10f; KesarHits.NowOverride = _now;
                Hit(d.Target, KesarHitKind.Vehicle, car, 30f); d.Tick(_now + delay + 0.01f); d.Tick(_now + delay + 5f);
                Check("KC-23", "a cost in data is charged once per defeat, through lane A's delegate only", charges == 1 && asked == 25 && d.Respawns == 2 && Wallet.Balance == wallet, $"charges {charges}, asked {asked}, respawns {d.Respawns}");
            }
            finally { KesarCombatRules.Override = null; }
        }

        /// <summary>Every reaction clip named in the data is an existing clip in the project (no new animation).</summary>
        static void Clips()
        {
            var c = KesarCombatRules.Current.clips; var missing = new List<string>(); int found = 0;
            foreach (var f in typeof(KesarCombatRules.ClipsDoc).GetFields())
            {
                string path = f.GetValue(c) as string;
                bool ok = !string.IsNullOrEmpty(path) && Array.Exists(AssetDatabase.LoadAllAssetsAtPath(path), a => a is AnimationClip ac && !ac.name.StartsWith("__preview"));
                if (ok) found++; else missing.Add($"{f.Name}={path}");
            }
            Check("KC-24", "every reaction clip in the data is an existing animation clip", missing.Count == 0, $"{found} found; missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))}");
        }

        /// <summary>The router allocates nothing per blow (after warm-up).</summary>
        static void NoAllocation()
        {
            var by = Attacker(new Vector3(800, 1, 799));
            var t = Body("Alloc", KesarBodyRole.Civilian, new Vector3(800, 0, 800));
            t.Health.SetMaxHealth(1e9f, true);
            for (int i = 0; i < 20; i++) Hit(t, KesarHitKind.Punch, by);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Hit(t, KesarHitKind.Punch, by);
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Check("KC-25", "1000 blows through the router allocate nothing", bytes == 0, $"{bytes} bytes");
        }

        static int NoiseCount() => NoiseSystem.Latest;
    }
}
#endif
