using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Kesar player dashboard and the home-storage screen, in the shared <see cref="KesarUI"/> style (his brief
/// 2026-12-11). Built around what the player wants to know:
/// - <b>Overview</b>: the active profile, single player or multiplayer, current job, wallet and currency, outstanding
///   bills, the crime-record summary and the current location;
/// - <b>Map</b>, <b>Inventory</b> (the bag), <b>Storage</b> (home), <b>Bills</b> (open one: shop, items, tax, balance)
///   and <b>Crime</b> (open one: what it relates to). Unpaid-shop offences and household theft stay separate kinds.
/// Every value is read live from the <see cref="ShopLedger"/> of the profile shown (each profile is its own file, so one
/// player's money and inventory never mix with another's). A system this build does not have yet says so plainly
/// (no invented numbers). The storage screen (at an open fridge or cupboard) offers Store one and Take one per item.
/// Keys: Tab opens and closes, 1-6 pick a view, arrows move in the bag, Enter opens a bill or crime entry, Esc goes
/// back one step. On touch every one of these is a button. Holds no static state.
/// </summary>
[DefaultExecutionOrder(20)]
public class KesarDashboard : MonoBehaviour
{
    public KiranaProtoGame game;

    public enum View { Overview, Map, Inventory, Storage, Bills, Crime }
    static readonly string[] Names = { "Overview", "Map", "Inventory", "Storage", "Bills", "Crime" };
    static readonly string[] Icons = { "person", "map", "bag", "fridge", "bill", "badge" };

    public bool Open => _root && _root.gameObject.activeSelf;
    public bool StorageOpen => Open && _storageUnit != null;
    public View Current { get; private set; }
    /// <summary>What the open screen shows, as plain lines (the tests and the review log read this).</summary>
    public string Text { get; private set; } = "";
    public string HeadingFinal { get; private set; } = "";

    RectTransform _canvas, _root, _body;
    string _detail;            // a bill's shop id ("bill:<shop>") or a crime entry ("crime:<id>")
    string _storageUnit;       // non-null: the storage screen of this unit
    int _sel;                  // the selected bag square
    string _msg = "";
    ShopLedger L => game.Ledger;

    void Start()
    {
        _canvas = KesarUI.Canvas(transform, "KesarCanvas", 30);
        var bg = KesarUI.Box(_canvas, "Dashboard", KesarUI.Ink, KesarUI.Ink);
        bg.borderPixels = 0f;
        bg.raycastTarget = true;
        _root = bg.rectTransform;
        UIKit.Fill(_root);
        _root.gameObject.SetActive(false);
        L.Changed += _ => { if (Open) Rebuild(); };
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (game.UI && game.UI.CheckoutOpen) return;
        if (kb.tabKey.wasPressedThisFrame) { if (Open && _storageUnit == null) Close(); else if (!Open) Show(View.Overview); }
        if (!Open) return;
        if (kb.escapeKey.wasPressedThisFrame) { Back(); return; }
        if (_storageUnit != null) return;
        for (int i = 0; i < Names.Length; i++)
            if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Show((View)i);
        if (Current == View.Inventory && _detail == null)
        {
            int n = BagGroups().Count;
            int was = _sel;
            if (kb.rightArrowKey.wasPressedThisFrame) _sel++;
            if (kb.leftArrowKey.wasPressedThisFrame) _sel--;
            if (kb.downArrowKey.wasPressedThisFrame) _sel += 4;
            if (kb.upArrowKey.wasPressedThisFrame) _sel -= 4;
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, Mathf.Max(n, 8) - 1));
            if (_sel != was) Rebuild(false);
        }
    }

    // ------------------------------------------------------------------ open, close, back

    public void Show(View v)
    {
        bool fresh = !Open || v != Current || _storageUnit != null;
        Current = v; _detail = null; _storageUnit = null; _msg = "";
        Activate();
        Rebuild(fresh);
    }

    /// <summary>The storage screen of one unit (from the fridge's Use prompt).</summary>
    public void ShowStorage(string unitId)
    {
        _storageUnit = unitId; _detail = null; _msg = "";
        Activate();
        Rebuild(true);
    }

    public void OpenDetail(string key) { _detail = key; Rebuild(true); }

    public void Back()
    {
        if (_detail != null) { _detail = null; Rebuild(false); }
        else Close();
    }

    public void Close()
    {
        if (!_root) return;
        _root.gameObject.SetActive(false);
        _storageUnit = null; _detail = null;
        if (!Application.isBatchMode) Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
        if (game.interactor) game.interactor.ResetStillness();
    }

    void Activate()
    {
        _root.gameObject.SetActive(true);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    // ------------------------------------------------------------------ actions (each one ledger request with a fresh id)

    public string StoreOne(string itemId)
    {
        string r = L.StoreOne(Guid.NewGuid().ToString("N"), _storageUnit, itemId);
        _msg = r.StartsWith("ok:") ? "" : r.Substring(r.IndexOf(':') + 1);
        Rebuild(false);
        return r;
    }

    public string TakeOne(string itemId)
    {
        string r = L.TakeOne(Guid.NewGuid().ToString("N"), _storageUnit, itemId);
        _msg = r.StartsWith("ok:") ? "" : r.Substring(r.IndexOf(':') + 1);
        Rebuild(false);
        return r;
    }

    // ------------------------------------------------------------------ building

    void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

    void Rebuild(bool fresh = false)
    {
        if (!_root) return;
        Clear(_root);
        var sb = new StringBuilder();
        var page = KesarUI.Rect(_root, "Page");
        UIKit.Fill(page, 40, 34, 40, 30);
        UIKit.Column(page, 18f, null);

        // header: heading, place, whose profile, close control
        var head = KesarUI.Rect(page, "Header");
        UIKit.Row(head, 20f, null, TextAnchor.UpperLeft);
        var left = KesarUI.Rect(head, "Left"); UIKit.Column(left, 4f, null); UIKit.Size(left, flexWidth: 1);
        string w1, w2;
        if (_storageUnit != null) { var u = L.StorageOf(_storageUnit); w1 = "HOME"; w2 = (u?.kind ?? "storage").ToUpperInvariant() + "."; }
        else { w1 = "PLAYER"; w2 = Current == View.Overview ? "STATUS." : Names[(int)Current].ToUpperInvariant() + "."; }
        var h = KesarUI.Heading(left, w1, w2);
        HeadingFinal = h.GetComponent<KesarGlitch>().Final;
        if (!fresh) h.GetComponent<KesarGlitch>().seconds = 0f;              // a rebuild for a value change never re-glitches
        KesarUI.Text(left, "Place", game.PlaceName(), KesarUI.Role.Body);
        sb.AppendLine("HEADING " + HeadingFinal).AppendLine("PLACE " + game.PlaceName());
        var right = KesarUI.Rect(head, "Right"); UIKit.Column(right, 6f, null, TextAnchor.UpperRight);
        KesarUI.Text(right, "Profile", $"Profile: <b>{L.D.profileName}</b>", KesarUI.Role.Small).alignment = TextAlignmentOptions.Right;
        KesarUI.Button(right, "Close", _detail != null ? "Back" : "Resume", "Esc", Back);
        sb.AppendLine("PROFILE " + L.D.profileName);

        if (_storageUnit == null)
        {
            var tabs = KesarUI.Rect(page, "Tabs");
            UIKit.Row(tabs, 10f, null, TextAnchor.MiddleLeft);
            for (int i = 0; i < Names.Length; i++)
            {
                int k = i;
                var b = KesarUI.Button(tabs, "Tab_" + Names[i], Names[i], (i + 1).ToString(), () => Show((View)k), i == (int)Current);
                if (i == (int)Current) { var f = b.GetComponent<FlatRect>(); f.borderColor = KesarUI.Mint; f.borderPixels = 5f; Destroy(b.GetComponent<KesarSelect>()); }
            }
        }

        _body = KesarUI.Rect(page, "Body");
        UIKit.Size(_body, flexHeight: 1, flexWidth: 1);
        if (_storageUnit != null) StorageScreen(sb);
        else if (_detail != null && _detail.StartsWith("bill:")) BillDetail(_detail.Substring(5), sb);
        else if (_detail != null && _detail.StartsWith("crime:")) CrimeDetail(_detail.Substring(6), sb);
        else
            switch (Current)
            {
                case View.Overview: Overview(sb); break;
                case View.Map: Map(sb); break;
                case View.Inventory: Inventory(sb); break;
                case View.Storage: StorageView(sb); break;
                case View.Bills: Bills(sb); break;
                case View.Crime: Crime(sb); break;
            }
        Text = sb.ToString();
    }

    RectTransform Columns(out RectTransform a, out RectTransform b, float split = 0.52f)
    {
        UIKit.Row(_body, 26f, null, TextAnchor.UpperLeft).childForceExpandHeight = true;
        a = Card(_body, "A"); UIKit.Size(a, flexWidth: split * 10);
        b = KesarUI.Rect(_body, "B"); UIKit.Column(b, 22f, null); UIKit.Size(b, flexWidth: (1 - split) * 10);
        return _body;
    }

    RectTransform Card(Transform parent, string name)
    {
        var c = KesarUI.Box(parent, name);
        UIKit.Column(c, 10f, new RectOffset(28, 28, 22, 22));
        return c.rectTransform;
    }

    // ------------------------------------------------------------------ views

    long Outstanding(out int shops)
    {
        long sum = 0; var seen = new HashSet<string>();
        foreach (var l in L.D.lines)
            if (l.state == ShopLedger.LineState.Exited || l.state == ShopLedger.LineState.InShop) { sum += l.Total; seen.Add(l.shopId); }
        shops = seen.Count;
        return sum;
    }

    string Cur => L.Currency(KiranaProtoGame.Country);

    void Overview(StringBuilder sb)
    {
        Columns(out var a, out var b);
        var who = KesarUI.Section(a, "Who", "person", "Player");
        KesarUI.Pair(who, "Profile", L.D.profileName);
        KesarUI.Pair(who, "Session", "Single player (offline)");
        KesarUI.Pair(who, "Job", "None: jobs are not in this build", KesarUI.Muted);
        KesarUI.Pair(who, "Location", game.PlaceName());
        KesarUI.Pair(who, "Time", ShopLedger.ClockText(L.D.gameMinutes));
        sb.AppendLine($"SESSION single JOB unavailable TIME {ShopLedger.ClockText(L.D.gameMinutes)}");
        int bagN = L.Bag().Count, stored = L.D.inventory.Count - bagN;
        KesarUI.Pair(who, "Bag", $"{bagN} item(s)");
        KesarUI.Pair(who, "Home storage", $"{stored} item(s)");
        sb.AppendLine($"BAG {bagN} STORED {stored}");

        var wal = Card(b, "Wallet");
        var ws = KesarUI.Section(wal, "W", "coins", "Wallet");
        KesarUI.Pair(ws, "Cash (carried)", L.D.cash.ToString("N0"));
        KesarUI.Pair(ws, "Bank (card)", L.D.card.ToString("N0"));
        KesarUI.Text(ws, "Cur", $"Currency: {Cur} (provisional name)", KesarUI.Role.Small);
        sb.AppendLine($"WALLET cash {L.D.cash} bank {L.D.card} {Cur}");

        var bills = Card(b, "BillsCard");
        var bs = KesarUI.Section(bills, "Bi", "bill", "Unpaid bills");
        long due = Outstanding(out int shops);
        if (due > 0) KesarUI.Pair(bs, $"Outstanding at {shops} shop(s)", $"{due:N0} credits", KesarUI.Amber);
        else KesarUI.Text(bs, "None", "No unpaid bills.", KesarUI.Role.Body);
        sb.AppendLine($"BILLS outstanding {due} shops {shops}");

        var cr = Card(b, "CrimeCard");
        var cs = KesarUI.Section(cr, "Cr", "badge", "Crime record");
        string c = KiranaProtoGame.Country;
        long off = L.ActiveOffences(c);
        KesarUI.Pair(cs, "Unpaid-shop offences", off.ToString(), off > 0 ? KesarUI.Alarm : (Color?)null);
        KesarUI.Pair(cs, "Household theft incidents", L.D.incidents.Count.ToString(), L.D.incidents.Count > 0 ? KesarUI.Alarm : (Color?)null);
        sb.AppendLine($"CRIME offences {off} theft {L.D.incidents.Count}");
    }

    void Map(StringBuilder sb)
    {
        var a = Card(_body, "Map");
        UIKit.Fill(a);
        var s = KesarUI.Section(a, "M", "map", "World map");
        KesarUI.Text(s, "Un", "The world map is not in this build yet. Places in this test street:", KesarUI.Role.Body, KesarUI.Muted);
        string here = game.PlaceName();
        foreach (var place in new[] { "Kesar / Bazaar Row / Kesar Kirana", "Kesar / Bazaar Row / Closed shop (to let)", "Kesar / Bazaar Row / Patel family home", "Kesar / Bazaar Row" })
        {
            bool at = here == place;
            KesarUI.Pair(s, (at ? "> " : "  ") + place, at ? "You are here" : "", at ? KesarUI.Mint : (Color?)null);
        }
        sb.AppendLine("MAP unavailable; places listed; here " + here);
    }

    struct Group { public string itemId; public int count; public List<ShopLedger.Owned> units; }

    List<Group> BagGroups()
    {
        var res = new List<Group>();
        foreach (var o in L.Bag())
        {
            int i = res.FindIndex(g => g.itemId == o.itemId);
            if (i < 0) res.Add(new Group { itemId = o.itemId, count = 1, units = new List<ShopLedger.Owned> { o } });
            else { var g = res[i]; g.count++; g.units.Add(o); res[i] = g; }
        }
        return res;
    }

    string StatusWords(ShopLedger.Owned o)
    {
        switch (o.status)
        {
            case "paid": return "Paid";
            case "unpaid": return "Unpaid";
            case "own": return "Yours";
            case "stolen": return "Taken from " + (o.owner ?? "a household").Replace("resident.kesar.d01.", "").Replace('_', ' ');
            default: return o.status;
        }
    }

    void Inventory(StringBuilder sb)
    {
        Columns(out var a, out var b, 0.6f);
        var s = KesarUI.Section(a, "Bag", "bag", "Bag");
        var groups = BagGroups();
        var grid = KesarUI.Rect(s, "Grid");
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(130, 130); gl.spacing = new Vector2(16, 16); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
        UIKit.Size(grid, height: 130 * 2 + 16);
        int cells = Mathf.Max(8, groups.Count);
        for (int i = 0; i < cells; i++)
        {
            int k = i;
            if (i < groups.Count) KesarUI.Slot(grid, "Slot" + i, groups[i].itemId, groups[i].count, i == _sel, () => { _sel = k; Rebuild(false); }, 130);
            else KesarUI.Slot(grid, "Slot" + i, null, 0, i == _sel, () => { _sel = k; Rebuild(false); }, 130);
        }
        foreach (var g in groups) sb.AppendLine($"BAG {L.ItemOf(g.itemId)?.name ?? g.itemId} x{g.count}");
        if (groups.Count == 0) sb.AppendLine("BAG empty");
        KesarUI.Rule(s);
        if (_sel < groups.Count)
        {
            var g = groups[_sel];
            var row = KesarUI.Rect(s, "Selected"); UIKit.Row(row, 18f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(row, "Big", KesarSprites.ForItem(g.itemId), 96);
            var col = KesarUI.Rect(row, "Words"); UIKit.Column(col, 2f, null);
            KesarUI.Text(col, "Name", L.ItemOf(g.itemId)?.name ?? g.itemId, KesarUI.Role.Head);
            KesarUI.Text(col, "N", $"{g.count} in bag", KesarUI.Role.Body);
        }
        else KesarUI.Text(s, "Empty", groups.Count == 0 ? "Your bag is empty." : "Empty square.", KesarUI.Role.Body, KesarUI.Muted);

        var d = Card(b, "Detail");
        var ds = KesarUI.Section(d, "D", "bill", "Item record");
        if (_sel < groups.Count)
        {
            foreach (var o in groups[_sel].units)
            {
                bool owed = o.status == "unpaid";
                var line = string.IsNullOrEmpty(o.lineId) ? null : L.D.lines.Find(x => x.lineId == o.lineId);
                string from = string.IsNullOrEmpty(o.shopId) ? (o.fromPlace ?? "") : (L.ShopOf(o.shopId)?.name ?? o.shopId);
                KesarUI.Pair(ds, $"From {from}", owed ? "Unpaid" : StatusWords(o), owed ? KesarUI.Amber : (o.status == "stolen" ? KesarUI.Alarm : (Color?)null), KesarUI.Role.Small);
                if (line != null && !string.IsNullOrEmpty(line.receiptId)) KesarUI.Text(ds, "Rc", "Receipt " + line.receiptId, KesarUI.Role.Small);
                sb.AppendLine($"UNIT {o.itemId} status {o.status} shop {o.shopId} receipt {line?.receiptId}");
            }
        }
        else KesarUI.Text(ds, "No", "Select an item to see where it came from and whether it is paid.", KesarUI.Role.Small);
    }

    void StorageView(StringBuilder sb)
    {
        var a = Card(_body, "Storage"); UIKit.Fill(a);
        var s = KesarUI.Section(a, "S", "fridge", "Home storage");
        if (L.D.storage.Count == 0) { KesarUI.Text(s, "None", "No home storage in this build.", KesarUI.Role.Body, KesarUI.Muted); sb.AppendLine("STORAGE none"); return; }
        foreach (var u in L.D.storage)
        {
            var row = KesarUI.Rect(s, "Unit"); UIKit.Row(row, 16f, null, TextAnchor.UpperLeft);
            KesarUI.Sprite(row, "Ic", KesarSprites.Get(u.kind == "fridge" ? "fridge" : "box"), 56);
            var col = KesarUI.Rect(row, "C"); UIKit.Column(col, 4f, null); UIKit.Size(col, flexWidth: 1);
            var stored = L.StoredIn(u.unitId);
            KesarUI.Text(col, "Name", $"{Cap(u.name)}  ·  {stored.Count}/{u.slots} used", KesarUI.Role.Body);
            var ev = string.IsNullOrEmpty(u.doorId) ? null : L.LastDoorChange(u.doorId);
            string door = string.IsNullOrEmpty(u.doorId) ? "" : (L.DoorOpen(u.doorId) ? "Door open" : "Door closed") + (ev != null ? $" since {ShopLedger.ClockText(ev.gameMinute)}" : "");
            if (door.Length > 0) KesarUI.Text(col, "Door", door, KesarUI.Role.Small);
            var counts = new Dictionary<string, int>();
            foreach (var o in stored) counts[o.itemId] = counts.TryGetValue(o.itemId, out var n) ? n + 1 : 1;
            if (counts.Count == 0) KesarUI.Text(col, "E", "Empty.", KesarUI.Role.Small);
            foreach (var kv in counts)
            {
                var it = KesarUI.Rect(col, "It"); UIKit.Row(it, 10f, null, TextAnchor.MiddleLeft);
                KesarUI.Sprite(it, "S", KesarSprites.ForItem(kv.Key), 36);
                KesarUI.Text(it, "T", $"{L.ItemOf(kv.Key)?.name ?? kv.Key} × {kv.Value}", KesarUI.Role.Body);
            }
            sb.AppendLine($"UNIT {u.unitId} {stored.Count}/{u.slots} {door}");
            foreach (var kv in counts) sb.AppendLine($"STORED {L.ItemOf(kv.Key)?.name} x{kv.Value}");
        }
        KesarUI.Text(s, "How", "Store and take at the fridge itself: open its door and use it.", KesarUI.Role.Small);
    }

    static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    void Bills(StringBuilder sb)
    {
        var a = Card(_body, "Bills"); UIKit.Fill(a);
        var s = KesarUI.Section(a, "B", "bill", "Bills and receipts");
        bool any = false;
        foreach (var shop in L.D.shops)
        {
            var due = L.Unpaid(shop.shopId);
            if (due.Count == 0) continue;
            any = true;
            long t = 0; bool exited = false; foreach (var l in due) { t += l.Total; exited |= l.state == ShopLedger.LineState.Exited; }
            string id = shop.shopId;
            var row = KesarUI.Rect(s, "Bill"); UIKit.Row(row, 14f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(row, "I", KesarSprites.Get("shop"), 44);
            KesarUI.Text(row, "N", $"{shop.name} · {(exited ? "unpaid, taken out" : "in your basket")}", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
            KesarUI.Text(row, "V", $"Unpaid {t:N0} credits", KesarUI.Role.Body, KesarUI.Amber).alignment = TextAlignmentOptions.Right;
            KesarUI.Button(row, "Open", "Open", "", () => OpenDetail("bill:" + id));
            sb.AppendLine($"BILL {shop.name} unpaid {t}");
        }
        foreach (var r in L.D.receipts)
        {
            any = true;
            string id = r.receiptId;
            var row = KesarUI.Rect(s, "Receipt"); UIKit.Row(row, 14f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(row, "I", KesarSprites.Get("bill"), 44);
            KesarUI.Text(row, "N", $"{L.ShopOf(r.shopId)?.name} · receipt {r.receiptId}", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
            KesarUI.Text(row, "V", $"Paid {r.total:N0} by {r.method}", KesarUI.Role.Body).alignment = TextAlignmentOptions.Right;
            KesarUI.Button(row, "Open", "Open", "", () => OpenDetail("bill:" + id));
            sb.AppendLine($"RECEIPT {r.receiptId} {r.total} {r.method}");
        }
        if (!any) { KesarUI.Text(s, "None", "No bills or receipts yet.", KesarUI.Role.Body, KesarUI.Muted); sb.AppendLine("BILLS none"); }
    }

    void BillDetail(string key, StringBuilder sb)
    {
        var a = Card(_body, "BillDetail"); UIKit.Fill(a);
        var receipt = L.D.receipts.Find(r => r.receiptId == key);
        string shopId = receipt != null ? receipt.shopId : key;
        var shop = L.ShopOf(shopId);
        var country = L.CountryOf(shop?.country ?? KiranaProtoGame.Country);
        var lines = receipt != null ? L.D.lines.FindAll(l => l.receiptId == receipt.receiptId) : L.Unpaid(shopId);
        var s = KesarUI.Section(a, "B", "shop", receipt != null ? $"Receipt {receipt.receiptId}" : "Unpaid bill");
        KesarUI.Pair(s, "Shop", shop?.name ?? shopId);
        var qty = new Dictionary<string, int>(); var order = new List<string>(); var unit = new Dictionary<string, long>();
        long sub = 0, tax = 0;
        foreach (var l in lines)
        {
            if (!qty.ContainsKey(l.itemId)) { qty[l.itemId] = 0; order.Add(l.itemId); unit[l.itemId] = l.unit; }
            qty[l.itemId]++; sub += l.unit; tax += l.tax;
        }
        foreach (var id in order)
        {
            KesarUI.Pair(s, $"{L.ItemOf(id)?.name ?? id}  × {qty[id]}  @ {unit[id]}", (qty[id] * unit[id]).ToString("N0"), null, KesarUI.Role.Small);
            sb.AppendLine($"LINE {L.ItemOf(id)?.name} x{qty[id]} {qty[id] * unit[id]}");
        }
        KesarUI.Rule(s);
        KesarUI.Pair(s, "Subtotal", sub.ToString("N0"));
        KesarUI.Pair(s, $"{country?.taxName} {country?.taxBasisPoints / 100f:0.#}%", tax.ToString("N0"));
        if (receipt != null)
        {
            KesarUI.Pair(s, $"Paid by {receipt.method}", $"{receipt.total:N0} credits");
            KesarUI.Pair(s, "Balance", "0 (settled)");
            sb.AppendLine($"DETAIL receipt {receipt.receiptId} sub {sub} tax {tax} total {receipt.total} balance 0");
        }
        else
        {
            KesarUI.Pair(s, "Balance, unpaid", $"{sub + tax:N0} credits", KesarUI.Amber);
            KesarUI.Text(s, "Pay", "Pay at the shop's self-checkout. Paying settles this bill only, never other debts or thefts.", KesarUI.Role.Small);
            sb.AppendLine($"DETAIL unpaid {shop?.name} sub {sub} tax {tax} balance {sub + tax}");
        }
    }

    void Crime(StringBuilder sb)
    {
        var a = Card(_body, "Crime"); UIKit.Fill(a);
        var s = KesarUI.Section(a, "C", "badge", "Crime record");
        string c = KiranaProtoGame.Country;
        KesarUI.Text(s, "Kinds", "Two separate kinds: unpaid-shop offences (goods taken out of a shop unpaid) and household theft (taking a resident's belongings).", KesarUI.Role.Small);
        var bills = L.OpenBills(c);
        long off = L.ActiveOffences(c);
        var r1 = KesarUI.Rect(s, "ShopOff"); UIKit.Row(r1, 14f, null, TextAnchor.MiddleLeft);
        KesarUI.Sprite(r1, "I", KesarSprites.Get("shop"), 44);
        KesarUI.Text(r1, "N", $"Unpaid-shop offences: {off}  ·  {bills.Count} shop bill(s) taken out unpaid", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
        KesarUI.Button(r1, "Open", "Open", "", () => OpenDetail("crime:shop"));
        sb.AppendLine($"CRIME shop offences {off} bills {bills.Count}");
        foreach (var i in L.D.incidents)
        {
            string id = i.incidentId;
            var r = KesarUI.Rect(s, "Theft"); UIKit.Row(r, 14f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(r, "I", KesarSprites.ForItem(i.itemId), 44);
            KesarUI.Text(r, "N", $"Household theft · {L.ItemOf(i.itemId)?.name} · {i.incidentId}", KesarUI.Role.Body, KesarUI.Alarm).GetComponent<LayoutElement>().flexibleWidth = 1;
            KesarUI.Button(r, "Open", "Open", "", () => OpenDetail("crime:" + id));
            sb.AppendLine($"CRIME theft {i.incidentId} {i.itemId}");
        }
        if (L.D.incidents.Count == 0) KesarUI.Text(s, "NoTheft", "No household theft recorded.", KesarUI.Role.Small);
    }

    void CrimeDetail(string id, StringBuilder sb)
    {
        var a = Card(_body, "CrimeDetail"); UIKit.Fill(a);
        string c = KiranaProtoGame.Country;
        if (id == "shop")
        {
            var s = KesarUI.Section(a, "C", "shop", "Unpaid-shop offences");
            KesarUI.Text(s, "Rule", "One offence for each full 1,000 credits taken out of shops unpaid in this country. Goods still inside a shop never count. Paying a bill recalculates at once.", KesarUI.Role.Small);
            KesarUI.Pair(s, "Outstanding from unpaid exits", $"{L.OutstandingExited(c):N0} credits", L.OutstandingExited(c) > 0 ? KesarUI.Amber : (Color?)null);
            KesarUI.Pair(s, "Offences now", L.ActiveOffences(c).ToString());
            foreach (var shopId in L.OpenBills(c))
            {
                string sid = shopId;
                long t = 0; foreach (var l in L.LinesOf(shopId, ShopLedger.LineState.Exited)) t += l.Total;
                var r = KesarUI.Rect(s, "Rel"); UIKit.Row(r, 12f, null, TextAnchor.MiddleLeft);
                KesarUI.Text(r, "N", $"Relates to: {L.ShopOf(shopId)?.name} bill, unpaid {t:N0}", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
                KesarUI.Button(r, "Bill", "Open bill", "", () => OpenDetail("bill:" + sid));
                sb.AppendLine($"RELATES bill {shopId} {t}");
            }
            sb.AppendLine($"DETAIL shop offences {L.ActiveOffences(c)}");
            return;
        }
        var i = L.D.incidents.Find(x => x.incidentId == id);
        var hs = KesarUI.Section(a, "H", "badge", "Household theft");
        if (i == null) { KesarUI.Text(hs, "Gone", "This entry no longer exists.", KesarUI.Role.Body); return; }
        KesarUI.Pair(hs, "Item", L.ItemOf(i.itemId)?.name ?? i.itemId);
        KesarUI.Pair(hs, "Belongs to", i.ownerId.Replace("resident.kesar.d01.", "").Replace('_', ' '));
        KesarUI.Pair(hs, "Place", i.placeId);
        KesarUI.Pair(hs, "Record", i.incidentId);
        var held = L.D.inventory.Find(o => o.pickupId == i.pickupId);
        KesarUI.Pair(hs, "Where it is now", held == null ? "Not held" : string.IsNullOrEmpty(held.location) ? "In your bag" : "In " + (L.StorageOf(ShopLedger.UnitOfLocation(held.location))?.name ?? "storage"));
        KesarUI.Text(hs, "Sep", "Household theft is its own record: paying a shop never settles it.", KesarUI.Role.Small);
        sb.AppendLine($"DETAIL theft {i.incidentId} {i.itemId} owner {i.ownerId}");
    }

    // ------------------------------------------------------------------ the storage screen (at the unit)

    void StorageScreen(StringBuilder sb)
    {
        var u = L.StorageOf(_storageUnit);
        Columns(out var a, out var b, 0.5f);
        var bs = KesarUI.Section(a, "Bag", "bag", "Bag");
        var groups = BagGroups();
        if (groups.Count == 0) KesarUI.Text(bs, "E", "Your bag is empty.", KesarUI.Role.Body, KesarUI.Muted);
        foreach (var g in groups)
        {
            string id = g.itemId;
            var row = KesarUI.Rect(bs, "Item"); UIKit.Row(row, 12f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(row, "S", KesarSprites.ForItem(id), 44);
            KesarUI.Text(row, "N", $"{L.ItemOf(id)?.name ?? id} × {g.count}", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
            string why = L.WhyNotStore(_storageUnit, id);
            var btn = KesarUI.Button(row, "StoreOne", "Store one", "", () => StoreOne(id));
            if (why.Length > 0 && !why.StartsWith("Open")) btn.GetComponentInChildren<TextMeshProUGUI>().color = KesarUI.Muted;   // still pressable: the reason is shown
            sb.AppendLine($"BAG {L.ItemOf(id)?.name} x{g.count}{(why.Length > 0 ? " (" + why + ")" : "")}");
        }
        var card = Card(b, "Unit");
        var us = KesarUI.Section(card, "U", u?.kind == "fridge" ? "fridge" : "box", Cap(u?.name ?? "storage"));
        var stored = L.StoredIn(_storageUnit);
        KesarUI.Text(us, "Used", $"{stored.Count} of {u?.slots} places used · takes {string.Join(", ", u?.accepts ?? new List<string>())}", KesarUI.Role.Small);
        var counts = new Dictionary<string, int>(); var order = new List<string>();
        foreach (var o in stored) { if (!counts.ContainsKey(o.itemId)) { counts[o.itemId] = 0; order.Add(o.itemId); } counts[o.itemId]++; }
        if (order.Count == 0) KesarUI.Text(us, "E", "Empty.", KesarUI.Role.Body, KesarUI.Muted);
        foreach (var id in order)
        {
            string iid = id;
            var row = KesarUI.Rect(us, "Item"); UIKit.Row(row, 12f, null, TextAnchor.MiddleLeft);
            KesarUI.Sprite(row, "S", KesarSprites.ForItem(id), 44);
            KesarUI.Text(row, "N", $"{L.ItemOf(id)?.name ?? id} × {counts[id]}", KesarUI.Role.Body).GetComponent<LayoutElement>().flexibleWidth = 1;
            KesarUI.Button(row, "TakeOne", "Take one", "", () => TakeOne(iid));
            sb.AppendLine($"STORED {L.ItemOf(id)?.name} x{counts[id]}");
        }
        if (_msg.Length > 0)
        {
            var m = Card(b, "Message");
            KesarUI.Text(m, "T", "Not stored: " + _msg, KesarUI.Role.Body, KesarUI.Alarm);
            sb.AppendLine("MESSAGE " + _msg);
        }
        KesarUI.Text(b, "Hint", "Items keep their owner, payment and receipt wherever they are kept.", KesarUI.Role.Small);
    }
}
