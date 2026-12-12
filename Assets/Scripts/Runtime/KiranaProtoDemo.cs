using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// A recorded shopping trip through the real controls, with screenshots (<c>-kpDemo &lt;folder&gt;</c>, with graphics). It
/// adds a virtual keyboard to the Input System and presses exactly the keys a player would: the arrow keys to walk, the
/// keyboard look keys (J L I K) to turn and aim, E to use, Tab for the status panel, 2 and Enter at the till. The
/// game reads them through <see cref="GameInput"/> and <see cref="ControlSettings"/> like any keyboard, so standing still,
/// reach, walls and prompts are all the ordinary rules. Each step is logged; each screenshot also gets an overhead view
/// with a marker where the player stands. Quits when done. Inactive without -kpDemo. Holds no static state.
/// </summary>
public class KiranaProtoDemo : MonoBehaviour
{
    public KiranaProtoGame game;
    public KiranaProtoController controller;

    Keyboard _kb;
    readonly HashSet<Key> _held = new HashSet<Key>();
    string _out;
    int _shot;
    readonly List<string> _log = new List<string>();

    void Start()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-kpDemo");
        if (i < 0 || i + 1 >= a.Length) { enabled = false; return; }
        _out = a[i + 1];
        Directory.CreateDirectory(_out);
        Application.targetFrameRate = 60;
        _kb = InputSystem.AddDevice<Keyboard>("KiranaDemoKeyboard");
        StartCoroutine(Run());
    }

    void Log(string s) { _log.Add($"{Time.time:0.0}s {s}"); Debug.Log("[KiranaDemo] " + s); }

    void LateUpdate()
    {
        if (_kb == null) return;
        _kb.MakeCurrent();
        InputSystem.QueueStateEvent(_kb, new KeyboardState(new List<Key>(_held).ToArray()));
    }

    IEnumerator Tap(Key k)
    {
        _held.Add(k); yield return null; yield return null;
        _held.Remove(k); yield return null; yield return null;
    }

    static float Yaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

    /// <summary>Walks to a point: turn with J/L, hold Up when roughly facing it.</summary>
    IEnumerator WalkTo(Vector3 p, float timeout = 20f)
    {
        float end = Time.time + timeout;
        while (Time.time < end)
        {
            Vector3 d = p - game.player.position; d.y = 0f;
            if (d.magnitude < 0.18f) break;
            float dy = Mathf.DeltaAngle(game.player.eulerAngles.y, Yaw(d));
            _held.Remove(Key.L); _held.Remove(Key.J); _held.Remove(Key.UpArrow);
            if (dy > 3f) _held.Add(Key.L); else if (dy < -3f) _held.Add(Key.J);
            if (Mathf.Abs(dy) < 25f) _held.Add(Key.UpArrow);
            yield return null;
        }
        _held.Clear();
        yield return null;
        Log($"walked to {game.player.position:F2} (aim {p:F2})");
    }

    /// <summary>Turns and tilts with J L I K until the centre dot is on a point, then stands still.</summary>
    IEnumerator AimAt(Vector3 p, float timeout = 8f)
    {
        float end = Time.time + timeout;
        while (Time.time < end)
        {
            Vector3 d = p - game.eye.position;
            float dy = Mathf.DeltaAngle(game.player.eulerAngles.y, Yaw(d));
            float wantPitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            float dp = Mathf.DeltaAngle(game.eye.localEulerAngles.x, wantPitch);
            _held.Clear();
            if (Mathf.Abs(dy) < 0.8f && Mathf.Abs(dp) < 0.8f) break;
            if (dy > 0.8f) _held.Add(Key.L); else if (dy < -0.8f) _held.Add(Key.J);
            if (dp > 0.8f) _held.Add(Key.K); else if (dp < -0.8f) _held.Add(Key.I);
            yield return null;
        }
        _held.Clear();
        float still = Time.time + 0.6f;
        while (Time.time < still) yield return null;
    }

    IEnumerator Shot(string name, ShopTarget focus = null)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(_out, $"{++_shot:00}_{name}.png"), tex.EncodeToPNG());
        Destroy(tex);
        Log($"shot {_shot:00}_{name}: prompt '{game.UI.PromptText}' target {(game.interactor.Target ? game.interactor.Target.targetId : "none (" + game.interactor.Reason + ")")}");
        yield return Overhead(name, focus);
    }

    /// <summary>An overview from above the shop with a marker where the player stands and a line to what they aim at.</summary>
    IEnumerator Overhead(string name, ShopTarget focus)
    {
        var marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(marker.GetComponent<Collider>());
        marker.transform.position = game.player.position + Vector3.up * 0.9f;
        marker.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.color = new Color(1f, 0.55f, 0.1f);
        marker.GetComponent<Renderer>().sharedMaterial = mat;
        GameObject ray = null;
        if (focus)
        {
            ray = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(ray.GetComponent<Collider>());
            Vector3 a = game.eye.position, b = focus.Col.bounds.center;
            ray.transform.position = (a + b) * 0.5f; ray.transform.rotation = Quaternion.LookRotation(b - a);
            ray.transform.localScale = new Vector3(0.03f, 0.03f, (b - a).magnitude);
            ray.GetComponent<Renderer>().sharedMaterial = mat;
        }
        var shop = game.shopInside[0];
        var go = new GameObject("OverheadCam"); var cam = go.AddComponent<Camera>();
        cam.transform.position = new Vector3(shop.center.x + 0.6f, shop.max.y - 0.75f, shop.center.z);    // under the shop ceiling, above the racks
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        cam.orthographic = true; cam.orthographicSize = 4.4f; cam.nearClipPlane = 0.01f; cam.farClipPlane = 6f;
        var rt = new RenderTexture(1200, 900, 24);
        cam.targetTexture = rt; cam.aspect = 1200f / 900f;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1200, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(_out, $"{_shot:00}_{name}_overhead.png"), tex.EncodeToPNG());
        Destroy(tex); cam.targetTexture = null; rt.Release(); Destroy(go); Destroy(marker); if (ray) Destroy(ray);
        yield return null;
    }

    ShopTarget Find(Predicate<ShopTarget> p) => Array.Find(game.Targets, p);

    Vector3 Front(ShopTarget t, float dist)
    {
        Vector3 n = t.Out;
        Vector3 c = t.Col.bounds.center + n * dist; c.y = game.player.position.y;
        return c;
    }

    /// <summary>A still from any camera placed in the scene (front, above, side views of a shelf).</summary>
    IEnumerator CamShot(string name, Vector3 pos, Vector3 look, float fov = 50f)
    {
        yield return new WaitForEndOfFrame();
        var go = new GameObject("DemoCam"); var cam = go.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Mathf.Abs(Vector3.Dot((look - pos).normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up));
        cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 30f;
        var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt; cam.aspect = 1.6f;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(_out, $"{++_shot:00}_{name}.png"), tex.EncodeToPNG());
        Destroy(tex); cam.targetTexture = null; rt.Release(); Destroy(go);
        Log($"shot {_shot:00}_{name} (scene camera)");
    }

    const float AisleX = 0.45f;                                    // the open walkway from the shop front to the back

    /// <summary>Walks like a shopper: into the aisle, along it, then across to the spot.</summary>
    IEnumerator Go(Vector3 p)
    {
        yield return WalkTo(new Vector3(AisleX, 0, game.player.position.z));
        yield return WalkTo(new Vector3(AisleX, 0, p.z));
        yield return WalkTo(p);
    }

    IEnumerator Press(Key k, float wait = 0.5f) { yield return Tap(k); yield return new WaitForSeconds(wait); }

    IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

    bool Has(string flag) => Array.IndexOf(Environment.GetCommandLineArgs(), flag) >= 0;

    IEnumerator WalkIn()
    {
        var shop = game.shopInside[0];
        Vector3 entry = new Vector3(game.player.position.x - 0.6f, game.player.position.y, shop.max.z + 1.2f);
        if (Mathf.Abs(game.player.position.z - shop.min.z) < Mathf.Abs(game.player.position.z - shop.max.z)) entry.z = shop.min.z - 1.2f;
        float sgn = Mathf.Sign(shop.center.z - entry.z);
        float aisleX = 0.45f;                                          // the gap between the sacks and the fridge
        yield return WalkTo(new Vector3(aisleX, 0, entry.z));
        yield return WalkTo(new Vector3(aisleX, 0, entry.z + sgn * 2.6f));
        yield return WalkTo(new Vector3(aisleX, 0, entry.z + sgn * 5.0f));
        Log($"inside the shop: {game.PlayerInside}, visit {game.Ledger.D.currentVisit}");
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(1.0f);
        Log($"start at {game.player.position:F2}; profile {game.Ledger.ProfileFile}");
        if (Has("-kpDemoCheck")) yield return CheckAfterRestart();
        else if (Has("-kpDemoRow")) yield return EmptyRow();
        else if (Has("-kpDemoStore")) yield return StoreDemo();
        else if (Has("-kpDemoStoreBack")) yield return StoreBackDemo();
        else yield return Trip();
        string logName = Has("-kpDemoCheck") ? "demo_check_log.txt" : Has("-kpDemoRow") ? "demo_row_log.txt" : Has("-kpDemoStore") ? "demo_store_log.txt" : Has("-kpDemoStoreBack") ? "demo_storeback_log.txt" : "demo_log.txt";
        File.WriteAllLines(Path.Combine(_out, logName), _log);
        yield return new WaitForSeconds(0.3f);
        Application.Quit(0);
    }

    string Units(ShopTarget t) { var s = game.Ledger.SlotOf(t.targetId); return s == null ? "?" : $"{s.count}/{s.capacity}"; }

    /// <summary>His sequence: take two items, open the basket, put one back, see it on the shelf, open the fridge, take
    /// a drink, check out.</summary>
    IEnumerator Trip()
    {
        yield return Shot("street_start");
        var soap = Find(t => t.targetId.EndsWith("bay3/soap_2"));
        var staple = Find(t => t.targetId.Contains("staples_rack/shelf3/") && t.capacity >= 2);
        var door = Find(t => t.kind == ShopTarget.Kind.Door && !string.IsNullOrEmpty(t.shopId));
        var drink = Find(t => t.targetId.Contains("/fridge/shelf3/"));
        var ck = Find(t => t.kind == ShopTarget.Kind.Checkout);
        yield return WalkIn();

        // 1. two items: a soap bar and a staples pack
        yield return Go(Front(soap, 0.75f));
        yield return AimAt(soap.Col.ClosestPoint(game.eye.position));
        yield return Shot("soap_prompt", soap);
        yield return Press(Key.E, 0.7f);
        Log($"E on soap: {game.LastResult}; slot {Units(soap)}");
        yield return Shot("soap_taken_slot_empty", soap);
        yield return Go(Front(staple, 0.8f));
        yield return AimAt(staple.Col.ClosestPoint(game.eye.position));
        yield return Shot("staple_prompt", staple);
        yield return Press(Key.E, 0.7f);
        Log($"E on {staple.targetId}: {game.LastResult}; column {Units(staple)} (the pack behind stays on show)");
        yield return Shot("staple_taken_next_pack_behind", staple);

        // 2. the basket: put the soap back from it
        yield return Press(Key.B, 0.6f);
        yield return Shot("basket_two_items");
        var soapRow = FindPutBack(game.Ledger.ItemOf(soap.itemId).name);
        bool found = soapRow;
        if (found) soapRow.onClick.Invoke();
        yield return Wait(0.6f);
        Log($"clicked Put back one on the soap: {(found ? "ok" : "button missing")}; slot {Units(soap)}; basket lines {game.Ledger.LinesOf(game.shopInsideId, ShopLedger.LineState.InShop).Count}");
        yield return Shot("basket_after_put_back");
        yield return Press(Key.B, 0.5f);
        yield return Go(Front(soap, 0.75f));
        yield return AimAt(soap.Col.ClosestPoint(game.eye.position));
        yield return Shot("soap_back_on_shelf", soap);

        // 3. the fridge: closed glass, open, a drink
        yield return Go(Front(drink, 0.95f));
        yield return AimAt(drink.Col.bounds.center);
        yield return Shot("fridge_closed_prompt", door);
        yield return Press(Key.E, 0.8f);
        Log($"E on the fridge: {game.LastResult}; open {game.Ledger.DoorOpen(door.targetId)}");
        yield return AimAt(drink.Col.ClosestPoint(game.eye.position));
        yield return Shot("fridge_open_drink_prompt", drink);
        yield return Press(Key.E, 0.7f);
        Log($"E on {drink.targetId}: {game.LastResult}");
        yield return Shot("drink_taken");
        yield return AimAt(door.Col.bounds.center);
        yield return Press(Key.E, 0.6f);
        Log($"E on the fridge door: {game.LastResult}; open {game.Ledger.DoorOpen(door.targetId)}");

        // 4. the till: the sign from the aisle, then the basket, card, confirmation, receipt
        Vector3 kc = ck.Col.bounds.center;
        yield return Go(kc + ck.Out * 2.2f);
        yield return AimAt(kc + Vector3.up * 0.3f);
        yield return Shot("kiosk_from_aisle", ck);
        yield return Go(kc + ck.Out * 0.75f);
        yield return AimAt(kc);
        yield return Shot("kiosk_prompt", ck);
        yield return Press(Key.E, 0.6f);
        yield return Shot("till_basket");
        yield return Press(Key.Digit2, 0.6f);
        yield return Shot("till_confirm_amount");
        yield return Press(Key.Enter, 0.6f);
        Log($"paid: receipts {game.Ledger.D.receipts.Count}, card {game.Ledger.D.card}, cash {game.Ledger.D.cash}");
        yield return Shot("receipt");
        yield return Press(Key.Escape, 0.4f);
        game.Ledger.SetPose(game.player.position, game.player.eulerAngles.y, true);
    }

    // ------------------------------------------------------------------ the storage review (his brief 2026-12-11)

    const string HomeFridge = "home.kesar.d01.patel/kitchen_fridge";
    const string HomeDoor = HomeFridge + "/door";

    /// <summary>Moves the player straight to a spot (the home is upstairs: the recording skips the stairs, said in the log).</summary>
    IEnumerator Place(Vector3 feet, Vector3 look)
    {
        var cc = game.player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        float y = Physics.Raycast(feet + Vector3.up * 1.5f, Vector3.down, out var h, 4f) ? h.point.y : feet.y;
        game.player.position = new Vector3(feet.x, y + 0.02f, feet.z);
        if (cc) cc.enabled = true;
        Physics.SyncTransforms();
        yield return Wait(0.3f);
        yield return AimAt(look);
    }

    /// <summary>The dashboard opened with Tab and filmed as a burst: the 2-3 heading letters scramble, then settle.</summary>
    IEnumerator HeadingBurst(string name)
    {
        _held.Add(Key.Tab); yield return null; yield return null; _held.Remove(Key.Tab);
        float t0 = Time.time;
        for (int i = 0; i < 8; i++)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_out, $"{_shot:00}_{name}_t{(Time.time - t0) * 1000f:000}ms.png"), tex.EncodeToPNG());
            Destroy(tex);
            yield return new WaitForSeconds(0.07f);
        }
        ++_shot;
        Log($"heading burst {name}: 8 frames over {Time.time - t0:0.00}s; final heading '{game.UI.Dash.HeadingFinal}'");
    }

    IEnumerator StoreDemo()
    {
        var L = game.Ledger;
        yield return Shot("street_start");
        var door = Find(t => t.kind == ShopTarget.Kind.Door && !string.IsNullOrEmpty(t.shopId));
        var ck = Find(t => t.kind == ShopTarget.Kind.Checkout);
        yield return WalkIn();
        // 1. two drinks from the shop fridge, with E
        var drinks = Array.FindAll(game.Targets, t => t.kind == ShopTarget.Kind.ShelfSlot && t.targetId.Contains("/fridge/shelf1/"));
        yield return Go(Front(drinks[0], 0.95f));
        yield return AimAt(door.Col.bounds.center);
        yield return Press(Key.E, 0.8f);
        Log($"E on the shop fridge: {game.LastResult}");
        int took = 0;
        foreach (var d in drinks)
        {
            if (took == 2) break;
            yield return AimAt(d.Col.ClosestPoint(game.eye.position));
            if (game.interactor.Target != d) continue;
            yield return Press(Key.E, 0.6f);
            if (game.LastResult.StartsWith("ok:")) { took++; yield return Shot("drink_" + took + "_taken", d); }
        }
        Log($"drinks taken: {took}; bag {L.Bag().Count}");
        yield return AimAt(door.Col.bounds.center);
        yield return Press(Key.E, 0.6f);
        // 2. pay by card at the till
        Vector3 kc = ck.Col.bounds.center;
        yield return Go(kc + ck.Out * 0.75f);
        yield return AimAt(kc);
        yield return Press(Key.E, 0.6f);
        yield return Shot("till_two_drinks");
        yield return Press(Key.Digit2, 0.6f);
        yield return Press(Key.Enter, 0.6f);
        yield return Shot("receipt");
        Log($"paid: receipts {L.D.receipts.Count}, card {L.D.card}");
        yield return Press(Key.Escape, 0.4f);
        // 3. home: the kitchen fridge (placed upstairs directly; the stairs are not part of this recording)
        var hdoor = Find(t => t.targetId == HomeDoor); var unit = Find(t => t.targetId == HomeFridge);
        Vector3 hc = hdoor.Col.bounds.center;
        Log("moved to the Patel home kitchen (stairs skipped in the recording)");
        yield return Place(hc + hdoor.Out * 0.85f, hc);
        yield return Shot("home_fridge_closed_prompt");
        yield return Press(Key.E, 0.9f);
        Log($"E on the home fridge: {game.LastResult}; open {L.DoorOpen(HomeDoor)}");
        yield return AimAt(unit.Col.bounds.center);
        yield return Shot("home_fridge_open_store_prompt");
        yield return Press(Key.E, 0.8f);
        yield return Shot("storage_screen_before");
        string st = game.UI.Dash.StoreOne(L.Bag()[0].itemId);
        yield return Wait(0.5f);
        Log($"Store one: {st}; bag {L.Bag().Count}, fridge {L.StoredIn(HomeFridge).Count}");
        yield return Shot("storage_screen_after_store");
        yield return Press(Key.Escape, 0.5f);
        yield return Shot("drink_on_fridge_shelf");
        yield return AimAt(hdoor.Col.bounds.center);
        if (game.interactor.Target != hdoor) yield return AimAt(hc + hdoor.Out * 0.3f);
        yield return Press(Key.E, 0.9f);
        Log($"E on the open fridge door: {game.LastResult}; open {L.DoorOpen(HomeDoor)}; last change {ShopLedger.ClockText(L.LastDoorChange(HomeDoor)?.gameMinute ?? 0)}");
        yield return Shot("home_fridge_closed_again");
        // 4. the dashboard heading animation, then the views
        yield return HeadingBurst("dashboard_heading");
        yield return Shot("dashboard_overview");
        foreach (var k in new[] { Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit2 })
        { yield return Press(k, 0.6f); yield return Shot("dashboard_view_" + k.ToString().Replace("Digit", "")); }
        yield return Press(Key.Escape, 0.4f);
        // leave: back to the street, then quit (the restart run reads the profile)
        L.SetPose(game.player.position, game.player.eulerAngles.y, true);
    }

    IEnumerator StoreBackDemo()
    {
        var L = game.Ledger;
        var rc = L.D.receipts.Count > 0 ? L.D.receipts[L.D.receipts.Count - 1] : null;
        Log($"after restart: bag {L.Bag().Count}, fridge {L.StoredIn(HomeFridge).Count}, shown {game.ShownStoredCount(HomeFridge)}, door open {L.DoorOpen(HomeDoor)}, receipt {(rc != null ? rc.receiptId + " " + rc.lineIds.Count + " lines " + rc.total : "none")}");
        yield return HeadingBurst("restart_dashboard_heading");
        yield return Press(Key.Digit3, 0.6f);
        yield return Shot("restart_inventory_one_in_bag");
        yield return Press(Key.Escape, 0.4f);
        var hdoor = Find(t => t.targetId == HomeDoor); var unit = Find(t => t.targetId == HomeFridge);
        Vector3 hc = hdoor.Col.bounds.center;
        yield return Place(hc + hdoor.Out * 0.85f, hc);
        yield return Shot("restart_fridge_closed");
        yield return Press(Key.E, 0.9f);
        yield return AimAt(unit.Col.bounds.center);
        yield return Shot("restart_drink_still_on_shelf");
        yield return Press(Key.E, 0.8f);
        var it = L.StoredIn(HomeFridge);
        string tk = it.Count > 0 ? game.UI.Dash.TakeOne(it[0].itemId) : "nothing stored";
        yield return Wait(0.5f);
        Log($"Take one: {tk}; bag {L.Bag().Count}, fridge {L.StoredIn(HomeFridge).Count}, shown {game.ShownStoredCount(HomeFridge)}");
        yield return Shot("restart_after_take_one");
        yield return Press(Key.Escape, 0.4f);
        yield return Shot("restart_shelf_empty_again");
    }

    UnityEngine.UI.Button FindPutBack(string itemName)
    {
        foreach (var b in game.UI.GetComponentsInChildren<UnityEngine.UI.Button>(false))
        {
            if (b.name != "PutBack" || !b.interactable) continue;
            var row = b.transform.parent;
            var l = row ? row.Find("L") : null;
            var tmp = l ? l.GetComponent<TMPro.TMP_Text>() : null;
            if (tmp && tmp.text.StartsWith(itemName)) return b;
        }
        return null;
    }

    /// <summary>After a full quit: the receipt, the stock and the bill, read from the reloaded profile and on screen.</summary>
    IEnumerator CheckAfterRestart()
    {
        var L = game.Ledger;
        var soap = Find(t => t.targetId.EndsWith("bay3/soap_2"));
        var drink = Find(t => t.targetId.Contains("/fridge/shelf3/"));
        Log($"after restart: receipts {L.D.receipts.Count} ({(L.D.receipts.Count > 0 ? L.D.receipts[L.D.receipts.Count - 1].total + " by " + L.D.receipts[L.D.receipts.Count - 1].method : "-")}), " +
            $"unpaid {L.Unpaid(game.shopInsideId).Count}, soap slot {Units(soap)}, drink slot {Units(drink)}, inventory {L.D.inventory.Count} " +
            $"[{string.Join(", ", L.D.inventory.ConvertAll(o => L.ItemOf(o.itemId)?.name + ":" + o.status))}]");
        yield return Press(Key.Tab, 0.5f);
        yield return Shot("restart_status_panel");
        yield return Press(Key.Tab, 0.3f);
        if (!game.PlayerInside) yield return WalkIn();
        yield return Go(Front(soap, 0.75f));
        yield return AimAt(soap.Col.bounds.center);
        yield return Shot("restart_soap_still_on_shelf", soap);
    }

    /// <summary>A whole run of one product taken off a shelf with E, seen from the front, above and the side; then one
    /// pack put back with the put-back key. The restart check reads it back.</summary>
    IEnumerator EmptyRow()
    {
        var cols = new List<ShopTarget>();
        ShopTarget first = null;
        foreach (var t in game.Targets)                                // the shelf-2 row with the most columns
            if (t.targetId.Contains("staples_rack/shelf2/") && t.capacity >= 2)
            {
                int k = Array.FindAll(game.Targets, x => x.ticketGroup == t.ticketGroup).Length;
                int kf = first ? Array.FindAll(game.Targets, x => x.ticketGroup == first.ticketGroup).Length : 0;
                if (k > kf || (k == kf && string.CompareOrdinal(t.name, first.name) < 0)) first = t;
            }
        foreach (var t in game.Targets) if (first && t.ticketGroup == first.ticketGroup) cols.Add(t);
        cols.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        Log($"row {first?.ticketGroup}: {cols.Count} column(s), {cols.ConvertAll(c => Units(c)).Count} — " + string.Join(" ", cols.ConvertAll(c => c.name + " " + Units(c))));
        yield return WalkIn();
        var b = cols[0].Col.bounds; foreach (var c in cols) b.Encapsulate(c.Col.bounds);
        Vector3 n = cols[0].Out;
        Vector3 side = Vector3.Cross(Vector3.up, n);
        yield return CamShot("row_full_front", b.center + n * 0.75f + Vector3.up * 0.05f, b.center);
        yield return Go(Front(cols[0], 0.75f));
        foreach (var c in cols)
        {
            foreach (float d in new[] { 0.75f, 0.95f, 1.15f, 0.6f })   // step back when the shelf above hides it
            {
                yield return WalkTo(Front(c, d));
                yield return AimAt(c.Col.bounds.center);
                if (game.interactor.Target == c) break;
            }
            for (int k = 0; k < c.capacity + 1; k++)
            {
                yield return Press(Key.E, 0.45f);
                if (game.Ledger.SlotOf(c.targetId).count == 0) break;
                yield return Wait(0.3f);
            }
            Log($"column {c.name}: {Units(c)} after E presses; prompt '{game.UI.PromptText}'");
        }
        yield return WalkTo(Front(cols[cols.Count / 2], 0.95f));
        yield return AimAt(cols[cols.Count / 2].Col.bounds.center);
        yield return Shot("row_empty_player_view", cols[cols.Count / 2]);
        yield return CamShot("row_empty_front", b.center + n * 0.75f + Vector3.up * 0.05f, b.center);
        yield return CamShot("row_empty_above", b.center + n * 0.9f + Vector3.up * 0.42f, b.center - n * 0.05f);
        yield return CamShot("row_empty_side", b.center + n * 0.5f + side * 0.5f + Vector3.up * 0.05f, b.center);
        var last = cols[cols.Count - 1];
        foreach (float d in new[] { 0.75f, 0.95f, 1.15f, 0.6f })
        {
            yield return WalkTo(Front(last, d));
            yield return AimAt(last.Col.bounds.center);
            if (game.interactor.Target == last) break;
        }
        yield return Shot("row_put_back_prompt", last);
        yield return Press(Key.R, 0.7f);
        Log($"R on {last.name}: {game.LastResult}; {Units(last)}");
        yield return Shot("row_one_put_back", last);
        yield return CamShot("row_one_put_back_front", b.center + n * 0.75f + Vector3.up * 0.05f, b.center);
        game.Ledger.SetPose(game.player.position, game.player.eulerAngles.y, true);
    }
}
