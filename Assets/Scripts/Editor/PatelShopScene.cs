#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Building 1 (Patel Provision Store and home), refined 2026-12-15, as a playable test scene: the approved kirana
    /// shop system and Kesar UI on the new model, every door, drawer and lid working, every loose object liftable.
    /// Source: BuildingApproval/PatelKirana_01_Review/Refine (refine.py, then export.py). Reuses the PatelWalk atlases and
    /// floor materials read-only; writes only Assets/FPSKit_Generated/PatelShop. Menus: Tools > Patel.
    /// </summary>
    public static class PatelShopScene
    {
        const string Src = "BuildingApproval/PatelKirana_01_Review/Refine/";
        const string Pack = "BuildingApproval/PatelKirana_01_Review/SurfacePack_01/Textures/";
        const string Old = "Assets/FPSKit_Generated/PatelWalk/";
        public const string Folder = "Assets/FPSKit_Generated/PatelShop/";
        /// <summary>The packed version (PatelShopPack), approved 2026-12-16; the unpacked one before it was deleted on his word the same day.</summary>
        public const string ScenePath = Folder + "PatelShopPacked.unity";
        const string Home = "home.kesar.d01.patel";
        const string Pending = "PatelShop.OneShot";

        /// <summary>Copies a source in from the review folder when it is there and newer; the Studio only has the copies.</summary>
        static void Bring(string from, string to)
        {
            if (File.Exists(from) && (!File.Exists(to) || File.GetLastWriteTimeUtc(from) > File.GetLastWriteTimeUtc(to))) File.Copy(from, to, true);
            if (!File.Exists(to)) throw new FileNotFoundException(from);
        }

        // ------------------------------------------------------------------ materials
        static Texture2D Tex(string from, string name, bool alpha = false, bool point = false, bool linear = false)
        {
            string to = Folder + name + ".png";
            Bring(from, to);
            AssetDatabase.ImportAsset(to);
            var ti = (TextureImporter)AssetImporter.GetAtPath(to);
            ti.textureType = TextureImporterType.Default; ti.textureShape = TextureImporterShape.Texture2D; ti.sRGBTexture = !linear; ti.isReadable = false; ti.streamingMipmaps = false;
            ti.maxTextureSize = 1024; ti.alphaIsTransparency = alpha; ti.mipmapEnabled = !point;
            ti.wrapMode = alpha || point ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            ti.filterMode = point ? FilterMode.Point : FilterMode.Trilinear; ti.anisoLevel = point || alpha ? 1 : 4;
            ti.textureCompression = point ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
            if (!point)
            {
                var a = ti.GetPlatformTextureSettings("Android");
                a.name = "Android"; a.overridden = true; a.maxTextureSize = 1024; a.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(a);
            }
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(to) ?? throw new Exception($"{to} did not import as a picture");
        }

        static Material Mat(string name, Texture2D tex, float smooth, Color? colour = null, bool clear = false)
        {
            string path = Folder + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", colour ?? Color.white); m.SetFloat("_Smoothness", smooth);
            if (clear)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
                m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Dictionary<string, Material> Materials()
        {
            var d = new Dictionary<string, Material>();
            foreach (var k in new[] { "Patel_Structure", "Patel_Objects", "Patel_Goods", "Patel_Heritage", "Patel_Glass", "Stone_Kota", "Stone_Oxide", "Stone_Bath", "Stone_Clay", "Stone_Sand" })
                d[k] = AssetDatabase.LoadAssetAtPath<Material>(Old + k + ".mat") ?? throw new FileNotFoundException(Old + k + ".mat: run Tools > Patel > Refresh shop walkthrough once");
            foreach (var k in new[] { "Paint_Cream", "Paint_Green", "Paint_Line" }) d[k] = Mat(k, Tex(Src + "Textures/" + k + ".png", k), 0.08f);
            foreach (var k in new[] { "Tile_Cream", "Tile_Green", "Tile_Blue", "Tile_Band" }) d[k] = Mat(k, Tex(Src + "Textures/" + k + ".png", k), 0.62f);
            foreach (var (k, shine) in new[] { ("Roof_Terracotta", 0.06f), ("Band_Red", 0.14f), ("Paint_Rose", 0.06f), ("Stone_Black", 0.22f), ("Yard_Concrete", 0.05f), ("Road_Asphalt", 0.08f) })
                d[k] = Mat(k, Tex(Src + "Textures/" + k + ".png", k), shine);
            d["Cloth_Jute"] = Mat("Cloth_Jute", Tex(Src + "Textures/Cloth_Jute.png", "Cloth_Jute"), 0.03f);
            d["Wood_Teak"] = Mat("Wood_Teak", Tex("BuildingApproval/PatelKirana_01_Review/Interiors/Textures/Teak.png", "Wood_Teak"), 0.35f);
            var pal = Mat("Refine_Palette", Tex(Src + "Textures/Refine_Palette.png", "Refine_Palette", point: true), 1f);
            pal.SetTexture("_MetallicGlossMap", Tex(Src + "Textures/Refine_PaletteGloss.png", "Refine_PaletteGloss", point: true, linear: true));
            pal.EnableKeyword("_METALLICSPECGLOSSMAP"); pal.SetFloat("_SmoothnessTextureChannel", 0f);
            d["Refine_Palette"] = pal;
            d["Refine_Glass"] = Mat("Refine_Glass", null, 0.93f, new Color(0.80f, 0.89f, 0.93f, 0.15f), clear: true);
            var mirror = Mat("Refine_Mirror", null, 0.96f, new Color(0.74f, 0.80f, 0.83f)); mirror.SetFloat("_Metallic", 0.9f); d["Refine_Mirror"] = mirror;
            foreach (var (k, f) in new[] { ("RustRunoff", "01_Rust_Runoff"), ("RustFlaking", "02_Rust_Flaking"), ("RustFreckles", "03_Rust_Freckles"), ("CrackHairline", "04_Crack_Hairline"),
                ("CrackStepped", "05_Crack_Stepped"), ("CrackCrazing", "06_Crack_Crazing"), ("DampLeak", "09_Moisture_Leak"), ("DampRising", "10_Moisture_RisingDamp") })
                d["Decal_" + k] = Mat("Decal_" + k, Tex(Pack + f + ".png", "Decal_" + k, alpha: true), 0.05f, clear: true);
            return d;
        }

        // ------------------------------------------------------------------ the scene
        [MenuItem("Tools/Patel/Rebuild Building 1 shop test")]
        public static void BuildMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            const string fbx = "PatelPacked.fbx", slots = "SlotsPacked.txt", from = Src + "Packed/";
            Bring(from + fbx, Folder + fbx); Bring(from + "Slots.tsv", Folder + slots); Bring(from + "Rest.tsv", Folder + "PackRest.txt"); Bring(Src + "Goods.tsv", Folder + "Goods.txt");
            AssetDatabase.Refresh();
            var mats = Materials();
            var mi = (ModelImporter)AssetImporter.GetAtPath(Folder + fbx);
            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.materialName = ModelImporterMaterialName.BasedOnMaterialName; mi.isReadable = true;      // the carry physics and the storage display read the meshes
            mi.SaveAndReimport();
            var slotsOf = File.ReadAllLines(Folder + slots).Select(l => l.Split('\t')).ToDictionary(r => r[0], r => r.Skip(1).ToArray());
            var goods = File.ReadAllLines(Folder + "Goods.txt").Select(l => l.Split('\t')).ToDictionary(r => r[0], r => (name: r[1], price: long.Parse(r[2])));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + fbx));
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "Building 1 · Patel Provision Store and home";
            var by = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) by[t.name] = t;
            Vector3 O() => by["MapOrigin"].position;
            Vector3 North() => by["MapNorth"].position - O();
            // the street runs along x and the house goes back toward -z, as the approved kirana stands (the dashboard's place names read it)
            root.transform.localScale /= North().magnitude;
            root.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(North(), Vector3.back, Vector3.up), Vector3.up) * root.transform.rotation;
            root.transform.position -= O();
            Vector3 east = (by["MapEast"].position - O()).normalized, north = North().normalized;
            if (Vector3.Dot(Vector3.Cross(north, Vector3.up), east) < -0.9f == false && Vector3.Dot(Vector3.Cross(Vector3.up, north), east) < 0.9f) throw new Exception($"the model is mirrored or turned: east {east} north {north}");
            Vector3 origin = O();                                                                      // kept: the markers are removed before the lamps are hung
            Vector3 At(float x, float y, float z) => origin + east * x + north * y + Vector3.up * z;
            Bounds Box(float x0, float y0, float z0, float x1, float y1, float z1) { var b = new Bounds(At(x0, y0, z0), Vector3.zero); b.Encapsulate(At(x1, y1, z1)); return b; }

            var shopMain = Box(-2.88f, 1.86f, 0.45f, 0.54f, 8.54f, 3.6f);
            var shopStore = Box(-2.88f, 8.66f, 0.45f, 2.88f, 10.89f, 3.6f);
            var shopWc = Box(0.66f, 6.6f, 0.45f, 2.88f, 8.54f, 3.6f);
            Bounds Floor(float z) => Box(-3.3f, 0.4f, z - 0.15f, 3.3f, 13.2f, z + 0.9f);              // where the feet may be, per storey
            string shop = KiranaProtoGame.KiranaShop;

            var portable = new (string key, string label, float kg, string item)[]
            {
                ("Loose_carton", "stock carton", 3.2f, null), ("Loose_", "pack", 0.4f, null), ("jar_barni", "sweets jar", 0.9f, null), ("dining_chair", "chair", 4.7f, null),
                ("scale_digital", "weighing scale", 2.3f, null), ("cash_tray", "cash tray", 0.6f, null), ("scoop", "grain scoop", 0.3f, null), ("water_bottle", "steel water bottle", 0.75f, "bottle_steel"),
                ("tiffin", "your tiffin", 0.95f, "tiffin_home"), ("pressure_cooker", "pressure cooker", 2.4f, "cooker_pressure"), ("masala_dabba", "spice box", 0.6f, "box_spice"),
                ("steel_utensil", "steel utensils", 1.5f, "utensils_steel"), ("books_stack", "books", 1.8f, "books_home"), ("ledger_books", "account book", 0.65f, "book_accounts"),
                ("school_bag", "school bag", 2.1f, "bag_school"), ("floor_cushion", "cushion", 0.7f, null), ("planter_pot", "plant pot", 3.5f, null), ("crate_bottles", "bottle crate", 5.6f, null),
            };
            int nGoods = 0, nHome = 0, nProps = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials; var keys = slotsOf[r.name];
                for (int i = 0; i < ms.Length; i++)
                {
                    string want = ms[i] && mats.ContainsKey(ms[i].name) ? ms[i].name : keys[Mathf.Min(keys.Length - 1, i + Mathf.Max(0, keys.Length - ms.Length))];
                    ms[i] = mats[want];
                }
                r.sharedMaterials = ms;
                var go = r.gameObject; string n = r.name;
                if (n.StartsWith("LOD") || n.StartsWith("REST_")) continue;
                if (n.StartsWith("Decal_")) { r.shadowCastingMode = ShadowCastingMode.Off; continue; }
                var e = portable.FirstOrDefault(p => n.Contains(p.key));
                if (e.key == null) { go.AddComponent<MeshCollider>(); continue; }
                nProps++;
                var mb = r.GetComponent<MeshFilter>().sharedMesh.bounds; var ls = go.transform.lossyScale;
                Vector3 pad = new Vector3(0.012f / Mathf.Abs(ls.x), 0.012f / Mathf.Abs(ls.y), 0.012f / Mathf.Abs(ls.z));
                BoxCollider Trigger() { var b = go.AddComponent<BoxCollider>(); b.isTrigger = true; b.center = mb.center; b.size = mb.size + pad; return b; }
                Vector3 c = r.bounds.center; float bz = c.y;
                string label = e.label;
                if ((n.StartsWith("Loose_") && bz < 3.6f) || e.key == "jar_barni")
                {
                    Trigger();
                    var t = go.AddComponent<ShopTarget>();
                    string pid, rack; (string name, long price) info;
                    if (e.key == "jar_barni") { pid = "jar_sweets"; rack = "top"; info = ("Jar of sweets", 120); }
                    else
                    {
                        var w = n.Split('_'); rack = w[w.Length - 2]; pid = string.Join("_", w, 1, w.Length - 3); info = goods[pid];
                        pid = pid switch { "cola" => "cola_bottle", "lemon" => "lemon_bottle", "orange" => "soda_orange", "carton" => "carton_stock", _ => pid };
                    }
                    t.kind = ShopTarget.Kind.ShelfSlot; t.shopId = shop; t.targetId = $"{shop}/b1/{n}"; t.itemId = pid; t.itemName = info.name; t.label = label = info.name; t.price = info.price;
                    t.capacity = 1; t.shown = new Renderer[] { r }; t.access = Floor(0.45f);
                    t.facing = rack == "18" || rack[0] == 'C' ? -east : rack[0] == 'K' || rack[0] == 'S' || rack == "top" ? -north : east;
                    if (rack[0] != 'S' && rack != "top") t.ticketGroup = $"{rack}/{Mathf.RoundToInt(r.bounds.min.y * 12f)}/";      // completed below: one ticket per run
                    nGoods++;
                }
                else if (e.item != null)
                {
                    Trigger();
                    var t = go.AddComponent<ShopTarget>();
                    t.kind = ShopTarget.Kind.Household; t.shopId = ""; t.targetId = $"pickup.b1.{n}"; t.label = e.label; t.itemId = e.item; t.itemName = e.label.Replace("your ", "steel ");
                    t.shown = new Renderer[] { r }; t.access = Floor(bz < 3.6f ? 0.45f : bz < 6.6f ? 3.75f : bz < 9.6f ? 6.75f : 9.75f);
                    nHome++;
                }
                var solid = go.AddComponent<BoxCollider>(); solid.center = mb.center; solid.size = mb.size * 0.985f;
                var prop = go.AddComponent<PhysicsProp>();
                prop.propId = n;
                prop.spec = new PropSpecEntry { id = label, cls = "movable", mass = e.kg, grabbable = true, material = e.key.StartsWith("Loose_") ? "paper" : "wood", hit_scale = 0, fall_scale = 0 };
                prop.Body.isKinematic = true; prop.Body.mass = e.kg;
            }
            // one price ticket per run of the same product on a shelf
            foreach (var shelf in root.GetComponentsInChildren<ShopTarget>(true).Where(t => t.ticketGroup.Length > 0).GroupBy(t => t.ticketGroup).ToList())
            {
                var side = Vector3.Cross(Vector3.up, shelf.First().facing).normalized; string prev = null, run = null;
                foreach (var t in shelf.OrderBy(t => Vector3.Dot(t.transform.position, side)).ToList())
                {
                    if (t.itemId != prev) { run = $"{shelf.Key}{Vector3.Dot(t.transform.position, side) + 50f:00.00}"; prev = t.itemId; }
                    t.ticketGroup = run;
                }
            }
            // the television on the living room wall can be taken too
            {
                var tv = by["FF_tv_wall_04"].gameObject; var b = tv.AddComponent<BoxCollider>(); b.isTrigger = true; var m = tv.GetComponent<MeshFilter>().sharedMesh.bounds; b.center = m.center; b.size = m.size * 1.03f;
                var t = tv.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Household; t.label = "TV"; t.shopId = ""; t.targetId = "pickup.b1.tv"; t.shown = tv.GetComponentsInChildren<Renderer>(); t.access = Floor(3.75f);
            }

            // ---- doors, drawers, lids, the shutter: both poses come from the export
            int nDoors = 0;
            foreach (var pose in by.Values.Where(t => t.name.StartsWith("Pose_")).ToList())
            {
                var h = by[pose.name.Substring(5)];
                var d = h.gameObject.AddComponent<InspectionDoor>();
                d.localPose = true; d.startsShut = !h.name.StartsWith("ROLL_");
                d.kind = !d.startsShut ? InspectionDoor.Kind.Roll : h.name.StartsWith("T") ? InspectionDoor.Kind.Seat : h.name.StartsWith("HINGE_drawer") ? InspectionDoor.Kind.Slide : InspectionDoor.Kind.Hinge;
                d.closedPosition = h.localPosition; d.closedRotation = h.localRotation; d.closedScale = h.localScale;
                d.openPosition = pose.localPosition; d.openRotation = pose.localRotation; d.openScale = pose.localScale;
                if (!d.startsShut) d.OpenNow();
                nDoors++;
            }
            InspectionDoor[] Doors(string key) => by.Values.Where(t => t.name.StartsWith("HINGE_cab_" + key)).Select(t => t.GetComponent<InspectionDoor>()).Where(d => d).ToArray();
            var cooler = Doors("GF_visi_cooler_15");
            foreach (var t in root.GetComponentsInChildren<ShopTarget>(true).Where(t => t.targetId.Contains("_C") && t.ticketGroup.StartsWith("C"))) t.openWith = cooler;

            // ---- home storage: the kitchen fridge, the steel almirah, the shoe cabinet
            void Store(string id, string label, string kind, string doorKey, Bounds cavity, Bounds stand, string[] accepts, IEnumerable<Vector3> places)
            {
                var go = new GameObject("STORAGE_" + id); go.transform.SetParent(root.transform, true); go.transform.position = cavity.center;
                go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one / root.transform.lossyScale.x;
                var b = go.AddComponent<BoxCollider>(); b.isTrigger = true; b.size = cavity.size;
                var t = go.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Storage; t.shopId = ""; t.targetId = $"{Home}/{id}"; t.homeId = Home; t.storageKind = kind; t.label = label; t.accepts = accepts;
                t.access = stand; t.openWith = Doors(doorKey); t.shown = new Renderer[0];
                if (t.openWith.Length == 0) throw new Exception("no doors on " + id);
                int k = 0;
                t.slotAnchors = places.Select(p => { var a = new GameObject($"{id}_place_{k++}").transform; a.SetParent(go.transform, false); a.position = p; return a; }).ToArray();
            }
            IEnumerable<Vector3> Grid(float[] xs, float[] ys, float[] zs) => from z in zs from y in ys from x in xs select At(x, y, z);
            Store("kitchen_fridge", "kitchen fridge", "fridge", "FF_fridge_single_14", Box(2.22f, 8.70f, 3.82f, 2.76f, 9.30f, 5.50f), Floor(3.75f), new[] { "drink", "dairy", "food" },
                Grid(new[] { 2.34f }, new[] { 8.82f, 9.0f, 9.18f }, new[] { 3.825f, 4.22f, 4.57f }));
            Store("bedroom_almirah", "steel almirah", "cupboard", "SF_almirah_steel_02", Box(-2.84f, 2.2f, 6.83f, -2.38f, 3.7f, 8.8f), Floor(6.75f), new[] { "household", "care", "food", "drink", "appliance" },
                Grid(new[] { -2.5f }, new[] { 2.45f, 2.75f, 3.15f, 3.45f }, new[] { 6.835f, 7.22f, 7.925f }));
            Store("otla_shoe_cabinet", "shoe cabinet", "cupboard", "GF_shoe_cabinet_02", Box(2.63f, 0.80f, 0.51f, 2.85f, 1.50f, 1.31f), Floor(0.45f), new[] { "household", "care", "food" },
                Grid(new[] { 2.68f }, new[] { 0.95f, 1.35f }, new[] { 0.515f, 0.785f, 1.055f }));

            // ---- the till
            var till = by["KIOSK_screen"].gameObject;
            {
                var b = till.AddComponent<BoxCollider>(); b.isTrigger = true; var m = till.GetComponent<MeshFilter>().sharedMesh.bounds; b.center = m.center; b.size = m.size + Vector3.one * (0.02f / till.transform.lossyScale.x);
                var t = till.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Checkout; t.shopId = shop; t.targetId = shop + "/self_checkout"; t.label = "Use self-checkout"; t.shown = new Renderer[0];
                t.access = Box(-1.2f, 3.4f, 0.3f, 0.5f, 5.3f, 1.2f); t.facing = -east;
            }
            foreach (var h in new[] { "Map", "Pose_" }) foreach (var t in by.Values.Where(t => t && t.name.StartsWith(h)).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);

            // ---- street, light
            var paveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(Old + "Kota.png");
            var pave = Mat("Pavement", paveTex, 0.1f); pave.SetTextureScale("_BaseMap", new Vector2(40, 40));
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "Bazaar Row pavement"; ground.transform.position = new Vector3(0, -0.135f, -6f); ground.transform.localScale = new Vector3(80f, 0.2f, 80f);
            ground.GetComponent<Renderer>().sharedMaterial = pave;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.94f, 0.94f, 0.96f); RenderSettings.ambientEquatorColor = new Color(0.77f, 0.76f, 0.71f); RenderSettings.ambientGroundColor = new Color(0.56f, 0.51f, 0.46f);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.05f; sun.color = new Color(1f, 0.96f, 0.89f);
            sun.transform.rotation = Quaternion.LookRotation(north * 0.45f + east * 0.35f + Vector3.down * 0.9f); RenderSettings.sun = sun;
            void Lamp(string n, float x, float y, float z, float range, float power)
            { var l = new GameObject("Lamp " + n).AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.intensity = power; l.color = new Color(1f, 0.95f, 0.86f); l.shadows = LightShadows.None; l.transform.position = At(x, y, z); l.transform.SetParent(root.transform, true); }
            Lamp("shop", -1.1f, 4.6f, 3.0f, 5.5f, 1.5f); Lamp("store", 0f, 9.8f, 3.0f, 4.5f, 1.0f); Lamp("stairs", 2.3f, 4.2f, 6.2f, 5f, 0.8f); Lamp("living", -1.2f, 5f, 6.1f, 5.5f, 1.0f);
            Lamp("kitchen", 0f, 9.8f, 6.1f, 4.5f, 1.0f); Lamp("wc", 1.8f, 7.6f, 3.0f, 3f, 0.8f); Lamp("cooler", 0.1f, 2.35f, 1.9f, 0.9f, 0.35f);

            // ---- player and the approved shop system
            var player = new GameObject("Player");
            var cc = player.AddComponent<CharacterController>(); cc.radius = 0.24f; cc.height = 1.63f; cc.center = new Vector3(0, 0.815f, 0); cc.stepOffset = 0.3f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            player.transform.SetPositionAndRotation(At(-1.19f, -2.2f, 0.06f), Quaternion.LookRotation(north, Vector3.up));
            var eye = new GameObject("Eye"); eye.transform.SetParent(player.transform, false); eye.transform.localPosition = new Vector3(0, 1.48f, 0);
            var cam = eye.AddComponent<Camera>(); cam.nearClipPlane = 0.035f; cam.farClipPlane = 130f; cam.fieldOfView = 70f; cam.tag = "MainCamera"; eye.AddComponent<AudioListener>();
            var ctl = player.AddComponent<KiranaProtoController>(); ctl.view = eye.transform;
            var reach = player.AddComponent<ReachInteractor>(); reach.eye = eye.transform;
            var hands = player.AddComponent<PropInteractor>(); hands.eye = eye.transform;

            var sys = new GameObject("Shop"); sys.SetActive(false);                                   // fields before Awake
            var game = sys.AddComponent<KiranaProtoGame>();
            game.profileSubfolder = "PatelShopTest"; game.shopInside = new[] { shopMain, shopStore, shopWc };
            game.interactor = reach; game.player = player.transform; game.eye = eye.transform; game.movement = ctl;
            var signs = sys.AddComponent<KiranaProtoSigns>(); signs.game = game;
            signs.kioskBody = by["KIOSK_body"].GetComponent<Renderer>(); signs.kioskScreen = till.GetComponent<Renderer>();
            var head = GameObject.CreatePrimitive(PrimitiveType.Quad); head.name = "Cooler header"; UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.position = At(-0.126f, 2.35f, 2.145f); head.transform.rotation = Quaternion.LookRotation(east, Vector3.up); head.transform.localScale = new Vector3(0.48f, 0.19f, 1f);
            head.GetComponent<Renderer>().sharedMaterial = mats["Refine_Palette"]; signs.fridgeSign = head.GetComponent<Renderer>();
            var walk = sys.AddComponent<PatelShopWalk>(); walk.game = game; walk.hands = hands; walk.body = cc; walk.eye = eye.transform;
            sys.SetActive(true);
            Physics.SyncTransforms();

            // ---- nothing may be missing
            var bad = root.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => !m)).Select(r => r.name).ToList();
            if (bad.Count > 0) throw new Exception("no material on " + string.Join(", ", bad.Take(8)));
            var plain = mats.Where(m => !m.Value.GetTexture("_BaseMap") && m.Key != "Refine_Glass" && m.Key != "Refine_Mirror" && m.Key != "Patel_Glass").Select(m => m.Key).ToList();
            if (plain.Count > 0) throw new Exception("no picture on " + string.Join(", ", plain));          // 2026-12-15: all white, and every play check passed
            var ids = root.GetComponentsInChildren<ShopTarget>(true).GroupBy(t => t.targetId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (ids.Count > 0) throw new Exception("ids used twice: " + string.Join(", ", ids.Take(8)));
            if (nGoods < 250 || nDoors < 40) throw new Exception($"only {nGoods} goods, {nDoors} doors");
            PatelShopPack.Pack(root, mats, origin, east, north);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("the scene was not saved");
            AssetDatabase.SaveAssets();
            Debug.Log($"[PatelShop] saved {ScenePath}: {nGoods} goods, {nHome + 1} household items, {nProps} liftable objects, {nDoors} doors, drawers and lids, 3 storage units; east {east} north {north}");
        }

        // ------------------------------------------------------------------ playing it
        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending); FPSKitPlayMode.RestoreStartScene(); FPSKitPlayMode.ApplyNow();
            };
        }

        [MenuItem("Tools/Patel/Play Building 1 (optimised)")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath)) Build();
            EditorSceneManager.OpenScene(ScenePath);
            SessionState.SetBool(Pending, true);
            FPSKitPlayMode.SuspendStartScene();
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Batch: build, then play the scene through every interaction, with pictures (a real graphics device).</summary>
        public static void BuildAndCheck()
        {
            try { Build(); PatelShopCheck.Begin(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
#endif
