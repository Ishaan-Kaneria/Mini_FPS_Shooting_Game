using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// The kirana prototype's own checks, run by the built player (<c>-kpTest &lt;phase&gt; -kpOut &lt;file&gt;</c>; driven by
/// Tools/kirana-proto-test.sh, one process per phase, each with its own HOME and profile). Phases:
/// - <c>logic</c>: the ledger alone, on a throwaway folder: the 700 + 300 two-shop case, request ids, empty slots,
///   refused payments, exits crossed twice, visit goods kept out of the police count, theft against own items, reload.
/// - <c>scene</c>: the real scene and the real reach checks: an aisle walk, stop and face, the adjacent and empty slots,
///   behind the exterior wall, from the next room, through a closed shutter, look away, step back, checkout, TV, tiffin.
/// - <c>pickup</c>, <c>after_pickup</c>, <c>after_exit</c>, <c>after_payment</c>: one shopping trip cut by three full
///   quits and relaunches on one profile.
/// Every check prints "[KiranaTest] PASS|FAIL name: detail"; the result file lists them; the process exits 0 only if
/// all passed. Inactive without -kpTest. Holds no static state.
/// </summary>
public class KiranaProtoTests : MonoBehaviour
{
    public KiranaProtoGame game;
    public KiranaProtoController controller;

    readonly List<string> _results = new List<string>();
    int _fail;
    string _phase, _out;

