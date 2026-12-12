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
    /// Every Kesar design becomes a shared building type in one pass (his rule 2026-12-11: scalable, never per-house hand
    /// work). For each building in the inspection manifest: a shared prefab (the exported model, no id of its own) with a
    /// BuildingInstance and its finish slots, and a BuildingType asset owning each slot's default material. Slots are found by
    /// the export's own object names, so a new design gets them with no extra step. Placing a copy gives it a permanent id;
    /// a change to a type's default reaches every copy; an address override reaches only that copy.
    /// Output: Assets/FPSKit_Generated/BuildingTypes/&lt;key&gt;/ (regenerable). Check: <see cref="VerifyBatch"/>.
    /// Not yet in the type: the inspection build's movers, garments and shop stock (they are set up per scene by
    /// FPSKitInspection.Generate) and storage; those move into the type as the next layer.
    /// </summary>
    public static class FPSKitBuildingTypes
    {
        public const string Folder = "Assets/FPSKit_Generated/BuildingTypes";
        const string Src = FPSKitInspection.Folder + "/Source";
        static readonly System.Text.RegularExpressions.Regex StoreName =
            new System.Text.RegularExpressions.Regex(@"^(GF|FF|SF|TF|RF)_(fridge|almirah|wardrobe)[a-z_]*_\d+$");
        const string TestScene = Folder + "/TypesTest.unity";

        // slot name -> object-name fragment in every export (the Blender set names its parts the same way in all designs)
        static readonly (string slot, string match)[] SlotRules =
        {
            ("exterior_paint", "_Exterior_Walls"),
            ("interior_paint", "_Interior_Walls"),
            ("parapet", "_Parapets"),
            ("sunshade", "_Sunshade"),
        };

#pragma warning disable 0649
        [Serializable] class MB { public string key, fbx, title; }
        [Serializable] class M { public List<MB> buildings; }
#pragma warning restore 0649

        static List<MB> Designs()
        {
            var man = JsonUtility.FromJson<M>(File.ReadAllText(Src + "/manifest.json"));
            var all = man.buildings.Where(b => b.key != "kirana_proto" && !string.IsNullOrEmpty(b.fbx)).ToList();
            // 2026-12-11 (his approval): the kirana and the closed shop, which the walkthrough shows only inside the approved
            // kirana prototype, are exported standalone for their types (types_extra.json, never placed on the street)
            string extra = Src + "/types_extra.json";
            if (File.Exists(extra))
                all.AddRange(JsonUtility.FromJson<M>(File.ReadAllText(extra)).buildings.Where(b => all.All(a => a.key != b.key)));
            return all;
        }

        [MenuItem("FPSKit/Buildings/Make Shared Types For All Designs")]
        public static void ConvertAllMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) ConvertAll(); }

        public static List<BuildingType> ConvertAll()
        {
            var types = new List<BuildingType>();
            var report = new StringBuilder();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ctx = new FPSKitInspection.Ctx();
            foreach (var b in Designs())
            {
                string dir = $"{Folder}/{b.key}";
                Directory.CreateDirectory(dir);
                // prepared exactly as the walkthrough prepares it (movers, colliders, garments, materials, shop shelves)
                var go = FPSKitInspection.PrepareDesign(b.key, ctx, out var shopFloor, out var shopId);

                var typePath = $"{dir}/{b.key}.buildingtype.asset";
                var type = AssetDatabase.LoadAssetAtPath<BuildingType>(typePath);
                if (!type) { type = ScriptableObject.CreateInstance<BuildingType>(); AssetDatabase.CreateAsset(type, typePath); }
                type.typeId = "kesar." + b.key.ToLowerInvariant();
                type.displayName = b.title;
                var oldDefaults = type.slots.ToDictionary(s => s.name, s => s.defaultMaterial);
                type.slots = new List<BuildingType.Slot>();

                var map = go.AddComponent<BuildingFinishSlots>();
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var counts = new List<string>();
                foreach (var (slot, match) in SlotRules)
                {
                    var rs = renderers.Where(r => r.name.Contains(match)).ToList();
                    if (rs.Count == 0) continue;
                    // the slot paints the part's main material only (a wall's stone band or trim keeps its own)
                    var main = rs.SelectMany(r => r.sharedMaterials).Where(m => m).GroupBy(m => m.name).OrderByDescending(g => g.Count()).First().First();
                    int n = 0;
                    foreach (var r in rs)
                        for (int i = 0; i < r.sharedMaterials.Length; i++)
                            if (r.sharedMaterials[i] && r.sharedMaterials[i].name == main.name)
                            { map.entries.Add(new BuildingFinishSlots.Entry { renderer = r, materialIndex = i, slot = slot }); n++; }
                    // the type owns its default: keep one already made (it may have been retuned), else a copy of the export's
                    var defPath = $"{dir}/{b.key}_{slot}.mat";
                    var def = oldDefaults.TryGetValue(slot, out var keep) && keep ? keep : AssetDatabase.LoadAssetAtPath<Material>(defPath);
                    if (!def) { def = new Material(main) { name = $"{b.key}_{slot}" }; AssetDatabase.CreateAsset(def, defPath); }
                    type.slots.Add(new BuildingType.Slot { name = slot, defaultMaterial = def, matchObjects = new[] { match }, matchMaterials = new[] { main.name } });
                    counts.Add($"{slot} {n}");
                }
                // his rule (2026-12-11): every fridge and almirah in every design is real storage, never a show-piece. Each body
                // becomes a container with a stable local id (its export name), so each placed copy's store is its own:
                // <buildingInstanceId>/<local id>.
                int stores = 0;
                foreach (var r in renderers)
                {
                    var m = StoreName.Match(r.name);
                    if (!m.Success || r.GetComponent<BuildingContainer>()) continue;
                    var c = r.gameObject.AddComponent<BuildingContainer>();
                    c.localContainerId = r.name.ToLowerInvariant();
                    bool cold = m.Groups[2].Value == "fridge";
                    c.kind = cold ? "fridge" : "almirah";
                    c.slots = cold ? 6 : 12;
                    c.accepts = cold ? new[] { "drink", "dairy", "food" } : new[] { "clothes", "valuables", "documents", "general" };
                    stores++;
                    Storage(go, r, c);
                }
                int movers = go.GetComponentsInChildren<InspectionDoor>(true).Length, garments = go.GetComponentsInChildren<InspectionGarment>(true).Length;
                int shelves = go.GetComponentsInChildren<ShopTarget>(true).Count(t => t.kind == ShopTarget.Kind.ShelfSlot);
                counts.Add($"movers {movers}, garments {garments}, shelves {shelves}{(shopId.Length > 0 ? " (shop " + shopId + ")" : "")}");
                counts.Add($"storage {stores}");
                var bi = go.AddComponent<BuildingInstance>();
                bi.type = type; bi.buildingInstanceId = "";                      // the shared prefab never holds an id
                bi.authoredWorldToLocal = go.transform.worldToLocalMatrix;
                bi.shopLocalId = shopId; bi.shopFloor = shopFloor;
                bi.Apply();
                bi.buildingInstanceId = "";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{b.key}.prefab");
                UnityEngine.Object.DestroyImmediate(go);
                type.prefab = prefab;
                EditorUtility.SetDirty(type);
                types.Add(type);
                report.AppendLine($"{b.key}\t{type.typeId}\t{string.Join(", ", counts)}");
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Build/BuildingTypes");
            File.WriteAllText("Build/BuildingTypes/types.txt", report.ToString());
            Debug.Log($"[FPSKitBuildingTypes] {types.Count} shared types\n{report}");
            return types;
        }

        /// <summary>A fridge or almirah made usable: E on it (once one of its doors is open) opens the storage screen; its
        /// places inside, front first; reach from in front of its doors. Its ids are the type's; a placed copy's are its own.</summary>
        static void Storage(GameObject root, Renderer body, BuildingContainer c)
        {
            var bb = body.bounds;
            var doors = root.GetComponentsInChildren<InspectionDoor>(true).Where(d => d.name.StartsWith("HINGE_cab_" + body.name + "_")).ToArray();
            // the front: from the body toward its doors' leaves, on the dominant horizontal axis
            var n = Vector3.zero;
            foreach (var d in doors) foreach (var col in d.GetComponentsInChildren<Collider>(true)) n += col.bounds.center - bb.center;
            n.y = 0f;
            if (n.sqrMagnitude < 1e-6f) n = Vector3.forward;
            n = Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector3(Mathf.Sign(n.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(n.z));
            var side = Vector3.Cross(Vector3.up, n);
            float depth = Mathf.Abs(Vector3.Dot(bb.size, n)), width = Mathf.Abs(Vector3.Dot(bb.size, side));

            var go = new GameObject("Store_" + c.localContainerId);
            go.transform.SetParent(body.transform, true);
            go.transform.SetPositionAndRotation(bb.center, Quaternion.identity);
            var trig = go.AddComponent<BoxCollider>(); trig.isTrigger = true; trig.size = bb.size * 0.92f;
            var st = go.AddComponent<ShopTarget>();
            st.kind = ShopTarget.Kind.Storage;
            st.targetId = c.localContainerId; st.label = c.kind; st.storageKind = c.kind;
            st.homeId = "home"; st.doorId = ""; st.accepts = c.accepts; st.openWith = doors;
            st.facing = n;
            var ac = bb.center + n * (depth * 0.5f + 0.75f); ac.y = bb.min.y + 0.4f;
            st.access = new Bounds(ac, Abs(n * 1.4f) + Abs(side * (width + 0.8f)) + Vector3.up * 1.0f);
            // places: a grid inside, near the front (fridge 2 x 3, almirah 3 x 4)
            int cols = c.kind == "fridge" ? 2 : 3, rows = Mathf.Max(1, c.slots / cols);
            var anchors = new List<Transform>();
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                {
                    var a = new GameObject($"Place_{r * cols + k}").transform;
                    a.SetParent(go.transform, false);
                    float u = (k + 0.5f) / cols - 0.5f, v = 0.12f + 0.76f * (r + 0.5f) / rows;
                    a.position = bb.center + side * (u * width * 0.8f) + n * (depth * 0.2f) + Vector3.up * (bb.min.y + bb.size.y * v - bb.center.y);
                    anchors.Add(a);
                }
            st.slotAnchors = anchors.ToArray();
            c.slotAnchors = st.slotAnchors;
        }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ---- the check: two copies of every type ------------------------------------------------------------------------

        static readonly List<string> Lines = new List<string>();
        static int _fail;
        static void Check(string name, bool ok, string detail = "")
        {
            Lines.Add($"{(ok ? "PASS" : "FAIL")}  {name}{(detail.Length > 0 ? "  |  " + detail : "")}");
            if (!ok) _fail++;
        }

        static BuildingInstance Place(BuildingType t, Vector3 at, string address, float yaw = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(t.prefab);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var bi = go.GetComponent<BuildingInstance>();
            bi.type = t; bi.address = address;
            go.name = address;
            bi.ReissueIfDuplicate(); bi.Apply();
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bi);
            return bi;
        }

        static Material Shown(BuildingInstance b, string slot)
        {
            var e = b.GetComponent<BuildingFinishSlots>().entries.FirstOrDefault(x => x.slot == slot);
            return e?.renderer ? e.renderer.sharedMaterials[e.materialIndex] : null;
        }

        /// <summary>Batch: converts every design, then places two copies of each and proves the shared-type rules.</summary>
        public static void VerifyBatch()
        {
            Lines.Clear(); _fail = 0;
            try
            {
                var types = ConvertAll();
                Check("every design has a shared type", types.Count == Designs().Count, $"{types.Count} of {Designs().Count}");
                foreach (var t in types)
                    Check($"{t.typeId}: shared prefab holds no id, has finish slots", t.prefab && string.IsNullOrEmpty(t.prefab.GetComponent<BuildingInstance>().buildingInstanceId) && t.slots.Count > 0,
                          $"slots: {string.Join(", ", t.slots.Select(s => s.name))}");

                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var placed = new List<(BuildingType t, BuildingInstance a, BuildingInstance b)>();
                float x = 0f;
                for (int i = 0; i < types.Count; i++, x += 40f)
                    placed.Add((types[i], Place(types[i], new Vector3(x, 0, 0), $"{i * 2 + 1} Test Row, Kesar"), Place(types[i], new Vector3(x, 0, 60f), $"{i * 2 + 2} Test Row, Kesar", 90f)));
                var ids = placed.SelectMany(p => new[] { p.a.buildingInstanceId, p.b.buildingInstanceId }).ToList();
                Check("every placed copy has a permanent id, all different", ids.All(s => !string.IsNullOrEmpty(s)) && ids.Distinct().Count() == ids.Count, $"{ids.Count} copies, {ids.Distinct().Count()} ids");

                // every fridge and almirah is storage, and each copy's store is its own
                foreach (var (t, a, b) in placed)
                {
                    var ca = a.GetComponentsInChildren<BuildingContainer>(true); var cb = b.GetComponentsInChildren<BuildingContainer>(true);
                    int bodies = a.GetComponentsInChildren<Renderer>(true).Count(r => StoreName.IsMatch(r.name));
                    if (bodies == 0) continue;
                    Check($"{t.typeId}: every fridge and almirah is storage, each copy's ids its own", ca.Length == bodies && cb.Length == bodies &&
                          !ca.Select(c => c.GlobalId).Intersect(cb.Select(c => c.GlobalId)).Any() && ca.All(c => c.GlobalId.StartsWith(a.buildingInstanceId + "/")),
                          $"{bodies} stores: {string.Join(", ", ca.Select(c => c.localContainerId))}; e.g. {ca[0].GlobalId} vs {cb[0].GlobalId}");
                }
                // moving parts: every door, cupboard door, toilet lid and garment came with the type; a copy turned 90
                // degrees opens its doors in its own frame (the same leaf pose relative to its house as the first copy's)
                foreach (var (t, a, b) in placed)
                {
                    var da = a.GetComponentsInChildren<InspectionDoor>(true); var db = b.GetComponentsInChildren<InspectionDoor>(true);
                    float worst = 0f;
                    for (int i = 0; i < Mathf.Min(da.Length, db.Length); i++)
                    {
                        da[i].OpenNow(); db[i].OpenNow();
                        var pa = a.transform.InverseTransformPoint(da[i].transform.position); var pb = b.transform.InverseTransformPoint(db[i].transform.position);
                        worst = Mathf.Max(worst, (pa - pb).magnitude);
                        da[i].CloseNow(); db[i].CloseNow();
                        pa = a.transform.InverseTransformPoint(da[i].transform.position); pb = b.transform.InverseTransformPoint(db[i].transform.position);
                        worst = Mathf.Max(worst, (pa - pb).magnitude);
                    }
                    Check($"{t.typeId}: moving parts in the type, open and shut in a turned copy's own frame", da.Length > 0 && da.Length == db.Length && da.All(d => d.localPose) && worst < 0.001f,
                          $"{da.Length} movers, {a.GetComponentsInChildren<InspectionGarment>(true).Length} garments; worst pose difference {worst * 1000f:0.0} mm");
                }

                // usable storage and shops, through the game's own id rules and the real ledger, with a save and reload
                var targets = placed.SelectMany(p => p.a.GetComponentsInChildren<ShopTarget>(true).Concat(p.b.GetComponentsInChildren<ShopTarget>(true))).ToList();
                KiranaProtoGame.LocalizeIds(targets);
                string prof = Path.GetFullPath("Build/BuildingTypes/ledger");
                if (Directory.Exists(prof)) Directory.Delete(prof, true);
                Directory.CreateDirectory(prof);
                var led = new ShopLedger(prof); led.Load();
                KiranaProtoGame.Define(led, targets);
                led.DefineItem("kurta_cotton", "cotton kurta", 0, "clothes", "small");
                int req = 0;
                foreach (var (t, a, b) in placed)
                {
                    var sa = a.GetComponentsInChildren<ShopTarget>(true).Where(x => x.kind == ShopTarget.Kind.Storage).ToList();
                    var sb = b.GetComponentsInChildren<ShopTarget>(true).Where(x => x.kind == ShopTarget.Kind.Storage).ToList();
                    if (sa.Count == 0) continue;
                    bool reach = sa.Concat(sb).All(x => x.slotAnchors.Length > 0 && x.access.size != Vector3.zero);
                    var solid = sa.Where(x => x.openWith.Length == 0).Select(x => x.targetId.Substring(x.targetId.IndexOf('/') + 1)).ToList();
                    Check($"{t.typeId}: every store has doors that open", solid.Count == 0, solid.Count > 0 ? "solid, no doors: " + string.Join(", ", solid) : $"{sa.Count} stores");
                    // copy B's first store holds one thing; copy A's stays empty
                    var unit = sb[0]; string item = unit.storageKind == "fridge" ? "tiffin_steel" : "kurta_cotton";
                    led.Grant($"g{++req}", item, ShopLedger.PlayerId);
                    string r = led.StoreOne($"s{++req}", unit.targetId, item);
                    bool doorsFirst = unit.openWith.Length == 0 || !unit.DoorsOpen;   // with doors: shut, it offers nothing
                    Check($"{t.typeId}: every fridge and almirah is usable storage, each copy's own", reach && r.StartsWith("ok") && doorsFirst
                          && led.StoredIn(sa[0].targetId).Count == 0 && led.StoredIn(unit.targetId).Count == 1,
                          $"{sa.Count} stores; {unit.targetId}: {r}; copy A {sa[0].targetId}: {led.StoredIn(sa[0].targetId).Count}; shut doors hide it: {doorsFirst}");
                }
                foreach (var (t, a, b) in placed.Where(p => !string.IsNullOrEmpty(p.a.shopLocalId)))
                {
                    var shA = a.GetComponentsInChildren<ShopTarget>(true).First(x => x.kind == ShopTarget.Kind.ShelfSlot);
                    var shB = b.GetComponentsInChildren<ShopTarget>(true).First(x => x.targetId.EndsWith(shA.targetId.Substring(shA.targetId.IndexOf('/'))));
                    int before0 = led.SlotOf(shB.targetId).count;
                    string r = led.TakeFromSlot($"t{++req}", shA.targetId);
                    Check($"{t.typeId}: each copy is its own shop (own bill, own stock)", r.StartsWith("ok") && shA.shopId != shB.shopId && led.SlotOf(shB.targetId).count == before0
                          && led.ShopOf(shA.shopId) != null && led.ShopOf(shB.shopId) != null,
                          $"{led.ShopOf(shA.shopId)?.name} / {led.ShopOf(shB.shopId)?.name}; took from A: {r}; B's stock {before0} -> {led.SlotOf(shB.targetId).count}");
                }
                // 2026-12-12 (his brief: make the freezer work): stock behind a lid is offered only while the lid is open
                foreach (var (t, a, b) in placed)
                {
                    var lidded = b.GetComponentsInChildren<ShopTarget>(true).Where(x => x.kind == ShopTarget.Kind.ShelfSlot && x.openWith.Length > 0).ToList();
                    if (lidded.Count == 0) continue;
                    var u = lidded[0]; var lidB = u.openWith[0];
                    var uA = a.GetComponentsInChildren<ShopTarget>(true).First(x => x.targetId.EndsWith(u.targetId.Substring(u.targetId.IndexOf('/'))));
                    lidB.CloseNow(); bool hidden = !u.DoorsOpen;
                    lidB.OpenNow(); bool shown = u.DoorsOpen && !uA.DoorsOpen && uA.openWith[0] != lidB;
                    int a0 = led.SlotOf(uA.targetId)?.count ?? -1;
                    string r = led.TakeFromSlot($"f{++req}", u.targetId);
                    lidB.CloseNow();
                    Check($"{t.typeId}: stock behind a lid (chest freezer) needs the lid open, each copy's own", hidden && shown && r.StartsWith("ok") && (led.SlotOf(uA.targetId)?.count ?? -1) == a0,
                          $"{lidded.Count} units behind {lidB.name}; shut hides: {hidden}; open offers: {shown}; took {u.itemName}: {r}; copy A's {a0} -> {led.SlotOf(uA.targetId)?.count}");
                }
                // v6 (his brief 2026-12-12): the police station's lock-up doors are locked to the player, in every copy
                foreach (var (t, a, b) in placed)
                {
                    var cells = a.GetComponentsInChildren<InspectionDoor>(true).Concat(b.GetComponentsInChildren<InspectionDoor>(true)).Where(d => d.name.Contains("lockup")).ToList();
                    if (cells.Count == 0) continue;
                    foreach (var d in cells) { d.CloseNow(); d.OpenNow(); d.Toggle(); }   // shut, then the player tries it twice
                    bool shutLocked = cells.All(d => d.locked && !d.IsOpen);
                    Check($"{t.typeId}: the lock-up doors are locked (they stay shut when the player tries them)", shutLocked,
                          $"{cells.Count} cell doors in two copies; " + string.Join(", ", cells.Take(2).Select(d => $"{d.name}: {d.Prompt}")));
                }
                led.Save();
                var led2 = new ShopLedger(prof); led2.Load();
                int keep = placed.Count(p => { var sb = p.b.GetComponentsInChildren<ShopTarget>(true).FirstOrDefault(x => x.kind == ShopTarget.Kind.Storage);
                                               var sa = p.a.GetComponentsInChildren<ShopTarget>(true).FirstOrDefault(x => x.kind == ShopTarget.Kind.Storage);
                                               return sb == null || (led2.StoredIn(sb.targetId).Count == 1 && led2.StoredIn(sa.targetId).Count == 0); });
                Check("after a reload of the save, each copy's store still holds only its own", keep == placed.Count, $"{keep} of {placed.Count} designs");

                var green = new Material(types[0].slots[0].defaultMaterial) { name = "TEST_override_green", color = new Color(0.3f, 0.6f, 0.35f) };
                AssetDatabase.CreateAsset(green, Folder + "/TEST_override_green.mat");
                foreach (var (t, a, b) in placed)
                {
                    string slot = t.slots[0].name;
                    var def = t.slots[0].defaultMaterial;
                    a.SetOverride(slot, green);
                    Check($"{t.typeId}: an override at one address reaches only that copy", Shown(a, slot) == green && Shown(b, slot) == def,
                          $"{a.address}: {Shown(a, slot)?.name}; {b.address}: {Shown(b, slot)?.name}");
                }
                // one change to a type's default reaches every copy that does not override it ("edit all similar in one tap")
                var t0 = placed[0].t; var s0 = t0.slots[0]; var was = s0.defaultMaterial.color;
                s0.defaultMaterial.color = new Color(0.85f, 0.4f, 0.3f);
                foreach (var b in UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None)) b.Apply();
                Check($"{t0.typeId}: the type's default changed once, shown by the copy without an override", Shown(placed[0].b, s0.name) == s0.defaultMaterial && Shown(placed[0].b, s0.name).color == s0.defaultMaterial.color);
                Check($"{t0.typeId}: the copy with an override keeps its own", Shown(placed[0].a, s0.name) == green);
                s0.defaultMaterial.color = was; EditorUtility.SetDirty(s0.defaultMaterial);
                placed[0].a.RestoreInherited(s0.name);
                Check($"{t0.typeId}: restore inherited finish", Shown(placed[0].a, s0.name) == s0.defaultMaterial);

                // ids and overrides survive a save and a reload
                string probe = placed[Mathf.Min(1, placed.Count - 1)].a.address;
                var before = placed.ToDictionary(p => p.a.address, p => p.a.buildingInstanceId);
                foreach (var p in placed) before[p.b.address] = p.b.buildingInstanceId;
                EditorSceneManager.SaveScene(scene, TestScene);
                EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);
                var after = UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int same = after.Count(b => before.TryGetValue(b.address, out var id) && id == b.buildingInstanceId);
                Check("after save and reload every copy keeps its id", same == before.Count, $"{same} of {before.Count}");
                var a1 = after.FirstOrDefault(b => b.address == probe);
                Check("after reload an address override is still only on that copy", a1 && Shown(a1, a1.type.slots[0].name) && Shown(a1, a1.type.slots[0].name).name == "TEST_override_green");
            }
            catch (Exception e) { Check("ran without an exception", false, e.ToString()); }
            Lines.Add($"SUMMARY building types: {Lines.Count(l => l.StartsWith("PASS"))} passed, {_fail} failed");
            Directory.CreateDirectory("Build/BuildingTypes");
            File.WriteAllLines("Build/BuildingTypes/verify.txt", Lines);
            Debug.Log("[FPSKitBuildingTypes]\n" + string.Join("\n", Lines));
            AssetDatabase.DeleteAsset(TestScene); AssetDatabase.DeleteAsset(Folder + "/TEST_override_green.mat");
            EditorApplication.Exit(_fail == 0 ? 0 : 1);
        }
    }
}
#endif
