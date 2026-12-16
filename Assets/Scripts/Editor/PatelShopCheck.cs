#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Plays the Building 1 shop test the way a person does and stops at the first thing that does not work: take and put
    /// back a shelf item, hold, carry and drop one, open every door, drawer and lid, take a cold drink only when the cooler
    /// is open, pay at the till, store a drink in the kitchen fridge, carry goods out unpaid, climb from street to roof.
    /// Runs on its own profile folder, removed first; exits the editor without saving.
    /// </summary>
    public static class PatelShopCheck
    {
        static IEnumerator _run; static float _wait; static double _timeout; static readonly List<string> _ok = new List<string>(), _bad = new List<string>();
        const string Out = "BuildingApproval/PatelKirana_01_Review/Refine/Packed/Shots/";
        static string Profile => Path.Combine(Application.persistentDataPath, "PatelShopTest");

        public static void Begin()
        {
            // his own play profile, if there is one, is put aside and given back
            if (Directory.Exists(Profile)) { if (Directory.Exists(Profile + ".his")) Directory.Delete(Profile, true); else Directory.Move(Profile, Profile + ".his"); }
            Directory.CreateDirectory(Out);
            _run = null; _ok.Clear(); _bad.Clear(); _timeout = EditorApplication.timeSinceStartup + 420;
            EditorApplication.update += Tick;
            PatelShopScene.Play();
        }

        static void Finish(int code)
        {
            if (_rt) { if (Camera.main) Camera.main.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            EditorApplication.update -= Tick;
            foreach (var s in _ok) Debug.Log("[PatelShopCheck] ok   " + s);
            foreach (var s in _bad) Debug.Log("[PatelShopCheck] FAIL " + s);
            Debug.Log($"[PatelShopCheck] {_ok.Count} ok, {_bad.Count} failed");
            foreach (var g in UnityEngine.Object.FindObjectsByType<KiranaProtoGame>(FindObjectsSortMode.None)) if (g.Ledger != null) g.Ledger.SaveEnabled = false;
            if (Directory.Exists(Profile)) Directory.Delete(Profile, true);
            if (Directory.Exists(Profile + ".his")) Directory.Move(Profile + ".his", Profile);
            EditorApplication.Exit(code);
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > _timeout) throw new Exception("timed out");
                if (!EditorApplication.isPlaying || Time.frameCount < 30 || Time.time < _wait || ShaderUtil.anythingCompiling) return;
                HangCanvases();
                _run ??= Steps();
                if (!_run.MoveNext()) { Finish(_bad.Count == 0 ? 0 : 1); return; }
                _wait = Time.time + (_run.Current is float f ? f : 0.05f);
            }
            catch (Exception e) { _bad.Add(e.Message); Debug.LogException(e); Finish(1); }
        }

        // ---- pictures: ScreenCapture writes nothing in batch mode, so the player's camera is drawn into a texture, with the
        // screen canvases hung in front of it (given a few frames to lay themselves out before a picture asks for them)
        static RenderTexture _rt;
        static void HangCanvases()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || !Camera.main) return;
            if (!_rt) _rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            if (Camera.main.targetTexture != _rt) Camera.main.targetTexture = _rt;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>())
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = Camera.main; c.planeDistance = 0.06f; }
        }

        static void Picture(string path)
        {
            if (!_rt) return;
            Canvas.ForceUpdateCanvases();
            var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = _rt };
            for (int k = 0; k < 2; k++) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Camera.main, req);
            var old = RenderTexture.active; RenderTexture.active = _rt;
            var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); t.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        static void Check(bool ok, string what) => (ok ? _ok : _bad).Add(what);

        static IEnumerator Steps()
        {
            var game = UnityEngine.Object.FindAnyObjectByType<KiranaProtoGame>(); var walk = UnityEngine.Object.FindAnyObjectByType<PatelShopWalk>();
            var ctl = UnityEngine.Object.FindAnyObjectByType<KiranaProtoController>(); var cc = walk.body; var hands = walk.hands; var eye = walk.eye; var L = game.Ledger;
            ctl.ScriptedMove = Vector2.zero;
            // plan metres: the house stands at the origin, east is the world's -x or +x, north is -z
            float ex = Mathf.Sign(GameObject.Find("KIOSK_body").GetComponent<Renderer>().bounds.center.x);
            Vector3 At(float x, float y, float z) => new Vector3(x * ex, z, -y);
            void Stand(Vector3 feet, Vector3 look)
            {
                cc.enabled = false; cc.transform.position = feet; var d = look - (feet + Vector3.up * 1.48f);
                ctl.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); cc.enabled = true; Physics.SyncTransforms();
            }
            void Shot(string n) => Picture(Out + n + ".png");
            string Id() => Guid.NewGuid().ToString("N");
            var targets = game.Targets; var doors = UnityEngine.Object.FindObjectsByType<InspectionDoor>(FindObjectsSortMode.None);
            InspectionDoor Door(string key) => doors.First(d => d.name.Contains(key));

            // the packed version: everything movable drawn once, by the joined meshes while at rest and by itself once moved
            var pack = UnityEngine.Object.FindAnyObjectByType<PackedParts>(); void Drawn(string when) { if (pack) { string f = pack.Faults(); Check(f.Length == 0, $"{when}: {pack.AtRest} of {pack.Count} things drawn joined" + (f.Length > 0 ? "; wrong: " + (f.Length > 300 ? f.Substring(0, 300) : f) : "")); } }
            Check(pack && pack.AtRest == pack.Count, "the packed house starts with everything joined"); Drawn("at the start");
            Shot("01_street"); yield return 0.8f;
            // ---- take from the shelf, put back
            Stand(At(-1.1f, 5.7f, 0.5f), At(-2.5f, 5.7f, 1.7f)); yield return 0.6f;
            foreach (float h in new[] { 1.7f, 1.6f, 1.8f, 1.4f, 2.0f }) { if (game.interactor.Target) break; foreach (float y in new[] { 5.3f, 5.5f, 5.9f, 6.1f }) { Stand(At(-1.25f, y, 0.5f), At(-2.5f, y, h)); yield return 0.5f; if (game.interactor.Target) break; } }
            var t = game.interactor.Target; Check(t && t.kind == ShopTarget.Kind.ShelfSlot, "a shelf product answers E: " + (t ? t.label : game.interactor.Reason));
            Shot("02_shelf"); yield return 0.6f;
            if (t)
            {
                string r = game.Use(t, Id()); yield return 0.3f;
                Check(r.StartsWith("ok") && !t.shown[0].enabled && t.GetComponents<Collider>().Where(c => !c.isTrigger).All(c => !c.enabled), $"E takes the {t.label} into the basket and its body goes");
                r = game.PutBack(t, Id()); yield return 0.3f;
                Check(r.StartsWith("ok") && t.shown[0].enabled && t.GetComponents<Collider>().All(c => c.enabled), $"R puts the {t.label} back ({r})");
                // ---- hold, carry, drop
                yield return 0.3f;
                var p = walk.AimedProp; Check(p, "a product can be held"); 
                if (p)
                {
                    hands.ToggleCarry(); var from = p.transform.position; yield return 0.4f;
                    Stand(At(-1.0f, 5.0f, 0.5f), At(-1.0f, 7.5f, 1.4f)); yield return 0.9f; Shot("03_carry"); yield return 0.5f;
                    Check(hands.HeldProp == p && Vector3.Distance(from, p.transform.position) > 0.4f, "the held product follows the hands");
                    hands.ReleaseHeld(); yield return 1.4f;
                    Check(p.transform.position.y > 0.35f && p.transform.position.y < 1.2f, $"it falls to the floor ({p.transform.position.y:0.00} m)");
                }
            }
            Drawn("one product on the floor");
            // ---- the cooler: shut, nothing; open, a cold drink
            var cool = Door("cab_GF_visi_cooler"); Stand(At(-1.15f, 2.35f, 0.5f), At(-0.1f, 2.35f, 1.35f)); yield return 0.6f;
            Check(!cool.IsOpen && walk.AimedDoor == cool && (!game.interactor.Target || game.PromptFor(game.interactor.Target, out _).Length == 0), "the shut cooler offers only its door: " + walk.PromptText); Shot("04_cooler_shut"); yield return 0.5f;
            cool.Toggle(); yield return 1.0f;
            var bottle = targets.Where(x => x.openWith.Contains(cool)).OrderBy(x => Vector3.Distance(x.transform.position, At(-0.1f, 2.35f, 1.4f))).First();
            Stand(At(-1.0f, 2.35f, 0.5f), bottle.transform.position); yield return 0.6f; t = game.interactor.Target; Shot("05_cooler_open"); yield return 0.5f;
            Check(t && t.openWith.Contains(cool), "the open cooler gives a bottle: " + (t ? t.label : game.interactor.Reason));
            if (t) Check(game.Use(t, Id()).StartsWith("ok"), "a bottle is taken"); yield return 0.2f;
            // ---- pay
            Stand(At(-0.55f, 4.35f, 0.5f), At(0.42f, 4.35f, 1.65f)); yield return 0.7f; t = game.interactor.Target; Shot("06_till"); yield return 0.5f;
            Check(t && t.kind == ShopTarget.Kind.Checkout, "the till answers: " + (t ? t.label : game.interactor.Reason));
            if (t) { game.Use(t, Id()); yield return 0.5f; Shot("07_checkout"); yield return 0.5f; Check(game.UI.CheckoutOpen, "the checkout screen opens"); game.UI.CloseCheckout(); }
            Check(L.Pay(Id(), KiranaProtoGame.KiranaShop, ShopLedger.Method.Card).StartsWith("ok") && L.Unpaid(KiranaProtoGame.KiranaShop).Count == 0, "the bill is paid"); yield return 0.2f;
            // ---- every door, drawer and lid
            foreach (var d in doors) if (d.IsOpen) d.Toggle(); yield return 1.0f;
            var shut = doors.ToDictionary(d => d, d => (d.transform.position, d.transform.rotation, d.transform.localScale));
            foreach (var d in doors) d.Toggle(); yield return 1.0f;
            var still = doors.Where(d => { var s = shut[d]; return Vector3.Distance(s.position, d.transform.position) < 0.02f && Quaternion.Angle(s.rotation, d.transform.rotation) < 5f && Vector3.Distance(s.localScale, d.transform.localScale) < 0.02f; }).Select(d => d.name).ToList();
            Check(still.Count == 0, $"all {doors.Length} doors, drawers and lids move" + (still.Count > 0 ? ": not " + string.Join(", ", still) : ""));
            Drawn("every door open");
            // ---- pictures of what he asked for, doors open
            var views = new (string, Vector3, Vector3)[] {
                ("08_counter", At(-1.85f, 1.98f, .5f), At(-1.85f, 3.2f, 1.2f)), ("09_shop", At(-.9f, 2.6f, .5f), At(-1.6f, 8, 1.3f)), ("10_wc", At(1.0f, 7.0f, .5f), At(2.6f, 8.0f, 1.2f)), ("11_stairs_up", At(2.35f, 2.2f, .5f), At(2.35f, 5f, 2.6f)),
                ("12_stairs_mid", At(2.3f, 6.1f, 2.15f), At(1.2f, 3.4f, 3.9f)), ("13_landing", At(1.2f, 2.3f, 3.8f), At(2.5f, 5f, 5.0f)), ("14_living", At(.1f, 7.6f, 3.8f), At(-1.9f, 2f, 4.8f)), ("15_balcony_doors", At(-1.9f, 4.3f, 3.8f), At(-1.9f, 1.8f, 4.9f)),
                ("16_fridge", At(1.0f, 9.2f, 3.8f), At(2.4f, 9.1f, 4.7f)), ("17_bath", At(1.0f, 7.0f, 3.8f), At(2.5f, 7.9f, 4.6f)), ("18_bedroom", At(-1.1f, 3.6f, 6.8f), At(-2.5f, 2.9f, 7.8f)), ("19_books", At(-1.2f, 4.9f, 6.8f), At(-1.2f, 6.2f, 7.7f)), ("19b_stove", At(.6f, 9.3f, 3.8f), At(.6f, 10.6f, 4.7f)), ("19c_sacks", At(-1.2f, 8.9f, .5f), At(-2.4f, 9.5f, .9f)), ("19d_handcart", At(-.2f, 12.2f, .1f), At(-1.8f, 13.6f, .5f)),
                ("20_roof", At(-2.4f, 8.6f, 9.8f), At(1.0f, 5.0f, 10.9f)), ("21_back", At(.2f, 13.4f, .06f), At(1.4f, 16f, 1.1f)), ("22_front", At(-4.2f, -5.5f, .06f), At(0f, 1.5f, 4.6f)), ("23_store", At(-.4f, 9.2f, .5f), At(2.2f, 10.6f, 1.4f)), ("24_rear", At(-1.5f, 15.6f, .06f), At(.3f, 11f, 3.4f)),
                // his 2026-12-16 list: the gate pillars, the meter, the red floor bands and undersides, the kitchen wall
                ("29_gate_pillar", At(1.5f, 14.4f, .06f), At(2.4f, 16f, 1.2f)), ("30_meter", At(1.2f, 12.7f, .06f), At(2.9f, 12.6f, 1.2f)), ("31_red_underside", At(-2.0f, -1.4f, .06f), At(.6f, 1.3f, 3.6f)), ("32_side", At(-6.0f, -2.0f, .06f), At(-3.1f, 4.5f, 4.6f)), ("33_kitchen_wall", At(-1.4f, 9.3f, 3.8f), At(2.9f, 9.7f, 5.2f)) };
            foreach (var (n, f, look) in views) { Stand(f, look); yield return 0.45f; Shot(n); yield return 0.35f; }
            // ---- home storage
            Stand(At(1.15f, 9.0f, 3.8f), At(2.35f, 9.0f, 4.5f)); yield return 0.7f; t = game.interactor.Target; Check(t && t.kind == ShopTarget.Kind.Storage, "the open fridge is storage: " + (t ? t.label : game.interactor.Reason));
            if (t) { string item = L.Bag().FirstOrDefault(o => o.itemId.Contains("cola") || o.itemId.Contains("lemon") || o.itemId.Contains("soda"))?.itemId; string r = item == null ? "no drink in the bag" : L.StoreOne(Id(), t.targetId, item); yield return 0.4f; Check(r.StartsWith("ok") && game.ShownStoredCount(t.targetId) == 1, "the paid drink goes in the fridge and shows there: " + r); Shot("25_fridge_stored"); yield return 0.5f; game.Use(t, Id()); yield return 0.5f; Shot("26_storage_screen"); yield return 0.5f; game.UI.Dash.Close(); }
            // ---- carry goods out by hand: unpaid
            yield return 0.3f;
            var g = targets.First(x => x.kind == ShopTarget.Kind.ShelfSlot && x.targetId.Contains("_16_") && L.SlotOf(x.targetId).count > 0 && x.GetComponent<PhysicsProp>().Body.isKinematic);
            for (int tries = 0; tries < 12 && !hands.HeldProp; tries++) { var q = targets.Where(x => x.kind == ShopTarget.Kind.ShelfSlot && (x.targetId.Contains("_16_") || x.targetId.Contains("_17_")) && L.SlotOf(x.targetId).count > 0).Skip(tries * 5).First(); Stand(new Vector3(q.transform.position.x + ex * 1.2f, 0.5f, q.transform.position.z), q.transform.position); yield return 0.4f; if (walk.AimedProp) hands.ToggleCarry(); }
            var carried = hands.HeldProp; Check(carried, "a product is in the hands again"); yield return 0.3f;
            if (carried)
            {
                Stand(At(-1.2f, 3.0f, .5f), At(-1.2f, -3f, 1.5f)); yield return 0.5f; Stand(At(-1.2f, 0.2f, .1f), At(-1.2f, -3f, 1.5f)); yield return 0.6f;
                Check(!hands.HeldProp && L.LinesOf(KiranaProtoGame.KiranaShop, ShopLedger.LineState.Exited).Count == 1, "carried out by hand it is on the bill, unpaid"); Shot("27_unpaid"); yield return 0.5f;
            }
            Drawn("after the shopping");
            // ---- on foot from the street to the roof, through the doors (all open)
            Stand(At(1.82f, -.6f, .06f), At(1.82f, 3f, 1.5f)); yield return 0.3f;
            var way = new[] { At(1.8f, 2.45f, 0), At(2.35f, 2.55f, 0), At(2.35f, 5.95f, 0), At(1.2f, 5.95f, 0), At(1.2f, 2.6f, 0), At(2.35f, 2.6f, 0), At(2.35f, 5.95f, 0), At(1.2f, 5.95f, 0), At(1.2f, 2.6f, 0), At(2.35f, 2.6f, 0), At(2.35f, 5.95f, 0), At(1.2f, 5.95f, 0), At(1.2f, 2.62f, 0), At(-1.2f, 2.62f, 0) };
            foreach (var w in way)
            {
                float until = Time.time + 6f; Vector3 d;
                while (true)
                {
                    d = w - cc.transform.position; d.y = 0; if (d.magnitude < 0.12f || Time.time > until) break;
                    ctl.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); ctl.ScriptedMove = new Vector2(0, 2.4f); yield return 0.0f;
                }
                ctl.ScriptedMove = Vector2.zero;
                if (d.magnitude >= 0.12f) { Shot("99_stuck"); Check(false, $"the way up is blocked at {cc.transform.position}, going to {w}"); break; }
            }
            yield return 0.4f; Check(cc.transform.position.y > 9.6f, $"walked from the street to the roof terrace ({cc.transform.position.y:0.0} m)"); Shot("28_roof_on_foot"); yield return 0.6f;
        }
    }
}
#endif