    void Start()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-kpTest");
        if (i < 0 || i + 1 >= a.Length) { enabled = false; return; }
        _phase = a[i + 1];
        Application.targetFrameRate = 60;
        int o = Array.IndexOf(a, "-kpOut");
        _out = o >= 0 && o + 1 < a.Length ? a[o + 1] : Path.Combine(Application.persistentDataPath, $"kirana_test_{_phase}.txt");
        StartCoroutine(Run());
    }

    void Check(string name, bool ok, string detail = "")
    {
        string line = $"{(ok ? "PASS" : "FAIL")} {_phase}/{name}: {detail}";
        if (!ok) _fail++;
        _results.Add(line);
        Debug.Log("[KiranaTest] " + line);
    }

    IEnumerator Run()
    {
        yield return null; yield return null;
        IEnumerator body = _phase switch
        {
            "logic" => Logic(),
            "scene" => Scene(),
            "pickup" => Pickup(),
            "after_pickup" => AfterPickup(),
            "after_exit" => AfterExit(),
            "after_payment" => AfterPayment(),
            "row" => Row(),
            "after_row" => AfterRow(),
            "storage_logic" => StorageLogic(),
            "store_trip" => StoreTrip(),
            "after_store" => AfterStore(),
            "second_profile" => SecondProfile(),
            "twohouse_store_b" => TwoHouseStore(false),
            "twohouse_check_b" => TwoHouseCheck(false),
            "twohouse_store_both" => TwoHouseStore(true),
            "twohouse_check_both" => TwoHouseCheck(true),
            _ => Unknown(),
        };
        while (true)
        {
            object cur;
            try { if (!body.MoveNext()) break; cur = body.Current; }
            catch (Exception e) { Check("exception", false, e.ToString()); break; }
            yield return cur;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_out)));
        File.WriteAllText(_out, string.Join("\n", _results) + $"\nSUMMARY {_phase}: {_results.Count - _fail} passed, {_fail} failed\n");
        Debug.Log($"[KiranaTest] SUMMARY {_phase}: {_results.Count - _fail} passed, {_fail} failed");
        Application.Quit(_fail == 0 ? 0 : 1);
    }

    IEnumerator Unknown() { Check("phase", false, "unknown phase " + _phase); yield break; }

    // ------------------------------------------------------------------ logic: the ledger alone

    IEnumerator Logic()
    {
        string dir = Path.Combine(Application.temporaryCachePath, "kp_logic_" + Guid.NewGuid().ToString("N"));
        var L = new ShopLedger(dir);
        L.DefineCountry("sura", "Sura", "Sura credits", 500, "Sura sales tax");
        L.DefineCountry("veyra", "Veyra", "Veyra credits", 800, "Veyra VAT");
        L.DefineShop("shop.A", "Shop A", "sura");
        L.DefineShop("shop.B", "Shop B", "sura");
        L.DefineShop("shop.V", "Shop V", "veyra");
        L.DefineItem("soap", "soap", 40);
        L.DefineItem("big", "big item", 667);      // 667 + 33 tax = 700
        L.DefineItem("mid", "mid item", 286);      // 286 + 14 tax = 300
        L.DefineSlot("A/soap1", "shop.A", "soap", "p.soap1");
        L.DefineSlot("A/soap2", "shop.A", "soap", "p.soap2");
        L.DefineSlot("A/big", "shop.A", "big", "p.big");
        L.DefineSlot("B/mid", "shop.B", "mid", "p.mid");
        L.DefineSlot("V/big", "shop.V", "big", "p.vbig");
        L.DefineFixture("p.tv", "tv", "resident.patel", "home.patel");
        L.DefineFixture("p.tiffin", "tiffin", ShopLedger.PlayerId, "home.patel");
        L.SetOpeningBalances(25, 5000);
        L.Save();

        Check("tax 40 -> 2", L.TaxOn(40, "sura") == 2, $"{L.TaxOn(40, "sura")}");
        Check("tax 667 -> 33, 286 -> 14", L.TaxOn(667, "sura") == 33 && L.TaxOn(286, "sura") == 14, "");

        // one press, one unit; the same request again changes nothing; the empty slot refuses
        L.EnterShop("shop.A");
        string r1 = L.TakeFromSlot("req-1", "A/soap1");
        string r1b = L.TakeFromSlot("req-1", "A/soap1");
        string r2 = L.TakeFromSlot("req-2", "A/soap1");
        Check("take once", r1.StartsWith("ok:") && L.D.inventory.Count == 1 && L.D.lines.Count == 1, r1);
        Check("same request twice = one item", r1b == r1 && L.D.inventory.Count == 1 && L.D.lines.Count == 1, r1b);
        Check("empty slot refuses", r2 == "refused:empty" && L.D.inventory.Count == 1, r2);
        Check("neighbour slot still stocked", L.SlotOf("A/soap2").stocked, "");
        var line = L.D.lines[0];
        Check("one unpaid line 40 + 2", line.unit == 40 && line.tax == 2 && line.Total == 42 && line.state == ShopLedger.LineState.InShop, $"{line.unit}+{line.tax}");

        // reload from disk keeps everything, the request record included
        var L2 = new ShopLedger(dir); L2.Load();
        Check("reload equal", L2.Snapshot() == L.Snapshot(), "");
        string r1c = L2.TakeFromSlot("req-1", "A/soap1");
        Check("request after reload = same answer, no item", r1c == r1 && L2.D.inventory.Count == 1, r1c);

        // this visit's goods are not in the police count
        Check("visit goods excluded", L2.ActiveOffences("sura") == 0 && L2.OutstandingExited("sura") == 0, $"{L2.OutstandingExited("sura")}");
        // insufficient cash: wallet and bill intact
        long cash0 = L2.D.cash, card0 = L2.D.card;
        string p0 = L2.Pay("pay-0", "shop.A", ShopLedger.Method.Cash);
        Check("insufficient cash refused, intact", p0 == "refused:insufficient" && L2.D.cash == cash0 && L2.D.card == card0 && L2.Unpaid("shop.A").Count == 1, p0);
        string p1 = L2.Pay("pay-1", "shop.A", ShopLedger.Method.Card);
        string p1b = L2.Pay("pay-1", "shop.A", ShopLedger.Method.Card);
        Check("card pays 42 once", p1.StartsWith("ok:") && p1b == p1 && L2.D.card == card0 - 42 && L2.D.receipts.Count == 1, $"{p1} card {L2.D.card}");
        Check("paid goods stay mine", L2.D.inventory[0].status == "paid", L2.D.inventory[0].status);
        string p2 = L2.Pay("pay-2", "shop.A", ShopLedger.Method.Card);
        Check("receipt never reappears as debt", p2 == "refused:nothing to pay" && L2.Unpaid("shop.A").Count == 0, p2);
        Check("leaving after paying adds nothing", L2.ExitShop("shop.A") == 0 && L2.ActiveOffences("sura") == 0, "");

        // the two-shop case: 700 at A + 300 at B = two bills, one offence
        L2.EnterShop("shop.A"); L2.TakeFromSlot("req-big", "A/big"); L2.ExitShop("shop.A");
        Check("crossing again adds nothing", L2.ExitShop("shop.A") == 0 && L2.OutstandingExited("sura") == 700, $"{L2.OutstandingExited("sura")}");
        Check("700 alone: one bill, 0 offences", L2.OpenBills("sura").Count == 1 && L2.ActiveOffences("sura") == 0, "");
        L2.EnterShop("shop.B"); L2.TakeFromSlot("req-mid", "B/mid");
        Check("B goods still inside: not counted", L2.OutstandingExited("sura") == 700 && L2.ActiveOffences("sura") == 0, "");
        L2.ExitShop("shop.B");
        Check("700 + 300: two bills, one offence", L2.OpenBills("sura").Count == 2 && L2.OutstandingExited("sura") == 1000 && L2.ActiveOffences("sura") == 1,
              $"bills {L2.OpenBills("sura").Count} out {L2.OutstandingExited("sura")} off {L2.ActiveOffences("sura")}");
        // another country is its own count
        L2.EnterShop("shop.V"); L2.TakeFromSlot("req-v", "V/big"); L2.ExitShop("shop.V");
        Check("per country", L2.ActiveOffences("veyra") == 0 && L2.OutstandingExited("veyra") == 667 + L2.TaxOn(667, "veyra") && L2.ActiveOffences("sura") == 1, "");

        // a resident's TV: one incident naming the owner; the player's own tiffin: none
        string tv = L2.TakeFixture("req-tv", "p.tv");
        string tv2 = L2.TakeFixture("req-tv2", "p.tv");
        Check("TV theft: one incident with owner", tv.StartsWith("ok:theft:") && tv2 == "refused:gone" && L2.D.incidents.Count == 1 && L2.D.incidents[0].ownerId == "resident.patel", tv);
        string tf = L2.TakeFixture("req-tiffin", "p.tiffin");
        Check("own item: no incident", tf == "ok:own" && L2.D.incidents.Count == 1, tf);

        // pay B: 700 owed, one bill, zero offences; pay A: no debt, no record; the theft stays
        L2.Pay("pay-B", "shop.B", ShopLedger.Method.Card);
        Check("pay B -> 700, one bill, 0 offences", L2.OutstandingExited("sura") == 700 && L2.OpenBills("sura").Count == 1 && L2.ActiveOffences("sura") == 0,
              $"out {L2.OutstandingExited("sura")} bills {L2.OpenBills("sura").Count}");
        L2.Pay("pay-A", "shop.A", ShopLedger.Method.Card);
        Check("pay A -> no debt, no active record", L2.OutstandingExited("sura") == 0 && L2.OpenBills("sura").Count == 0 && L2.ActiveOffences("sura") == 0, "");
        Check("theft survives both payments", L2.D.incidents.Count == 1, "");
        var L3 = new ShopLedger(dir); L3.Load();
        Check("all of it survives a reload", L3.Snapshot() == L2.Snapshot() && L3.D.incidents.Count == 1 && L3.D.receipts.Count == 3, $"receipts {L3.D.receipts.Count}");

        // put back (v3): one column of three soaps; three taken, one put back from the basket, one at the shelf
        L3.DefineItem("tea", "tea", 60);
        L3.DefineSlot("A/col", "shop.A", "soap", "p.col", 3);
        L3.DefineSlot("A/tea", "shop.A", "tea", "p.tea", 2);
        Check("column starts full", L3.SlotOf("A/col").count == 3 && L3.SlotOf("A/col").capacity == 3, "");
        L3.EnterShop("shop.A");
        long card3 = L3.D.card;
        int inv3 = L3.D.inventory.Count;
        string c1 = L3.TakeFromSlot("col-1", "A/col"), c2 = L3.TakeFromSlot("col-2", "A/col"), c3 = L3.TakeFromSlot("col-3", "A/col");
        string c4 = L3.TakeFromSlot("col-4", "A/col");
        Check("three taken one at a time, then empty", c1.StartsWith("ok:") && c2.StartsWith("ok:") && c3.StartsWith("ok:") && c4 == "refused:empty" &&
              L3.SlotOf("A/col").count == 0 && L3.D.inventory.Count == inv3 + 3, c4);
        L3.TakeFromSlot("tea-1", "A/tea");
        Check("basket 3 soap + 1 tea: 120 + 60 + 9 tax = 189", Due(L3, "shop.A") == 189, $"{Due(L3, "shop.A")}");
        string b1 = L3.ReturnOneOf("back-1", "shop.A", "soap");
        string b1b = L3.ReturnOneOf("back-1", "shop.A", "soap");
        Check("basket put back one: two soaps stay", b1.StartsWith("ok:returned:") && b1b == b1 && L3.SlotOf("A/col").count == 1 &&
              L3.D.inventory.FindAll(o => o.itemId == "soap" && o.status == "unpaid").Count == 2 && Due(L3, "shop.A") == 147, $"{b1} due {Due(L3, "shop.A")}");
        var back = L3.D.lines.Find(l => "ok:returned:" + l.lineId == b1);
        Check("returned line: charge and tax reversed together, kept as Returned", back != null && back.state == ShopLedger.LineState.Returned &&
              !L3.Unpaid("shop.A").Contains(back), back?.state.ToString());
        string s1 = L3.ReturnToSlot("back-2", "A/col");
        Check("shelf put back: same operation, exact column", s1.StartsWith("ok:returned:") && L3.SlotOf("A/col").count == 2 && Due(L3, "shop.A") == 105, s1);
        Check("put back into the wrong column: refused", L3.ReturnToSlot("back-x", "A/soap2") == "refused:nothing to put back", "");
        var L4 = new ShopLedger(dir); L4.Load();
        Check("put backs survive a reload, no duplicate", L4.Snapshot() == L3.Snapshot() && L4.ReturnOneOf("back-1", "shop.A", "soap") == b1 && L4.SlotOf("A/col").count == 2, "");
        string done = L4.ReturnLine("back-again", back.lineId);
        Check("a returned line cannot come back twice", done == "refused:already returned" && L4.SlotOf("A/col").count == 2, done);
        L4.ExitShop("shop.A");
        string ex = L4.ReturnOneOf("back-3", "shop.A", "soap");
        Check("earlier unpaid exits are not returnable", ex == "refused:nothing to put back" && L4.SlotOf("A/col").count == 2, ex);
        L4.EnterShop("shop.A");
        Check("not on a later visit either", L4.ReturnToSlot("back-4", "A/col") == "refused:nothing to put back", "");
        L4.TakeFromSlot("col-5", "A/col");
        L4.Pay("pay-col", "shop.A", ShopLedger.Method.Card);
        var paidLine = L4.D.lines[L4.D.lines.Count - 1];
        Check("paid lines are not returnable", L4.ReturnLine("back-5", paidLine.lineId) == "refused:not this visit" && L4.SlotOf("A/col").count == 1, "");
        Check("a v2 one-unit slot reads as count 0/1", L4.SlotOf("A/soap1").capacity == 1 || L4.SlotOf("A/soap1").capacity == 0, "");
        try { Directory.Delete(dir, true); } catch { }
        yield break;
    }

    static long Due(ShopLedger l, string shop) { long d = 0; foreach (var x in l.Unpaid(shop)) d += x.Total; return d; }

    // ------------------------------------------------------------------ scene helpers

    ShopTarget T(string idEnd) => Array.Find(game.Targets, t => t.targetId.EndsWith(idEnd));
    ReachInteractor R => game.interactor;

    float Ground(Vector3 at)
    {
        float best = float.NegativeInfinity;                     // RaycastAll is unordered: the highest surface is the floor
        foreach (var h in Physics.RaycastAll(at + Vector3.up * 1.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(game.player) && h.point.y > best) best = h.point.y;
        return float.IsNegativeInfinity(best) ? at.y : best;
    }

    void Place(Vector3 feet, Vector3 lookAt)
    {
        var cc = game.player.GetComponent<CharacterController>();
        cc.enabled = false;
        game.player.position = new Vector3(feet.x, Ground(feet) + 0.02f, feet.z);
        cc.enabled = true;
        Physics.SyncTransforms();
        Vector3 d = lookAt - (game.player.position + Vector3.up * game.eye.localPosition.y);
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        controller.SetLook(yaw, pitch);
        R.ResetStillness();
    }

    /// <summary>Lets a few frames pass standing still, then reads the prompt the player would see.</summary>
    IEnumerator Settle()
    {
        controller.ScriptedMove = Vector2.zero;
        float until = Time.time + 0.35f;                         // real stillness time, at any frame rate
        while (Time.time < until) yield return null;
        yield return null;
    }

    string Prompt() => game.UI.PromptText;
    Vector3 Feet() => game.player.position;

    Vector3 Out(ShopTarget t)
    {
        return t.Out;                                            // toward the customer side
    }

    // ------------------------------------------------------------------ scene

    IEnumerator Scene()
    {
        controller.enabled = true;
        var s1 = T("soap_1"); var s2 = T("soap_2"); var s3 = T("soap_3"); var s4 = T("soap_4");
        var ck = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Checkout && t.shopId == game.HomeShopId);
        var closed = Array.Find(game.Targets, t => t.targetId.Contains("closed"));
        var tv = Array.Find(game.Targets, t => t.label == "TV");
        var tiffin = Array.Find(game.Targets, t => t.label.StartsWith("your"));
        Check("targets found", s1 && s2 && s3 && s4 && ck && closed && tv && tiffin, $"{game.Targets.Length} targets");
        Vector3 n = Out(s2);
        Vector3 along = Vector3.Cross(Vector3.up, n).normalized;
        Vector3 c2 = s2.Col.bounds.center;

        // walking down the aisle facing the shelf: no prompt on any frame
        Place(c2 + n * 0.75f - along * 1.0f, c2);
        bool anyPrompt = false;
        controller.ScriptedMove = new Vector2(controller.walkSpeed, 0f);       // strafe along the shelf
        var face = Quaternion.Inverse(game.player.rotation) * along;
        controller.ScriptedMove = new Vector2(face.x, face.z) * controller.walkSpeed;
        for (int i = 0; i < 30; i++) { yield return null; controller.SetLook(controller.Yaw, 20f); if (Prompt().Length > 0) anyPrompt = true; }
        Check("aisle walk shows no prompt", !anyPrompt, R.Reason);

        // stop, face a bar, within reach on the customer side
        Place(c2 + n * 0.75f, c2);
        yield return Settle();
        Check("stopped at soap 2: prompt", Prompt().Contains("Pick up soap · 40 credits") && R.Target == s2, Prompt());
        int inv0 = game.Ledger.D.inventory.Count;
        if (!R.Target) { Check("no target at soap 2", false, R.Reason + " " + Diag(s2)); yield break; }
        string r = game.Use(R.Target, "scene-take-1");
        yield return null;
        Check("one press takes exactly that bar", r.StartsWith("ok:") && game.Ledger.D.inventory.Count == inv0 + 1 && !game.Ledger.SlotOf(s2.targetId).stocked, r);
        Check("its mesh is gone, neighbours stay", !s2.shown[0].enabled && s1.shown[0].enabled && s3.shown[0].enabled, "");
        string again = game.Use(s2, "scene-take-1");
        string held = game.Use(s2, "scene-take-2");
        string ledgerAgain = game.Ledger.TakeFromSlot("scene-take-1", s2.targetId);
        Check("held key / repeat makes nothing", again.StartsWith("refused") && ledgerAgain == r && held.StartsWith("refused") && game.Ledger.D.inventory.Count == inv0 + 1, held);
        yield return Settle();
        Check("empty slot: 'No soap available', E does nothing, R puts back", Prompt().StartsWith("No soap available") && Prompt().Contains("Put back soap") && R.Target == s2 &&
              game.Use(s2, "scene-take-3").StartsWith("refused") && game.Ledger.SlotOf(s2.targetId).count == 0, Prompt());
        Place(c2 + n * 0.75f, s3.Col.bounds.center);
        yield return Settle();
        Check("adjacent stocked slot selectable", R.Target == s3 && Prompt().Contains("Pick up soap"), Prompt());

        // every customer-facing product on the three racks is its own unit
        foreach (var rack in new[] { "staples_rack", "care_rack", "snacks_rack" })
        {
            int nSel = Array.FindAll(game.Targets, t => t.targetId.Contains("/" + rack + "/")).Length;
            Check($"{rack}: front products selectable", nSel >= 60, $"{nSel}");
        }
        var staple = Array.Find(game.Targets, t => t.targetId.Contains("staples_rack/shelf3/"));
        yield return FindStand(staple);
        Check("staples front: prompt names it and its price", R.Target == staple && Prompt().Contains($"Pick up {staple.label} · {staple.price} credits"), Prompt() + " " + R.Reason);
        int invS = game.Ledger.D.inventory.Count, linesS = game.Ledger.D.lines.Count;
        string rs = R.Target == staple ? game.Use(staple, "scene-staple") : "no target";
        yield return null;
        Check("staples front: one unit gone, one in inventory, one line", rs.StartsWith("ok:") && !staple.shown[0].enabled &&
              game.Ledger.D.inventory.Count == invS + 1 && game.Ledger.D.lines.Count == linesS + 1 &&
              game.Ledger.D.lines[game.Ledger.D.lines.Count - 1].itemId == staple.itemId, rs);
        Check("staples front: the same press again makes nothing", game.Use(staple, "scene-staple").StartsWith("ok:") && game.Ledger.D.inventory.Count == invS + 1, "");
        Check("staples: the next pack behind is still on show and selectable", staple.capacity == 1 ||
              (staple.shown[staple.shown.Length - 1].enabled && R.Target == staple && Prompt().Contains("Pick up")), Prompt());
        game.UI.OpenCheckout(KiranaProtoGame.KiranaShop);
        yield return null;
        Check("checkout lists it", game.UI.CheckoutText.Contains(staple.itemName) && game.UI.CheckoutText.Contains("Luma Neem Soap"), game.UI.CheckoutText.Replace("\n", " | "));
        game.UI.CloseCheckout();

        yield return FridgeChecks();
        Check("price tickets on the shelf edges", GetComponent<KiranaProtoSigns>() && GetComponent<KiranaProtoSigns>().Tickets >= 40, $"{GetComponent<KiranaProtoSigns>()?.Tickets}");
        Check("kiosk screen: Review your basket and pay here", GetComponent<KiranaProtoSigns>() && GetComponent<KiranaProtoSigns>().KioskText.Contains("Review your basket"), "");
        Check("kiosk sign present", GameObject.Find("Sign_SelfCheckout"), "");

        // look away, walk away, step back out of reach
        controller.SetLook(controller.Yaw + 70f, 0f);
        yield return Settle();
        Check("look away hides it", Prompt().Length == 0 && R.Target == null, R.Reason);
        Place(c2 + n * 0.75f, s3.Col.bounds.center);
        yield return Settle();
        var f3 = Quaternion.Inverse(game.player.rotation) * (-n);
        controller.ScriptedMove = new Vector2(f3.x, f3.z) * controller.walkSpeed;
        yield return null; yield return null;
        Check("walking hides it at once", Prompt().Length == 0, R.Reason);
        Place(c2 + n * 2.2f, s3.Col.bounds.center);
        yield return Settle();
        Check("out of reach: none", R.Target == null, R.Reason);

        // behind the exterior wall, from the next room, through a closed shutter
        Place(c2 - n * 0.98f, s3.Col.bounds.center);
        yield return Settle();
        Check("behind the exterior wall: unreachable", R.Target == null && Prompt().Length == 0, $"{R.Reason} at {Feet():F2}");
        var c4 = s4.Col.bounds.center;
        Vector3 store = c4 + along * Mathf.Sign(Vector3.Dot(game.shopInside[1].center - c4, along)) * 1.0f;
        Place(store, c4);
        yield return Settle();
        Check("from the next room (store): unreachable", R.Target == null && Prompt().Length == 0, $"{R.Reason} at {Feet():F2} inside {game.InsideShop(Feet())}");
        Vector3 sd = SpawnPoint() - game.shopInside[0].center;
        Vector3 street = Mathf.Abs(sd.x) > Mathf.Abs(sd.z) ? new Vector3(Mathf.Sign(sd.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(sd.z));
        Vector3 cc = closed.Col.bounds.center;
        Place(cc + street * 1.05f, cc);
        yield return Settle();
        Check("through the closed shutter: unreachable", R.Target == null && Prompt().Length == 0, $"{R.Reason} at {Feet():F2}");

        // checkout from the customer side; not from the stair hall behind the wall
        Vector3 kc = ck.Col.bounds.center;
        Vector3 kn = Out(ck);
        yield return FindStand(ck);
        Check("checkout prompt", Prompt().Contains("Use self-checkout") && R.Target == ck, Prompt() + " " + R.Reason + " " + Diag(ck));
        Place(kc - kn * 0.9f, kc);
        yield return Settle();
        Check("checkout not through its wall", R.Target == null, $"{R.Reason} at {Feet():F2}");

        // the household: TV (theft, owner named), tiffin (own: none)
        yield return FindStand(tv);
        Check("TV prompt", Prompt().Contains("Take TV · Patel family's"), Prompt());
        int inc0 = game.Ledger.D.incidents.Count;
        string rt = R.Target ? game.Use(R.Target, "scene-tv") : "no target";
        yield return null;
        Check("TV taken: off its mount, one incident, owner named", rt.StartsWith("ok:theft") && !tv.shown[0].enabled && game.Ledger.D.incidents.Count == inc0 + 1 &&
              game.Ledger.D.incidents[game.Ledger.D.incidents.Count - 1].ownerId.Contains("patel"), rt);
        yield return FindStand(tiffin);
        string rf = R.Target == tiffin ? game.Use(R.Target, "scene-tiffin") : "no target: " + R.Reason;
        Check("own tiffin: no incident", rf == "ok:own" && game.Ledger.D.incidents.Count == inc0 + 1, rf);
        controller.ScriptedMove = Vector2.zero;
    }

    IEnumerator FridgeChecks()
    {
        var door = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Door && !string.IsNullOrEmpty(t.shopId));   // the shop's fridge (a home fridge may exist)
        var drink = Array.Find(game.Targets, t => t.targetId.Contains("/fridge/shelf3/"));
        Check("fridge: door and drinks", door && drink && door.hinge, "");
        if (!door || !drink) yield break;
        if (game.Ledger.DoorOpen(door.targetId)) game.Use(door, "door-reset");
        yield return FindStandAim(drink, door);
        Check("closed glass: aiming at a drink offers the door, not the drink", R.Target == door && Prompt().Contains("Open fridge door"), Prompt() + " " + R.Reason + " " + Diag(drink));
        string od = R.Target == door ? game.Use(door, "door-open") : "no door";
        yield return Settle();
        Check("door opens (state saved)", od == "ok:door" && game.Ledger.DoorOpen(door.targetId), od);
        var dirToDrink = drink.Col.bounds.center - game.eye.position;
        Place(game.player.position, drink.Col.bounds.center);
        yield return Settle();
        if (R.Target != drink) yield return FindStand(drink);
        Check("open: the drink is selectable with its price", R.Target == drink && Prompt().Contains($"· {drink.price} credits"), Prompt() + " " + R.Reason + " " + Diag(drink));
        int inv = game.Ledger.D.inventory.Count;
        string td = R.Target == drink ? game.Use(drink, "drink-take") : "no target";
        yield return Settle();
        Check("drink taken: one unit, gone from the shelf", td.StartsWith("ok:") && game.Ledger.D.inventory.Count == inv + 1 && !drink.shown[0].enabled, td);
        Check("its empty place offers Put back", Prompt().Contains("Put back") && R.Target == drink, Prompt());
        string pb = R.Target == drink ? game.PutBack(drink, "drink-back") : "no target";
        yield return null;
        Check("put back at the fridge: on the shelf again, off the bill", pb.StartsWith("ok:returned") && drink.shown[0].enabled && game.Ledger.D.inventory.Count == inv, pb);
        game.Use(door, "door-close");
        yield return Settle();
        Check("door closes", !game.Ledger.DoorOpen(door.targetId), "");
    }

    /// <summary>Stands where the ray to <paramref name="aim"/> is clear of walls and inside the access box, looking at it,
    /// and stops when <paramref name="want"/> (or the aim itself) is the target.</summary>
    IEnumerator FindStandAim(ShopTarget aim, ShopTarget want)
    {
        Vector3 c = aim.Col.bounds.center;
        foreach (float r in new[] { 0.7f, 0.9f, 1.1f })
            for (int a = 0; a < 360; a += 20)
            {
                Vector3 p = c + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
                p.y = aim.access.min.y + 0.12f;
                if (p.x < aim.access.min.x || p.x > aim.access.max.x || p.z < aim.access.min.z || p.z > aim.access.max.z) continue;
                Place(p, c);
                yield return Settle();
                if (R.Target == want || R.Target == aim) yield break;
            }
    }

    // ------------------------------------------------------------------ a column emptied, put back, and a restart

    ShopTarget RowColumn()                                       // the same column in every process: the first by name
    {
        ShopTarget best = null;
        foreach (var t in game.Targets)
            if (t.targetId.Contains("staples_rack/shelf2/") && t.capacity >= 3 && (!best || string.CompareOrdinal(t.name, best.name) < 0)) best = t;
        return best;
    }

    IEnumerator Row()
    {
        var col = RowColumn();
        Check("a deep staples column", col, "");
        if (!col) yield break;
        yield return FindStand(col);
        Check("stand at it", R.Target == col, R.Reason);
        int n = col.capacity, taken = 0;
        for (int i = 0; i < n + 1; i++)
        {
            string r = R.Target == col ? game.Use(col, "row-" + i) : "no target";
            if (r.StartsWith("ok:")) taken++;
            yield return Settle();
        }
        bool allHidden = Array.TrueForAll(col.shown, x => !x.enabled);
        Check("all units taken, one press each; the column is bare", taken == n && game.Ledger.SlotOf(col.targetId).count == 0 && allHidden, $"{taken}/{n}");
        Check("empty column offers Put back (this visit)", Prompt().Contains("Put back " + col.label), Prompt());
        string pb = game.PutBack(col, "row-back");
        yield return null;
        Check("one put back: the exact column, the back pack on show", pb.StartsWith("ok:returned") && game.Ledger.SlotOf(col.targetId).count == 1 &&
              col.shown[n - 1].enabled && !col.shown[0].enabled, pb);
        game.UI.OpenBasket();
        yield return null;
        Check("basket lists the rest of this visit", game.UI.CheckoutText.Contains("BASKET") && game.UI.CheckoutText.Contains($"×{n - 1}"), game.UI.CheckoutText.Replace("\n", " | "));
        game.UI.CloseCheckout();
        game.Ledger.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator AfterRow()
    {
        var col = RowColumn();
        yield return null;
        var s = game.Ledger.SlotOf(col.targetId);
        int n = col.capacity;
        Check("restart: the column holds 1, shown as 1", s.count == 1 && col.shown[n - 1].enabled && Array.FindAll(col.shown, x => x.enabled).Length == 1, $"{s.count}");
        Check("restart: still inside, the rest on the bill, no duplicate", game.PlayerInside && game.Ledger.Unpaid(KiranaProtoGame.KiranaShop).Count == n - 1 &&
              game.Ledger.D.inventory.Count == n - 1, $"{game.Ledger.Unpaid(KiranaProtoGame.KiranaShop).Count}");
        string again = game.PutBack(col, "row-back");
        Check("restart: the same put back again changes nothing", again.StartsWith("ok:returned") && s.count == 1, again);
    }

    /// <summary>Tries standing places round a target (on its own floor, inside its access box) until one reaches it.</summary>
    IEnumerator FindStand(ShopTarget t)
    {
        Vector3 c = t.Col.bounds.center;
        foreach (float r in new[] { 0.6f, 0.8f, 1.1f, 1.35f })
            for (int a = 0; a < 360; a += 30)
            {
                Vector3 p = c + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
                p.y = t.access.min.y + 0.12f;
                if (Mathf.Abs(Ground(p) - (t.access.min.y + 0.1f)) > 0.15f) continue;
                Place(p, c);
                yield return Settle();
                if (R.Target == t) yield break;
            }
    }

    string Diag(ShopTarget t)
    {
        var e = game.eye;
        var sb = new System.Text.StringBuilder($"eye {e.position:F2} fwd {e.forward:F2} target {t.Col.bounds.center:F2} size {t.Col.bounds.size:F3} trig {t.Col.isTrigger} en {t.Col.enabled} access {t.access.min:F2}-{t.access.max:F2} feet {Feet():F2} hits:");
        foreach (var h in Physics.RaycastAll(e.position, e.forward, 3f, ~0, QueryTriggerInteraction.Collide)) sb.Append($" {h.collider.name}@{h.distance:F2}");
        return sb.ToString();
    }

    Vector3 SpawnPoint()
    {
        var sp = GameObject.Find("KP_Spawn");
        return sp ? sp.transform.position : game.shopInside[0].center + Vector3.back * 5f;
    }

    // ------------------------------------------------------------------ the trip across three restarts

    IEnumerator WalkTo(Vector3 feet, Vector3 look)
    {
        Place(feet, look);
        for (int i = 0; i < 4; i++) yield return null;           // the game's Update sees where the player is
    }

    IEnumerator Pickup()
    {
        var s2 = T("soap_2");
        Vector3 c2 = s2.Col.bounds.center; Vector3 n = Out(s2);
        Check("fresh profile", game.Ledger.D.inventory.Count == 0 && game.Ledger.D.lines.Count == 0, game.Ledger.ProfileFile);
        yield return WalkTo(c2 + n * 0.75f, c2);
        yield return Settle();
        Check("inside: visit started", game.PlayerInside && game.Ledger.D.currentShop == KiranaProtoGame.KiranaShop, "");
        string r = R.Target == s2 ? game.Use(s2, "trip-take") : "no target: " + R.Reason;
        Check("took one soap", r.StartsWith("ok:") && game.Ledger.D.inventory.Count == 1, r);
        game.Ledger.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator AfterPickup()
    {
        var L = game.Ledger; var s2 = T("soap_2");
        yield return null;
        Check("restart: soap in inventory, unpaid", L.D.inventory.Count == 1 && L.D.inventory[0].status == "unpaid", L.D.inventory.Count + "");
        Check("restart: slot still empty, mesh hidden", !L.SlotOf(s2.targetId).stocked && !s2.shown[0].enabled, "");
        Check("restart: one line, this visit, still inside", L.D.lines.Count == 1 && L.D.lines[0].state == ShopLedger.LineState.InShop && game.PlayerInside, $"inside {game.PlayerInside}");
        Check("restart: no second item from the old request", L.TakeFromSlot("trip-take", s2.targetId).StartsWith("ok:") && L.D.inventory.Count == 1, "");
        // walk out with it, then cross the doorway twice more
        Vector3 street = SpawnPoint();
        yield return WalkTo(street, game.shopInside[0].center);
        Check("exit: line now an unpaid exit", L.D.lines[0].state == ShopLedger.LineState.Exited && !game.PlayerInside, L.D.lines[0].state.ToString());
        yield return WalkTo(game.shopInside[0].center, street);
        yield return WalkTo(street, game.shopInside[0].center);
        Check("crossing again adds nothing", L.D.lines.Count == 1 && L.OutstandingExited(KiranaProtoGame.Country) == 42, $"{L.OutstandingExited(KiranaProtoGame.Country)}");
        Check("42 outstanding: one bill, 0 offences", L.OpenBills(KiranaProtoGame.Country).Count == 1 && L.ActiveOffences(KiranaProtoGame.Country) == 0, "");
        L.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator AfterExit()
    {
        var L = game.Ledger;
        yield return null;
        Check("restart: unpaid exit kept, soap still carried", L.D.lines.Count == 1 && L.D.lines[0].state == ShopLedger.LineState.Exited && L.D.inventory.Count == 1, "");
        Check("restart: outside", !game.PlayerInside, "");
        var ck = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Checkout && t.shopId == game.HomeShopId);
        yield return FindStand(ck);
        Check("back inside, prompt at the terminal", R.Target == ck && Prompt().Contains("Use self-checkout"), Prompt() + " " + R.Reason + " " + Diag(ck));
        Check("old goods stay an earlier unpaid exit", L.D.lines[0].state == ShopLedger.LineState.Exited, "");
        game.Use(ck, "trip-open");
        yield return null;
        string txt = game.UI.CheckoutText;
        Check("checkout lists it as earlier unpaid, 40 + 2 = 42", game.UI.CheckoutOpen && txt.Contains("EARLIER") && !txt.Contains("VISIT ") && txt.Contains("SUBTOTAL 40 TAX 2 TOTAL 42"), txt.Replace("\n", " | "));
        long cash = L.D.cash, card = L.D.card;
        game.UI.ChooseMethod(ShopLedger.Method.Cash);
        string p0 = game.UI.Confirm();
        Check("cash 25 < 42: refused, wallet and bill intact", p0 == "refused:insufficient" && L.D.cash == cash && L.D.card == card && L.Unpaid(KiranaProtoGame.KiranaShop).Count == 1, p0);
        game.UI.ChooseMethod(ShopLedger.Method.Card);
        string p1 = game.UI.Confirm();
        Check("card: charged once, receipt", p1.StartsWith("ok:rcpt") && L.D.card == card - 42 && L.D.receipts.Count == 1 && game.UI.CheckoutText.Contains("RECEIPT"), p1);
        game.UI.CloseCheckout();
        Check("paid: no debt, no offence", L.OutstandingExited(KiranaProtoGame.Country) == 0 && L.OpenBills(KiranaProtoGame.Country).Count == 0, "");
        L.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator AfterPayment()
    {
        var L = game.Ledger;
        yield return null;
        Check("restart: soap still mine (paid)", L.D.inventory.Count == 1 && L.D.inventory[0].status == "paid", L.D.inventory.Count > 0 ? L.D.inventory[0].status : "none");
        Check("restart: one receipt, card charged once", L.D.receipts.Count == 1 && L.D.card == 1500 - 42 && L.D.cash == 25, $"card {L.D.card}");
        Check("restart: receipt never reappears as debt", L.Unpaid(KiranaProtoGame.KiranaShop).Count == 0 && L.OutstandingExited(KiranaProtoGame.Country) == 0, "");
        var ck = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Checkout && t.shopId == game.HomeShopId);
        yield return FindStand(ck);
        game.Use(ck, "trip-open-2");
        yield return null;
        Check("checkout: nothing to pay", game.UI.CheckoutText.Contains("EMPTY"), game.UI.CheckoutText.Replace("\n", " | "));
        game.UI.CloseCheckout();
        yield return WalkTo(SpawnPoint(), game.shopInside[0].center);
        Check("leaving with paid goods: no unpaid exit", L.OutstandingExited(KiranaProtoGame.Country) == 0 && L.D.lines[0].state == ShopLedger.LineState.Paid, "");
    }

    // ------------------------------------------------------------------ home storage and the dashboard (his brief 2026-12-11)

    const string HomeDoor = "home.kesar.d01.patel/kitchen_fridge/door";
    const string HomeFridge = "home.kesar.d01.patel/kitchen_fridge";
    ShopTarget Exact(string id) => Array.Find(game.Targets, t => t.targetId == id);

    // ------------------------------------------------------------------ the two-house acceptance test (2026-12-11)
    // Two placed copies of the Patel shop-house (House A, House B), one shared building type. The fridge and the shop of
    // each are found through the building they stand in, never by a fixed name.

    BuildingInstance House(string letter) => Array.Find(FindObjectsByType<BuildingInstance>(FindObjectsSortMode.None), b => b.address.StartsWith("House " + letter));
    ShopTarget In(BuildingInstance b, Predicate<ShopTarget> p) => Array.Find(game.Targets, t => t.GetComponentInParent<BuildingInstance>() == b && p(t));
    ShopTarget FridgeOf(BuildingInstance b) => In(b, t => t.kind == ShopTarget.Kind.Storage && t.targetId.EndsWith("/kitchen_fridge"));
    ShopTarget FridgeDoorOf(BuildingInstance b) => In(b, t => t.kind == ShopTarget.Kind.Door && t.targetId.EndsWith("/kitchen_fridge/door"));

    /// <summary>Opens a home fridge with the real E path (reach decides the target), opens its storage screen, runs the
    /// screen's Store one or Take one, closes the screen and the door. Returns the screen's result.</summary>
    IEnumerator UseFridge(string who, BuildingInstance b, bool store, string itemId, Action<string> done)
    {
        var door = FridgeDoorOf(b); var unit = FridgeOf(b);
        yield return Face(door, 0.8f);
        Check($"{who}: fridge door in reach", R.Target == door, R.Reason + " " + Diag(door));
        if (R.Target == door) game.Use(door, $"open-{who}-{Guid.NewGuid():N}");
        yield return Face(unit, 0.9f);
        Check($"{who}: open fridge in reach", R.Target == unit, R.Reason + " " + Diag(unit));
        if (R.Target == unit) game.Use(unit, $"use-{who}-{Guid.NewGuid():N}");
        Check($"{who}: storage screen open for this fridge", game.UI.Dash.StorageOpen, game.UI.Dash.Text.Replace("\n", " | "));
        string r = itemId == null ? "looked" : store ? game.UI.Dash.StoreOne(itemId) : game.UI.Dash.TakeOne(itemId);
        game.UI.Dash.Close();
        yield return null;
        yield return Face(door, 0.8f);
        if (R.Target != door) { var c = door.Col.bounds.center; yield return WalkTo(unit.access.center, c); yield return Settle(); }
        if (R.Target == door) game.Use(door, $"close-{who}-{Guid.NewGuid():N}");
        done(r);
    }

    IEnumerator TwoHouseStore(bool both)
    {
        var L = game.Ledger;
        var A = House("A"); var B = House("B");
        Check("fresh profile", L.D.inventory.Count == 0 && L.D.receipts.Count == 0, L.ProfileFile);
        Check("two placed Patel houses from one shared type, two permanent ids", A && B && A.type == B.type && A.buildingInstanceId != B.buildingInstanceId,
              $"A {A?.buildingInstanceId} ({A?.address})  B {B?.buildingInstanceId} ({B?.address})");
        var fA = FridgeOf(A); var fB = FridgeOf(B);
        Check("each house's fridge has its own id", fA && fB && fA.targetId.StartsWith(A.buildingInstanceId + "/") && fB.targetId.StartsWith(B.buildingInstanceId + "/"), $"{fA?.targetId}  {fB?.targetId}");
        // buy two drinks at House A's shop (real reach, E on the fridge door and on each drink), pay by card
        var shopDoor = In(A, t => t.kind == ShopTarget.Kind.Door && !string.IsNullOrEmpty(t.shopId) && t.targetId.EndsWith("/fridge/door"));
        yield return Face(shopDoor, 0.8f);
        if (R.Target == shopDoor) game.Use(shopDoor, "open-shop-fridge");
        int took = 0;
        foreach (var d in Array.FindAll(game.Targets, t => t.GetComponentInParent<BuildingInstance>() == A && t.kind == ShopTarget.Kind.ShelfSlot && t.targetId.Contains("/fridge/shelf1/")))
        {
            if (took == 2) break;
            yield return Face(d, 0.7f);
            if (R.Target == d && game.Use(d, "buy-" + d.targetId).StartsWith("ok:")) took++;
        }
        Check("two drinks in the bag", took == 2 && L.Bag().Count == 2, $"{took} {R.Reason}");
        game.UI.OpenCheckout(shopDoor.shopId); game.UI.ChooseMethod(ShopLedger.Method.Card);
        string paid = game.UI.Confirm(); game.UI.CloseCheckout();
        Check("paid at House A's shop", paid.StartsWith("ok:rcpt"), paid);
        string res = null;
        yield return UseFridge("House B", B, true, L.Bag()[0].itemId, r => res = r);
        Check("one drink stored in House B's fridge", res != null && res.StartsWith("ok:store:" + fB.targetId), res);
        if (both)
        {
            yield return UseFridge("House A", A, true, L.Bag()[0].itemId, r => res = r);
            Check("the second drink stored in House A's fridge", res != null && res.StartsWith("ok:store:" + fA.targetId), res);
        }
        int wantA = both ? 1 : 0;
        Check($"before restart: A {wantA}, B 1 (save and shelf)", L.StoredIn(fA.targetId).Count == wantA && L.StoredIn(fB.targetId).Count == 1
              && game.ShownStoredCount(fA.targetId) == wantA && game.ShownStoredCount(fB.targetId) == 1,
              $"saved A {L.StoredIn(fA.targetId).Count} B {L.StoredIn(fB.targetId).Count}; shown A {game.ShownStoredCount(fA.targetId)} B {game.ShownStoredCount(fB.targetId)}; bag {L.Bag().Count}");
        L.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator TwoHouseCheck(bool both)
    {
        var L = game.Ledger;
        yield return null; yield return null;
        var A = House("A"); var B = House("B");
        var fA = FridgeOf(A); var fB = FridgeOf(B);
        Check("after restart: the saved fridges are these two buildings' (ids unchanged, different)",
              A.buildingInstanceId != B.buildingInstanceId && L.StorageOf(fA.targetId) != null && L.StorageOf(fB.targetId) != null && L.D.storage.Count(u => u.unitId.EndsWith("/kitchen_fridge")) == 2,
              string.Join(", ", L.D.storage.Select(u => u.unitId)));
        int wantA = both ? 1 : 0, bagBefore = L.Bag().Count;
        // open A first, then B, as a player would
        string res = null;
        yield return UseFridge("House A", A, false, null, r => res = r);
        Check($"House A opened first: {(both ? "exactly one drink" : "empty")} (save and shelf)", L.StoredIn(fA.targetId).Count == wantA && game.ShownStoredCount(fA.targetId) == wantA,
              $"saved {L.StoredIn(fA.targetId).Count} shown {game.ShownStoredCount(fA.targetId)}");
        yield return UseFridge("House B", B, false, null, r => res = r);
        Check("House B: exactly one drink (save and shelf)", L.StoredIn(fB.targetId).Count == 1 && game.ShownStoredCount(fB.targetId) == 1,
              $"saved {L.StoredIn(fB.targetId).Count} shown {game.ShownStoredCount(fB.targetId)}");
        if (!both)
        {
            var item = L.StoredIn(fB.targetId).FirstOrDefault()?.itemId;
            yield return UseFridge("House B", B, false, item, r => res = r);
            Check("Take one from B: bag +1, B empty, A still empty", res == "ok:bag" && L.Bag().Count == bagBefore + 1 && L.StoredIn(fB.targetId).Count == 0
                  && game.ShownStoredCount(fB.targetId) == 0 && L.StoredIn(fA.targetId).Count == 0 && game.ShownStoredCount(fA.targetId) == 0,
                  $"{res}; bag {bagBefore} -> {L.Bag().Count}; B {L.StoredIn(fB.targetId).Count}; A {L.StoredIn(fA.targetId).Count}");
        }
    }

    /// <summary>Stands in front of a target (its customer side) and lets the real reach checks run.</summary>
    IEnumerator Face(ShopTarget t, float back = 0.75f)
    {
        Vector3 c = t.Col.bounds.center;
        yield return WalkTo(c + t.Out * back, c);
        yield return Settle();
    }

    IEnumerator StorageLogic()
    {
        string dir = Path.Combine(Application.temporaryCachePath, "storage_logic_" + Guid.NewGuid().ToString("N"));
        var L = new ShopLedger(dir);
        KiranaProtoGame.Define(L, game.Targets);
        Check("home fridge defined from the scene", L.StorageOf(HomeFridge) != null && L.StorageOf(HomeFridge).slots == 6, L.StorageOf(HomeFridge)?.slots.ToString());
        var drinkSlot = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.ShelfSlot && t.targetId.Contains("/fridge/shelf1/"));
        var soap = T("soap_1");
        L.TakeFromSlot("a", drinkSlot.targetId); L.TakeFromSlot("b", soap.targetId);
        string inShop = L.StoreOne("c0", HomeFridge, drinkSlot.itemId);
        Check("goods still inside the shop cannot be stored", inShop.StartsWith("refused:still in the shop"), inShop);
        L.ExitShop(KiranaProtoGame.KiranaShop);
        string shut = L.StoreOne("c1", HomeFridge, drinkSlot.itemId);
        Check("closed door refuses and says why", shut.Contains("Open the kitchen fridge first"), shut);
        L.SetDoor(HomeDoor, true);
        Check("door change keeps the in-game time", L.LastDoorChange(HomeDoor) != null && L.LastDoorChange(HomeDoor).open, "");
        string ok = L.StoreOne("c2", HomeFridge, drinkSlot.itemId);
        Check("a drink goes in the fridge, slot 0", ok == "ok:store:" + HomeFridge + "#0" && L.Bag().Count == 1, ok);
        Check("same request twice changes nothing", L.StoreOne("c2", HomeFridge, drinkSlot.itemId) == ok && L.StoredIn(HomeFridge).Count == 1, "");
        var stored = L.StoredIn(HomeFridge)[0];
        Check("stored keeps owner, payment status and shop", stored.status == "unpaid" && stored.shopId == KiranaProtoGame.KiranaShop && stored.owner == ShopLedger.PlayerId, stored.status + " " + stored.shopId);
        string care = L.StoreOne("c3", HomeFridge, soap.itemId);
        Check("soap is not for the fridge, stays in the bag", care.StartsWith("refused:") && L.Bag().Count == 1, care);
        // a TV that cannot fit (a theft, on this throwaway ledger only)
        var tv = Array.Find(game.Targets, t => t.kind == ShopTarget.Kind.Household && t.label == "TV");
        L.TakeFixture("tv", tv.targetId);
        string big = L.StoreOne("c4", HomeFridge, "tv_wall_43");
        Check("the TV does not fit: refused with a reason, stays in the bag", big.Contains("too big") && L.Bag().Exists(o => o.itemId == "tv_wall_43"), big);
        string back = L.TakeOne("c5", HomeFridge, drinkSlot.itemId);
        Check("take one reverses it", back == "ok:bag" && L.StoredIn(HomeFridge).Count == 0 && L.Bag().Count == 3, back);
        Check("a stored item never counts as returnable at the shop", L.Returnable(KiranaProtoGame.KiranaShop).Count == 0, "");
        for (int i = 0; i < 6; i++) { L.TakeFromSlot("f" + i, Array.FindAll(game.Targets, t => t.kind == ShopTarget.Kind.ShelfSlot && t.targetId.Contains("/fridge/shelf"))[i + 1].targetId); }
        L.ExitShop(KiranaProtoGame.KiranaShop);
        int n = 0; foreach (var o in L.Bag().ToArray()) if (L.StoreOne("s" + n++, HomeFridge, o.itemId).StartsWith("ok:")) { }
        string full = L.StoreOne("full", HomeFridge, drinkSlot.itemId);
        Check("six places, then full", L.StoredIn(HomeFridge).Count == 6 && (full.Contains("full") || full.Contains("none in the bag")), full + " stored " + L.StoredIn(HomeFridge).Count);
        var L2 = new ShopLedger(dir); L2.Load();
        Check("reload: same locations and door", L2.StoredIn(HomeFridge).Count == 6 && L2.DoorOpen(HomeDoor), "");
        try { Directory.Delete(dir, true); } catch { }
        yield break;
    }

    IEnumerator StoreTrip()
    {
        var L = game.Ledger;
        Check("fresh profile", L.D.inventory.Count == 0 && L.D.receipts.Count == 0, L.ProfileFile);
        // the shop's drinks fridge: open it, take two of the same drink with E (real reach), pay by card
        var door = Exact(KiranaProtoGame.KiranaShop + "/fridge/door");
        yield return Face(door, 0.8f);
        Check("shop fridge door in reach", R.Target == door, R.Reason + " " + Diag(door));
        if (R.Target == door) game.Use(door, "open-shop-fridge");
        var drinks = Array.FindAll(game.Targets, t => t.kind == ShopTarget.Kind.ShelfSlot && t.targetId.Contains("/fridge/shelf1/"));
        int took = 0;
        foreach (var d in drinks)
        {
            if (took == 2) break;
            yield return Face(d, 0.7f);
            if (R.Target == d && game.Use(d, "buy-" + d.targetId).StartsWith("ok:")) took++;
        }
        Check("two drinks in the bag", took == 2 && L.Bag().Count == 2, took + " " + R.Reason);
        yield return Face(door, 0.8f);
        if (R.Target == door) game.Use(door, "close-shop-fridge");
        game.UI.OpenCheckout(KiranaProtoGame.KiranaShop);
        game.UI.ChooseMethod(ShopLedger.Method.Card);
        string paid = game.UI.Confirm();
        game.UI.CloseCheckout();
        Check("paid by card, one receipt of two lines", paid.StartsWith("ok:rcpt") && L.D.receipts.Count == 1 && L.D.receipts[0].lineIds.Count == 2, paid);
        // home: the kitchen fridge, open, store one, close
        var hdoor = Exact(HomeDoor); var unit = Exact(HomeFridge);
        Check("home fridge in the scene", hdoor && unit, "");
        yield return Face(hdoor, 0.8f);
        Check("home fridge door in reach (closed)", R.Target == hdoor, R.Reason + " " + Diag(hdoor));
        if (R.Target == hdoor) game.Use(hdoor, "open-home");
        yield return Face(unit, 0.9f);
        Check("open fridge: the storage is in reach", R.Target == unit, R.Reason + " " + Diag(unit));
        if (R.Target == unit) game.Use(unit, "use-home");
        Check("storage screen open", game.UI.Dash.StorageOpen && game.UI.Dash.Text.Contains("HEADING HOME FRIDGE."), game.UI.Dash.Text.Replace("\n", " | "));
        string st = game.UI.Dash.StoreOne(L.Bag()[0].itemId);
        game.UI.Dash.Close();
        yield return null;
        Check("stored one: one in the bag, one in the fridge", st.StartsWith("ok:") && L.Bag().Count == 1 && L.StoredIn(HomeFridge).Count == 1, st);
        Check("it shows on the shelf", game.ShownStoredCount(HomeFridge) == 1, game.ShownStoredCount(HomeFridge).ToString());
        // close the door: aim at the swung leaf
        yield return Face(hdoor, 0.8f);
        if (R.Target != hdoor) { var c = hdoor.Col.bounds.center; yield return WalkTo(unit.access.center, c); yield return Settle(); }
        Check("open door in reach", R.Target == hdoor, R.Reason + " " + Diag(hdoor));
        if (R.Target == hdoor) game.Use(hdoor, "close-home");
        Check("door closed, time kept", !L.DoorOpen(HomeDoor) && L.LastDoorChange(HomeDoor) != null && !L.LastDoorChange(HomeDoor).open, "");
        // the dashboard reads the same
        game.UI.Dash.Show(KesarDashboard.View.Overview);
        string ov = game.UI.Dash.Text;
        Check("dashboard overview: profile, wallet, bag 1, stored 1", ov.Contains("PROFILE ") && ov.Contains("WALLET cash 25") && ov.Contains("BAG 1 STORED 1"), ov.Replace("\n", " | "));
        game.UI.Dash.Show(KesarDashboard.View.Bills);
        game.UI.Dash.OpenDetail("bill:" + L.D.receipts[0].receiptId);
        Check("bill detail: shop, items, tax, balance", game.UI.Dash.Text.Contains("LINE ") && game.UI.Dash.Text.Contains("balance 0"), game.UI.Dash.Text.Replace("\n", " | "));
        game.UI.Dash.Close();
        // leave the home (the street), then quit
        yield return WalkTo(SpawnPoint(), SpawnPoint() + Vector3.forward);
        L.SetPose(game.player.position, controller.Yaw, true);
    }

    IEnumerator AfterStore()
    {
        var L = game.Ledger;
        yield return null; yield return null;
        var rc = L.D.receipts.Count == 1 ? L.D.receipts[0] : null;
        Check("after restart: one drink in the bag", L.Bag().Count == 1, L.Bag().Count.ToString());
        Check("after restart: one in the fridge, shown on the shelf", L.StoredIn(HomeFridge).Count == 1 && game.ShownStoredCount(HomeFridge) == 1, game.ShownStoredCount(HomeFridge).ToString());
        Check("after restart: door closed, with its time", !L.DoorOpen(HomeDoor) && L.LastDoorChange(HomeDoor) != null, "");
        Check("after restart: the receipt intact (2 lines, paid)", rc != null && rc.lineIds.Count == 2 && L.D.lines.FindAll(l => l.receiptId == rc.receiptId && l.state == ShopLedger.LineState.Paid).Count == 2, rc?.receiptId);
        var stored = L.StoredIn(HomeFridge).Count == 1 ? L.StoredIn(HomeFridge)[0] : null;
        Check("stored drink is still paid, from the kirana", stored != null && stored.status == "paid" && stored.shopId == KiranaProtoGame.KiranaShop, stored?.status);
        var hdoor = Exact(HomeDoor); var unit = Exact(HomeFridge);
        yield return Face(hdoor, 0.8f);
        if (R.Target == hdoor) game.Use(hdoor, "open-again");
        yield return Face(unit, 0.9f);
        if (R.Target == unit) game.Use(unit, "use-again");
        string back = game.UI.Dash.StorageOpen ? game.UI.Dash.TakeOne(stored?.itemId) : "no screen: " + R.Reason;
        game.UI.Dash.Close();
        yield return null;
        Check("take one: two in the bag, fridge empty, nothing shown", back == "ok:bag" && L.Bag().Count == 2 && L.StoredIn(HomeFridge).Count == 0 && game.ShownStoredCount(HomeFridge) == 0, back);
        Check("receipt unchanged by moving it", L.D.receipts.Count == 1 && L.D.receipts[0].total == rc?.total, "");
        game.UI.Dash.Show(KesarDashboard.View.Inventory);
        Check("dashboard bag lists the two drinks", game.UI.Dash.Text.Contains("x2"), game.UI.Dash.Text.Replace("\n", " | "));
        game.UI.Dash.Close();
    }

    IEnumerator SecondProfile()
    {
        var L = game.Ledger;
        yield return null;
        Check("second profile: its own empty bag and storage", L.Bag().Count == 0 && L.StoredIn(HomeFridge).Count == 0 && L.D.receipts.Count == 0, L.ProfileFile);
        Check("second profile: its own wallet", L.D.cash == 25 && L.D.card == 1500, $"{L.D.cash} {L.D.card}");
        game.UI.Dash.Show(KesarDashboard.View.Overview);
        Check("dashboard names this profile", game.UI.Dash.Text.Contains("PROFILE " + L.D.profileName) && L.D.profileName.Length > 0, L.D.profileName);
        game.UI.Dash.Close();
    }
}
