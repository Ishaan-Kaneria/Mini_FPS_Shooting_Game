#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    public static class FPSKitGruntTest
    {
        static GameObject _grunt;
        static Weapon _weapon;
        static WeaponData _data;
        static Camera _camera;
        static float _at;
        static int _phase, _shots, _frame;
        static double _started;
        static bool _blood;
        static float _captureDelta;
        static int _corpseHits, _damageEvents;
        static readonly MethodInfo FireOnce = typeof(Weapon).GetMethod("FireOnce", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Bake()
        {
            AssetDatabase.Refresh();
            foreach (string mesh in new[] { "Human_Body", "Outfit_Worksuit" })
                Debug.Log(FPSKitFaceDamage.Bake("Assets/Models/Enemy/Human_Body_Damage.fbx", mesh,
                    "Assets/FPSKit_Generated/Resources/BodyDamage/" + mesh + ".asset", 8));
            FPSKitBatch.Exit(0);
        }

        public static void Run()
        {
            var problems = FPSKitStaticProbe.Audit(out string audit);
            Debug.Log(audit);
            if (problems.Count > 0) Debug.LogWarning("[GruntTest] static reset audit findings " + string.Join("; ", problems));
            else Debug.Log("[GruntTest] static reset audit passed");
            _phase = _shots = _corpseHits = _damageEvents = 0;
            _frame = -1;
            _started = EditorApplication.timeSinceStartup;
            _blood = GameSettings.Blood;
            _captureDelta = Time.captureDeltaTime;
            GameSettings.Blood = true;
            FPSKitAITestScene.Build();
            FPSKitPlayMode.SuspendStartScene();
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 600) throw new Exception("Grunt test timed out");
                if (!EditorApplication.isPlaying)
                {
                    if (_phase == 0) { _phase = 1; EditorApplication.EnterPlaymode(); }
                    return;
                }
                if (_frame == Time.frameCount) return;
                _frame = Time.frameCount;
                Time.captureDeltaTime = 1f / 30f;
                if (_phase == 1) { Setup(); _phase = 2; _at = Time.time; return; }
                if (Time.time < _at) return;
                var wounds = _grunt.GetComponent<EnemyWounds>();
                var body = _grunt.GetComponent<EnemyBody>();
                var health = _grunt.GetComponent<Health>();
                switch (_phase)
                {
                    case 2:
                        Shoot(BodyPart.RightArm);
                        if (++_shots < 20) break;
                        Require(wounds.OneHanded, "one disabled arm");
                        _phase = 3; _at = Time.time + 4f; _shots = 0; return;
                    case 3:
                        Require(body.PistolHand == -1, "pistol in healthy left hand");
                        Picture("one_arm");
                        _phase = 4; goto case 4;
                    case 4:
                        Shoot(BodyPart.LeftForearm);
                        if (++_shots < 20) break;
                        Require(wounds.Disarmed, "both arms disabled");
                        _phase = 5; _shots = 0; _at = Time.time + 1f; return;
                    case 5:
                        if (_shots == 0)
                        {
                            Require(body.PistolHand == 0 && body.pistol == null, "second arm drops pistol");
                            Picture("both_arms");
                            Require(!_grunt.GetComponent<EnemyAI>().TryAttack(), "disabled arms cannot attack");
                        }
                        Shoot(BodyPart.LeftLeg);
                        if (++_shots < 20) break;
                        Require(wounds.Legs == EnemyWounds.LegState.Limping, "one disabled leg limps");
                        _phase = 6; _shots = 0; break;
                    case 6:
                        Shoot(BodyPart.RightShin);
                        if (++_shots < 20) break;
                        Require(wounds.Legs == EnemyWounds.LegState.Crawling, "both legs remain disabled");
                        Require(!health.IsDead, "limb hits preserve core floor");
                        _phase = 7; _at = Time.time + 6f; return;
                    case 7:
                        Require(wounds.Legs == EnemyWounds.LegState.Crawling, "leg impairment persists");
                        foreach (var renderer in _grunt.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            if (renderer.name != "Outfit_Shirt") continue;
                            int shape = renderer.sharedMesh.GetBlendShapeIndex("Damage_LeftLeg");
                            Require(shape >= 0 && renderer.GetBlendShapeWeight(shape) > 95f, "Blender injury shape applied");
                            Require(renderer.quality == SkinQuality.Bone4, "four influence skinning");
                        }
                        Picture("disabled_legs");
                        Shoot(BodyPart.Head);
                        Require(health.IsDead, "headshot kills");
                        _phase = 8; _at = Time.time + 3f; return;
                    case 8:
                        int damageBefore = _damageEvents;
                        foreach (var mark in _grunt.GetComponentsInChildren<Transform>().Where(t => t.name == "Wound"))
                            Object.DestroyImmediate(mark.gameObject);
                        // A fresh instance owns an empty wound-mark pool for the corpse check.
                        var oldGore = _grunt.GetComponent<EnemyGore>();
                        var library = oldGore.library;
                        Object.DestroyImmediate(oldGore);
                        _grunt.AddComponent<EnemyGore>().library = library;
                        int particlesBefore = Object.FindObjectsByType<ParticleSystem>().Sum(p => p.particleCount);
                        Shoot(BodyPart.Torso);
                        Require(Object.FindObjectsByType<ParticleSystem>().Sum(p => p.particleCount) > particlesBefore, "corpse emits blood particles");
                        Require(_corpseHits == 1 && _damageEvents == damageBefore, "corpse hit stays outside damage scoring");
                        Require(_grunt.GetComponentsInChildren<Transform>().Count(t => t.name == "Wound") == 1, "corpse adds wound mark");
                        _phase = 9; _at = Time.time + 10f; return;
                    case 9:
                        Shoot(BodyPart.Torso);
                        Require(_corpseHits == 2, "settled corpse receives hits");
                        Picture("corpse_hit");
                        int woundCount = _grunt.GetComponentsInChildren<Transform>().Count(t => t.name == "Wound");
                        GameSettings.Blood = false;
                        Shoot(BodyPart.Torso);
                        Require(_grunt.GetComponentsInChildren<Transform>().Count(t => t.name == "Wound") == woundCount, "blood off adds no wound");
                        Require(_corpseHits == 3, "blood toggle allows physical hit");
                        Finish(null); return;
                }
                _at = Time.time + 0.22f;
            }
            catch (Exception error) { Finish(error); }
        }

        static void Setup()
        {
            SaveMigration.Apply();
            _grunt = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPSKit_Generated/Enemy.prefab"),
                new Vector3(0f, 0f, 8f), Quaternion.identity);
            FPSKitEnemyRoster.GetOrCreate("Grunt").ApplyTo(_grunt);
            _grunt.GetComponent<EnemyBrain>().enabled = false;
            _grunt.GetComponent<EnemyAI>().target = GameObject.FindGameObjectWithTag("Player").transform;
            _grunt.GetComponent<Health>().CorpseHit += (_, __) => _corpseHits++;
            _grunt.GetComponent<Health>().Damaged += (_, __) => _damageEvents++;
            _camera = new GameObject("GruntTestCamera").AddComponent<Camera>();
            _data = ScriptableObject.CreateInstance<WeaponData>();
            _data.damage = 24f;
            _data.infiniteAmmo = true;
            _data.baseSpread = _data.maxSpread = 0f;
            _data.impactForce = 0f;
            var weaponObject = new GameObject("GruntTestWeapon");
            weaponObject.SetActive(false);
            _weapon = weaponObject.AddComponent<Weapon>();
            _weapon.data = _data;
            _weapon.fpsCamera = _camera;
            _weapon.hitMask = LayerMask.GetMask("Enemy");
            weaponObject.SetActive(true);
            _weapon.enabled = false;
        }

        static void Shoot(BodyPart part)
        {
            var box = _grunt.GetComponentsInChildren<Hitbox>().First(h => h.Part == part);
            var collider = box.GetComponent<Collider>();
            Physics.SyncTransforms();
            Vector3 center = collider.bounds.center;
            Vector3 outward = BodyParts.IsArm(part) ? (part == BodyPart.RightArm || part == BodyPart.RightForearm ? _grunt.transform.right : -_grunt.transform.right) : -_grunt.transform.forward;
            Physics.SyncTransforms();
            foreach (var direction in new[] { outward, Vector3.up, -outward, _grunt.transform.forward, -_grunt.transform.forward, _grunt.transform.right, -_grunt.transform.right })
            {
                _camera.transform.position = center + direction * 0.6f;
                _camera.transform.LookAt(center);
                if (!Physics.Raycast(_camera.transform.position, _camera.transform.forward, out var hit, 2f, _weapon.hitMask)
                    || hit.collider != collider) continue;
                FireOnce.Invoke(_weapon, null);
                return;
            }
            throw new Exception($"No unobstructed weapon ray to {part}, collider {collider.name}, enabled {collider.enabled}, layer {collider.gameObject.layer}, center {center}, bounds {collider.bounds}");
        }

        static void Picture(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var animator = _grunt.GetComponentInChildren<Animator>();
            Vector3 at = animator.GetBoneTransform(HumanBodyBones.Hips).position;
            _camera.transform.position = at + _grunt.transform.forward * 2.8f + _grunt.transform.right * 1.2f + Vector3.up * 0.4f;
            _camera.transform.LookAt(at);
            System.IO.Directory.CreateDirectory("Build/GruntTest");
            FairgroundShots.Capture(_camera, "Build/GruntTest/" + name + ".png", 960, 720);
        }

        static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            if (!message.StartsWith("weapon ray")) Debug.Log("[GruntTest] passed " + message);
        }

        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            GameSettings.Blood = _blood;
            Time.captureDeltaTime = _captureDelta;
            if (error != null) Debug.LogException(error);
            else Debug.Log("[GruntTest] passed all Grunt checks");
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () =>
            {
                FPSKitPlayMode.RestoreStartScene();
                FPSKitBatch.Exit(error == null ? 0 : 1);
            };
        }
    }
}
#endif
