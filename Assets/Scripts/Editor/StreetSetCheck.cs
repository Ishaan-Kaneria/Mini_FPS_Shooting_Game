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
    /// Plays the street of 22 buildings as a person would, house by house: every door, drawer, lid and shutter moves; what is
    /// drawn joined stays right; each shop gives one thing, takes it back, sells it and is paid; each kind of storage takes and
    /// keeps a thing; the plan's own walks (street, stairs, roof, yard) are walked on foot. Own profile folder, removed first;
    /// exits the editor without saving. With a graphics device it also takes pictures (-streetShots &lt;folder&gt;).
    /// </summary>
    public static class StreetSetCheck
    {
        static IEnumerator _run; static float _wait; static double _timeout; static readonly List<string> _ok = new List<string>(), _bad = new List<string>(); static RenderTexture _rt; static string _out;
        static string Profile => Path.Combine(Application.persistentDataPath, "StreetSetTest");

        public static void Begin()
        {
            if (Directory.Exists(Profile)) { if (Directory.Exists(Profile + ".his")) Directory.Delete(Profile, true); else Directory.Move(Profile, Profile + ".his"); }
            var a = Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-streetShots"); _out = i >= 0 ? a[i + 1] + "/" : null; if (_out != null) Directory.CreateDirectory(_out);
            _run = null; _ok.Clear(); _bad.Clear(); _wait = 0; _timeout = EditorApplication.timeSinceStartup + 3000; EditorApplication.update += Tick; StreetSetScene.Play();
        }
        /// <summary>Batch: the scene as it stands, not rebuilt.</summary>
        public static void CheckOnly() { try { Begin(); } catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        static void Finish(int code)
        {
            Time.captureDeltaTime = 0f; if (_rt) { if (Camera.main) Camera.main.targetTexture = null; _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); } EditorApplication.update -= Tick;
            foreach (var s in _ok) Debug.Log("[StreetSetCheck] ok   " + s); foreach (var s in _bad) Debug.Log("[StreetSetCheck] FAIL " + s); Debug.Log($"[StreetSetCheck] {_ok.Count} ok, {_bad.Count} failed");
            foreach (var g in UnityEngine.Object.FindObjectsByType<KiranaProtoGame>(FindObjectsSortMode.None)) if (g.Ledger != null) g.Ledger.SaveEnabled = false;
            if (Directory.Exists(Profile)) Directory.Delete(Profile, true); if (Directory.Exists(Profile + ".his")) Directory.Move(Profile + ".his", Profile); EditorApplication.Exit(code);
        }
        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > _timeout) throw new Exception("timed out");
                if (!EditorApplication.isPlaying || Time.frameCount < 30 || Time.time < _wait || ShaderUtil.anythingCompiling) return;
                Time.captureDeltaTime = 1f / 60f; if (_out != null) Hang(); _run ??= Steps(); if (!_run.MoveNext()) { Finish(_bad.Count == 0 ? 0 : 1); return; } _wait = Time.time + (_run.Current is float f ? f : 0.05f);
            }
            catch (Exception e) { _bad.Add(e.Message); Debug.LogException(e); Finish(1); }
        }
        static void Check(bool ok, string what) { (ok ? _ok : _bad).Add(what); if (!ok) Debug.Log("[StreetSetCheck] failing: " + what); }
        static void Hang()
        {
            if (!Camera.main) return; if (!_rt) _rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; if (Camera.main.targetTexture != _rt) Camera.main.targetTexture = _rt;
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>()) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = Camera.main; c.planeDistance = 0.06f; }
        }
        static void Shot(string n)
        {
            if (_out == null || !_rt) return; Canvas.ForceUpdateCanvases(); var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = _rt }; for (int k = 0; k < 2; k++) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(Camera.main, req);
            var old = RenderTexture.active; RenderTexture.active = _rt; var t = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); t.Apply(); RenderTexture.active = old; File.WriteAllBytes(_out + n + ".png", t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        static IEnumerator Steps()
        {
            var street = UnityEngine.Object.FindAnyObjectByType<StreetSet>(); var game = street.game; var walk = UnityEngine.Object.FindAnyObjectByType<PatelShopWalk>(); var ctl = street.controller; var cc = street.body; var eye = walk.eye; var L = game.Ledger; ctl.ScriptedMove = Vector2.zero; string Id() => Guid.NewGuid().ToString("N");
            void Stand(Vector3 feet, Vector3 look) { cc.enabled = false; cc.transform.position = feet; var d = look - (feet + Vector3.up * 1.48f); ctl.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg); cc.enabled = true; Physics.SyncTransforms(); }
            Check(street.houses.Count == 22, $"{street.houses.Count} buildings stand on the street"); L.SetOpeningBalances(25, 100000);           // every shop is bought from in one run
            for (int hi = 0; hi < street.houses.Count; hi++)
            {
                var H = street.houses[hi]; street.Go(hi); yield return 0.5f; string who = H.title; Check(street.At == hi && Vector3.Distance(cc.transform.position, H.door) < 0.6f, $"{who}: N leads to its door"); if (_out != null) { var look = H.plot.center; var f = new Vector3(look.x - H.plot.extents.x * 0.6f, 0.06f, H.door.z + (H.yaw < 90f ? -3f : 3f)); Stand(f, new Vector3(look.x, H.plot.extents.y, look.z)); yield return 0.5f; Shot($"{hi:00}_{H.id}_street"); }
                var pack = H.root.GetComponent<PackedParts>(); string faults = pack.Faults(); Check(faults.Length == 0, $"{who}: {pack.AtRest} of {pack.Count} things drawn joined" + (faults.Length > 0 ? ": " + faults.Substring(0, Mathf.Min(200, faults.Length)) : ""));
                // ---- doors
                var doors = H.root.GetComponentsInChildren<InspectionDoor>(true).Where(d => !d.locked).ToArray(); Stand(H.door, H.door + H.root.forward); foreach (var d in doors) if (d.IsOpen) d.Toggle(); yield return 2.4f; var shut = doors.ToDictionary(d => d, d => (d.transform.position, d.transform.rotation, d.transform.localScale)); foreach (var d in doors) d.Toggle(); yield return 2.4f;
                var still = doors.Where(d => { var s = shut[d]; return Vector3.Distance(s.position, d.transform.position) < 0.02f && Quaternion.Angle(s.rotation, d.transform.rotation) < 5f && Vector3.Distance(s.localScale, d.transform.localScale) < 0.02f; }).Select(d => d.name).ToList(); Check(doors.Length > 5 && still.Count == 0, $"{who}: all {doors.Length} doors, drawers and lids move" + (still.Count > 0 ? ", not " + string.Join(", ", still.Take(6)) : ""));
                if (hi == 0) continue;                                             // Building 1 has its own check (PatelShopCheck)
                var h = StreetSetScene.Read(H.id); h.origin = H.root.position; { float q = H.yaw < 90f ? 1f : -1f; h.north = Vector3.forward * q; h.east = Vector3.right * q; } var plot0 = h.Box(h.plot[0], h.plot[1], 0, h.plot[2], h.plot[3], 1f); h.origin += new Vector3(H.plot.center.x - plot0.center.x, -H.root.position.y, H.plot.center.z - plot0.center.z);
                // ---- the shop
                var T = game.Targets.Where(t => t && t.transform.IsChildOf(H.root)).ToArray();
                if (h.HasShop)
                {
                    ShopTarget got = null; int tried = 0, answered = 0; var slots = T.Where(t => t.kind == ShopTarget.Kind.ShelfSlot && t.DoorsOpen).ToArray();
                    foreach (var t in slots.Where((_, i) => i % Mathf.Max(1, slots.Length / 8) == 0))
                    {
                        tried++; foreach (float away in new[] { 0.9f, 0.7f, 1.15f }) { var c = t.Col.bounds.center; var f = c + t.Out * (t.Col.bounds.extents.magnitude * 0.3f + away); f.y = h.shop.z0 + 0.04f; if (!t.access.Contains(new Vector3(f.x, t.access.center.y, f.z))) { var q = t.access.ClosestPoint(f); f = new Vector3(q.x, f.y, q.z); } Stand(f, c); yield return 0.4f; if (game.interactor.Target && game.interactor.Target.kind == ShopTarget.Kind.ShelfSlot) break; }
                        var a = game.interactor.Target; if (a && a.kind == ShopTarget.Kind.ShelfSlot) { answered++; got = a; }
                    }
                    Check(answered * 2 >= tried && got, $"{who}: {answered} of {tried} places on the shelves and counter answer E"); Shot($"{hi:00}_{H.id}_shop"); yield return 0.2f;
                    if (got)
                    {
                        int n = L.SlotOf(got.targetId).count; string r = game.Use(got, Id()); yield return 0.2f; Check(r.StartsWith("ok") && L.SlotOf(got.targetId).count == n - 1 && !got.shown[0].enabled, $"{who}: E takes {got.label} ({r})"); r = game.PutBack(got, Id()); yield return 0.2f; Check(r.StartsWith("ok") && got.shown[0].enabled, $"{who}: R puts it back ({r})");
                        var prop = got.GetComponent<PhysicsProp>(); Check(prop && got.GetComponents<Collider>().Any(c => !c.isTrigger && c.enabled), $"{who}: it has a body again to hold");
                        game.Use(got, Id()); yield return 0.1f; var pay = T.FirstOrDefault(t => t.kind == ShopTarget.Kind.Checkout); Check(pay, $"{who}: has a till"); if (pay) { var c = pay.Col.bounds.center; bool hit = false; foreach (float away in new[] { 0.7f, 0.95f, 0.55f }) { var f = c + pay.Out * away; f.y = h.shop.z0 + 0.04f; Stand(f, c); yield return 0.5f; if (game.interactor.Target == pay) { hit = true; break; } } Check(hit, $"{who}: the till answers" + (hit ? "" : ": " + game.interactor.Reason)); }
                        r = L.Pay(Id(), h.shop.id, ShopLedger.Method.Card); Check(r.StartsWith("ok"), $"{who}: the bill is paid ({r})");
                    }
                }
                // ---- storage: reachable, and it keeps a thing
                var stores = T.Where(t => t.kind == ShopTarget.Kind.Storage).ToArray(); int reach = 0; var deaf = new List<string>();
                foreach (var t in stores)
                {
                    bool hit = false; var c = t.Col.bounds.center; float floor = h.levels.Where(l => l.z <= t.Col.bounds.min.y + 0.4f).Max(l => l.z) + 0.04f;
                    foreach (float away in new[] { 0.75f, 0.55f, 1.0f }) foreach (float s in new[] { 0f, 0.35f, -0.35f }) { if (hit) break; var f = c + t.Out * (Mathf.Abs(Vector3.Dot(t.Col.bounds.extents, t.Out)) + away) + Vector3.Cross(Vector3.up, t.Out) * s; f.y = floor; foreach (float y in new[] { 0f, 0.3f, -0.3f }) { Stand(f, c + Vector3.up * y); yield return 0.3f; if (game.interactor.Target == t) { hit = true; break; } } }
                    if (hit) reach++; else deaf.Add(t.targetId.Split('/').Last() + " (" + game.interactor.Reason + ")");
                }
                if (stores.Length > 0) Check(reach == stores.Length, $"{who}: {reach} of {stores.Length} fridges and cupboards open as storage" + (deaf.Count > 0 ? ", not " + string.Join(", ", deaf.Take(4)) : ""));
                faults = pack.Faults(); Check(faults.Length == 0, $"{who}: everything still drawn once with the doors open" + (faults.Length > 0 ? ": " + faults.Substring(0, Mathf.Min(200, faults.Length)) : ""));
                // ---- on foot along the plan's walks
                foreach (var route in h.routes)
                {
                    if (H.id.Contains("closed") && route.label.Contains("shop")) continue; var pts = route.points.Select(p => h.At(p.x, p.y, p.z)).ToArray(); Stand(pts[0] + Vector3.up * 0.1f, pts[1] + Vector3.up * 1.5f); yield return 0.3f; bool stuck = false; float far = 0; int pic = 0;
                    for (int i = 1; i < pts.Length && !stuck; i++)
                    {
                        float until = Time.time + 1.5f + Vector3.Distance(pts[i], cc.transform.position) / 1.2f; Vector3 d;
                        while (true)
                        {
                            d = pts[i] - cc.transform.position; d.y = 0; if (d.magnitude < 0.16f) break; if (Time.time > until) { if (d.magnitude < 0.45f) break; stuck = true; break; }
                            ctl.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0); ctl.ScriptedMove = new Vector2(0, 2.6f); yield return 0.0f;
                        }
                        far += Vector3.Distance(pts[i - 1], pts[i]); if (_out != null && i % 14 == 0) { ctl.ScriptedMove = Vector2.zero; yield return 0.2f; Shot($"{hi:00}_{H.id}_walk{++pic}{route.label.GetHashCode() & 7}"); }
                    }
                    ctl.ScriptedMove = Vector2.zero; var at = h.Plan(cc.transform.position);
                    var cell = stuck ? H.root.GetComponentsInChildren<InspectionDoor>(true).FirstOrDefault(d => d.locked && !d.IsOpen && d.GetComponentsInChildren<Renderer>(true).Any(x => x.bounds.SqrDistance(cc.transform.position + Vector3.up) < 0.36f)) : null;
                    if (cell) { Check(true, $"{who}: walked to a door that is locked by design ({cell.name}), {route.label}"); yield return 0.1f; continue; }
                    Check(!stuck && Mathf.Abs(cc.transform.position.y - pts.Last().y) < 0.5f, $"{who}: walked {far:0} m, {route.label}" + (stuck ? $": stopped at plan {at.x:0.00}, {at.y:0.00}, {at.z:0.00}" : "")); yield return 0.1f;
                }
            }
        }
    }
}
#endif
