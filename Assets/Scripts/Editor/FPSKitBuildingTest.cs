#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The two-bungalow test (his brief 2026-12-11, before repeated bungalows and shops are placed across the city): one
    /// shared building prefab with named finish slots (<see cref="BuildingType"/>), two identical copies side by side
    /// (<see cref="BuildingInstance"/>), an NPC family in A and a player household in B, and the checks:
    /// - A blue (its own override), then the shared exterior terracotta: only B turns terracotta;
    /// - the shared front door improved (the type's door finish and a nameplate added to the prefab): both update, A
    ///   keeps its blue;
    /// - a drink stored in B's fridge (container id = B's buildingInstanceId + "/kitchen_fridge"), the scene unloaded and
    ///   the editor restarted (a second process): the drink is only in B;
    /// - A's paint restored to inherited: it picks up terracotta;
    /// - ids: a duplicate gets a new one; moving, renaming and rebuilding the same house keep it;
    /// - moving a household changes occupancy only (owners and locations of items unchanged).
    /// Batch: <c>FPSKit.EditorTools.FPSKitBuildingTest.Part1</c> then <c>Part2</c> in a new process, each with
    /// <c>-btOut &lt;dir&gt;</c> (report, ledger profile, captures when a graphics device is present). The scene and
    /// assets are generated into Assets/FPSKit_Generated/BuildingTest (git-ignored). The address editor:
    /// FPSKit &gt; Buildings &gt; Address Editor.
    /// </summary>
    public static class FPSKitBuildingTest
    {
        public const string Folder = "Assets/FPSKit_Generated/BuildingTest";
        public const string ScenePath = Folder + "/TwoBungalows.unity";
        const string Fbx = "Assets/FPSKit_Generated/Inspection/Source/KesarBungalow_finish/KesarBungalow_finish.fbx";
        const string PrefabPath = Folder + "/KesarBungalow_Shared.prefab";
        const string TypePath = Folder + "/KesarBungalow.buildingtype.asset";
        const string Fridge = "kitchen_fridge";
        static readonly List<string> Lines = new List<string>();
        static int _fail;

        static string _aId, _bId;
        /// <summary>Both ids must be the ones first given, after every step (a prefab save must never re-issue one).</summary>
        static void Ids(string step)
        {
            var a = Get("A"); var b = Get("B");
            Check($"ids kept after: {step}", a && b && a.buildingInstanceId == _aId && b.buildingInstanceId == _bId, $"A {a?.buildingInstanceId}  B {b?.buildingInstanceId}");
        }
        static string Out => ReadArg("-btOut") ?? "Build/BuildingTest";
        static string Profile => Path.Combine(Out, "profile");

        static void Check(string name, bool ok, string detail = "")
        {
            string l = $"{(ok ? "PASS" : "FAIL")}  {name}{(detail.Length > 0 ? "  |  " + detail : "")}";
            if (!ok) _fail++;
            Lines.Add(l); Debug.Log("[BuildingTest] " + l);
        }
        static void Note(string s) { Lines.Add("NOTE  " + s); Debug.Log("[BuildingTest] " + s); }

        // ------------------------------------------------------------------ assets: materials, shared prefab, type

        static Material MatCopy(Material src, string name, Color? tint)
        {
            string p = $"{Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(src) { name = name }; AssetDatabase.CreateAsset(m, p); }
            if (tint.HasValue) { if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint.Value); m.color = tint.Value; }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Generate()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx) ?? throw new Exception($"{Fbx} missing: run the inspection export first");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "KesarBungalow_Shared";
            var ext = go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.Contains("_Exterior_Walls")).ToList();
            var door = go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Door_verandah-foyer")).ToList();
            if (ext.Count == 0 || door.Count == 0) throw new Exception($"exterior walls {ext.Count}, front door leaves {door.Count}");
            var paintBase = ext[0].sharedMaterials[0];
            var cream = MatCopy(paintBase, "Paint_Cream_Default", null);
            var blue = MatCopy(paintBase, "Paint_Blue", new Color(0.32f, 0.52f, 0.78f));
            var terracotta = MatCopy(paintBase, "Paint_Terracotta", new Color(0.78f, 0.42f, 0.28f));
            var doorBase = MatCopy(door[0].sharedMaterials[0], "Door_Teak_Default", null);
            var doorNew = MatCopy(door[0].sharedMaterials[0], "Door_Walnut_Improved", new Color(0.45f, 0.30f, 0.22f));

            var slots = go.AddComponent<BuildingFinishSlots>();
            foreach (var r in ext) for (int i = 0; i < r.sharedMaterials.Length; i++) slots.entries.Add(new BuildingFinishSlots.Entry { renderer = r, materialIndex = i, slot = "exterior_paint" });
            foreach (var r in door) for (int i = 0; i < r.sharedMaterials.Length; i++) slots.entries.Add(new BuildingFinishSlots.Entry { renderer = r, materialIndex = i, slot = "front_door" });

            // the kitchen fridge as a container with a stable local id, six slot anchors inside its body
            var fr = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.Contains("fridge")) ?? throw new Exception("no fridge in the bungalow");
            var cgo = new GameObject("Container_" + Fridge);
            cgo.transform.SetParent(go.transform, false);
            cgo.transform.position = fr.bounds.center;
            var c = cgo.AddComponent<BuildingContainer>();
            c.localContainerId = Fridge; c.kind = "fridge"; c.slots = 6;
            var anchors = new List<Transform>();
            var b = fr.bounds;
            for (int k = 0; k < 6; k++)
            {
                var a = new GameObject("Slot_" + k).transform;
                a.SetParent(cgo.transform, false);
                a.position = new Vector3(b.min.x + b.size.x * (0.25f + 0.25f * (k % 3)), b.min.y + b.size.y * (k < 3 ? 0.45f : 0.7f), b.min.z + b.size.z * (0.25f + 0.25f * (k % 3)));
                anchors.Add(a);
            }
            c.slotAnchors = anchors.ToArray();
            go.AddComponent<BuildingInstance>().buildingInstanceId = "";       // the shared prefab never holds an id
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
            go.GetComponent<BuildingInstance>().buildingInstanceId = "";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);

            var type = AssetDatabase.LoadAssetAtPath<BuildingType>(TypePath);
            if (!type) { type = ScriptableObject.CreateInstance<BuildingType>(); AssetDatabase.CreateAsset(type, TypePath); }
            type.typeId = "kesar.bungalow.v7"; type.displayName = "Kesar Bungalow (v7)"; type.prefab = prefab;
            type.slots = new List<BuildingType.Slot>
            {
                new BuildingType.Slot { name = "exterior_paint", defaultMaterial = cream, matchObjects = new[] { "_Exterior_Walls" } },
                new BuildingType.Slot { name = "front_door", defaultMaterial = doorBase, matchObjects = new[] { "Door_verandah-foyer" } },
            };
            EditorUtility.SetDirty(type);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(42f, 150f, 0f); sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f); RenderSettings.ambientEquatorColor = new Color(0.5f, 0.48f, 0.44f); RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.24f);
            var cam = new GameObject("ReviewCamera").AddComponent<Camera>();
            cam.transform.position = new Vector3(7.5f, 14f, -26f); cam.transform.LookAt(new Vector3(7.5f, 2f, 10f)); cam.fieldOfView = 55f;
            Place(type, "A", new Vector3(0, 0, 0), "1 Station Road, Kesar");
            Place(type, "B", new Vector3(17f, 0, 0), "2 Station Road, Kesar");
            EditorSceneManager.SaveScene(scene, ScenePath);
            foreach (var bi in UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None)) bi.EnsureId();   // owners recorded once saved
            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyAll();                                                    // the scene save merges placed copies with the prefab; show finishes again
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static BuildingInstance Place(BuildingType type, string name, Vector3 at, string address)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(type.prefab);
            go.name = "Bungalow_" + name;
            go.transform.position = at;
            var bi = go.GetComponent<BuildingInstance>();
            bi.type = type; bi.address = address;
            bi.households = name == "A"
                ? new List<BuildingInstance.Household> { new BuildingInstance.Household { householdId = "hh.desai", name = "Desai family (NPC)", members = new List<BuildingInstance.Member> {
                      new BuildingInstance.Member { memberId = "npc.desai.ramesh", name = "Ramesh" }, new BuildingInstance.Member { memberId = "npc.desai.meera", name = "Meera" },
                      new BuildingInstance.Member { memberId = "npc.desai.kavya", name = "Kavya" } } } }
                : new List<BuildingInstance.Household> { new BuildingInstance.Household { householdId = "hh.player1", name = "Player household", members = new List<BuildingInstance.Member> {
                      new BuildingInstance.Member { memberId = ShopLedger.PlayerId, name = "Player 1", player = true }, new BuildingInstance.Member { memberId = "player.guest2", name = "Player 2", player = true } } } };
            bi.ReissueIfDuplicate(); bi.Apply();                          // a placement is a new building (the create event does this in the editor)
            RecordPlacement(go);
            return bi;
        }

        /// <summary>Replaces a placed building's prefab instance (Change building type, or a rebuild of the same house),
        /// keeping its id, address, households and overrides.</summary>
        public static BuildingInstance Replace(BuildingInstance old, BuildingType newType)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(newType.prefab, old.gameObject.scene);
            go.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            go.name = old.name;
            var bi = go.GetComponent<BuildingInstance>();
            bi.buildingInstanceId = old.buildingInstanceId;
            bi.type = newType; bi.address = old.address;
            bi.overrides = old.overrides.Where(o => newType.SlotNamed(o.slot) != null).ToList();     // a slot the new type lacks is dropped
            bi.households = old.households;
            Undo.DestroyObjectImmediate(old.gameObject);
            bi.EnsureId(); bi.Apply();
            RecordPlacement(go);
            return bi;
        }

        /// <summary>A placed copy's name and transform are its own (prefab-instance overrides); unrecorded, the next save of
        /// the shared prefab resets them (found by the screenshot run: house B was renamed back to the prefab's name).</summary>
        static void RecordPlacement(GameObject go)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            var bi = go.GetComponent<BuildingInstance>();
            if (bi) PrefabUtility.RecordPrefabInstancePropertyModifications(bi);       // its id, address, households, overrides
        }

        static void ApplyAll() { foreach (var b in UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None)) b.Apply(); }

        /// <summary>A house by name, active or not (with a graphics device the prefab refresh after a save can leave it
        /// briefly inactive, where GameObject.Find does not look).</summary>
        static BuildingInstance Get(string n) => UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(b => b.name == "Bungalow_" + n);
        static Material ExtOf(BuildingInstance b) => b.GetComponentsInChildren<Renderer>(true).First(r => r.name.Contains("_Exterior_Walls")).sharedMaterials[0];
        static Material DoorOf(BuildingInstance b) => b.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith("Door_verandah-foyer")).sharedMaterials[0];
        static string N(Material m) => m ? m.name : "none";

        static bool Graphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>A floating label over each house: "House A" and its stable id (made for the shot, removed after).</summary>
        static List<GameObject> Labels(string step)
        {
            var made = new List<GameObject>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var n in new[] { "A", "B" })
            {
                var b = Get(n); if (!b) continue;
                var bounds = new Bounds(b.transform.position, Vector3.zero);
                foreach (var r in b.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                var go = new GameObject("Label_" + n); made.Add(go);
                var tm = go.AddComponent<TextMesh>();
                tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                tm.text = $"HOUSE {n}\n{b.buildingInstanceId}\n{N(ExtOf(b))} / {N(DoorOf(b))}";
                tm.anchor = TextAnchor.LowerCenter; tm.alignment = TextAlignment.Center;
                tm.fontSize = 64; tm.characterSize = 0.09f; tm.color = Color.white;
                var cam = UnityEngine.Object.FindAnyObjectByType<Camera>(); Frame(cam);
                go.transform.position = new Vector3(bounds.center.x, bounds.max.y + 1.0f, bounds.min.z - 1f);
                tm.characterSize = 0.16f;
                go.transform.rotation = Quaternion.LookRotation(go.transform.position - cam.transform.position);
            }
            var cap = new GameObject("Label_step"); made.Add(cap);
            var t2 = cap.AddComponent<TextMesh>(); t2.font = font; cap.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            t2.text = step; t2.fontSize = 64; t2.characterSize = 0.07f; t2.anchor = TextAnchor.UpperCenter; t2.color = new Color(1f, 0.85f, 0.4f);
            var c = UnityEngine.Object.FindAnyObjectByType<Camera>(); Frame(c);
            cap.transform.position = c.transform.position + c.transform.forward * 6f + c.transform.up * 2.1f; t2.characterSize = 0.05f;
            cap.transform.rotation = c.transform.rotation;
            return made;
        }

        /// <summary>Frames both houses from the same diagonal, outside and above, every step (computed once from their bounds).</summary>
        static void Frame(Camera cam)
        {
            var all = new Bounds(Get("A").transform.position, Vector3.zero);
            foreach (var n in new[] { "A", "B" }) foreach (var r in Get(n).GetComponentsInChildren<Renderer>()) if (!r.name.StartsWith("Label")) all.Encapsulate(r.bounds);
            float ext = Mathf.Max(all.size.x, all.size.z) * 0.5f;
            cam.fieldOfView = 50f; cam.farClipPlane = 400f;
            cam.transform.position = all.center + new Vector3(0f, ext * 0.75f, -ext * 2.1f);
            cam.transform.LookAt(all.center + Vector3.down * all.size.y * 0.15f);
        }

        /// <summary>The same fixed camera every step, both houses in view, each labelled with its stable id.</summary>
        static void Shot(string name, string step = null)
        {
            if (!Graphics) return;
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            Frame(cam);
            var labels = Labels(step ?? name);
            Note("capture " + FairgroundShots.Capture(cam, Path.Combine(Out, name + ".png")));
            foreach (var l in labels) UnityEngine.Object.DestroyImmediate(l);
        }

        /// <summary>Each house's kitchen fridge with its body hidden (a cutaway), same framing for both, labelled.</summary>
        static void FridgeShots(string prefix)
        {
            if (!Graphics) return;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach (var n in new[] { "A", "B" })
            {
                var b = Get(n); var c = b.Container(Fridge);
                var hidden = b.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("fridge") && r.enabled).ToList();
                var fb = hidden.Count > 0 ? hidden[0].bounds : new Bounds(c.transform.position, Vector3.one);
                foreach (var r in hidden) r.enabled = false;
                var ghost = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.DestroyImmediate(ghost.GetComponent<Collider>());
                ghost.transform.position = fb.center; ghost.transform.localScale = fb.size;
                var gm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); gm.color = new Color(0.6f, 0.8f, 1f);
                ghost.GetComponent<Renderer>().sharedMaterial = gm;
                ghost.transform.localScale = new Vector3(fb.size.x, 0.02f, fb.size.z); ghost.transform.position = new Vector3(fb.center.x, fb.min.y, fb.center.z);
                var go = new GameObject("FridgeCam"); var cam = go.AddComponent<Camera>(); cam.fieldOfView = 60f;
                go.transform.position = new Vector3(fb.center.x, fb.max.y + 0.05f, fb.center.z);
                go.transform.rotation = Quaternion.LookRotation(Vector3.down, b.transform.forward);
                cam.nearClipPlane = 0.06f; cam.farClipPlane = fb.size.y + 0.3f;
                var lamp = new GameObject("FridgeLamp").AddComponent<Light>(); lamp.type = LightType.Point; lamp.range = 3f; lamp.intensity = 3f;
                lamp.transform.position = go.transform.position + Vector3.down * 0.2f;
                var lab = new GameObject("FridgeLabel"); var tm = lab.AddComponent<TextMesh>(); tm.font = font; lab.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                var L = new ShopLedger(Profile); L.Load();
                tm.text = $"HOUSE {n} fridge: {c.GlobalId}\nstored here: {L.StoredIn(c.GlobalId).Count}"; tm.fontSize = 48; tm.characterSize = 0.012f; tm.anchor = TextAnchor.UpperCenter; tm.color = Color.yellow;
                lab.transform.position = go.transform.position + go.transform.forward * 0.5f + go.transform.up * 0.22f; lab.transform.rotation = go.transform.rotation;
                Note("capture " + FairgroundShots.Capture(cam, Path.Combine(Out, $"{prefix}_house{n}_fridge.png")));
                UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(lab); UnityEngine.Object.DestroyImmediate(lamp.gameObject); UnityEngine.Object.DestroyImmediate(ghost);
                foreach (var r in hidden) r.enabled = true;
            }
        }

        // ------------------------------------------------------------------ part 1: edits, ids, store, unload

        public static void Part1()
        {
            Run(() =>
            {
                if (Directory.Exists(Profile)) Directory.Delete(Profile, true);
                Generate();
                var A = Get("A"); var B = Get("B");
                var type = A.type;
                Check("two identical bungalows from one shared prefab", A && B && PrefabUtility.GetCorrespondingObjectFromSource(A.gameObject) == PrefabUtility.GetCorrespondingObjectFromSource(B.gameObject));
                Check("each has its own permanent id", A.buildingInstanceId.Length > 0 && B.buildingInstanceId.Length > 0 && A.buildingInstanceId != B.buildingInstanceId, $"A {A.buildingInstanceId}  B {B.buildingInstanceId}");
                string bId = B.buildingInstanceId; _aId = A.buildingInstanceId; _bId = bId;
                File.WriteAllText(Path.Combine(Out, "ids.txt"), $"A {_aId}\nB {_bId}\n");
                // a duplicate gets a new id; the original keeps its own
                var dup = UnityEngine.Object.Instantiate(B.gameObject); dup.name = "Bungalow_B_copy";
                var dbi = dup.GetComponent<BuildingInstance>(); FPSKitBuildingIds.OnCreated(dup);   // the handler the editor's create event calls
                Check("a duplicate gets a new id; the original keeps its own", dbi.buildingInstanceId != bId && B.buildingInstanceId == bId, $"copy {dbi.buildingInstanceId}");
                UnityEngine.Object.DestroyImmediate(dup);
                // moving and renaming keep it
                B.transform.position += new Vector3(0.5f, 0, 0); B.name = "Bungalow_B_renamed"; RecordPlacement(B.gameObject); B.EnsureId();
                Check("moving and renaming keep the id", B.buildingInstanceId == bId);
                B.transform.position -= new Vector3(0.5f, 0, 0); B.name = "Bungalow_B"; RecordPlacement(B.gameObject);
                // rebuilding the same house keeps it
                B = Replace(B, type);
                Check("rebuilding the same house keeps the id", B.buildingInstanceId == bId, B.buildingInstanceId);
                Check("container ids are building id + local id", B.Container(Fridge).GlobalId == bId + "/" + Fridge && A.Container(Fridge).GlobalId != B.Container(Fridge).GlobalId, B.Container(Fridge).GlobalId);
                Ids("duplicate, move, rename, rebuild"); Shot("1_identical", "1. Two identical bungalows from one shared prefab");

                var blue = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Paint_Blue.mat");
                var terra = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Paint_Terracotta.mat");
                var doorNew = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Door_Walnut_Improved.mat");
                A.SetOverride("exterior_paint", blue);
                Check("A blue (its own override), B still the shared cream", N(ExtOf(A)) == "Paint_Blue" && N(ExtOf(B)) == "Paint_Cream_Default", $"A {N(ExtOf(A))}  B {N(ExtOf(B))}");
                Ids("A painted blue"); Shot("2_A_blue", "2. House A painted blue (its own override)");
                type.SlotNamed("exterior_paint").defaultMaterial = terra; EditorUtility.SetDirty(type); ApplyAll();
                Check("shared exterior to terracotta: only B changes", N(ExtOf(A)) == "Paint_Blue" && N(ExtOf(B)) == "Paint_Terracotta", $"A {N(ExtOf(A))}  B {N(ExtOf(B))}");
                Ids("shared paint changed"); Shot("3_shared_terracotta", "3. Shared exterior changed to terracotta: only B follows");
                // improve the shared front door: the type's door finish and a nameplate added to the prefab itself
                type.SlotNamed("front_door").defaultMaterial = doorNew; EditorUtility.SetDirty(type);
                var root = PrefabUtility.LoadPrefabContents(PrefabPath);
                var leaf = root.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith("Door_verandah-foyer"));
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube); plate.name = "FrontDoor_Nameplate_Brass";
                UnityEngine.Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.transform.SetParent(leaf.transform, false);
                plate.transform.position = leaf.bounds.center + Vector3.up * 0.35f; plate.transform.localScale = new Vector3(0.22f, 0.08f, 0.012f);
                plate.GetComponent<Renderer>().sharedMaterial = MatCopy(doorNew, "Brass_Nameplate", new Color(0.85f, 0.68f, 0.3f));
                root.GetComponent<BuildingInstance>().buildingInstanceId = "";      // editing the shared prefab never gives it an id
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); PrefabUtility.UnloadPrefabContents(root);
                ApplyAll();
                Note("after prefab save: " + string.Join(", ", UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(b => $"{b.name}:{b.buildingInstanceId}:{b.gameObject.activeInHierarchy}:{b.gameObject.scene.name}")));
                Note("scene roots: " + string.Join(", ", EditorSceneManager.GetActiveScene().GetRootGameObjects().Select(g => g.name)));
                A = Get("A"); B = Get("B");
                bool plates = A.GetComponentsInChildren<Transform>(true).Any(t => t.name == "FrontDoor_Nameplate_Brass") && B.GetComponentsInChildren<Transform>(true).Any(t => t.name == "FrontDoor_Nameplate_Brass");
                Check("improved shared front door: both update (finish and nameplate)", plates && N(DoorOf(A)) == "Door_Walnut_Improved" && N(DoorOf(B)) == "Door_Walnut_Improved", $"A {N(DoorOf(A))}  B {N(DoorOf(B))}  plates {plates}");
                Check("A keeps its blue through the door change", N(ExtOf(A)) == "Paint_Blue");
                Check("both houses keep their names through the shared prefab save", A && B, "");
                Ids("shared prefab saved (door improved)"); Shot("4_door_improved", "4. Shared front door improved (walnut + brass plate): both update");

                // households and belongings (the save): NPC family in A, a player household in B
                var L = new ShopLedger(Profile);
                L.DefineHousehold("hh.desai", "Desai family", A.buildingInstanceId, new[] { "npc.desai.ramesh", "npc.desai.meera", "npc.desai.kavya" }, null);
                L.DefineHousehold("hh.player1", "Player household", B.buildingInstanceId, null, new[] { ShopLedger.PlayerId, "player.guest2" });
                foreach (var bi in new[] { A, B })
                {
                    var c = bi.Container(Fridge);
                    L.DefineStorage(c.GlobalId, "kitchen fridge", bi.buildingInstanceId, bi == A ? "hh.desai" : "hh.player1", "", c.kind, c.slots, c.accepts);
                }
                L.DefineItem("cola_basin_500", "Basin Fizz cola 500 ml", 30, "drink", "small");
                L.Grant("grant-drink", "cola_basin_500", ShopLedger.PlayerId, "paid");
                string st = L.StoreOne("store-b", B.Container(Fridge).GlobalId, "cola_basin_500");
                Check("drink stored in B's fridge", st == $"ok:store:{B.Container(Fridge).GlobalId}#0", st);
                Check("occupancy recorded per address", L.HouseholdsAt(A.buildingInstanceId).Count == 1 && L.HouseholdsAt(B.buildingInstanceId)[0].playerMembers.Count == 2, "");
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
                Ids("scene saved");
                // unload both houses
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Check("both houses unloaded", UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None).Length == 0);
            }, "part1");
        }

        // ------------------------------------------------------------------ part 2 (a new process): reload, check, restore

        public static void Part2()
        {
            Run(() =>
            {
                var ids = File.ReadAllLines(Path.Combine(Out, "ids.txt")).Select(l => l.Split(' ')).ToDictionary(p => p[0], p => p[1]);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var A = Get("A"); var B = Get("B");
                Check("after restart: ids unchanged", A.buildingInstanceId == ids["A"] && B.buildingInstanceId == ids["B"], $"{A.buildingInstanceId} {B.buildingInstanceId}");
                var L = new ShopLedger(Profile); bool loaded = L.Load();
                var inB = L.StoredIn(B.Container(Fridge).GlobalId); var inA = L.StoredIn(A.Container(Fridge).GlobalId);
                Check("after restart: the drink is in B's fridge only", loaded && inB.Count == 1 && inA.Count == 0 && L.Bag().Count == 0, $"B {inB.Count} A {inA.Count} bag {L.Bag().Count}");
                if (inB.Count == 1)                                              // show it at its slot (a stand-in bottle)
                {
                    var anchor = B.Container(Fridge).slotAnchors[ShopLedger.SlotOfLocation(inB[0].location)];
                    var bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder); bottle.name = "Stored_cola_basin_500";
                    bottle.transform.SetParent(anchor, false); bottle.transform.localScale = new Vector3(0.09f, 0.13f, 0.09f);
                    var red = new Material(Shader.Find("Universal Render Pipeline/Unlit")); red.color = new Color(0.85f, 0.1f, 0.1f); bottle.GetComponent<Renderer>().sharedMaterial = red;
                }
                Shot("5a_after_restart", "5. After restart: A blue, B terracotta, drink in B only");
                FridgeShots("5b_after_restart");
                Check("after restart: A paint still its own blue, B terracotta", N(ExtOf(A)) == "Paint_Blue" && N(ExtOf(B)) == "Paint_Terracotta", $"A {N(ExtOf(A))}  B {N(ExtOf(B))}");
                // moving a household: occupancy only
                var drink = inB.Count == 1 ? inB[0] : null;
                L.MoveHousehold("hh.player1", A.buildingInstanceId);
                Check("moving the player household moves no belongings", drink != null && drink.owner == ShopLedger.PlayerId && ShopLedger.UnitOfLocation(drink.location) == B.Container(Fridge).GlobalId, drink?.location);
                L.MoveHousehold("hh.player1", B.buildingInstanceId);
                A.RestoreInherited("exterior_paint");
                Check("A restored to inherited paint: picks up terracotta", N(ExtOf(A)) == "Paint_Terracotta" && !A.Overrides("exterior_paint"), N(ExtOf(A)));
                Shot("5_A_restored_terracotta", "6. A restored to inherited paint: terracotta");
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            }, "part2");
        }

        static void Run(Action body, string part)
        {
            Lines.Clear(); _fail = 0;
            try { Directory.CreateDirectory(Out); body(); }
            catch (Exception e) { Check("exception", false, e.ToString()); }
            File.WriteAllText(Path.Combine(Out, $"report_{part}.txt"), string.Join("\n", Lines) + $"\nSUMMARY {part}: {Lines.Count(l => l.StartsWith("PASS"))} passed, {_fail} failed\n");
            Debug.Log($"[BuildingTest] SUMMARY {part}: {_fail} failed");
            if (Application.isBatchMode) EditorApplication.Exit(_fail == 0 ? 0 : 1);
        }

        static string ReadArg(string flag)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }

        [MenuItem("FPSKit/Buildings/Generate Two-Bungalow Test Scene")]
        static void GenerateMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Generate(); }
    }

    /// <summary>Gives a copied building its own id: the editor publishes every created object (duplicate, paste, prefab
    /// placement, undo of a delete); for each building under it whose id another live building holds, a new id.</summary>
    [InitializeOnLoad]
    public static class FPSKitBuildingIds
    {
        static FPSKitBuildingIds() { ObjectChangeEvents.changesPublished -= OnChanges; ObjectChangeEvents.changesPublished += OnChanges; }

        static void OnChanges(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
            {
                if (stream.GetEventType(i) != ObjectChangeKind.CreateGameObjectHierarchy) continue;
                stream.GetCreateGameObjectHierarchyEvent(i, out var e);
                if (EditorUtility.EntityIdToObject(e.entityId) is GameObject go) OnCreated(go);
            }
        }

        public static void OnCreated(GameObject go)
        {
            foreach (var bi in go.GetComponentsInChildren<BuildingInstance>(true)) bi.ReissueIfDuplicate();
        }
    }

    /// <summary>
    /// The address editor (his brief 2026-12-11): for the selected placed building, three actions:
    /// <b>Change building type</b> (keeps the id, address, households and every override the new type still has),
    /// <b>Change this address</b> (the address text, and a per-slot override of this house only), and
    /// <b>Restore inherited finish</b> (per slot: drop this house's override so later shared changes reach it again).
    /// </summary>
    public class FPSKitAddressEditor : EditorWindow
    {
        BuildingType _newType;
        string _search = "";
        Vector2 _scroll;

        /// <summary>Every placed building in the open scenes, by address (store numbers sort as numbers), so a property is
        /// picked by "Shop 12" or "2 Station Road", never by its internal id.</summary>
        void Picker()
        {
            EditorGUILayout.LabelField("Find a property", EditorStyles.boldLabel);
            _search = EditorGUILayout.TextField("Address or shop no.", _search);
            var all = FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(b => string.IsNullOrEmpty(_search) || b.address.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0
                         || b.name.IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(b => System.Text.RegularExpressions.Regex.Replace(b.address, @"\d+", m => m.Value.PadLeft(6, '0'))).ToList();
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(160));
            foreach (var b in all)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool sel = Selection.activeGameObject && Selection.activeGameObject.GetComponentInParent<BuildingInstance>() == b;
                    string own = b.overrides.Count > 0 ? $"  ({b.overrides.Count} own finish{(b.overrides.Count > 1 ? "es" : "")})" : "";
                    if (GUILayout.Toggle(sel, $"{(string.IsNullOrEmpty(b.address) ? b.name : b.address)}  ·  {(b.type ? b.type.displayName : "no type")}{own}", "Button") && !sel)
                    { Selection.activeGameObject = b.gameObject; EditorGUIUtility.PingObject(b.gameObject); SceneView.lastActiveSceneView?.FrameSelected(); }
                }
            }
            if (all.Count == 0) EditorGUILayout.LabelField("No placed buildings match.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space();
        }

        [MenuItem("FPSKit/Buildings/Address Editor")]
        static void Open() => GetWindow<FPSKitAddressEditor>("Address Editor");

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            Picker();
            var bi = Selection.activeGameObject ? Selection.activeGameObject.GetComponentInParent<BuildingInstance>() : null;
            if (!bi) { EditorGUILayout.HelpBox("Select a placed building (a BuildingInstance).", MessageType.Info); return; }
            EditorGUILayout.LabelField("Building", bi.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("buildingInstanceId", bi.buildingInstanceId);
            EditorGUILayout.LabelField("Type", bi.type ? bi.type.displayName : "none");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Change building type", EditorStyles.boldLabel);
            _newType = (BuildingType)EditorGUILayout.ObjectField("New type", _newType, typeof(BuildingType), false);
            using (new EditorGUI.DisabledScope(!_newType || _newType == bi.type))
                if (GUILayout.Button("Change building type (keeps id, address, households)"))
                    Selection.activeGameObject = FPSKitBuildingTest.Replace(bi, _newType).gameObject;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Change this address", EditorStyles.boldLabel);
            string addr = EditorGUILayout.TextField("Address", bi.address);
            if (addr != bi.address) { Undo.RecordObject(bi, "Change address"); bi.address = addr; EditorUtility.SetDirty(bi); PrefabUtility.RecordPrefabInstancePropertyModifications(bi); }
            if (!bi.type) return;
            foreach (var s in bi.type.slots)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool own = bi.Overrides(s.name);
                    var cur = bi.Resolve(s.name);
                    var pick = (Material)EditorGUILayout.ObjectField($"{s.name}{(own ? " (this house)" : " (inherited)")}", cur, typeof(Material), false);
                    if (pick != cur) { Undo.RecordObject(bi, "Override finish"); bi.SetOverride(s.name, pick); EditorUtility.SetDirty(bi); }
                    if (s.shared || !string.IsNullOrEmpty(s.defaultText))
                    {
                        string cur2 = bi.ResolveText(s.name);
                        string nt = EditorGUILayout.TextField(cur2, GUILayout.Width(220));
                        if (nt != cur2) { Undo.RecordObject(bi, "Own sign text"); bi.SetOverride(s.name, bi.OverrideFor(s.name), nt); EditorUtility.SetDirty(bi); }
                    }
                    using (new EditorGUI.DisabledScope(!own))
                        if (GUILayout.Button("Restore inherited finish", GUILayout.Width(170))) { Undo.RecordObject(bi, "Restore finish"); bi.RestoreInherited(s.name); EditorUtility.SetDirty(bi); }
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Households (occupancy only; belongings keep their owner and place)", EditorStyles.miniBoldLabel);
            foreach (var h in bi.households) EditorGUILayout.LabelField("  " + h.name, string.Join(", ", h.members.Select(m => m.name + (m.player ? " (player)" : ""))));
        }
    }
}
#endif
