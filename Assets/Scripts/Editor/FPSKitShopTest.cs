#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The shop equivalent of the two-house test (his brief 2026-12-11). Four stores on one street, three trades, each
    /// trade its own <see cref="BuildingType"/>, every one showing one shared checkout sign (<see cref="SharedFinish"/>):
    /// Shop 11 and Shop 12 are both Shree Mahalaxmi kiranas, Shop 14 the pharmacy, Shop 15 the hardware store.
    /// - the shared sign is changed once: all four stores follow, across the three trades;
    /// - Shop 12's sign is made its own: then the shared sign changes again, three follow and Shop 12 keeps its own;
    /// - each store keeps its own stock and its own outstanding bill in the save (shop id = the store's permanent id):
    ///   two taken at Shop 11 (one paid, one walked out), one walked out of Shop 14, nothing at 12 or 15;
    /// - unloaded, then a second Unity process: every sign, every stock count and every bill is still that store's own;
    ///   Shop 12 restored to the shared sign follows it again.
    /// Batch: <c>FPSKit.EditorTools.FPSKitShopTest.Part1</c>, then <c>Part2</c> in a new process, each with -stOut.
    /// Select a store by its address in FPSKit &gt; Buildings &gt; Address Editor.
    /// </summary>
    public static class FPSKitShopTest
    {
        const string Folder = "Assets/FPSKit_Generated/ShopTest";
        const string ScenePath = Folder + "/FourShops.unity";
        const string Src = "Assets/FPSKit_Generated/Inspection/Source";
        const string Slot = "checkout_sign";
        const string Country = "kesar";
        static readonly List<string> Lines = new List<string>();
        static int _fail;

        static readonly (string num, string trade, string src, string name)[] Stores =
        {
            ("11", "kirana",   "D_ShopHouse_kirana_b",   "Shree Mahalaxmi General Store"),
            ("12", "kirana",   "D_ShopHouse_kirana_b",   "Shree Mahalaxmi General Store (branch)"),
            ("14", "pharmacy", "D_ShopHouse_pharmacy_a", "Sanjeevani Medical Store"),
            ("15", "hardware", "D_ShopHouse_hardware_a", "Majboot Hardware & Paints"),
        };
        static readonly Dictionary<string, (string id, string name, long price)[]> Goods = new Dictionary<string, (string, string, long)[]>
        {
            ["kirana"]   = new[] { ("rice_basmati_1kg", "Basmati rice 1 kg", 120L), ("tea_leaf_250", "Assam tea 250 g", 90L) },
            ["pharmacy"] = new[] { ("paracetamol_10", "Paracetamol, 10 tablets", 25L), ("bandage_roll", "Bandage roll", 40L) },
            ["hardware"] = new[] { ("screws_box", "Wood screws, box of 50", 60L), ("paint_white_1l", "White enamel 1 l", 310L) },
        };

        static string Out => ReadArg("-stOut") ?? "Build/ShopTest";
        static string Profile => Path.Combine(Out, "profile");

        static void Check(string n, bool ok, string d = "")
        {
            string l = $"{(ok ? "PASS" : "FAIL")}  {n}{(d.Length > 0 ? "  |  " + d : "")}";
            if (!ok) _fail++;
            Lines.Add(l); Debug.Log("[ShopTest] " + l);
        }
        static void Note(string s) { Lines.Add("NOTE  " + s); Debug.Log("[ShopTest] " + s); }

        static BuildingInstance Store(string num) => UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(b => b.address.StartsWith("Shop " + num + ","));
        static string SignOf(BuildingInstance b) => b.GetComponentsInChildren<TextMesh>(true).First(t => t.name == Slot + "_Text").text.Replace("\n", " / ");
        static string BoardOf(BuildingInstance b) => b.GetComponentsInChildren<Renderer>(true).First(r => r.name == "CheckoutSign_Board").sharedMaterial.name;
        static string Signs() => string.Join("  ", Stores.Select(s => $"{s.num}: '{SignOf(Store(s.num))}' {BoardOf(Store(s.num))}"));

        static Material Mat(string name, Color c)
        {
            string p = $"{Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", c); m.color = c; EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ assets and scene

        static void Generate()
        {
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var shared = AssetDatabase.LoadAssetAtPath<SharedFinish>(Folder + "/CheckoutSign_Shared.asset");
            if (!shared) { shared = ScriptableObject.CreateInstance<SharedFinish>(); AssetDatabase.CreateAsset(shared, Folder + "/CheckoutSign_Shared.asset"); }
            shared.finishId = "kesar.sign.checkout"; shared.material = Mat("Sign_Ink", new Color(0.09f, 0.12f, 0.25f)); shared.text = "SELF CHECKOUT\nPay here";
            EditorUtility.SetDirty(shared);
            Mat("Sign_Mint", new Color(0.24f, 0.9f, 0.63f)); Mat("Sign_Saffron", new Color(0.95f, 0.55f, 0.15f));
            var types = new Dictionary<string, BuildingType>();
            foreach (var trade in Stores.Select(s => (s.trade, s.src)).Distinct())
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Src}/{trade.src}/{trade.src}.fbx") ?? throw new Exception($"{trade.src}.fbx missing: run the inspection export");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "ShopHouse_" + trade.trade;
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                var kiosk = go.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name.StartsWith("KIOSK_body")) ?? throw new Exception("no self-checkout kiosk in " + trade.src);
                var kb = kiosk.bounds;
                // the shared checkout sign: a board above the kiosk with its text on both faces
                var sign = new GameObject("CheckoutSign"); sign.transform.SetParent(go.transform, false);
                sign.transform.position = new Vector3(kb.center.x, kb.max.y + 0.45f, kb.center.z);
                var board = GameObject.CreatePrimitive(PrimitiveType.Cube); board.name = "CheckoutSign_Board";
                UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());
                board.transform.SetParent(sign.transform, false); board.transform.localScale = new Vector3(0.9f, 0.3f, 0.03f);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                foreach (var side in new[] { 1f })                         // one face, toward the street (the font draws through the board, so a back face would show mirrored)
                {
                    var t = new GameObject(Slot + "_Text"); t.transform.SetParent(sign.transform, false);
                    t.transform.localPosition = new Vector3(0, 0, -0.02f * side); t.transform.localRotation = Quaternion.Euler(0, side > 0 ? 0 : 180, 0);
                    var tm = t.AddComponent<TextMesh>(); tm.font = font; t.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                    tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 60; tm.characterSize = 0.012f; tm.color = Color.white;
                }
                var map = go.AddComponent<BuildingFinishSlots>();
                map.entries.Add(new BuildingFinishSlots.Entry { renderer = board.GetComponent<Renderer>(), materialIndex = 0, slot = Slot });
                go.AddComponent<BuildingInstance>().buildingInstanceId = "";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Folder}/ShopHouse_{trade.trade}.prefab");
                UnityEngine.Object.DestroyImmediate(go);
                string tp = $"{Folder}/ShopHouse_{trade.trade}.buildingtype.asset";
                var type = AssetDatabase.LoadAssetAtPath<BuildingType>(tp);
                if (!type) { type = ScriptableObject.CreateInstance<BuildingType>(); AssetDatabase.CreateAsset(type, tp); }
                type.typeId = "kesar.shophouse." + trade.trade; type.displayName = "Kesar Shop-House (" + trade.trade + ")"; type.prefab = prefab;
                type.slots = new List<BuildingType.Slot> { new BuildingType.Slot { name = Slot, shared = shared, matchObjects = new[] { "CheckoutSign_Board" } } };
                EditorUtility.SetDirty(type);
                types[trade.trade] = type;
            }
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.transform.rotation = Quaternion.Euler(45f, 160f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f); RenderSettings.ambientEquatorColor = new Color(0.5f, 0.48f, 0.44f); RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.24f);
            new GameObject("ReviewCamera").AddComponent<Camera>();
            for (int i = 0; i < Stores.Length; i++)
            {
                var s = Stores[i];
                var go = (GameObject)PrefabUtility.InstantiatePrefab(types[s.trade].prefab);
                go.name = $"Shop {s.num} · {s.name}";                          // readable in the Hierarchy and the Address Editor
                go.transform.position = new Vector3(i * 7f, 0, 0);
                var bi = go.GetComponent<BuildingInstance>();
                bi.type = types[s.trade]; bi.address = $"Shop {s.num}, Bazaar Row, Kesar";
                bi.ReissueIfDuplicate(); bi.Apply();
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(bi);
            }
            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyAll();                                                    // the scene save merges placed copies with the prefab; show finishes again
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void ApplyAll() { foreach (var b in UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None)) b.Apply(); }

        static void DefineStock(ShopLedger L)
        {
            L.DefineCountry(Country, "Kesar", "credits", 500, "GST");
            foreach (var s in Stores)
            {
                var b = Store(s.num);
                L.DefineShop(b.buildingInstanceId, $"Shop {s.num} {s.name}", Country);
                foreach (var g in Goods[s.trade])
                {
                    L.DefineItem(g.id, g.name, g.price);
                    L.DefineSlot($"{b.buildingInstanceId}/shelf/{g.id}", b.buildingInstanceId, g.id, $"{b.buildingInstanceId}/{g.id}", 6);
                }
            }
            L.SetOpeningBalances(1000, 1000);
        }

        static string StockLine(ShopLedger L) => string.Join("  ", Stores.Select(s =>
        {
            var b = Store(s.num);
            return $"{s.num}: " + string.Join(",", Goods[s.trade].Select(g => $"{g.id} {L.SlotOf($"{b.buildingInstanceId}/shelf/{g.id}")?.count}/6")) +
                   $" unpaid {L.Unpaid(b.buildingInstanceId).Count}";
        }));

        static void Shot(string name, string caption)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            var made = new List<GameObject>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var all = new Bounds(Store("11").transform.position, Vector3.zero);
            foreach (var s in Stores) foreach (var r in Store(s.num).GetComponentsInChildren<Renderer>()) if (r.name != Slot + "_Text") all.Encapsulate(r.bounds);
            cam.fieldOfView = 45f; cam.farClipPlane = 300f;
            // the street side (the sign faces it) from in front, low enough to read the signs through the shop fronts
            var signs = Stores.Select(s => Store(s.num).GetComponentsInChildren<Transform>(true).First(t => t.name == "CheckoutSign").position).ToList();
            var mid = signs.Aggregate(Vector3.zero, (a, b) => a + b) / signs.Count;
            cam.transform.position = new Vector3(mid.x, mid.y + 6f, all.min.z - 16f); cam.transform.LookAt(mid);
            foreach (var s in Stores)
            {
                var b = Store(s.num);
                var g = new GameObject("Label"); made.Add(g);
                var tm = g.AddComponent<TextMesh>(); tm.font = font; g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                tm.text = $"SHOP {s.num}\n{b.buildingInstanceId}\n{(b.Overrides(Slot) ? "own sign" : "shared sign")}";
                tm.anchor = TextAnchor.LowerCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 60; tm.characterSize = 0.08f;
                tm.color = b.Overrides(Slot) ? new Color(1f, 0.75f, 0.3f) : Color.white;
                var sb = new Bounds(b.transform.position, Vector3.zero); foreach (var r in b.GetComponentsInChildren<Renderer>()) sb.Encapsulate(r.bounds);
                tm.characterSize = 0.06f; tm.anchor = TextAnchor.UpperCenter;
                g.transform.position = new Vector3(sb.center.x, sb.min.y + 2.2f, sb.min.z - 0.6f); g.transform.rotation = cam.transform.rotation;
            }
            var cap = new GameObject("Caption"); made.Add(cap);
            var ct = cap.AddComponent<TextMesh>(); ct.font = font; cap.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            ct.text = caption; ct.fontSize = 60; ct.characterSize = 0.035f; ct.anchor = TextAnchor.UpperCenter; ct.color = new Color(1f, 0.85f, 0.4f);
            cap.transform.position = cam.transform.position + cam.transform.forward * 4f + cam.transform.up * 1.35f; cap.transform.rotation = cam.transform.rotation;
            Note("capture " + FairgroundShots.Capture(cam, Path.Combine(Out, name + ".png")));
            // a close-up of each sign, same framing
            for (int i = 0; i < Stores.Length; i++)
            {
                var sign = Store(Stores[i].num).GetComponentsInChildren<Transform>(true).First(t => t.name == "CheckoutSign");
                var c2 = new GameObject("SignCam").AddComponent<Camera>(); c2.fieldOfView = 30f; c2.nearClipPlane = 0.05f;
                c2.transform.position = sign.position - sign.forward * 2.2f; c2.transform.LookAt(sign.position);
                FairgroundShots.Capture(c2, Path.Combine(Out, $"{name}_sign_shop{Stores[i].num}.png"), 640, 360);
                UnityEngine.Object.DestroyImmediate(c2.gameObject);
            }
            foreach (var m in made) UnityEngine.Object.DestroyImmediate(m);
        }

        // ------------------------------------------------------------------ part 1

        public static void Part1() => Run("part1", () =>
        {
            if (Directory.Exists(Profile)) Directory.Delete(Profile, true);
            Generate();
            var shared = AssetDatabase.LoadAssetAtPath<SharedFinish>(Folder + "/CheckoutSign_Shared.asset");
            var ids = Stores.Select(s => Store(s.num).buildingInstanceId).ToList();
            Check("four stores, three trades, four distinct permanent ids", ids.Distinct().Count() == 4 && ids.All(i => i.StartsWith("bld.")), string.Join(" ", ids));
            Check("every store shows the one shared checkout sign", Stores.All(s => SignOf(Store(s.num)) == "SELF CHECKOUT / Pay here" && BoardOf(Store(s.num)) == "Sign_Ink"), Signs());
            Shot("1_shared_sign", "1. One shared checkout sign, three trades");

            shared.text = "SELF CHECKOUT\nScan, pay, go"; shared.material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Sign_Mint.mat"); EditorUtility.SetDirty(shared); ApplyAll();
            Check("shared sign changed once: all four stores follow, across the three trades", Stores.All(s => SignOf(Store(s.num)) == "SELF CHECKOUT / Scan, pay, go" && BoardOf(Store(s.num)) == "Sign_Mint"), Signs());
            Shot("2_shared_changed", "2. Shared sign changed once: all four follow");

            Store("12").SetOverride(Slot, AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Sign_Saffron.mat"), "MAHALAXMI BRANCH\nPay at the counter");
            Check("Shop 12's own sign: only Shop 12 changes", SignOf(Store("12")) == "MAHALAXMI BRANCH / Pay at the counter" && BoardOf(Store("12")) == "Sign_Saffron"
                  && new[] { "11", "14", "15" }.All(n => SignOf(Store(n)) == "SELF CHECKOUT / Scan, pay, go"), Signs());
            shared.text = "SELF CHECKOUT\nTap to pay"; EditorUtility.SetDirty(shared); ApplyAll();
            Check("shared sign changed again: 11, 14 and 15 follow, Shop 12 keeps its own", SignOf(Store("12")) == "MAHALAXMI BRANCH / Pay at the counter"
                  && new[] { "11", "14", "15" }.All(n => SignOf(Store(n)) == "SELF CHECKOUT / Tap to pay"), Signs());
            Shot("3_shop12_own_sign", "3. Shop 12 has its own sign; the shared one changed again");

            // stock and bills: each store is its own shop in the save (shop id = its permanent id)
            var L = new ShopLedger(Profile); DefineStock(L);
            string s11 = Store("11").buildingInstanceId, s14 = Store("14").buildingInstanceId;
            L.TakeFromSlot("t1", $"{s11}/shelf/rice_basmati_1kg");
            string paid = L.Pay("p1", s11, ShopLedger.Method.Card);
            L.TakeFromSlot("t2", $"{s11}/shelf/tea_leaf_250"); L.ExitShop(s11);            // walked out unpaid
            L.TakeFromSlot("t3", $"{s14}/shelf/paracetamol_10"); L.ExitShop(s14);          // walked out unpaid
            Note("stock and bills before restart: " + StockLine(L));
            Check("Shop 11 paid for one, walked out with one; Shop 14 walked out with one", paid.StartsWith("ok:rcpt") && L.Unpaid(s11).Count == 1 && L.Unpaid(s14).Count == 1
                  && L.Unpaid(Store("12").buildingInstanceId).Count == 0 && L.Unpaid(Store("15").buildingInstanceId).Count == 0, paid);
            Check("the two kirana stores share no stock", L.SlotOf($"{s11}/shelf/rice_basmati_1kg").count == 5 && L.SlotOf($"{Store("12").buildingInstanceId}/shelf/rice_basmati_1kg").count == 6, StockLine(L));
            L.Save();
            File.WriteAllLines(Path.Combine(Out, "ids.txt"), Stores.Select(s => $"{s.num} {Store(s.num).buildingInstanceId}"));
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Check("all four stores unloaded", UnityEngine.Object.FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None).Length == 0);
        });

        // ------------------------------------------------------------------ part 2 (a new process)

        public static void Part2() => Run("part2", () =>
        {
            var ids = File.ReadAllLines(Path.Combine(Out, "ids.txt")).Select(l => l.Split(' ')).ToDictionary(p => p[0], p => p[1]);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Check("after restart: every store keeps its id", Stores.All(s => Store(s.num).buildingInstanceId == ids[s.num]), string.Join(" ", Stores.Select(s => Store(s.num).buildingInstanceId)));
            Check("after restart: signs as left (Shop 12 its own, the rest shared)", SignOf(Store("12")) == "MAHALAXMI BRANCH / Pay at the counter"
                  && new[] { "11", "14", "15" }.All(n => SignOf(Store(n)) == "SELF CHECKOUT / Tap to pay"), Signs());
            var L = new ShopLedger(Profile); bool ok = L.Load(); DefineStock(L);          // defining again changes nothing already saved
            Note("stock and bills after restart: " + StockLine(L));
            string s11 = ids["11"], s12 = ids["12"], s14 = ids["14"], s15 = ids["15"];
            Check("after restart: each store's own stock", ok && L.SlotOf($"{s11}/shelf/rice_basmati_1kg").count == 5 && L.SlotOf($"{s11}/shelf/tea_leaf_250").count == 5
                  && L.SlotOf($"{s12}/shelf/rice_basmati_1kg").count == 6 && L.SlotOf($"{s14}/shelf/paracetamol_10").count == 5 && L.SlotOf($"{s15}/shelf/screws_box").count == 6, StockLine(L));
            Check("after restart: each store's own outstanding bill", L.Unpaid(s11).Count == 1 && L.Unpaid(s11)[0].itemId == "tea_leaf_250"
                  && L.Unpaid(s14).Count == 1 && L.Unpaid(s14)[0].itemId == "paracetamol_10" && L.Unpaid(s12).Count == 0 && L.Unpaid(s15).Count == 0
                  && L.D.receipts.Count == 1 && L.D.receipts[0].shopId == s11, StockLine(L));
            Shot("4_after_restart", "4. After restart: signs, stock and bills each store's own");
            Store("12").RestoreInherited(Slot);
            Check("Shop 12 restored to the shared sign: follows it again", SignOf(Store("12")) == "SELF CHECKOUT / Tap to pay" && BoardOf(Store("12")) == "Sign_Mint", Signs());
            Shot("5_shop12_restored", "5. Shop 12 restored to the shared sign");
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        });

        static void Run(string part, Action body)
        {
            Lines.Clear(); _fail = 0;
            try { Directory.CreateDirectory(Out); body(); }
            catch (Exception e) { Check("exception", false, e.ToString()); }
            File.WriteAllText(Path.Combine(Out, $"report_{part}.txt"), string.Join("\n", Lines) + $"\nSUMMARY {part}: {Lines.Count(l => l.StartsWith("PASS"))} passed, {_fail} failed\n");
            if (Application.isBatchMode) EditorApplication.Exit(_fail == 0 ? 0 : 1);
        }

        static string ReadArg(string flag)
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, flag);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
        }
    }
}
#endif
