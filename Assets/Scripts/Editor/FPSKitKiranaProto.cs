#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The playable Kesar kirana prototype (his brief 2026-12-09; Unity import approved for these test pieces only): the
    /// approved D Shop-House with the kirana_a fit-out and the Patel family home, the closed shop next door, one soap bay
    /// of single bars, a self-checkout kiosk, the family's TV and the player's tiffin, the reach-checked prompt, the
    /// ledger and its tests (<see cref="KiranaProtoGame"/>, <see cref="ReachInteractor"/>, <see cref="ShopLedger"/>,
    /// <see cref="KiranaProtoTests"/>), on a stand-in first-person controller that reads the game's bindings. Built as a
    /// small Linux player. Everything it makes is git-ignored tool output passed to the build directly: no production
    /// scene, prefab, material, project setting or Build Settings entry is touched.
    /// Input: Assets/FPSKit_Generated/KiranaProto/Source from Tools/blender/export_kirana_proto.py.
    /// Batch: -executeMethod FPSKit.EditorTools.FPSKitKiranaProto.BuildBatch [-kpBuildOut path/KesarKirana.x86_64]
    /// </summary>
    public static class FPSKitKiranaProto
    {
        public const string Folder = "Assets/FPSKit_Generated/KiranaProto";
        const string Src = Folder + "/Source";
        public const string ScenePath = Folder + "/KesarKiranaProto.unity";
        const string DefaultOut = "Build/KiranaProto/KesarKirana.x86_64";

        [Serializable] class Pick { public string @object, kind, label, item, access, shop, owner, place, name, rack, rear, hinge, door_id, home, storage_kind; public long price; public int shelf, capacity, run; public float[] face; public string[] slots, accepts; }
        [Serializable] class Meta { public List<Pick> picks; public List<string> volumes; }

        public static void BuildBatch()
        {
            try
            {
                string kf = ReadArg("-kpFolder");                 // the 2026-12-11 review build: its own export and scene
                bool two = Environment.GetCommandLineArgs().Contains("-kpTwoHouses");     // the two-house acceptance build
                string scene = kf == null ? Generate() : Generate(kf + "/Source", kf, kf + (two ? "/KesarTwoPatelHouses.unity" : "/KesarKiranaReview.unity"), two);
                Build(scene, ReadArg("-kpBuildOut") ?? DefaultOut);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[FPSKitKiranaProto] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("FPSKit/Walkthrough/Generate Kirana Prototype Scene")]
        public static void GenerateMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Generate();
        }

        static string ShopIdFor(string key) => key == "closed_neighbour" ? KiranaProtoGame.ClosedShop : KiranaProtoGame.KiranaShop;

        public static string Generate() => Generate(Src, Folder, ScenePath);

        /// <summary>The same scene from another export folder (the inspection walkthrough passes its finishing-pass copy):
        /// <paramref name="src"/> holds KiranaProto.fbx and kirana_proto.json, generated materials go to
        /// <paramref name="folder"/>, the scene to <paramref name="scenePath"/>.</summary>
        public static string Generate(string src, string folder, string scenePath, bool twoHouses = false)
        {
            string Src = src, Folder = folder, ScenePath = scenePath;
            foreach (var f in new[] { "KiranaProto.fbx", "kirana_proto.json" })
                if (!File.Exists($"{Src}/{f}")) throw new FileNotFoundException($"{Src}/{f} missing: run Tools/blender/export_kirana_proto.py first");
            AssetDatabase.Refresh();
            string fbx = $"{Src}/KiranaProto.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
            mi.globalScale = 1f; mi.useFileScale = true; mi.importCameras = false; mi.importLights = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.isReadable = true; mi.addCollider = false;
            mi.SaveAndReimport();
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Src }))          // the palette is point-sampled, terrazzo mirrors
            {
                var tp = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(tp) is TextureImporter ti)) continue;
                string tn = Path.GetFileName(tp).ToLowerInvariant();
                bool ch = false;
                if (tn.Contains("palette") && ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ch = true; }
                if (tn.Contains("terrazzo") && ti.wrapMode != TextureWrapMode.Mirror) { ti.wrapMode = TextureWrapMode.Mirror; ch = true; }
                if (ch) ti.SaveAndReimport();
            }
            var meta = JsonUtility.FromJson<Meta>(File.ReadAllText($"{Src}/kirana_proto.json"));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.5f; sun.color = new Color(1f, 0.94f, 0.84f);
            sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.64f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.52f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.33f, 0.3f);

            Directory.CreateDirectory(Folder);
            var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.62f, 0.56f, 0.46f) };
            AssetDatabase.CreateAsset(groundMat, Folder + "/Ground.mat");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Street ground"; ground.transform.position = new Vector3(0f, -0.53f, 0f); ground.transform.localScale = new Vector3(120f, 1f, 120f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMat; ground.isStatic = true;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.name = "Kesar_D_ShopHouse_Patel_Kirana_and_Closed_Neighbour";
            var vols = new Dictionary<string, Bounds>();
            int cols = 0, doors = 0;
            var picks = new HashSet<string>(meta.picks.Select(p => p.@object));
            foreach (var p in meta.picks) if (!string.IsNullOrEmpty(p.rear)) foreach (var r in p.rear.Split(',')) picks.Add(r);
            foreach (var t in model.GetComponentsInChildren<Transform>(true).ToList())
            {
                if (!t) continue;
                var mf = t.GetComponent<MeshFilter>();
                string n = t.name;
                if (n.StartsWith("VOL_") && t.GetComponent<Renderer>())
                {
                    vols[n] = t.GetComponent<Renderer>().bounds;
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                    continue;
                }
                bool pick = picks.Contains(n);
                t.gameObject.isStatic = !pick;
                if (n.Contains("COL_") && mf)
                {
                    t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    UnityEngine.Object.DestroyImmediate(t.GetComponent<MeshRenderer>()); UnityEngine.Object.DestroyImmediate(mf); cols++;
                }
                else if ((n.StartsWith("Door_") || n.StartsWith("NB_Door_") || n.StartsWith("Gate_")) && mf)
                {
                    t.gameObject.AddComponent<BoxCollider>(); doors++;
                }
                else if ((n == "KIOSK_body" || n == "FRIDGE_body" || n == "HFRIDGE_body") && mf)
                    t.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;      // exact: a ledge or an open front must not wall off what it holds
                else if ((n == "FRIDGE_frame" || n == "HFRIDGE_leaf") && mf)
                {
                    t.gameObject.isStatic = false;
                    t.gameObject.AddComponent<BoxCollider>();                                    // the closed door is solid: it blocks reaching the drinks
                }
                else if (n.StartsWith("FRIDGE_") || n.StartsWith("HFRIDGE_")) t.gameObject.isStatic = false;
            }
            Bounds V(string name) => vols.TryGetValue(name, out var b) ? b : throw new Exception($"volume {name} missing");

            var screenMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Kiosk_Screen" };
            screenMat.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.07f));
            screenMat.EnableKeyword("_EMISSION"); screenMat.SetColor("_EmissionColor", new Color(0.9f, 0.55f, 0.15f) * 0.35f);
            screenMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(screenMat, Folder + "/Kiosk_Screen.mat");

            int nTargets = 0, units = 0;
            var byName = new Dictionary<string, Transform>();
            foreach (var x in model.GetComponentsInChildren<Transform>(true)) byName[x.name] = x;
            foreach (var p in meta.picks)
            {
                var go = (byName.TryGetValue(p.@object, out var gt) ? gt : null)?.gameObject ?? throw new Exception($"pick {p.@object} not in the model");
                var rends = go.GetComponentsInChildren<Renderer>(true);
                if (!string.IsNullOrEmpty(p.rear))                 // a column: the front pack, then the packs behind it
                    rends = rends.Concat(p.rear.Split(',').Select(r => byName.TryGetValue(r, out var rt) ? rt.GetComponent<Renderer>() : throw new Exception($"unit {r} missing"))).ToArray();
                var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                b.Expand(0.01f);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.center = go.transform.InverseTransformPoint(b.center);
                var size = go.transform.InverseTransformVector(b.size);
                box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                var st = go.AddComponent<ShopTarget>();
                st.access = V(p.access);
                st.shown = rends;
                st.label = p.label;
                if (p.face != null && p.face.Length == 3) st.facing = new Vector3(-p.face[0], p.face[2], -p.face[1]).normalized;   // Blender (x, y, z) -> Unity (-x, z, -y)
                string key = p.@object.StartsWith("PICK_") ? p.@object.Substring(5) : p.@object;
                switch (p.kind)
                {
                    case "shelf_slot":
                        st.kind = ShopTarget.Kind.ShelfSlot; st.shopId = ShopIdFor(p.shop);
                        st.targetId = st.shopId + (p.shop == "closed_neighbour" ? "/crate/" : key.StartsWith("soap_") || key.StartsWith("tea_")
                            ? "/care_rack/bay3/" : $"/{p.rack}_rack/shelf{p.shelf}/") + key;
                        st.itemId = p.item; st.itemName = p.name; st.price = p.price;
                        st.capacity = Mathf.Max(1, p.capacity); units += st.capacity;
                        if (st.capacity != rends.Length) throw new Exception($"{p.@object}: capacity {st.capacity} but {rends.Length} unit meshes");
                        st.ticketGroup = p.rack == "fridge" ? $"fridge/s{p.shelf}/x" : p.run > 0 ? $"{p.rack}/s{p.shelf}/x" : $"{p.rack}/bay/{p.item}";
                        if (p.rack == "fridge") st.targetId = st.shopId + $"/fridge/shelf{p.shelf}/{key}";
                        break;
                    case "door":
                        st.kind = ShopTarget.Kind.Door;
                        st.shopId = string.IsNullOrEmpty(p.shop) ? "" : ShopIdFor(p.shop);
                        st.targetId = !string.IsNullOrEmpty(p.door_id) ? p.door_id : st.shopId + "/fridge/door";
                        st.shown = new Renderer[0];
                        st.hinge = byName[string.IsNullOrEmpty(p.hinge) ? "FRIDGE_door" : p.hinge];
                        {
                            var acc = st.access.center; var h = st.hinge; var q = h.rotation;   // open toward the customer
                            h.rotation = Quaternion.AngleAxis(60f, Vector3.up) * q; float dPlus = Vector3.Distance(go.GetComponent<Renderer>().bounds.center, acc);
                            h.rotation = Quaternion.AngleAxis(-60f, Vector3.up) * q; float dMinus = Vector3.Distance(go.GetComponent<Renderer>().bounds.center, acc);
                            h.rotation = q;
                            st.openSign = dPlus < dMinus ? 1f : -1f;
                        }
                        break;
                    case "checkout":
                        st.kind = ShopTarget.Kind.Checkout; st.shopId = ShopIdFor(p.shop); st.targetId = st.shopId + "/self_checkout";
                        st.shown = new Renderer[0];
                        go.GetComponent<Renderer>().sharedMaterial = screenMat;
                        break;
                    case "storage":                       // a home fridge or cupboard (his brief 2026-12-11)
                        st.kind = ShopTarget.Kind.Storage; st.shopId = "";
                        st.targetId = p.place; st.homeId = p.home; st.doorId = p.door_id ?? ""; st.storageKind = p.storage_kind;
                        st.accepts = p.accepts ?? new string[0];
                        st.slotAnchors = (p.slots ?? new string[0]).Select(a => byName.TryGetValue(a, out var at) ? at : throw new Exception($"storage slot {a} missing")).ToArray();
                        st.shown = new Renderer[0];
                        go.GetComponent<Renderer>().enabled = false;      // the cavity is an aim box, not something to see
                        foreach (var a in st.slotAnchors) a.gameObject.isStatic = false;
                        break;
                    default:
                        st.kind = ShopTarget.Kind.Household; st.shopId = "";
                        st.targetId = "pickup." + p.place + "." + key;
                        break;
                }
                nTargets++;
            }

            // a product row: neighbouring columns of the same product on one shelf (one price ticket, cleared together)
            foreach (var shelf in model.GetComponentsInChildren<ShopTarget>(true).Where(t => t.kind == ShopTarget.Kind.ShelfSlot && t.ticketGroup.Contains("/s"))
                         .GroupBy(t => t.ticketGroup.Substring(0, t.ticketGroup.LastIndexOf('/'))))
            {
                string prev = null, group = null;
                foreach (var t in shelf.OrderBy(t => t.name, StringComparer.Ordinal))
                {
                    if (t.itemId != prev) { group = $"{shelf.Key}/{t.itemId}@{t.name}"; prev = t.itemId; }
                    t.ticketGroup = group;
                }
            }

            // light the rooms the test uses (tube lights in the shop, the living room, the store)
            foreach (var (vn, i) in new[] { ("VOL_shop_main", 3.2f), ("VOL_shop_store", 1.6f), ("VOL_access_patel_living", 2.6f) })
            {
                var b = V(vn);
                var l = new GameObject("Light_" + vn).AddComponent<Light>();
                l.type = LightType.Point; l.range = 7f; l.intensity = i; l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.None;
                l.transform.position = new Vector3(b.center.x, vn.Contains("living") ? b.min.y + 2.5f : b.max.y - 0.5f, b.center.z);
            }

            // player
            var spawn = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "KP_Spawn");
            var shopMain = V("VOL_shop_main");
            var player = new GameObject("Player");
            var cc = player.AddComponent<CharacterController>();
            cc.radius = 0.3f; cc.height = 1.63f; cc.center = new Vector3(0f, 0.815f, 0f); cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            var look = shopMain.center - spawn.position; look.y = 0f;
            player.transform.SetPositionAndRotation(spawn.position + Vector3.up * 0.05f, Quaternion.LookRotation(look.normalized, Vector3.up));
            var eye = new GameObject("Eye"); eye.transform.SetParent(player.transform, false); eye.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            var cam = eye.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 250f; cam.fieldOfView = 70f; cam.tag = "MainCamera";
            eye.AddComponent<AudioListener>();
            var ctl = player.AddComponent<KiranaProtoController>(); ctl.view = eye.transform;
            var reach = player.AddComponent<ReachInteractor>(); reach.eye = eye.transform;

            var sys = new GameObject("KiranaProto");
            sys.SetActive(false);                       // fields set before Awake
            var game = sys.AddComponent<KiranaProtoGame>();
            game.shopInside = new[] { shopMain, V("VOL_shop_store"), V("VOL_shop_wc") };
            game.interactor = reach; game.player = player.transform; game.eye = eye.transform; game.movement = ctl;
            var tests = sys.AddComponent<KiranaProtoTests>();
            tests.game = game; tests.controller = ctl;
            var signs = sys.AddComponent<KiranaProtoSigns>();
            signs.game = game;
            signs.kioskBody = byName["KIOSK_body"].GetComponent<Renderer>();
            signs.kioskScreen = byName["KIOSK_screen"].GetComponent<Renderer>();
            signs.fridgeSign = byName["FRIDGE_sign"].GetComponent<Renderer>();
            var signMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Fridge_Sign" };
            signMat.SetColor("_BaseColor", new Color(0.6f, 0.08f, 0.08f));
            signMat.EnableKeyword("_EMISSION"); signMat.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.2f) * 0.8f);
            signMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(signMat, Folder + "/Fridge_Sign.mat");
            signs.fridgeSign.sharedMaterial = signMat;
            var glassMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Fridge_Glass" };    // see-through, its own part
            glassMat.SetFloat("_Surface", 1f); glassMat.SetFloat("_Blend", 0f);
            glassMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); glassMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            glassMat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); glassMat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            glassMat.SetFloat("_ZWrite", 0f); glassMat.SetFloat("_Smoothness", 0.92f);
            glassMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); glassMat.SetOverrideTag("RenderType", "Transparent");
            glassMat.renderQueue = (int)RenderQueue.Transparent;
            glassMat.SetColor("_BaseColor", new Color(0.82f, 0.9f, 0.95f, 0.14f));
            AssetDatabase.CreateAsset(glassMat, Folder + "/Fridge_Glass.mat");
            byName["FRIDGE_glass"].GetComponent<Renderer>().sharedMaterial = glassMat;
            var demo = sys.AddComponent<KiranaProtoDemo>();
            demo.game = game; demo.controller = ctl;
            if (twoHouses) PlaceTwoHouses(model, folder, game);
            sys.SetActive(true);

            // every textured Blender material must arrive with its texture (the first build had none: blank white shelves)
            var mats = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct()
                .Where(m => !m.name.StartsWith("KIT_") && !m.name.StartsWith("KIOSK_") && !m.name.StartsWith("SIGN_")).ToList();   // v5: the shared kits are plain colour by design
            int textured = mats.Count(m => m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"));
            Debug.Log($"[FPSKitKiranaProto] materials {mats.Count}, with a base texture {textured}; untextured: " +
                      string.Join(", ", mats.Where(m => !(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))).Select(m => m.name).Take(30)));
            if (textured < mats.Count / 2) throw new Exception($"only {textured} of {mats.Count} materials have a texture");
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[FPSKitKiranaProto] scene {ScenePath}: {cols} collider meshes, {doors} door/kiosk boxes, {nTargets} targets, {units} shelf units, {vols.Count} volumes");
            if (nTargets < 200) throw new Exception($"only {nTargets} targets");
            return ScenePath;
        }

        /// <summary>
        /// The two-house acceptance scene (his test, 2026-12-11): the finished Patel shop-house becomes one shared building
        /// type (a prefab), placed twice on the street as House A and House B, each with its own permanent id. Every
        /// fridge, shelf, door and till in a copy takes its id from its building at runtime (KiranaProtoGame.LocalizeIds);
        /// the shop's inside boxes are given per copy here.
        /// </summary>
        static void PlaceTwoHouses(GameObject model, string folder, KiranaProtoGame game)
        {
            var bounds = new Bounds(model.transform.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            var biA = model.AddComponent<BuildingInstance>(); biA.buildingInstanceId = "";      // the shared prefab never holds an id
            model.AddComponent<BuildingFinishSlots>();
            string tp = folder + "/PatelShopHouse.buildingtype.asset";
            var type = AssetDatabase.LoadAssetAtPath<BuildingType>(tp);
            if (!type) { type = ScriptableObject.CreateInstance<BuildingType>(); AssetDatabase.CreateAsset(type, tp); }
            biA.buildingInstanceId = "";
            biA.authoredWorldToLocal = model.transform.worldToLocalMatrix;        // the reach boxes were authored in this pose
            var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(model, folder + "/PatelShopHouse.prefab", InteractionMode.AutomatedAction);
            type.typeId = "kesar.shophouse.patel_kirana"; type.displayName = "Kesar Shop-House: Patel kirana + home"; type.prefab = prefab;
            EditorUtility.SetDirty(type); AssetDatabase.SaveAssets();
            BuildingInstance Setup(GameObject go, string letter, string addr)
            {
                var bi = go.GetComponent<BuildingInstance>();
                go.name = $"House {letter} · Patel shop-house";
                bi.type = type; bi.address = $"House {letter}, {addr}";
                bi.ReissueIfDuplicate();
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bi);
                return bi;
            }
            biA = Setup(model, "A", "1 Bazaar Row, Kesar");
            Vector3 off = Vector3.right * (bounds.size.x + 6f);
            var bgo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model.scene);
            bgo.transform.position = model.transform.position + off;
            var biB = Setup(bgo, "B", "2 Bazaar Row, Kesar");
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.name.StartsWith("Light_VOL")).ToList())
                UnityEngine.Object.Instantiate(l.gameObject, l.transform.position + off, l.transform.rotation).name = l.name + "_B";
            // the shop's inside: the same three boxes per copy, each with its copy's shop id
            var boxes = game.shopInside;
            game.shopInside = boxes.Concat(boxes.Select(b => new Bounds(b.center + off, b.size))).ToArray();
            string shopA = KiranaProtoGame.InBuilding(biA.buildingInstanceId, KiranaProtoGame.KiranaShop), shopB = KiranaProtoGame.InBuilding(biB.buildingInstanceId, KiranaProtoGame.KiranaShop);
            game.shopInsideIds = boxes.Select(_ => shopA).Concat(boxes.Select(_ => shopB)).ToArray();
            game.shopInsideId = shopA;
            Debug.Log($"[FPSKitKiranaProto] two houses: A {biA.buildingInstanceId} ({biA.address})  B {biB.buildingInstanceId} ({biB.address}) offset {off.x:0.0} m");
            if (biA.buildingInstanceId == biB.buildingInstanceId || string.IsNullOrEmpty(biA.buildingInstanceId)) throw new Exception("the two houses must have two different ids");
        }

        static void Build(string scene, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene }, locationPathName = output,
                target = BuildTarget.StandaloneLinux64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[FPSKitKiranaProto] build {s.result}: {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalSeconds:0} s -> {output}");
            if (s.result != BuildResult.Succeeded) throw new Exception($"kirana prototype build {s.result} with {s.totalErrors} error(s)");
        }

        static string ReadArg(string flag)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}
#endif
