#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Buf = FPSKit.EditorTools.PatelShopPack.Buf;
using Vx = FPSKit.EditorTools.PatelShopPack.Vx;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The 22 finished Kesar buildings on one street (2026-12-16): the approved Building 1 scene with the 21 designs brought
    /// to its standard (BuildingApproval/KesarSet_v2: enhance.py, pack.py) around it, each with working doors, storage and
    /// goods, all drawn from one surface array, one picture array, one glass and one decal sheet. A material's name in the
    /// model says everything (common.py), so nothing about a building is typed in here. Writes only
    /// Assets/FPSKit_Generated/StreetSet. Menu: Tools > Patel > Play the street of 22 buildings.
    /// </summary>
    public static class StreetSetScene
    {
        public const string Folder = "Assets/FPSKit_Generated/StreetSet/", Source = Folder + "Source/", ScenePath = Folder + "StreetSet.unity";
        const string Shop1 = "Assets/FPSKit_Generated/PatelShop/";
        const string Pending = "StreetSet.OneShot";
        const float Pitch = 6.24f, KerbSouth = -14f, Gap = 5f;

        // ---- what the model files say
        [Serializable] public class P3 { public float x, y, z; }
        [Serializable] public class Mover { public string name, kind; public bool shut, locked; }
        [Serializable] public class Slot { public string name; public string[] mats; }
        [Serializable] public class Level { public string id; public float z; }
        [Serializable] public class Room { public string level, id, kind; public float[] rect; public float z; }
        [Serializable] public class Route { public string label; public P3[] points; }
        [Serializable] public class Store { public string name, kind, label; public float[] lo, hi, facing; public P3[] places; }
        [Serializable] public class Pick { public string @object, kind, label, name, item, shop, rear, ticket, behind; public long price; public int capacity; public float[] access, facing; }
        [Serializable] public class Shop { public string id, trade; public float[] rect; public float z0, z1; }
        [Serializable] public class Report { public string title; }
        [Serializable] public class House
        {
            public Report report; public Pick[] picks; public Shop shop; public float[] plot; public Store[] stores; public Mover[] movers; public Slot[] slots; public Level[] levels; public Room[] rooms; public Route[] routes;
            [NonSerialized] public string id; [NonSerialized] public Vector3 origin, east, north;
            public Vector3 At(float x, float y, float z) => origin + east * x + north * y + Vector3.up * z;
            public Bounds Box(float x0, float y0, float z0, float x1, float y1, float z1) { var b = new Bounds(At(x0, y0, z0), Vector3.zero); b.Encapsulate(At(x1, y1, z1)); return b; }
            public Vector3 Plan(Vector3 w) { w -= origin; return new Vector3(Vector3.Dot(w, east), Vector3.Dot(w, north), w.y); }
            public string LevelAt(float z) => levels.Where(l => l.z <= z + 0.12f).OrderByDescending(l => l.z).Select(l => l.id).FirstOrDefault() ?? levels[0].id;
            public Room RoomAt(Vector3 plan) { string l = LevelAt(plan.z); return rooms.Where(r => r.level == l && plan.x > r.rect[0] && plan.x < r.rect[2] && plan.y > r.rect[1] && plan.y < r.rect[3]).OrderBy(r => (r.rect[2] - r.rect[0]) * (r.rect[3] - r.rect[1])).FirstOrDefault(); }
            public bool HasShop => shop != null && !string.IsNullOrEmpty(shop.id);
        }
        static readonly string[] Outside = { "street", "paving", "garden", "covered", "terrace", "court" };
        static bool Indoors(Room r) => r != null && !Outside.Contains(r.kind);

        /// <summary>West to east on the north side after Building 1; then the south side, turned to face it, with plot widths.</summary>
        public static readonly string[] North = { "D_ShopHouse_closed_a", "D_ShopHouse_chai_a", "D_ShopHouse_chai_b", "D_ShopHouse_cloth_a", "D_home_ambika_cloth", "D_ShopHouse_electronics_a", "D_home_vani_electronics",
            "D_ShopHouse_hardware_a", "D_ShopHouse_kirana_b", "D_ShopHouse_pharmacy_a", "D_ShopHouse_stationery_a", "D_ShopHouse_sweets_a", "D_ShopHouse_tailor_a" };
        public static readonly string[] South = { "G_home_chawl_three", "F_home_pol_house2", "E_home_arcade_flats", "C_home_rowhouse_pair", "B_home_teacher", "B_home_it_couple", "KesarBungalow_finish", "KesarCrimeDataStation" };
        public static House Read(string id) { var h = JsonUtility.FromJson<House>(File.ReadAllText($"{Source}{id}.json")); h.id = id; return h; }

        // ------------------------------------------------------------------ materials
        static readonly string[] Slices = { "White", "Paint", "Wall", "Band", "BandRust", "Tile", "Kota", "Wood", "Weave", "Worn", "Stone", "Yard", "Road", "Terracotta", "Limewash", "Brick",
            "LoomWall", "OxideFloor", "StepwellWall", "CeladonCementFloor", "GraphiteMosaicFloor", "HoneyParquetFloor", "IndigoIkatWall", "NeemSilhouetteWall", "PeacockArcWall", "SaffronRibbonWall", "TravertineFloor",
            "BathJade", "BathPearl", "LaundryStripe", "WashroomFloor", "MonsoonLotus", "IvoryTerrazzo", "DhurrieBlue", "DhurrieRed", "PrintRed", "PrintIndigo", "PrintPlain", "Quilt", "Rope", "LatticeCream", "LatticeSand", "Spines", "Stitch" };
        static readonly string[] Atlases = { "Patel_Objects", "Patel_Heritage", "Patel_Goods", "ShopAtlas", "CivicAtlas" };
        static readonly string[] Decals = { "RustRunoff", "RustFlaking", "RustFreckles", "CrackHairline", "CrackStepped", "CrackCrazing", "DampLeak", "DampRising" };
        static Material[] _mats;

        static Texture2DArray Array(string file, int cols, int rows, int cell, int aniso)
        {
            string p = Folder + file; AssetDatabase.ImportAsset(p); var ti = (TextureImporter)AssetImporter.GetAtPath(p); var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
            st.textureType = TextureImporterType.Default; st.textureShape = TextureImporterShape.Texture2DArray; st.flipbookColumns = cols; st.flipbookRows = rows; st.npotScale = TextureImporterNPOTScale.None; st.mipmapEnabled = true; st.sRGBTexture = true;
            st.wrapMode = TextureWrapMode.Repeat; st.filterMode = FilterMode.Trilinear; st.aniso = aniso; st.readable = false; st.alphaSource = TextureImporterAlphaSource.None;
            ti.SetTextureSettings(st); ti.maxTextureSize = 8192; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            var a = AssetDatabase.LoadAssetAtPath<Texture2DArray>(p); if (!a || a.width != cell) throw new Exception($"{p}: {(a ? $"{a.width} x {a.depth}" : "not an array")}");
            return a;
        }
        static void Materials()
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/World/BuildingArray.shader"); if (!sh || ShaderUtil.ShaderHasError(sh)) throw new Exception("BuildingArray.shader");
            Material Arr(string n, Texture2DArray t)
            { string p = Folder + n + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } m.shader = sh; m.enableInstancing = true; m.SetTexture("_Surfaces", t); EditorUtility.SetDirty(m); return m; }
            Material Have(string n) => AssetDatabase.LoadAssetAtPath<Material>(Shop1 + n + ".mat") ?? throw new FileNotFoundException(Shop1 + n + ".mat");
            _mats = new[] { Arr("SetTiles", Array("SetTiles.png", 8, 6, 1024, 4)), Arr("SetAtlas", Array("SetAtlas.png", 4, 2, 2048, 4)), Have("Refine_Glass"), Have("Refine_Glass"), Have("PackDecals") };
        }

        /// <summary>One triangle in the shared materials, from what its material's name says (common.py).</summary>
        static void Put(Buf b, string k, Vx[] q)
        {
            int dup = k.IndexOf('.'); if (dup > 0) k = k.Substring(0, dup); int space = k.IndexOf(' '); if (space > 0) k = k.Substring(0, space);
            var white = new Color32(255, 255, 255, 255); var w = k.Split('_');
            if (k == "Set_Glass") { b.Tri(PatelShopPack.GlassA, q[0], q[1], q[2], u => new Vector4(u.x, u.y, 0, 0), white); return; }
            if (w[0] == "Decal")
            {
                int d = System.Array.IndexOf(Decals, w[1]); if (d < 0) throw new Exception("no decal " + k);
                b.Tri(PatelShopPack.Decal, q[0], q[1], q[2], u => new Vector4((d % 4 + Mathf.Lerp(0.004f, 0.996f, u.x)) / 4f, (1 - d / 4 + Mathf.Lerp(0.004f, 0.996f, u.y)) / 2f, 0, 0), white); return;
            }
            Color32 Hex(string s, int metal = 0) => new Color32(Convert.ToByte(s.Substring(0, 2), 16), Convert.ToByte(s.Substring(2, 2), 16), Convert.ToByte(s.Substring(4, 2), 16), (byte)Mathf.Clamp(metal * 255 / 100, 0, 255));
            float shine = int.Parse(w[w.Length - 1]) / 100f;
            if (w[0] == "C") { b.Tri(PatelShopPack.Tiles, q[0], q[1], q[2], _ => new Vector4(0.5f, 0.5f, 0, shine), Hex(w[1], int.Parse(w[2]))); return; }
            if (w[0] == "T")
            {
                int s = System.Array.IndexOf(Slices, w[1]); if (s < 0) throw new Exception("no surface " + k);
                var mid = (q[0].uv + q[1].uv + q[2].uv) / 3f; var off = new Vector2(Mathf.Floor(mid.x), Mathf.Floor(mid.y)); b.Tri(PatelShopPack.Tiles, q[0], q[1], q[2], u => new Vector4(u.x - off.x, u.y - off.y, s, shine), Hex(w[2])); return;
            }
            if (w[0] == "A")
            {
                int a = System.Array.IndexOf(Atlases, string.Join("_", w, 1, w.Length - 3)); if (a < 0) throw new Exception("no picture " + k); bool half = a == 2 || a == 3;      // two sheets are half as high
                b.Tri(PatelShopPack.Atlas, q[0], q[1], q[2], u => new Vector4(u.x, half ? u.y * 0.5f : u.y, a, shine), Hex(w[w.Length - 2])); return;
            }
            throw new Exception("no place for material " + k);
        }

        // ------------------------------------------------------------------ one building
        static readonly (string key, string label, float kg, string item)[] Portable =
        {
            ("Loose_carton", "stock carton", 3.2f, null), ("Loose_", "pack", 0.4f, null), ("jar_barni", "sweets jar", 0.9f, null), ("dining_chair", "chair", 4.7f, null),
            ("scale_digital", "weighing scale", 2.3f, null), ("cash_tray", "cash tray", 0.6f, null), ("scoop", "grain scoop", 0.3f, null), ("water_bottle", "steel water bottle", 0.75f, "bottle_steel"),
            ("tiffin", "your tiffin", 0.95f, "tiffin_home"), ("pressure_cooker", "pressure cooker", 2.4f, "cooker_pressure"), ("masala_dabba", "spice box", 0.6f, "box_spice"),
            ("steel_utensil", "steel utensils", 1.5f, "utensils_steel"), ("books_stack", "books", 1.8f, "books_home"), ("ledger_books", "account book", 0.65f, "book_accounts"),
            ("school_bag", "school bag", 2.1f, "bag_school"), ("floor_cushion", "cushion", 0.7f, null), ("planter_pot", "plant pot", 3.5f, null), ("crate_bottles", "bottle crate", 5.6f, null),
        };
        class Tally { public int goods, home, props, doors, stores, parts, near, nearDraws, street, streetDraws, l1, l2, buried; }

        static (GameObject root, Tally t) Build(House h, Vector3 origin, bool turned)
        {
            var T = new Tally(); string fbx = $"{Source}{h.id}.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx); if (mi == null) throw new FileNotFoundException(fbx);
            if (!mi.isReadable || mi.importAnimation || mi.importCameras || mi.animationType != ModelImporterAnimationType.None || mi.materialName != ModelImporterMaterialName.BasedOnMaterialName)
            {
                mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.materialName = ModelImporterMaterialName.BasedOnMaterialName; mi.isReadable = true; mi.SaveAndReimport();
            }
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); root.name = h.report.title;
            var by = new Dictionary<string, Transform>(); foreach (var t in root.GetComponentsInChildren<Transform>(true)) by[t.name] = t;
            Vector3 Mark(string n) => by["Map" + n].position; Vector3 dir = turned ? Vector3.forward : Vector3.back;
            root.transform.localScale /= (Mark("North") - Mark("Origin")).magnitude;
            root.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(Mark("North") - Mark("Origin"), dir, Vector3.up), Vector3.up) * root.transform.rotation;
            root.transform.position += origin - Mark("Origin");
            h.origin = Mark("Origin"); h.east = (Mark("East") - h.origin).normalized; h.north = (Mark("North") - h.origin).normalized;
            if (Vector3.Dot(Vector3.Cross(Vector3.up, h.north), h.east) < 0.9f) throw new Exception($"{h.id}: mirrored or turned, east {h.east} north {h.north}");

            // ---- every renderer's materials by name (the importer may drop unused ones, so the model's own list decides)
            var slots = h.slots.ToDictionary(s => s.name, s => s.mats); var names = new Dictionary<string, Material>(); Material Named(string n) { if (!names.TryGetValue(n, out var m)) names[n] = m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = n }; return m; }
            var all = root.GetComponentsInChildren<MeshRenderer>(true).ToList();
            foreach (var r in all)
            {
                var ms = r.sharedMaterials; if (!slots.TryGetValue(r.name, out var want)) throw new Exception($"{h.id}: {r.name} is not in the list");
                for (int i = 0; i < ms.Length; i++)
                {
                    string have = ms[i] ? ms[i].name : ""; string n = want.FirstOrDefault(x => x == have) ?? want[Mathf.Min(want.Length - 1, i + Mathf.Max(0, want.Length - ms.Length))]; ms[i] = Named(n);
                }
                r.sharedMaterials = ms;
            }
            bool Is(Renderer r, params string[] p) => p.Any(x => r.name.StartsWith(x));
            var stock = new GameObject("Stock_" + h.id).transform; stock.SetParent(root.transform, false);                       // price tickets hang under it
            var pickOf = h.picks.Where(p => p.kind != "checkout").ToDictionary(p => p.@object); var rear = new HashSet<string>(h.picks.Where(p => !string.IsNullOrEmpty(p.rear)).SelectMany(p => p.rear.Split(',')));
            Vector3 Dir(float[] f) => f == null || f.Length < 2 ? Vector3.zero : (h.east * f[0] + h.north * f[1]).normalized;
            Bounds Access(float[] a) => h.Box(a[0], a[1], a[2], a[3], a[4], a[5]);
            Bounds Storey(float z) { float f = h.levels.Where(l => l.z <= z + 0.12f).Max(l => l.z); return h.Box(h.plot[0], h.plot[1], f - 0.15f, h.plot[2], h.plot[3], f + 0.9f); }
            void Body(GameObject go, Bounds mb, string id, string label, float kg, string stuff)
            {
                var solid = go.AddComponent<BoxCollider>(); solid.center = mb.center; solid.size = mb.size * 0.985f; var prop = go.AddComponent<PhysicsProp>(); prop.propId = id;
                prop.spec = new PropSpecEntry { id = label, cls = "movable", mass = kg, grabbable = true, material = stuff, hit_scale = 0, fall_scale = 0 }; prop.Body.isKinematic = true; prop.Body.mass = kg; T.props++;
            }
            Bounds InFront(GameObject go, IEnumerable<Renderer> rs)
            {
                Bounds b = default; bool first = true; var w = go.transform.worldToLocalMatrix;
                foreach (var r in rs) { var mb = r.GetComponent<MeshFilter>().sharedMesh.bounds; var m = w * r.transform.localToWorldMatrix; for (int i = 0; i < 8; i++) { var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))); if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p); } }
                return b;
            }
            BoxCollider Trigger(GameObject go, Bounds b) { var c = go.AddComponent<BoxCollider>(); var s = go.transform.lossyScale; c.isTrigger = true; c.center = b.center; c.size = b.size + new Vector3(0.012f / Mathf.Abs(s.x), 0.012f / Mathf.Abs(s.y), 0.012f / Mathf.Abs(s.z)); return c; }

            // ---- doors, drawers, lids, shutters, gates
            foreach (var m in h.movers)
            {
                var t = by[m.name]; var pose = by["Pose_" + m.name]; var d = t.gameObject.AddComponent<InspectionDoor>(); d.localPose = true; d.locked = m.locked; d.lockedLabel = m.name.Contains("lockup") ? "Lock-up, police only" : "Closed shop";
                d.kind = m.kind == "roll" ? InspectionDoor.Kind.Roll : m.kind == "seat" ? InspectionDoor.Kind.Seat : m.kind == "slide" ? InspectionDoor.Kind.Slide : InspectionDoor.Kind.Hinge; d.startsShut = m.kind != "roll" || m.shut || m.locked;
                d.seconds = m.kind == "roll" ? 1.6f : m.kind == "slide" && !m.name.Contains("drawer") ? 2.2f : 0.5f;
                d.closedPosition = t.localPosition; d.closedRotation = t.localRotation; d.closedScale = t.localScale; d.openPosition = pose.localPosition; d.openRotation = pose.localRotation; d.openScale = pose.localScale; if (!d.startsShut) d.OpenNow(); T.doors++;
            }
            InspectionDoor DoorOf(string n) => !string.IsNullOrEmpty(n) && by.TryGetValue(n, out var t) ? t.GetComponent<InspectionDoor>() : null;

            // ---- goods, household things, everything else solid
            foreach (var r in all)
            {
                var go = r.gameObject; string n = r.name; if (Is(r, "LOD", "REST_")) continue;
                if (n.StartsWith("Decal_")) { r.shadowCastingMode = ShadowCastingMode.Off; continue; }
                if (rear.Contains(n)) { go.transform.SetParent(stock, true); continue; }
                var mb = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                if (pickOf.TryGetValue(n, out var p))
                {
                    go.transform.SetParent(stock, true); var units = new List<Renderer> { r }; if (!string.IsNullOrEmpty(p.rear)) foreach (var x in p.rear.Split(',')) if (by.TryGetValue(x, out var xt) && xt.GetComponent<Renderer>()) units.Add(xt.GetComponent<Renderer>());
                    Trigger(go, InFront(go, units)); var t = go.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.ShelfSlot; t.shopId = p.shop; t.targetId = p.shop + "/" + n; t.label = p.label; t.itemId = p.item; t.itemName = p.name; t.price = p.price; t.capacity = Mathf.Max(1, units.Count);
                    t.shown = units.ToArray(); t.access = Access(p.access); t.facing = Dir(p.facing); t.ticketGroup = string.IsNullOrEmpty(p.ticket) ? p.shop + "/counter/" + n : p.ticket; var lid = DoorOf(p.behind); if (lid) t.openWith = new[] { lid };
                    var s = r.bounds.size; Body(go, mb, n, p.label, Mathf.Clamp(s.x * s.y * s.z * 350f, 0.15f, 9f), "paper"); T.goods++; continue;
                }
                var e = Portable.FirstOrDefault(x => n.Contains(x.key)); bool own = go.GetComponentInParent<InspectionDoor>(true);
                if (e.key == null || own || go.transform.parent != root.transform)
                {
                    go.AddComponent<MeshCollider>();
                    if (n.Contains("_tv_wall") && !own)
                    { Trigger(go, mb); var t = go.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Household; t.label = "TV"; t.shopId = ""; t.targetId = $"pickup.{h.id}.{n}"; t.shown = go.GetComponentsInChildren<Renderer>(); t.access = Storey(r.bounds.center.y); T.home++; }
                    continue;
                }
                if (e.item != null)
                { Trigger(go, mb); var t = go.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Household; t.shopId = ""; t.targetId = $"pickup.{h.id}.{n}"; t.label = e.label; t.itemId = e.item; t.itemName = e.label.Replace("your ", "steel "); t.shown = new Renderer[] { r }; t.access = Storey(r.bounds.center.y); T.home++; }
                Body(go, mb, n, e.label, e.kg, e.key.StartsWith("Loose_") ? "paper" : "wood");
            }
            foreach (var p in h.picks.Where(p => p.kind == "checkout"))
            {
                var scr = by[p.@object].gameObject; var body = by.TryGetValue("KIOSK_body_" + h.id, out var bt) ? bt.GetComponent<Renderer>() : null; Trigger(scr, scr.GetComponent<MeshFilter>().sharedMesh.bounds); var t = scr.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Checkout;
                t.shopId = p.shop; t.targetId = p.shop + "/self_checkout"; t.label = "self-checkout"; t.shown = new[] { body, scr.GetComponent<Renderer>() }.Where(x => x).ToArray(); t.access = Access(p.access); t.facing = Dir(p.facing);
            }
            foreach (var s in h.stores)
            {
                var go = new GameObject("STORAGE_" + s.name); var box = h.Box(s.lo[0], s.lo[1], s.lo[2], s.hi[0], s.hi[1], s.hi[2]); go.transform.position = box.center; go.transform.SetParent(root.transform, true); go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one; go.transform.localScale = Vector3.one / go.transform.lossyScale.x;
                var c = go.AddComponent<BoxCollider>(); c.isTrigger = true; c.size = box.size * 0.9f; var t = go.AddComponent<ShopTarget>(); t.kind = ShopTarget.Kind.Storage; t.shopId = ""; t.targetId = $"home.{h.id}/{s.name.ToLowerInvariant()}"; t.homeId = "home." + h.id; t.storageKind = s.kind; t.label = s.label;
                t.accepts = s.kind == "fridge" ? new[] { "drink", "dairy", "food" } : new[] { "household", "care", "food", "drink", "appliance" }; t.facing = Dir(s.facing); t.shown = new Renderer[0];
                var mid = box.center + t.facing * (Mathf.Abs(Vector3.Dot(box.extents, t.facing)) + 0.7f); var side = Vector3.Cross(Vector3.up, t.facing); Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); mid.y = box.min.y + 0.4f;
                t.access = new Bounds(mid, Abs(t.facing) * 1.5f + Abs(side) * (2f * Mathf.Abs(Vector3.Dot(box.extents, side)) + 0.9f) + Vector3.up * 1.1f);
                t.openWith = h.movers.Where(m => m.name.StartsWith("HINGE_cab_" + s.name)).Select(m => by[m.name].GetComponent<InspectionDoor>()).ToArray(); int k = 0;
                if (t.openWith.Length == 0 || s.places.Length == 0) throw new Exception($"{h.id}: {s.name} has {t.openWith.Length} doors, {s.places.Length} places");
                t.slotAnchors = s.places.Select(p => { var a = new GameObject($"place_{k++}").transform; a.SetParent(go.transform, false); a.position = h.At(p.x, p.y, p.z); return a; }).ToArray(); T.stores++;
            }
            foreach (var t in by.Values.Where(t => t && (t.name.StartsWith("Map") || t.name.StartsWith("Pose_"))).ToList()) UnityEngine.Object.DestroyImmediate(t.gameObject);
            Pack(h, root, all, T);
            foreach (var m in names.Values) UnityEngine.Object.DestroyImmediate(m);
            return (root, T);
        }

        /// <summary>The joined meshes, the resting things drawn together, the inside only near a door, two distance versions (as Building 1).</summary>
        static void Pack(House h, GameObject root, List<MeshRenderer> all, Tally T)
        {
            string path = $"{Folder}Meshes/{h.id}.asset"; AssetDatabase.DeleteAsset(path); var box = new Mesh { name = h.id }; AssetDatabase.CreateAsset(box, path); void Keep(Mesh m) => AssetDatabase.AddObjectToAsset(m, box);
            var w2r = root.transform.worldToLocalMatrix; var still = all.Where(r => r.name.StartsWith("PACK_") || r.name.StartsWith("Decal_") || r.name.StartsWith("LOD")).ToList();
            var rest = new Dictionary<string, MeshRenderer>(); var byName = all.ToDictionary(r => r.name); string rf = $"{Source}{h.id}_rest.txt"; if (File.Exists(rf)) foreach (var l in File.ReadAllLines(rf)) { var a = l.Split('\t'); if (a.Length == 2 && byName.TryGetValue(a[1], out var q)) rest[a[0]] = q; }
            var moves = all.Where(r => !still.Contains(r) && !r.name.StartsWith("REST_")).OrderBy(r => r.name, StringComparer.Ordinal).ToList();
            foreach (var r in still)
            {
                var f = r.GetComponent<MeshFilter>(); var b = new Buf(); PatelShopPack.Add(b, f.sharedMesh, r.sharedMaterials, Matrix4x4.identity, null, Put); var m = b.Mesh(r.name, false, out var cls); MeshUtility.Optimize(m); Keep(m);
                f.sharedMesh = m; r.sharedMaterials = cls.Select(c => _mats[c]).ToArray(); var mc = r.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = m;
            }
            foreach (var r in still.Where(r => r.GetComponent<Collider>())) r.gameObject.layer = 31; Physics.SyncTransforms();
            bool Buried(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                var t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var t2 = Vector3.Cross(n, t1); var mid = (a + b + c) / 3f;
                foreach (var p in new[] { mid, Vector3.Lerp(mid, a, 0.75f), Vector3.Lerp(mid, b, 0.75f), Vector3.Lerp(mid, c, 0.75f) })
                    for (int k = 0; k < 9; k++) { float f = k * Mathf.PI / 4f; var d = k == 8 ? n : n * 0.5f + (t1 * Mathf.Cos(f) + t2 * Mathf.Sin(f)) * 0.866f; if (!Physics.Raycast(p + n * 0.0015f, d, 0.02f, 1 << 31, QueryTriggerInteraction.Ignore)) return false; }
                return true;
            }
            var packs = new SortedDictionary<string, (Buf b, List<PackedParts.Part> parts)>(StringComparer.Ordinal); var seen = new Dictionary<(Mesh, string), (Mesh, Material[])>(); var R = root.transform.localToWorldMatrix;
            foreach (var r in moves)
            {
                var f = r.GetComponent<MeshFilter>(); var mesh = f.sharedMesh; var ms = r.sharedMaterials; var c = h.Plan(r.bounds.center); bool door = r.GetComponentInParent<InspectionDoor>(true), cab = door && r.GetComponentInParent<InspectionDoor>(true).name.Contains("cab_");
                var here = h.RoomAt(c); bool street = !Indoors(here) || door && !cab && !r.GetComponentInParent<InspectionDoor>(true).name.StartsWith("T") && new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down }.Any(o => !Indoors(h.RoomAt(c + o * 0.5f)));
                string zone = street ? "OUT" : h.LevelAt(c.z).ToUpperInvariant(); if (!packs.TryGetValue(zone, out var pk)) packs[zone] = pk = (new Buf(), new List<PackedParts.Part>());
                var start = pk.b.t.Select(l => l.Count).ToArray(); var look = rest.TryGetValue(r.name, out var q) ? q : r; var l2r = w2r * r.transform.localToWorldMatrix;
                PatelShopPack.Add(pk.b, look.GetComponent<MeshFilter>().sharedMesh, look.sharedMaterials, l2r, door ? null : (Func<Vector3, Vector3, Vector3, Vector3, bool>)((a, b, d, n) =>
                { bool hide = Buried(R.MultiplyPoint3x4(a), R.MultiplyPoint3x4(b), R.MultiplyPoint3x4(d), R.MultiplyVector(n).normalized); if (hide) T.buried++; return hide; }), Put);
                pk.parts.Add(new PackedParts.Part { own = r, position = l2r.GetPosition(), rotation = l2r.rotation, scale = l2r.lossyScale, start = start, count = pk.b.t.Select((l, i) => l.Count - start[i]).ToArray() });
                var key = (mesh, string.Join("|", ms.Select(m => m.name))); if (!seen.TryGetValue(key, out var own)) { var b = new Buf(); PatelShopPack.Add(b, mesh, ms, Matrix4x4.identity, null, Put); var m = b.Mesh(mesh.name, false, out var cls); MeshUtility.Optimize(m); Keep(m); seen[key] = own = (m, cls.Select(x => _mats[x]).ToArray()); }
                f.sharedMesh = own.Item1; r.sharedMaterials = own.Item2; var mc = r.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = own.Item1;
            }
            foreach (var r in still) r.gameObject.layer = 0; foreach (var r in all.Where(r => r.name.StartsWith("REST_")).ToList()) UnityEngine.Object.DestroyImmediate(r.gameObject);
            var pp = root.AddComponent<PackedParts>(); var filters = new List<MeshFilter>(); var joined = new List<MeshRenderer>();
            foreach (var kv in packs)
            {
                var go = new GameObject("REST_" + kv.Key); go.transform.SetParent(root.transform, false); var mf = go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>(); var m = kv.Value.b.Mesh("REST_" + kv.Key, false, out var cls); Keep(m); mf.sharedMesh = m; mr.sharedMaterials = cls.Select(x => _mats[x]).ToArray();
                foreach (var p in kv.Value.parts) { p.pack = filters.Count; p.start = cls.Select(x => p.start[x]).ToArray(); p.count = cls.Select(x => p.count[x]).ToArray(); pp.parts.Add(p); } filters.Add(mf); joined.Add(mr);
            }
            pp.packs = filters.ToArray(); T.parts = pp.parts.Count; float top = h.levels.Max(l => l.z) + 3f; pp.idleBox = h.Box(h.plot[0], h.plot[1], 0, h.plot[2], h.plot[3], top); pp.idleBeyond = 14f;

            Renderer[] R0(Func<MeshRenderer, bool> f) => still.Where(f).ToArray<Renderer>();
            var inside = R0(r => r.name.StartsWith("PACK_") && r.name != "PACK_EXT" || r.name == "Decal_INT").Concat(joined.Where(r => r.name != "REST_OUT")).ToArray();
            var gate = root.AddComponent<BuildingInteriorGate>(); gate.radiusM = 28f; gate.interior = inside;
            var ways = root.GetComponentsInChildren<InspectionDoor>(true).Where(d => (d.name.StartsWith("HINGE_") || d.name.StartsWith("ROLL_")) && !d.name.Contains("cab_") && !d.name.Contains("drawer")).Select(d => { var rs = d.GetComponentsInChildren<Renderer>(true); return rs.Length > 0 ? rs[0].bounds.center : d.transform.position; })
                .Where(w => { var c = h.Plan(w); c.z = Mathf.Max(c.z - 0.6f, 0.46f); var near = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down }.Select(o => Indoors(h.RoomAt(c + o * 0.55f))).ToList(); return near.Contains(true) && near.Contains(false); }).ToList();
            if (ways.Count == 0) throw new Exception(h.id + " has no way in"); gate.entrances = ways.Select(w => root.transform.InverseTransformPoint(w)).ToArray();
            var close = still.Where(r => !r.name.StartsWith("LOD")).Concat(joined).Concat(moves.Where(r => r.GetComponentInParent<InspectionDoor>(true))).ToArray<Renderer>();
            var lod = root.AddComponent<LODGroup>(); var one = R0(r => r.name == "LOD1_house"); var two = R0(r => r.name == "LOD2_house"); lod.SetLODs(new[] { new LOD(0.5f, close), new LOD(0.1f, one), new LOD(0.004f, two) }); lod.RecalculateBounds();
            float extra = new Vector2(h.plot[2] - h.plot[0], h.plot[3] - h.plot[1]).magnitude * 0.5f - 9f, size = lod.size * Mathf.Max(root.transform.lossyScale.x, root.transform.lossyScale.y); float Far(float metres) => Mathf.Clamp(size / (2f * (metres + Mathf.Max(0f, extra)) * Mathf.Tan(35f * Mathf.Deg2Rad)), 0.002f, 0.99f);
            lod.SetLODs(new[] { new LOD(Far(32f), close), new LOD(Far(90f), one), new LOD(Far(700f), two) });
            EditorUtility.SetDirty(box);
            (T.near, T.nearDraws) = PatelShopPack.Cost(still.Where(r => !r.name.StartsWith("LOD")).Concat(joined)); (T.street, T.streetDraws) = PatelShopPack.Cost(R0(r => r.name == "PACK_EXT" || r.name == "Decal_EXT").Concat(joined.Where(r => r.name == "REST_OUT"))); T.l1 = PatelShopPack.Cost(one).tris; T.l2 = PatelShopPack.Cost(two).tris;
            if (T.nearDraws > 70) throw new Exception($"{h.id}: {T.nearDraws} draws, something was not packed");
        }

        // ------------------------------------------------------------------ the street
        public static void Build()
        {
            if (!File.Exists(PatelShopScene.ScenePath)) throw new FileNotFoundException("Building 1 first: " + PatelShopScene.ScenePath);
            Directory.CreateDirectory(Folder + "Meshes"); AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(PatelShopScene.ScenePath, OpenSceneMode.Single); Materials();
            var game = UnityEngine.Object.FindAnyObjectByType<KiranaProtoGame>(FindObjectsInactive.Include); var walk = UnityEngine.Object.FindAnyObjectByType<PatelShopWalk>(FindObjectsInactive.Include); var old = UnityEngine.Object.FindAnyObjectByType<PackedParts>(FindObjectsInactive.Include);
            var street = new GameObject("Street").AddComponent<StreetSet>(); street.game = game; street.body = walk.body; street.hands = walk.hands; street.controller = walk.body.GetComponent<KiranaProtoController>(); var lamps = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type == LightType.Point).ToList();
            Vector3 east = Vector3.left; Bounds B(float x0, float y0, float x1, float y1, float z) { var b = new Bounds(new Vector3(-x0, 0, -y0), Vector3.zero); b.Encapsulate(new Vector3(-x1, z, -y1)); return b; }
            street.houses.Add(new StreetSet.House { id = "Patel_Refined", title = "Patel Provision Store and home", root = old.transform, plot = B(-3.12f, 0f, 3.12f, 16.1f, 12f), door = new Vector3(1.2f, 0.06f, 2.2f), yaw = 180f }); old.idleBox = street.houses[0].plot; old.idleBeyond = 14f;
            var inside = game.shopInside.ToList(); var ids = inside.Select(_ => KiranaProtoGame.KiranaShop).ToList(); var moreIds = new List<string>(); var moreNames = new List<string>(); var lines = new List<string>(); var sum = new Tally();
            bool Ready(string id) { bool ok = File.Exists($"{Source}{id}.json") && File.Exists($"{Source}{id}.fbx"); if (!ok) Debug.LogWarning($"[StreetSet] {id} is not exported yet: left out"); return ok; }
            void Add(string id, Vector3 at, bool turned)
            {
                var h = Read(id); var (root, t) = Build(h, at, turned);
                if (h.HasShop) { var s = h.shop; inside.Add(h.Box(s.rect[0] + 0.05f, s.rect[1] + 0.05f, s.z0, s.rect[2] - 0.05f, s.rect[3] - 0.05f, s.z1)); ids.Add(s.id); moreIds.Add(s.id); moreNames.Add(h.report.title); }
                var start = h.routes.Length > 0 ? h.routes[0].points[0] : new P3 { x = 0, y = -1.6f };
                street.houses.Add(new StreetSet.House { id = id, title = h.report.title, root = root.transform, plot = h.Box(h.plot[0], h.plot[1], 0, h.plot[2], h.plot[3], h.levels.Max(l => l.z) + 3f), door = h.At(Mathf.Clamp(start.x, h.plot[0], h.plot[2]), -1.8f, 0.08f), yaw = turned ? 0f : 180f });
                foreach (var r in h.rooms.Where(Indoors))
                {
                    float w = r.rect[2] - r.rect[0], d = r.rect[3] - r.rect[1]; if (w * d < 1.6f || r.kind == "void" || r.kind == "loft") continue;
                    var l = new GameObject($"Lamp {id} {r.id}").AddComponent<Light>(); l.type = LightType.Point; l.shadows = LightShadows.None; l.color = new Color(1f, 0.95f, 0.86f); l.range = Mathf.Clamp(Mathf.Sqrt(w * w + d * d) * 0.95f, 3f, 6.5f); l.intensity = Mathf.Clamp(0.55f + w * d * 0.045f, 0.7f, 1.4f);
                    l.transform.position = h.At((r.rect[0] + r.rect[2]) / 2, (r.rect[1] + r.rect[3]) / 2, r.z + 2.45f); l.transform.SetParent(street.transform, true); l.enabled = false; lamps.Add(l);
                }
                lines.Add($"{id}\t{t.near} triangles {t.nearDraws} draws near\t{t.street} / {t.streetDraws} from the street\t{t.l1}\t{t.l2}\t{t.goods} goods\t{t.home} household\t{t.props} liftable\t{t.doors} doors\t{t.stores} storage"); Debug.Log("[StreetSet] " + lines[lines.Count - 1].Replace('\t', ' '));
                sum.near += t.near; sum.goods += t.goods; sum.doors += t.doors; sum.stores += t.stores; sum.props += t.props; sum.l1 += t.l1; sum.l2 += t.l2;
            }
            for (int i = 0; i < North.Length; i++) if (Ready(North[i])) Add(North[i], east * (Pitch * (i + 1)), false);
            float x = 4f;                                                          // the south side starts opposite Building 1; a turned plot's east runs west
            foreach (var id in South.Where(Ready)) { var h = Read(id); float w = h.plot[2] - h.plot[0]; x -= 0f; var at = east * (x + h.plot[2]) + Vector3.back * KerbSouth; Add(id, at, true); x += w + Gap; }

            // ---- ground: one pavement under everything, the carriageway between the kerbs
            var ground = GameObject.Find("Bazaar Row pavement"); if (ground) UnityEngine.Object.DestroyImmediate(ground); float length = Mathf.Max(x, Pitch * 15) + 30f;
            void Slab(string n, float x0, float y0, float x1, float y1, float top, string slice, string tint, float pitch)
            {
                var go = new GameObject(n); var b = new Buf(); Vx V(float a, float c) => new Vx { p = new Vector3(-a, top, -c), n = Vector3.up, uv = new Vector2(a, c) / pitch }; string k = $"T_{slice}_{tint}_05";
                int nx = Mathf.CeilToInt((x1 - x0) / 20f), ny = Mathf.CeilToInt((y1 - y0) / 20f);
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++)
                { float a = Mathf.Lerp(x0, x1, (float)i / nx), c = Mathf.Lerp(x0, x1, (float)(i + 1) / nx), d = Mathf.Lerp(y0, y1, (float)j / ny), e = Mathf.Lerp(y0, y1, (float)(j + 1) / ny); Put(b, k, new[] { V(a, d), V(a, e), V(c, e) }.Reverse().ToArray()); Put(b, k, new[] { V(a, d), V(c, e), V(c, d) }.Reverse().ToArray()); }
                var m = b.Mesh(n, false, out _); if (Vector3.Cross(m.vertices[m.triangles[1]] - m.vertices[m.triangles[0]], m.vertices[m.triangles[2]] - m.vertices[m.triangles[0]]).y < 0) { m.triangles = m.triangles.Reverse().ToArray(); }
                string p = $"{Folder}Meshes/{n.Replace(' ', '_')}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _mats[0]; r.shadowCastingMode = ShadowCastingMode.Off;
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(-(x0 + x1) / 2, top - 0.5f, -(y0 + y1) / 2); bc.size = new Vector3(x1 - x0, 1f, y1 - y0);
            }
            Slab("Street pavement", -30f, -70f, length, 40f, -0.04f, "Yard", "c9bda6", 2.2f); Slab("Bazaar Row carriageway", -30f, -12f, length, -2f, -0.03f, "Road", "ffffff", 2f);

            // ---- the shop system knows every shop
            game.profileSubfolder = "StreetSetTest"; game.shopInside = inside.ToArray(); game.shopInsideIds = ids.ToArray(); game.extraShopIds = moreIds.ToArray(); game.extraShopNames = moreNames.ToArray(); street.lamps = lamps.ToArray();
            Camera.main.farClipPlane = 260f; Physics.SyncTransforms();
            var bad = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.sharedMaterials.Any(m => !m)).Select(r => r.name).ToList(); if (bad.Count > 0) throw new Exception("no material on " + string.Join(", ", bad.Take(8)));
            var twice = UnityEngine.Object.FindObjectsByType<ShopTarget>(FindObjectsInactive.Include, FindObjectsSortMode.None).GroupBy(t => t.targetId).Where(g => g.Count() > 1).Select(g => g.Key).ToList(); if (twice.Count > 0) throw new Exception("ids used twice: " + string.Join(", ", twice.Take(8)));
            if (!EditorSceneManager.SaveScene(scene, ScenePath, true)) throw new Exception("the scene was not saved"); AssetDatabase.SaveAssets(); Directory.CreateDirectory("Build/StreetSet"); File.WriteAllLines("Build/StreetSet/buildings.txt", lines);
            Debug.Log($"[StreetSet] saved {ScenePath}: {street.houses.Count} buildings; the new ones: {sum.near} triangles if every one stood open before you, {sum.l1} at 90 m, {sum.l2} beyond; {sum.goods} goods columns, {sum.doors} doors, {sum.stores} storage units, {sum.props} liftable");
        }

        // ------------------------------------------------------------------ playing it
        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.playModeStateChanged += s =>
            { if (s != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Pending, false)) return; SessionState.EraseBool(Pending); FPSKitPlayMode.RestoreStartScene(); FPSKitPlayMode.ApplyNow(); };
        }

        [MenuItem("Tools/Patel/Play the street of 22 buildings")]
        public static void Play()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath)) Build();
            EditorSceneManager.OpenScene(ScenePath); SessionState.SetBool(Pending, true); FPSKitPlayMode.SuspendStartScene(); EditorApplication.EnterPlaymode();
        }

        /// <summary>Batch: build the street, then play through every building.</summary>
        public static void BuildAndCheck()
        {
            try { Build(); StreetSetCheck.Begin(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
#endif
