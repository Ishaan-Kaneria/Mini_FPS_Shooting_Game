#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The Kesar inspection walkthrough (his brief 2026-12-09): every finished entry of the finishing-pass board
    /// (BuildingApproval/KesarFinishPass_v1/Board.html) on one street, walkable at first-person scale, built as a small
    /// Linux player. North side: the D Shop-House bazaar row, starting with the playable Kirana v3 prototype (made by
    /// <see cref="FPSKitKiranaProto.Generate(string,string,string)"/> from the finishing-pass copies, so its rules, tests
    /// and saved profile are the approved ones). South side: the bungalow, B, C, E, F and G turned to face the street.
    /// Adds the directory, where-am-I line, doors and lamps (<see cref="InspectionWalk"/>, <see cref="InspectionDoor"/>)
    /// and the graphics check (<see cref="InspectionTour"/>, -insTour). Everything it makes is git-ignored tool output passed
    /// to the build directly: no production scene, prefab, material, project setting or Build Settings entry is touched.
    /// Input: Assets/FPSKit_Generated/Inspection/Source from Tools/blender/inspection_set.py.
    /// Batch: -executeMethod FPSKit.EditorTools.FPSKitInspection.BuildBatch [-insOut path/KesarInspection.x86_64]
    /// </summary>
    public static class FPSKitInspection
    {
        public const string Folder = "Assets/FPSKit_Generated/Inspection";
        const string Src = Folder + "/Source";
        public const string ScenePath = Folder + "/KesarInspection.unity";
        const string DefaultOut = "Build/Inspection/KesarInspection.x86_64";
        const string KiranaModel = "Kesar_D_ShopHouse_Patel_Kirana_and_Closed_Neighbour";
        static readonly string[] FeatureOrder = { "wc_", "shower", "counter", "kirana_rack", "cloth_rack", "bed", "sofa", "dining", "Wallpaper" };
        static readonly string[] LitKinds = { "room", "circulation", "stair", "wet", "service", "loft" };

#pragma warning disable 0649
        [Serializable] class MF { public string level, room, floor, wall; }
        [Serializable] class ME { public string id, building, title, address, use, side, note, board, rooms_of; public float door_x; public float[] plot_x; public List<MF> finishes; }
        [Serializable] class MR { public string building, board_id, level, level_name, id, label, kind; public float[] rect; public float z0, z1; }
        [Serializable] class MH { public string name, kind; public bool shut, locked; public float open_deg; }
        [Serializable] class MP { public string @object, kind, label, name, item, shop, rear, sign, ticket, behind; public long price; public int capacity; public float[] access, facing; }
        [Serializable] class MS { public string id, trade; public float[] rect; public float z0, z1; }
        [Serializable] class MG { public string name, kind, slot; }
        [Serializable] class MRt { public string label; public float[] pts; }
        [Serializable] class MM { public string name, image; }
        static readonly List<InspectionStock.Shop> StockShops = new List<InspectionStock.Shop>();
        [Serializable] class MB { public string key, fbx, title; public float x, y, rot, front; public List<MR> rooms; public List<MH> hinges; public List<MRt> routes; public List<MM> mats; public List<MP> picks; public MS shop; public List<MG> garments; public List<string> interior; }
        [Serializable] class M { public List<ME> entries; public List<MB> buildings; public float kerb_south, pitch; public List<string> coverage_ids; }
#pragma warning restore 0649

        // plan metres -> Unity, read from the INS_ markers of the first building (all exports use the same settings)
        static Vector3 _o, _ex, _ey, _ez;

        public static void BuildBatch()
        {
            try
            {
                string scene = Generate();
                Build(scene, ReadArg("-insOut") ?? DefaultOut);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[FPSKitInspection] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("FPSKit/Walkthrough/Generate Kesar Inspection Scene")]
        public static void GenerateMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Generate();
        }

        static Vector3 Local(float x, float y, float z) => _o + x * _ex + y * _ey + z * _ez;

        public static string Generate()
        {
            var mpath = Src + "/manifest.json";
            if (!File.Exists(mpath)) throw new FileNotFoundException($"{mpath} missing: run Tools/blender/inspection_set.py first");
            var man = JsonUtility.FromJson<M>(File.ReadAllText(mpath));
            var ids = new HashSet<string>(man.entries.Select(e => e.id));
            if (!ids.SetEquals(man.coverage_ids)) throw new Exception("entries differ from the board's coverage list");
            AssetDatabase.Refresh();
            ConfigureImports(man);

            // the kirana prototype first: it makes the scene, the player and the v3 shop systems
            FPSKitKiranaProto.Generate(Src + "/KiranaProto", Folder + "/Kirana", ScenePath);
            var scene = EditorSceneManager.GetActiveScene();
            var old = GameObject.Find("Street ground");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var kirana = GameObject.Find(KiranaModel) ?? throw new Exception("kirana prototype model missing");
            var player = GameObject.Find("Player") ?? throw new Exception("kirana prototype player missing");

            var glass = GlassMaterial();
            var fixCache = new Dictionary<string, Material>();
            var roots = new Dictionary<string, GameObject> { ["kirana_proto"] = kirana };
            bool basis = false;
            var info = new List<InspectionBuilding>();
            var lineSlots = new List<Transform>();
            var garmentList = new List<InspectionGarment>();
            int doors = 0, cols = 0, fixedMats = 0;
            var stillBare = new List<string>();
            foreach (var b in man.buildings.Where(b => b.key != "kirana_proto"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/{b.fbx}") ?? throw new Exception($"{b.fbx} not imported");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = b.key;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var all = go.GetComponentsInChildren<Transform>(true).ToList();
                Transform Find(string n) => all.FirstOrDefault(t => t.name == n) ?? throw new Exception($"{b.key}: {n} missing");
                Vector3 o = Find("INS_O").localPosition, ex = Find("INS_X").localPosition - o, ey = Find("INS_Y").localPosition - o, ez = Find("INS_Z").localPosition - o;
                if (!basis)
                {
                    _o = o; _ex = ex; _ey = ey; _ez = ez; basis = true;
                    if (Vector3.Dot(ez.normalized, Vector3.up) < 0.999f || Mathf.Abs(ex.magnitude - 1f) > 0.01f)
                        throw new Exception($"unexpected axes: x {ex}, y {ey}, z {ez}");
                    Debug.Log($"[FPSKitInspection] plan axes in Unity: x {ex}, y {ey}, z {ez}, origin {o}");
                }
                else if ((ex - _ex).sqrMagnitude > 1e-4f || (ey - _ey).sqrMagnitude > 1e-4f) throw new Exception($"{b.key}: axes differ from the first export");
                var rot = Quaternion.AngleAxis(b.rot, Vector3.up);
                go.transform.SetPositionAndRotation(Local(b.x, b.y, 0f) - rot * _o, rot);

                var ctx = new Ctx { glass = glass, fixCache = fixCache, stillBare = stillBare, lineSlots = lineSlots, garments = garmentList };
                Prepare(go, b, all, ctx);
                doors += ctx.doors; cols += ctx.cols; fixedMats += ctx.fixedMats;
                roots[b.key] = go;
            }
            if (!basis) throw new Exception("no building exports found");
            kirana.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            int ribbons = 0;                                         // the review route ribbons the prototype export kept
            foreach (var r in kirana.GetComponentsInChildren<Renderer>(true).ToList())
                if (r && r.sharedMaterials.Any(m => m && (m.name.StartsWith("R_npc_route") || m.name.StartsWith("R_player_route"))))
                { UnityEngine.Object.DestroyImmediate(r.gameObject); ribbons++; }
            Debug.Log($"[FPSKitInspection] kirana prototype: {ribbons} review route ribbons removed");
            foreach (var r in kirana.GetComponentsInChildren<Renderer>(true))       // its windows are see-through too (the fridge keeps its own glass)
            {
                if (r.name.StartsWith("FRIDGE")) continue;
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i] && ms[i].name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 && ms[i].name != "Fridge_Glass") { ms[i] = glass; ch = true; }
                if (ch) r.sharedMaterials = ms;
            }

            Vector3 W(GameObject root, float x, float y, float z) => root.transform.TransformPoint(Local(x, y, z));
            Vector3 Into(GameObject root) => root.transform.TransformDirection(_ey).normalized;
            Ground(man);
            Physics.SyncTransforms();
            int shopsMade = Shops(man, roots, W);
            // the closed neighbour inside the kirana prototype: its shutter says it is locked, from any side (v4)
            int locks = 0;
            float cx0 = Mathf.Min(W(kirana, 3.3f, 0f, 0f).x, W(kirana, 9.2f, 0f, 0f).x), cx1 = Mathf.Max(W(kirana, 3.3f, 0f, 0f).x, W(kirana, 9.2f, 0f, 0f).x);
            foreach (var t in kirana.GetComponentsInChildren<MeshFilter>(true).Select(m => m.transform).ToList())
            {
                if (t.name.IndexOf("Shutter", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var r = t.GetComponent<Renderer>();
                if (!r || r.bounds.center.x < cx0 || r.bounds.center.x > cx1) continue;
                if (!t.GetComponent<Collider>()) t.gameObject.AddComponent<BoxCollider>();
                var d = t.gameObject.AddComponent<InspectionDoor>();
                d.kind = InspectionDoor.Kind.Roll; d.locked = true; d.startsShut = true; d.lockedLabel = "Closed shop (to let)";
                d.openPosition = d.closedPosition = t.position; d.openRotation = d.closedRotation = t.rotation; d.openScale = d.closedScale = t.localScale;
                locks++;
            }
            Debug.Log($"[FPSKitInspection] closed shop: {locks} locked shutter(s)");
            Debug.Log($"[FPSKitInspection] {shopsMade} more shops with their own goods and self-checkout; {garmentList.Count} garments, {lineSlots.Count} line slots");

            // rooms, lamps, routes
            var lampRoot = new GameObject("Room lamps").transform;
            var rooms = new List<InspectionRoom>();
            int lamps = 0;
            foreach (var b in man.buildings)
            {
                var root = roots[b.key];
                var ib = new InspectionBuilding { key = b.key, title = b.title, root = root, cullRenderers = b.key != "kirana_proto" };
                ib.planO = W(root, 0f, 0f, 0f); ib.planX = W(root, 1f, 0f, 0f) - ib.planO; ib.planY = W(root, 0f, 1f, 0f) - ib.planO;
                var rs = root.GetComponentsInChildren<Renderer>(true);
                ib.renderers = ib.cullRenderers ? rs : new Renderer[0];
                var bb = rs.Length > 0 ? rs[0].bounds : new Bounds(root.transform.position, Vector3.one);
                foreach (var r in rs) bb.Encapsulate(r.bounds);
                ib.bounds = bb;
                var lights = new List<Light>();
                foreach (var m in b.rooms)
                {
                    var a = W(root, m.rect[0], m.rect[1], m.z0);
                    var c = W(root, m.rect[2], m.rect[3], m.z1);
                    var bounds = new Bounds((a + c) / 2f, new Vector3(Mathf.Abs(c.x - a.x), Mathf.Abs(c.y - a.y), Mathf.Abs(c.z - a.z)));
                    rooms.Add(new InspectionRoom { building = m.building, boardId = m.board_id, level = m.level, levelName = m.level_name, id = m.id, label = m.label, kind = m.kind, bounds = bounds });
                    float area = bounds.size.x * bounds.size.z;
                    bool kiranaLit = b.key == "kirana_proto" && (m.id == "shop" || m.id == "store" || m.id == "living") && m.board_id == "D_home_patel_kirana";
                    if (!LitKinds.Contains(m.kind) || area < 1.2f || kiranaLit || m.level == "site" || m.level == "roof") continue;
                    var l = new GameObject($"Lamp_{b.key}_{m.level}_{m.id}").AddComponent<Light>();
                    l.transform.SetParent(lampRoot, true);
                    l.type = LightType.Point; l.shadows = LightShadows.None; l.color = new Color(1f, 0.95f, 0.86f);
                    float diag = new Vector2(bounds.size.x, bounds.size.z).magnitude;
                    // v4: softer and lower (v3's lamps sat 0.6 m under the ceiling and burned bright spots on it and on the
                    // landings' plain cream); a wider, dimmer light at mid height. Stairs get a soft-shadowed lamp so each
                    // tread's nosing throws a line onto the riser below it and the steps read.
                    bool stair = m.kind == "stair";
                    l.range = Mathf.Max(4f, diag * 1.1f + 1.5f); l.intensity = Mathf.Clamp(0.35f + area * 0.025f, 0.45f, stair ? 0.9f : 1.0f);
                    l.transform.position = new Vector3(bounds.center.x, Mathf.Min(bounds.min.y + 1.75f, bounds.max.y - 0.9f), bounds.center.z);
                    if (stair) { l.shadows = LightShadows.Soft; l.shadowStrength = 0.65f; }
                    l.enabled = false;
                    lights.Add(l); lamps++;
                }
                ib.lights = lights.ToArray();
                foreach (var rt in b.routes)
                {
                    var route = new InspectionRoute { label = rt.label };
                    for (int i = 0; i + 2 < rt.pts.Length; i += 3) route.points.Add(W(root, rt.pts[i], rt.pts[i + 1], rt.pts[i + 2]));
                    ib.routes.Add(route);
                }
                info.Add(ib);
            }

            // entries: entrance spawns, finished-room spots, address signs
            var entries = new List<InspectionEntry>();
            var signs = new GameObject("Address signs").transform;
            var cover = new StringBuilder("Kesar inspection walkthrough: coverage (board id, address, title, use, finished rooms)\n\n");
            int unsafeSpots = 0;
            foreach (var e in man.entries)
            {
                var b = man.buildings.First(x => x.key == e.building);
                var root = roots[b.key];
                var into = Into(root);
                float yaw = Mathf.Atan2(into.x, into.z) * Mathf.Rad2Deg;
                var sp = W(root, e.door_x, b.front - 1.0f, 0f);
                if (!InspectionWalk.SafeSpot(sp, sp.y, out var spawn)) unsafeSpots++;
                var ie = new InspectionEntry
                {
                    id = e.id, title = e.title, address = e.address, use = e.use, note = e.note, buildingKey = b.key, roomsOf = e.rooms_of,
                    playable = e.use.StartsWith("playable"), spawn = spawn, yaw = yaw, doorInside = W(root, e.door_x, 2.6f, 0.45f),
                };
                foreach (var f in e.finishes.OrderBy(f => f.wall == "peacock_arc" || f.wall == "neem_silhouette" || f.wall == "indigo_ikat" ? 0 : string.IsNullOrEmpty(f.wall) ? 2 : 1))   // the wallpapered room first
                {
                    var m = b.rooms.FirstOrDefault(r => r.board_id == e.rooms_of && r.level == f.level && r.id == f.room);
                    if (m == null) { Debug.LogWarning($"[FPSKitInspection] {e.id}: room {f.level} {f.room} not in the plan"); continue; }
                    var a = W(root, m.rect[0], m.rect[1], m.z0);
                    var c = W(root, m.rect[2], m.rect[3], m.z0);
                    var mid = (a + c) / 2f;
                    var corner = new Vector3(Mathf.Min(a.x, c.x), mid.y, Mathf.Min(a.z, c.z));
                    var want = Vector3.Lerp(mid, corner, 0.5f);
                    var box = new Bounds(mid, new Vector3(Mathf.Abs(c.x - a.x), 4f, Mathf.Abs(c.z - a.z)));
                    if (!InspectionWalk.SafeSpot(want, mid.y, box, out var pos) && !InspectionWalk.SafeSpot(mid, mid.y, box, out pos))
                    { unsafeSpots++; Debug.LogWarning($"[FPSKitInspection] {e.id}: no clear floor in {m.level} {m.id}"); }
                    // v4: look at the room's feature (the fitting it is about), else across to the farthest corner so the
                    // finished walls fill the view; never just at the room's middle
                    Renderer feat = null;
                    var rrs = root.GetComponentsInChildren<Renderer>(true);
                    foreach (var key in FeatureOrder)
                    {
                        feat = rrs.FirstOrDefault(r => r.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0 && !r.name.StartsWith("COL_")
                                                       && box.Contains(new Vector3(r.bounds.center.x, mid.y + 1f, r.bounds.center.z))
                                                       && r.bounds.center.y > mid.y - 0.2f && r.bounds.center.y < mid.y + 2.6f);
                        if (feat) break;
                    }
                    Vector3 far = new Vector3(Mathf.Abs(a.x - pos.x) > Mathf.Abs(c.x - pos.x) ? a.x : c.x, mid.y, Mathf.Abs(a.z - pos.z) > Mathf.Abs(c.z - pos.z) ? a.z : c.z);
                    var look = (feat ? feat.bounds.center : far) - pos; look.y = 0f;
                    if (look.sqrMagnitude < 0.04f) look = into;
                    string tex = string.Join(", ", new[] { f.floor, f.wall }.Where(s => !string.IsNullOrEmpty(s)));
                    ie.rooms.Add(new InspectionSpot { room = m.id, label = $"{m.level_name}: {m.label}" + (tex.Length > 0 ? $" [{tex}]" : ""), pos = pos, yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg });
                }
                entries.Add(ie);
                float cx = (e.plot_x[0] + e.plot_x[1]) / 2f;                // at the plot edge away from the door, above head height
                float sx = e.door_x < cx ? e.plot_x[1] - 0.45f : e.plot_x[0] + 0.45f;
                Sign(signs, W(root, sx, b.front - 0.35f, 0f), into, e);
                cover.AppendLine($"{e.id}\t{e.address}\t{e.title}\t{(ie.playable ? "PLAYABLE" : "VISUAL")}: {e.use}\t" +
                                 string.Join("; ", ie.rooms.Select(r => r.label)));
            }

            // v5 (his brief: low-end devices): each building's interior goes to its own additive scene, streamed by
            // distance; the shell keeps everything a system references. Static batching on what never moves; GPU
            // instancing on every material.
            int noShadow = TrimShadows(info);                                // before the interiors leave the roots
            var interiorScenes = Interiors(man, roots, info);
            int statics = MarkStatic(info);
            int inst = 0;
            foreach (var m in info.Where(b => b.root).SelectMany(b => b.root.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct())
                if (!m.enableInstancing && AssetDatabase.Contains(m) && m.shader && m.shader.name.StartsWith("Universal Render Pipeline"))
                { m.enableInstancing = true; EditorUtility.SetDirty(m); inst++; }
            AssetDatabase.SaveAssets();
            Debug.Log($"[FPSKitInspection] v5: {interiorScenes.Count} interior scenes, {statics} static renderers, instancing on {inst} materials, {noShadow} renderers without sun shadow, {boxCols} box colliders");

            // the player: start on the street in front of the kirana, as the prototype does
            var cam = player.GetComponentInChildren<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 450f;
            var sys = new GameObject("Inspection");
            sys.SetActive(false);
            var walk = sys.AddComponent<InspectionWalk>();
            walk.controller = player.GetComponent<KiranaProtoController>();
            walk.cc = player.GetComponent<CharacterController>();
            walk.reach = player.GetComponent<ReachInteractor>();
            walk.eye = cam.transform;
            walk.entries = entries; walk.buildings = info; walk.rooms = rooms;
            walk.checks = Checks(info);
            walk.lineSlots = lineSlots; walk.garments = garmentList;
            var bodyCap = player.AddComponent<CapsuleCollider>();          // the cloth solver's view of the player's body
            bodyCap.isTrigger = true; bodyCap.radius = 0.28f; bodyCap.height = 1.6f; bodyCap.center = new Vector3(0f, 0.85f, 0f);
            foreach (var g in garmentList) g.body = bodyCap;
            var stock = sys.AddComponent<InspectionStock>();                 // v5e: shop stock only near its shop
            stock.player = player.transform; stock.shops = StockShops.ToArray(); StockShops.Clear();
            var streamer = sys.AddComponent<InspectionStreamer>();
            streamer.player = player.transform;
            streamer.interiors = interiorScenes;
            walk.streamer = streamer;
            var metrics = sys.AddComponent<InspectionMetrics>();
            metrics.walk = walk; metrics.streamer = streamer;
            var shots = sys.AddComponent<InspectionShots>();
            shots.walk = walk;
            var tour = sys.AddComponent<InspectionTour>();
            tour.walk = walk;
            sys.SetActive(true);

            // every textured material must arrive with its texture (white packs otherwise)
            var mats = info.SelectMany(b => b.root.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToList();
            var bare = mats.Where(m => m != glass && m.HasProperty("_BaseMap") && !m.GetTexture("_BaseMap")).Select(m => m.name).Distinct().ToList();
            Debug.Log($"[FPSKitInspection] materials {mats.Count}; textures attached by the generator {fixedMats}; plain colour by design (no image in Blender): " +
                      string.Join(", ", bare));
            if (stillBare.Count > 0) throw new Exception($"materials with an image in Blender but none found: {string.Join(", ", stillBare.Distinct().Take(30))}");

            File.WriteAllText(Folder + "/coverage.txt", cover.ToString());
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[FPSKitInspection] scene {ScenePath}: {info.Count} buildings, {entries.Count} entries, {rooms.Count} rooms, {lamps} lamps, " +
                      $"{doors} doors, {cols} collider meshes, {unsafeSpots} spots without a clear floor");
            return ScenePath;
        }


        /// <summary>Shared state of one Generate pass that a building's preparation adds to.</summary>
        public class Ctx
        {
            public Material glass; public Dictionary<string, Material> fixCache = new Dictionary<string, Material>();
            public List<string> stillBare = new List<string>(); public List<Transform> lineSlots = new List<Transform>();
            public List<InspectionGarment> garments = new List<InspectionGarment>();
            public int doors, cols, fixedMats;
        }

        /// <summary>One building, as exported, made usable: movers with both poses, colliders, garments, line slots,
        /// textured materials. Used by Generate (the walkthrough) and by FPSKitBuildingTypes (the shared types), so the two
        /// never drift apart.</summary>
        static void Prepare(GameObject go, MB b, List<Transform> all, Ctx c)
        {
                // movers (v4): the leaf as exported plus its other pose (SHUT_ or OPEN_ marker): Unity only blends the two
                var meta = b.hinges.ToDictionary(h => h.name);
                var drop = new List<GameObject>();
                foreach (var t in all)
                {
                    var mf = t.GetComponent<MeshFilter>();
                    string n = t.name;
                    if (n.StartsWith("INS_") || n.StartsWith("SHUT_") || n.StartsWith("OPEN_")) { drop.Add(t.gameObject); continue; }
                    if (n.StartsWith("LINESLOT_")) { c.lineSlots.Add(t); continue; }
                    if (n.StartsWith("GARMENT_") && mf)
                    {
                        var g = t.gameObject.AddComponent<InspectionGarment>();
                        mf.sharedMesh = ReadableCopy(mf.sharedMesh, b.key);         // v5c: the FBX is no longer readable in the player
                        var mg = b.garments?.FirstOrDefault(x => x.name == n);
                        g.kind = string.IsNullOrEmpty(mg?.kind) ? "garment" : mg.kind;
                        g.homeSlot = mg != null ? all.FirstOrDefault(x => x.name == mg.slot) : null;
                        c.garments.Add(g);                                          // no continue: its materials go through the same remap (v5: v4 skipped it, the cloth drew nothing)
                    }
                    else if (n.StartsWith("COL_") && mf)
                    {
                        var cm = mf.sharedMesh;
                        if (IsBox(cm)) { var bc = t.gameObject.AddComponent<BoxCollider>(); bc.center = cm.bounds.center; bc.size = cm.bounds.size; boxCols++; }
                        else t.gameObject.AddComponent<MeshCollider>().sharedMesh = cm;   // ramps and odd shapes stay as their mesh
                        UnityEngine.Object.DestroyImmediate(t.GetComponent<MeshRenderer>());
                        UnityEngine.Object.DestroyImmediate(mf);
                        c.cols++;
                    }
                    else if ((n.StartsWith("Door_") || n.StartsWith("Gate_") || n.StartsWith("Shutter_") || n.StartsWith("tseat_") || n.StartsWith("tlid_")) && mf)
                        t.gameObject.AddComponent<BoxCollider>();                  // the whole leaf: centre, edge, handle, lower panel
                    else if (n.StartsWith("HINGE_") || n.StartsWith("ROLL_") || n.StartsWith("TSEAT_") || n.StartsWith("TLID_"))
                    {
                        var d = t.gameObject.AddComponent<InspectionDoor>();
                        meta.TryGetValue(n, out var mh);
                        d.kind = mh?.kind == "slide" ? InspectionDoor.Kind.Slide : mh?.kind == "roll" ? InspectionDoor.Kind.Roll
                               : mh?.kind == "seat" ? InspectionDoor.Kind.Seat : InspectionDoor.Kind.Hinge;
                        d.startsShut = mh != null && mh.shut;
                        d.locked = mh != null && mh.locked;
                        d.lockedLabel = !d.locked ? "Locked" : n.Contains("lockup") ? "Lock-up, police only" : "Closed shop";   // v6: the station's cells
                        d.seconds = d.kind == InspectionDoor.Kind.Roll ? 1.6f : d.kind == InspectionDoor.Kind.Slide ? 2.2f : d.kind == InspectionDoor.Kind.Seat ? 0.6f : 0.9f;
                        var other = all.FirstOrDefault(x => x.name == (d.startsShut ? "OPEN_" : "SHUT_") + n);
                        Transform openT = d.startsShut ? other : t, shutT = d.startsShut ? t : other;
                        if (!other) { Debug.LogWarning($"[FPSKitInspection] {b.key}: {n} has no second pose"); openT = shutT = t; }
                        d.openPosition = openT.position; d.openRotation = openT.rotation; d.openScale = openT.localScale;
                        d.closedPosition = shutT.position; d.closedRotation = shutT.rotation; d.closedScale = shutT.localScale;
                        c.doors++;
                    }
                    var r = t.GetComponent<Renderer>();
                    if (r)
                    {
                        var ms = r.sharedMaterials;
                        bool ch = false;
                        for (int i = 0; i < ms.Length; i++)
                        {
                            if (!ms[i]) continue;
                            if (ms[i].name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0) { ms[i] = c.glass; ch = true; continue; }
                            var f = Surfaced(b, Textured(b, ms[i], c.fixCache, ref c.fixedMats, c.stillBare), c.fixCache);
                            if (f != ms[i]) { ms[i] = f; ch = true; }
                        }
                        if (ch) r.sharedMaterials = ms;
                    }
                }
                foreach (var g in drop) UnityEngine.Object.DestroyImmediate(g);
                Debug.Log($"[FPSKitInspection] {b.key}: {b.hinges.Count} movers ({b.hinges.Count(h => h.shut)} start shut, {b.hinges.Count(h => h.locked)} locked)");
        }

        /// <summary>For the shared building types: a design prepared at the origin as the walkthrough prepares it, its
        /// movers posed in their parent's space (a placed copy may stand anywhere, turned any way).</summary>
        public static GameObject PrepareDesign(string key, Ctx c, out Bounds shopInside, out string shopId)
        {
            var man = JsonUtility.FromJson<M>(File.ReadAllText(Src + "/manifest.json"));
            string extra = Src + "/types_extra.json";    // standalone type-only exports (FPSKitBuildingTypes.Designs)
            var b = man.buildings.FirstOrDefault(x => x.key == key)
                    ?? JsonUtility.FromJson<M>(File.ReadAllText(extra)).buildings.First(x => x.key == key);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/{b.fbx}") ?? throw new Exception($"{b.fbx} not imported");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = b.key;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (c.glass == null) c.glass = GlassMaterial();
            var tr = go.GetComponentsInChildren<Transform>(true);
            Vector3 P(string n) => (tr.FirstOrDefault(t => t.name == n) ?? throw new Exception($"{key}: {n} missing")).localPosition;
            _o = P("INS_O"); _ex = P("INS_X") - _o; _ey = P("INS_Y") - _o; _ez = P("INS_Z") - _o;
            Prepare(go, b, go.GetComponentsInChildren<Transform>(true).ToList(), c);
            foreach (var d in go.GetComponentsInChildren<InspectionDoor>(true))
            {
                var pt = d.transform.parent;
                if (!pt) continue;
                d.openPosition = pt.InverseTransformPoint(d.openPosition); d.closedPosition = pt.InverseTransformPoint(d.closedPosition);
                d.openRotation = Quaternion.Inverse(pt.rotation) * d.openRotation; d.closedRotation = Quaternion.Inverse(pt.rotation) * d.closedRotation;
                d.localPose = true;
            }
            if (b.shop != null && !string.IsNullOrEmpty(b.shop.id))
            {
                Vector3 W(GameObject root, float x, float y, float z) => root.transform.TransformPoint(Local(x, y, z));
                Physics.SyncTransforms();
                ShopTargets(b, go, W);
                var lo = W(go, b.shop.rect[0] + 0.05f, b.shop.rect[1] + 0.05f, b.shop.z0); var hi = W(go, b.shop.rect[2] - 0.05f, b.shop.rect[3] - 0.05f, b.shop.z1);
                var inside = new Bounds(lo, Vector3.zero); inside.Encapsulate(hi);
                shopInside = inside; shopId = b.shop.id;
            }
            else { shopInside = default; shopId = ""; }
            return go;
        }

        /// <summary>Every open shop beyond the kirana (v4, his brief 2026-12-09): its goods on the counter as shelf slots, the
        /// kirana's checkout with the shop's own name, its inside volume on the shared ledger (each its own bill).</summary>
        static int Shops(M man, Dictionary<string, GameObject> roots, Func<GameObject, float, float, float, Vector3> W)
        {
            var game = UnityEngine.Object.FindFirstObjectByType<KiranaProtoGame>(FindObjectsInactive.Include) ?? throw new Exception("kirana game missing");
            var inside = game.shopInside.ToList();
            var ids = Enumerable.Repeat("", inside.Count).ToList();
            var extraIds = new List<string>(); var extraNames = new List<string>();
            int made = 0; StockShops.Clear();
            foreach (var b in man.buildings.Where(b => b.key != "kirana_proto" && b.shop != null && !string.IsNullOrEmpty(b.shop.id)))
            {
                var root = roots[b.key];
                var holder = ShopTargets(b, root, W);
                Bounds Box(float[] a) { var p0 = W(root, a[0], a[1], a[2]); var p1 = W(root, a[3], a[4], a[5]); var bb = new Bounds(p0, Vector3.zero); bb.Encapsulate(p1); return bb; }
                StockShops.Add(new InspectionStock.Shop { holder = holder, room = Box(new[] { b.shop.rect[0], b.shop.rect[1], b.shop.z0, b.shop.rect[2], b.shop.rect[3], b.shop.z1 }) });
                inside.Add(Box(new[] { b.shop.rect[0] + 0.05f, b.shop.rect[1] + 0.05f, b.shop.z0, b.shop.rect[2] - 0.05f, b.shop.rect[3] - 0.05f, b.shop.z1 }));
                ids.Add(b.shop.id);
                extraIds.Add(b.shop.id); extraNames.Add(b.title);
                made++;
            }
            game.shopInside = inside.ToArray(); game.shopInsideIds = ids.ToArray();
            game.extraShopIds = extraIds.ToArray(); game.extraShopNames = extraNames.ToArray();
            return made;
        }


        /// <summary>A shop-house's shelves and self-checkout as shop targets under its root, and its stock under one holder
        /// (returned). Used by Shops (the walkthrough) and by PrepareDesign (the shared types).</summary>
        static GameObject ShopTargets(MB b, GameObject root, Func<GameObject, float, float, float, Vector3> W)
        {
                var all = root.GetComponentsInChildren<Transform>(true);
                Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
                Bounds Box(float[] a)
                {
                    var p0 = W(root, a[0], a[1], a[2]); var p1 = W(root, a[3], a[4], a[5]);
                    var bb = new Bounds(p0, Vector3.zero); bb.Encapsulate(p1); return bb;
                }
                Vector3 Dir(float[] f) => f == null || f.Length < 2 ? Vector3.zero
                    : (W(root, f[0], f[1], 0f) - W(root, 0f, 0f, 0f)).normalized;
                foreach (var p in b.picks)
                {
                    var front = Find(p.@object);
                    if (!front) { Debug.LogWarning($"[FPSKitInspection] {b.key}: {p.@object} missing"); continue; }
                    var rends = new List<Renderer> { front.GetComponent<Renderer>() };
                    if (!string.IsNullOrEmpty(p.rear))
                        foreach (var rn in p.rear.Split(',')) { var rt = Find(rn); if (rt && rt.GetComponent<Renderer>()) rends.Add(rt.GetComponent<Renderer>()); }
                    if (p.kind == "checkout")
                    {
                        var body = Find("KIOSK_body_" + b.key);
                        if (body && body.GetComponent<Renderer>()) rends.Insert(0, body.GetComponent<Renderer>());
                    }
                    rends.RemoveAll(r => !r);
                    var bb = rends[0].bounds; foreach (var r in rends) bb.Encapsulate(r.bounds);
                    var go = new GameObject("Target_" + p.@object);
                    go.transform.SetParent(root.transform, true);
                    go.transform.position = bb.center;
                    var col = go.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = bb.size + Vector3.one * 0.02f;
                    var st = go.AddComponent<ShopTarget>();
                    st.shopId = p.shop; st.access = Box(p.access); st.facing = Dir(p.facing);
                    if (p.kind == "checkout")
                    {
                        st.kind = ShopTarget.Kind.Checkout; st.targetId = p.shop + "/self_checkout"; st.label = "self-checkout";
                        st.shown = rends.ToArray();
                    }
                    else
                    {
                        st.kind = ShopTarget.Kind.ShelfSlot; st.targetId = p.shop + "/" + p.@object; st.label = p.label;
                        st.itemId = p.item; st.itemName = p.name; st.price = p.price; st.capacity = Mathf.Max(1, p.capacity);
                        st.shown = rends.ToArray(); st.ticketGroup = string.IsNullOrEmpty(p.ticket) ? p.shop + "/counter/" + p.@object : p.ticket;   // v5d: one ticket per product run
                        // 2026-12-12: stock behind a lid (the chest freezer) is offered only while its lid is open
                        var lid = string.IsNullOrEmpty(p.behind) ? null : Find(p.behind);
                        if (lid && lid.GetComponent<InspectionDoor>()) st.openWith = new[] { lid.GetComponent<InspectionDoor>() };
                    }
                }
                // v5e: the stock units (not the checkout, not the triggers) under one holder the InspectionStock culls
                var holder = new GameObject("Stock_" + b.key); holder.transform.SetParent(root.transform, false);
                foreach (var p in b.picks)
                {
                    if (p.kind == "checkout") continue;
                    var names = new List<string> { p.@object };
                    if (!string.IsNullOrEmpty(p.rear)) names.AddRange(p.rear.Split(','));
                    foreach (var nm in names) { var t = Find(nm); if (t) t.SetParent(holder.transform, true); }
                }
                return holder;
        }

        /// <summary>Moves each building's interior objects (the manifest's list) into Interiors/&lt;key&gt;.unity under one
        /// holder with the building's transform; saves and closes each scene; returns what the streamer needs.</summary>
        static List<InspectionStreamer.Interior> Interiors(M man, Dictionary<string, GameObject> roots, List<InspectionBuilding> info)
        {
            var list = new List<InspectionStreamer.Interior>();
            string dir = Folder + "/Interiors";
            if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
            AssetDatabase.CreateFolder(Folder, "Interiors");
            var main = EditorSceneManager.GetActiveScene();
            int moved = 0;
            foreach (var b in man.buildings)
            {
                if (b.key == "kirana_proto" || b.interior == null || b.interior.Count == 0 || !roots.TryGetValue(b.key, out var root)) continue;
                var names = new HashSet<string>(b.interior);
                var pick = root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform && names.Contains(t.name)
                    && !t.GetComponentInChildren<InspectionDoor>(true) && !t.GetComponentInChildren<InspectionGarment>(true)).ToList();
                if (pick.Count == 0) continue;
                var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var holder = new GameObject($"Interior_{b.key}");
                SceneManager.MoveGameObjectToScene(holder, sc);
                holder.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation);
                foreach (var t in pick)
                {
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                        GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    t.SetParent(holder.transform, true); moved++;
                }
                string path = $"{dir}/{b.key}.unity";
                EditorSceneManager.SaveScene(sc, path);
                var bounds = info.First(x => x.key == b.key).bounds;
                list.Add(new InspectionStreamer.Interior { key = b.key, scene = b.key, bounds = bounds });
                EditorSceneManager.CloseScene(sc, true);
            }
            EditorSceneManager.SetActiveScene(main);
            foreach (var ib in info.Where(x => x.cullRenderers && x.root)) ib.renderers = ib.root.GetComponentsInChildren<Renderer>(true);
            Debug.Log($"[FPSKitInspection] interiors: {moved} objects in {list.Count} scenes");
            return list;
        }

        /// <summary>Batching-static on every shell renderer that never moves (not a mover's leaf, a garment, a shop pick,
        /// a kiosk or sign the shop code relabels). Interiors are marked the same way inside their own scenes.</summary>
        static int boxCols;

        /// <summary>A collider mesh whose every vertex sits on a corner of its own bounds is a box (v5c: BoxCollider).</summary>
        static bool IsBox(Mesh m)
        {
            if (!m || m.vertexCount > 24) return false;
            var b = m.bounds; float e = 1e-3f;
            foreach (var v in m.vertices)
                if ((Mathf.Abs(v.x - b.min.x) > e && Mathf.Abs(v.x - b.max.x) > e) || (Mathf.Abs(v.y - b.min.y) > e && Mathf.Abs(v.y - b.max.y) > e)
                    || (Mathf.Abs(v.z - b.min.z) > e && Mathf.Abs(v.z - b.max.z) > e)) return false;
            return true;
        }

        static Mesh ReadableCopy(Mesh src, string key)
        {
            if (!src) return src;
            string dir = $"{Folder}/GarmentMeshes";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Folder, "GarmentMeshes");
            string path = $"{dir}/{key}_{src.name}.asset";
            var m = UnityEngine.Object.Instantiate(src); m.name = src.name;
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>v5c: small things (under 0.6 m) and thin trims cast no sun shadow: barely visible, a draw each.</summary>
        static int TrimShadows(List<InspectionBuilding> info)
        {
            int n = 0;
            foreach (var ib in info.Where(x => x.root))
                foreach (var r in ib.root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var sz = r.bounds.size; float big = Mathf.Max(sz.x, sz.y, sz.z), small = Mathf.Min(sz.x, sz.y, sz.z);
                    string nm = r.name.ToLowerInvariant();
                    bool trim = nm.Contains("rail") || nm.Contains("skirt") || nm.Contains("lining") || nm.Contains("trim") || nm.Contains("threshold");
                    if ((big < 0.6f || trim || small < 0.03f) && r.shadowCastingMode != ShadowCastingMode.Off) { r.shadowCastingMode = ShadowCastingMode.Off; n++; }
                    if (r.sharedMaterials.Any(m => m && m.name.StartsWith("Inspection_Window_Glass")))   // v5d: glass neither casts nor takes sun shadow
                    { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                }
            return n;
        }

        static int MarkStatic(List<InspectionBuilding> info)
        {
            int n = 0;
            string[] moving = { "PICK_", "KIOSK_", "SIGN_", "GARMENT_", "PEG_" };
            foreach (var ib in info.Where(x => x.root && x.key != "kirana_proto"))
                foreach (var r in ib.root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.GetComponentInParent<InspectionDoor>(true) || r.GetComponentInParent<InspectionGarment>(true)
                        || r.GetComponentInChildren<InspectionDoor>(true) || r.name.StartsWith("tlid_") || r.name.StartsWith("tseat_")) continue;   // v5: a mover, or the fixture a mover hangs on (toilet lids lay on the floor when batched)
                    bool skip = false;
                    for (var t = r.transform; t && !skip; t = t.parent) foreach (var m in moving) if (t.name.StartsWith(m)) { skip = true; break; }
                    if (skip) continue;
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    n++;
                }
            return n;
        }

        static List<InspectionCheck> Checks(List<InspectionBuilding> info)
        {
            var list = InspectionWalk.ChecksFromJson(File.ReadAllText("Tools/inspection_checks.json"), info);
            Debug.Log($"[FPSKitInspection] {list.Count} repeatable checks baked");
            return list;
        }

        /// <summary>The material as imported when it carries its base texture; else a copy (one per building and name)
        /// with the image the Blender export recorded for it, read from the building's Textures folder. A material that had
        /// no image in Blender (a plain module colour) is returned unchanged; one whose image is not found is listed.</summary>
        static Material Textured(MB b, Material m, Dictionary<string, Material> cache, ref int fixedMats, List<string> missing)
        {
            if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap")) return m;
            var mm = b.mats?.FirstOrDefault(x => x.name == m.name);
            if (mm == null) return m;
            string key = b.key + "/" + m.name;
            if (cache.TryGetValue(key, out var done)) return done;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Src}/{b.key}/Textures/{mm.image}");
            if (!tex) { missing.Add($"{b.key}:{m.name}:{mm.image}"); cache[key] = m; return m; }
            var c = new Material(m) { name = m.name };
            c.SetTexture("_BaseMap", tex); c.SetColor("_BaseColor", Color.white);
            if (c.HasProperty("_MainTex")) c.SetTexture("_MainTex", tex);
            Directory.CreateDirectory($"{Folder}/Fixed/{b.key}");
            AssetDatabase.CreateAsset(c, $"{Folder}/Fixed/{b.key}/{string.Concat(m.name.Split(Path.GetInvalidFileNameChars()))}.mat");
            cache[key] = c; fixedMats++;
            return c;
        }

        // v4: the bath kit and tiles read by their surface (his brief: "distinguish ceramic, chrome and matte flooring by
        // their surface response"); FBX brings colour but not Blender's roughness or metal, so they are set here by name.
        static readonly (string prefix, float metal, float smooth)[] SurfaceTable =
        {
            ("KIT_chrome", 1f, 0.86f), ("KIT_mirror", 1f, 0.95f), ("KIT_ceramic", 0f, 0.82f), ("KIT_seat", 0f, 0.6f), ("KIT_enamel", 0f, 0.7f),
            ("KIT_water", 0f, 0.92f), ("KIT_alu", 1f, 0.55f), ("KIT_pv_cells", 0.2f, 0.85f), ("KIT_steel", 1f, 0.45f), ("KIT_tank", 0f, 0.35f),
            ("KIT_cloth", 0f, 0.05f), ("KIT_hem", 0f, 0.05f), ("KIT_rubber", 0f, 0.15f), ("KIOSK_screen", 0f, 0.85f), ("KIOSK_steel", 0.8f, 0.55f),
            ("FIN_bath_jade", 0f, 0.7f), ("FIN_bath_pearl", 0f, 0.7f), ("FIN_washroom_floor", 0f, 0.12f), ("FIN_stair_kota", 0f, 0.3f),
            ("FIN_roof_paver", 0f, 0.08f), ("M_stair_nosing", 0f, 0.2f),
        };

        static Material Surfaced(MB b, Material m, Dictionary<string, Material> cache)
        {
            if (!m || !m.HasProperty("_Smoothness")) return m;
            var hit = SurfaceTable.FirstOrDefault(e => m.name.StartsWith(e.prefix, StringComparison.Ordinal));
            if (hit.prefix == null) return m;
            string key = "surf/" + b.key + "/" + m.name;
            if (cache.TryGetValue(key, out var done)) return done;
            Material c = m;
            if (!AssetDatabase.GetAssetPath(m).StartsWith(Folder + "/Fixed"))
            {
                c = new Material(m) { name = m.name };
                Directory.CreateDirectory($"{Folder}/Fixed/{b.key}");
                AssetDatabase.CreateAsset(c, $"{Folder}/Fixed/{b.key}/S_{string.Concat(m.name.Split(Path.GetInvalidFileNameChars()))}.mat");
            }
            c.SetFloat("_Metallic", hit.metal); c.SetFloat("_Smoothness", hit.smooth);
            cache[key] = c;
            return c;
        }

        static void ConfigureImports(M man)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var b in man.buildings.Where(b => b.key != "kirana_proto"))
                {
                    var mi = (ModelImporter)AssetImporter.GetAtPath($"{Src}/{b.fbx}") ?? throw new Exception($"{Src}/{b.fbx} missing: run inspection_set.py");
                    if (!mi.isReadable && !mi.importCameras && mi.materialImportMode == ModelImporterMaterialImportMode.ImportViaMaterialDescription) continue;
                    mi.globalScale = 1f; mi.useFileScale = true; mi.importCameras = false; mi.importLights = false;
                    mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                    mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                    mi.isReadable = false; mi.addCollider = false;   // v5c: no CPU copy in the player (garments get their own readable copy below)
                    mi.SaveAndReimport();
                }
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Src }))     // the library palette is point-sampled
                {
                    var tp = AssetDatabase.GUIDToAssetPath(g);
                    if (!(AssetImporter.GetAtPath(tp) is TextureImporter ti)) continue;
                    string fn = Path.GetFileName(tp).ToLowerInvariant();
                    bool palette = fn.Contains("palette"), hero = fn.Contains("atlas") || fn.Contains("sign") || fn.Contains("label");
                    // v5c (low end, inspection set only; the project's import policy is untouched): no CPU copy, compressed,
                    // tiling surfaces capped at 1024 with mips; the shop atlas and signs keep their size so print stays legible
                    int cap = hero ? Math.Max(ti.maxTextureSize, 2048) : 1024;
                    var droid = ti.GetPlatformTextureSettings("Android");
                    bool want = !ti.isReadable && ti.textureCompression == TextureImporterCompression.Compressed && ti.maxTextureSize == cap
                                && ti.mipmapEnabled == !palette && droid.overridden && droid.format == TextureImporterFormat.ASTC_6x6
                                && (!palette || ti.filterMode == FilterMode.Point);
                    if (want) continue;
                    ti.isReadable = false; ti.textureCompression = TextureImporterCompression.Compressed; ti.maxTextureSize = cap;
                    ti.mipmapEnabled = !palette; if (palette) ti.filterMode = FilterMode.Point;
                    droid.overridden = true; droid.format = TextureImporterFormat.ASTC_6x6; droid.maxTextureSize = cap;
                    ti.SetPlatformTextureSettings(droid);
                    ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        static Material GlassMaterial()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Inspection_Window_Glass" };
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Smoothness", 0.9f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.78f, 0.86f, 0.9f, 0.2f));
            AssetDatabase.CreateAsset(m, Folder + "/Inspection_Window_Glass.mat");
            return m;
        }

        static Material Flat(string name, Color c, float smooth)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = c };
            m.SetFloat("_Smoothness", smooth);
            AssetDatabase.CreateAsset(m, $"{Folder}/{name}.mat");
            return m;
        }

        /// <summary>The walkthrough's own ground and street (each building's own street piece was cut off at export).</summary>
        static void Ground(M man)
        {
            var root = new GameObject("Street and ground").transform;
            void Slab(string name, float x0, float y0, float x1, float y1, float top, Material mat)
            {
                var a = Local(x0, y0, top); var c = Local(x1, y1, top);
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name; g.transform.SetParent(root, false);
                g.transform.position = new Vector3((a.x + c.x) / 2f, top - 0.5f, (a.z + c.z) / 2f);
                g.transform.localScale = new Vector3(Mathf.Abs(c.x - a.x), 1f, Mathf.Abs(c.z - a.z));
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            float xmin = man.buildings.Min(b => b.x) - 30f, xmax = man.buildings.Max(b => b.x) + 30f;
            Slab("Ground", xmin, -70f, xmax, 60f, -0.06f, Flat("Inspection_Ground", new Color(0.66f, 0.58f, 0.46f), 0.05f));
            Slab("Street", xmin, man.kerb_south, xmax, -2f, -0.02f, Flat("Inspection_Street", new Color(0.30f, 0.30f, 0.31f), 0.1f));
        }

        static void Sign(Transform parent, Vector3 foot, Vector3 into, ME e)
        {
            var g = new GameObject("Sign_" + e.id).transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(foot, Quaternion.LookRotation(into, Vector3.up));
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post"; UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
            post.transform.SetParent(g, false); post.transform.localPosition = new Vector3(0f, 1.25f, 0f); post.transform.localScale = new Vector3(0.06f, 2.5f, 0.06f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board"; UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
            board.transform.SetParent(g, false); board.transform.localPosition = new Vector3(0f, 2.55f, 0f); board.transform.localScale = new Vector3(0.8f, 0.5f, 0.04f);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Inspection_Sign.mat") ?? Flat("Inspection_Sign", new Color(0.12f, 0.13f, 0.15f), 0.2f);
            post.GetComponent<Renderer>().sharedMaterial = mat; board.GetComponent<Renderer>().sharedMaterial = mat;
            var t = new GameObject("Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(g, false);
            t.transform.localPosition = new Vector3(0f, 2.55f, -0.025f);
            t.rectTransform.sizeDelta = new Vector2(0.74f, 0.44f);
            var th = UITheme.Active;
            if (th && th.bodyFont) t.font = th.bodyFont;
            t.enableAutoSizing = false; t.fontSize = 0.6f; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Truncate;
            t.alignment = TextAlignmentOptions.Center; t.color = new Color(0.95f, 0.93f, 0.88f);
            t.text = $"<b>{e.address}</b>\n{e.title}\n<size=70%><color=#E8A33D>{e.id}</color></size>";
        }

        static void Build(string scene, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { scene }.Concat(Directory.Exists(Folder + "/Interiors") ? Directory.GetFiles(Folder + "/Interiors", "*.unity").Select(f => f.Replace('\\', '/')).OrderBy(f => f) : Enumerable.Empty<string>()).ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneLinux64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[FPSKitInspection] build {s.result}: {s.totalSize / 1048576f:0.0} MB, {s.totalTime.TotalSeconds:0} s -> {output}");
            if (s.result != BuildResult.Succeeded) throw new Exception($"inspection build {s.result} with {s.totalErrors} error(s)");
            File.Copy(Folder + "/coverage.txt", Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output)), "coverage.txt"), true);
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
