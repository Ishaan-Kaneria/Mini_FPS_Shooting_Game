using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The Kesar kirana prototype's rules on the scene (his brief 2026-12-09): owns the <see cref="ShopLedger"/>, keeps every
/// <see cref="ShopTarget"/>'s mesh in step with it, turns an Interact press on the current <see cref="ReachInteractor"/>
/// target into one ledger request, and tracks the shop's inside (the VOL_shop boxes) to start a visit and to record an
/// unpaid exit. Profile folder: <c>-kpProfile &lt;dir&gt;</c>, else persistentDataPath/KiranaProto (the launcher gives the
/// build its own HOME, so nothing of the real game is shared). Built only by FPSKitKiranaProto; holds no static state.
/// </summary>
public class KiranaProtoGame : MonoBehaviour
{
    public const string Country = "sura";
    public const string KiranaShop = "shop.kesar.d01.kirana";
    public const string ClosedShop = "shop.kesar.d02.closed";

    [Tooltip("The kirana's inside: shop, store, shop WC (world boxes).")]
    public Bounds[] shopInside;
    public string shopInsideId = KiranaShop;
    [Tooltip("v4 (several shops): the shop each shopInside box belongs to, same order; empty: all are the kirana's.")]
    public string[] shopInsideIds = new string[0];
    [Tooltip("v4: more shops on the same ledger (id and display name, same order), each with its own bill.")]
    public string[] extraShopIds = new string[0], extraShopNames = new string[0];
    /// <summary>The kirana's own id (shopInsideId follows the player into whichever shop they are in).</summary>
    public string HomeShopId { get; private set; } = KiranaShop;
    public ReachInteractor interactor;
    public Transform player;
    public Transform eye;
    [Tooltip("This test scene's own profile folder under the save folder; empty: KiranaProto (or -kpProfile). Scenes with different shelves never share one.")]
    public string profileSubfolder = "";
    [Tooltip("Movement component disabled while the checkout screen is open.")]
    public Behaviour movement;

    public ShopLedger Ledger { get; private set; }
    public ShopTarget[] Targets { get; private set; }
    public bool PlayerInside { get; private set; }
    public KiranaProtoUI UI { get; private set; }
    public string LastResult { get; private set; } = "";

    float _poseTimer;
    bool _started;

    public static string ProfileFolder()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-kpProfile");
        if (i >= 0 && i + 1 < a.Length) return a[i + 1];
        return Path.Combine(Application.persistentDataPath, "KiranaProto");
    }

    /// <summary>The test profile's display name: <c>-kpName</c>, else the profile folder's name.</summary>
    public static string ProfileName()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-kpName");
        if (i >= 0 && i + 1 < a.Length) return a[i + 1];
        return new DirectoryInfo(ProfileFolder()).Name;
    }

    void Awake()
    {
        Targets = FindObjectsByType<ShopTarget>(FindObjectsInactive.Exclude);
        LocalizeIds(Targets);
        AddPlacedShops();
        Ledger = new ShopLedger(string.IsNullOrEmpty(profileSubfolder) ? ProfileFolder() : Path.Combine(Application.persistentDataPath, profileSubfolder));
        bool loaded = Ledger.Load();
        HomeShopId = shopInsideId;
        for (int i = 0; i < extraShopIds.Length; i++)
            Ledger.DefineShop(extraShopIds[i], i < extraShopNames.Length ? extraShopNames[i] : extraShopIds[i], Country);
        Define(Ledger, Targets);
        if (string.IsNullOrEmpty(Ledger.D.profileName)) Ledger.D.profileName = ProfileName();
        if (!loaded) Ledger.Save();
        Debug.Log($"[Kirana] profile {(loaded ? "loaded" : "new")}: {Ledger.ProfileFile}");
        if (loaded && Ledger.D.hasPose && player)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(Ledger.D.px, Ledger.D.py, Ledger.D.pz);
            player.rotation = Quaternion.Euler(0f, Ledger.D.yaw, 0f);
            if (cc) cc.enabled = true;
        }
        UI = gameObject.AddComponent<KiranaProtoUI>();
        UI.game = this;
        Ledger.Changed += what => { if (!string.IsNullOrEmpty(what)) { Debug.Log("[Kirana] " + what); UI.Toast(what); } SyncShown(); };
    }

    /// <summary>
    /// Ties every target to the building it stands in (his acceptance test, 2026-12-11): inside a placed building
    /// (<see cref="BuildingInstance"/>), a fridge, cupboard, shelf, door or till is identified as
    /// <c>&lt;buildingInstanceId&gt;/&lt;its id in the building type&gt;</c>, and so is the shop it belongs to. Two copies of the same
    /// house therefore never share a fridge, a shelf or a bill; a target outside any placed building keeps its own id (the
    /// single-house prototype and its tests). Idempotent.
    /// </summary>
    public static void LocalizeIds(IEnumerable<ShopTarget> targets)
    {
        foreach (var t in targets)
        {
            var bi = t.GetComponentInParent<BuildingInstance>();
            if (!bi || string.IsNullOrEmpty(bi.buildingInstanceId)) continue;
            string pre = bi.buildingInstanceId + "/";
            if (t.targetId.StartsWith(pre)) continue;                            // already done
            // where the player may stand is stored in world space as authored in the type (its root at the origin): carry it
            // with this copy, or a second copy's fridge would only answer from the first copy's kitchen (found by the test)
            if (t.access.size != Vector3.zero) t.access = new Bounds(bi.FromAuthored(t.access.center), t.access.size);
            t.facing = bi.FromAuthoredDir(t.facing);
            string P(string v) => string.IsNullOrEmpty(v) || v.StartsWith(pre) ? v : pre + v;
            t.targetId = P(t.targetId); t.shopId = P(t.shopId); t.doorId = P(t.doorId); t.homeId = P(t.homeId); t.ticketGroup = P(t.ticketGroup);
        }
    }

    /// <summary>Every placed shop-house (a shared building type with a shop) adds its own shop floor, so leaving it with
    /// unpaid goods is noticed for that copy's own bill. Runs once; a copy already listed is skipped.</summary>
    void AddPlacedShops()
    {
        var boxes = (shopInside ?? new Bounds[0]).ToList();
        var ids = Enumerable.Range(0, boxes.Count).Select(i => i < shopInsideIds.Length ? shopInsideIds[i] : "").ToList();
        foreach (var bi in FindObjectsByType<BuildingInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (string.IsNullOrEmpty(bi.shopLocalId) || string.IsNullOrEmpty(bi.buildingInstanceId)) continue;
            string id = InBuilding(bi.buildingInstanceId, bi.shopLocalId);
            if (ids.Contains(id)) continue;
            var c = bi.FromAuthored(bi.shopFloor.center);
            var e = bi.FromAuthoredDir(bi.shopFloor.extents);
            boxes.Add(new Bounds(c, new Vector3(Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z)) * 2f)); ids.Add(id);
        }
        shopInside = boxes.ToArray(); shopInsideIds = ids.ToArray();
    }

    /// <summary>The id a building-local id takes inside one placed building (the generator uses it for the shop boxes).</summary>
    public static string InBuilding(string buildingInstanceId, string localId) => string.IsNullOrEmpty(buildingInstanceId) ? localId : buildingInstanceId + "/" + localId;

    /// <summary>The catalogue, the country and every slot and household item: added only where the profile lacks them.</summary>
    public static void Define(ShopLedger l, IEnumerable<ShopTarget> targets)
    {
        l.DefineCountry(Country, "Sura", "Sura credits", 500, "Sura sales tax");
        l.DefineShop(KiranaShop, "Kesar Kirana", Country);
        l.DefineShop(ClosedShop, "Closed shop (to let)", Country);
        l.DefineItem("tv_wall_43", "TV", 0, "appliance", "large");
        l.DefineItem("tiffin_steel", "steel tiffin", 0, "food", "small");
        l.SetOpeningBalances(25, 1500);           // cash carried 25 (too little for 42), card 1,500
        if (targets == null) return;
        foreach (var t in targets)
        {
            if (!string.IsNullOrEmpty(t.shopId) && l.ShopOf(t.shopId) == null)              // a shop inside a placed building: its own bill
            {
                var bi = t.GetComponentInParent<BuildingInstance>();
                string baseName = t.shopId.EndsWith(ClosedShop) ? "Closed shop (to let)"
                    : t.shopId.EndsWith(KiranaShop) || !bi || !bi.type ? "Kesar Kirana" : bi.type.displayName;
                l.DefineShop(t.shopId, bi && !string.IsNullOrEmpty(bi.address) ? $"{baseName}, {bi.address}" : baseName, Country);
            }
            if (t.kind == ShopTarget.Kind.ShelfSlot)
            {
                l.DefineItem(t.itemId, t.itemName, t.price, CategoryOf(t.itemId), "small");
                l.DefineSlot(t.targetId, t.shopId, t.itemId, PickupFor(t), t.capacity);
            }
            else if (t.kind == ShopTarget.Kind.Household)
            {
                if (!string.IsNullOrEmpty(t.itemId)) l.DefineItem(t.itemId, t.itemName, 0, "household", "small");       // any household item, not only the TV and tiffin
                l.DefineFixture(t.targetId, ItemFor(t), t.label.StartsWith("your") ? ShopLedger.PlayerId : "resident.kesar.d01.patel_family", "home.kesar.d01.patel");
            }
            else if (t.kind == ShopTarget.Kind.Storage)
                l.DefineStorage(t.targetId, t.label, t.homeId, ShopLedger.PlayerId, t.doorId, t.storageKind, Mathf.Max(1, t.slotAnchors.Length), t.accepts);
        }
    }

    /// <summary>The storage category of a shop product id (what fridges and cupboards accept). Drinks go in a fridge or
    /// a cupboard; dry goods and care items only in a cupboard.</summary>
    public static string CategoryOf(string itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return "";
        string i = itemId.ToLowerInvariant();
        if (i.Contains("cola") || i.Contains("lemon") || i.Contains("nimbu") || i.Contains("soda") || i.Contains("water")) return "drink";
        if (i.Contains("milk") || i.Contains("ghee")) return "dairy";
        if (i.Contains("soap") || i.Contains("paste") || i.Contains("shampoo") || i.Contains("det_") || i.Contains("oil_hair")) return "care";
        if (i.Contains("tv")) return "appliance";
        return "food";
    }

    public static string ItemFor(ShopTarget t)
    {
        if (t.kind == ShopTarget.Kind.Household && string.IsNullOrEmpty(t.itemId)) return t.label == "TV" ? "tv_wall_43" : "tiffin_steel";
        return t.itemId;
    }
    public static string PickupFor(ShopTarget t) => "pickup." + t.targetId.Replace('/', '.');

    void Start()
    {
        SyncShown();
        string now = ShopAt(player.position);
        PlayerInside = now != null;
        if (now != null) shopInsideId = now;
        if (!string.IsNullOrEmpty(Ledger.D.currentShop) && Ledger.D.currentShop != now) Ledger.ExitShop(Ledger.D.currentShop);   // profile says inside, the player is not
        _started = true;
    }

    public bool InsideShop(Vector3 p) => ShopAt(p) != null;

    /// <summary>Where the player is, in words, for the dashboard (this build's three places; the world map comes later).</summary>
    public string PlaceName()
    {
        if (!player) return "Kesar / Bazaar Row";
        Vector3 p = player.position;
        string shop = ShopAt(p);
        if (shop != null) return "Kesar / Bazaar Row / " + (Ledger.ShopOf(shop)?.name ?? shop);
        // the Patel family home: the D shop-house's upper floors (Blender x -3..3, y 0.8..12.8 above 3.4 m; Unity x, -z)
        if (p.y > 3.3f && p.x > -3.1f && p.x < 3.1f && p.z < -0.7f && p.z > -12.9f) return "Kesar / Bazaar Row / Patel family home";
        return "Kesar / Bazaar Row";
    }

    /// <summary>The shop whose inside holds <paramref name="p"/>, or null.</summary>
    public string ShopAt(Vector3 p)
    {
        for (int i = 0; i < shopInside.Length; i++)
        {
            var b = shopInside[i];
            if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z && p.y >= b.min.y - 0.6f && p.y <= b.max.y)
                return i < shopInsideIds.Length && !string.IsNullOrEmpty(shopInsideIds[i]) ? shopInsideIds[i] : HomeShopId;
        }
        return null;
    }

    public void SyncShown()
    {
        if (Targets == null) return;
        foreach (var t in Targets)
        {
            if (t.kind == ShopTarget.Kind.ShelfSlot) t.ShowCount(Ledger.SlotOf(t.targetId)?.count ?? 0);
            else if (t.kind == ShopTarget.Kind.Door) t.SetDoor(Ledger.DoorOpen(t.targetId));
            else if (t.kind == ShopTarget.Kind.Storage) ShowStored(t);
            else if (t.kind == ShopTarget.Kind.Household)
            {
                bool present = Ledger.FixtureOf(t.targetId)?.present ?? false;
                t.SetShown(present);
                if (t.Col) t.Col.enabled = present;
            }
        }
    }

    void Update()
    {
        if (!_started) return;
        string at = ShopAt(player.position);
        string was = PlayerInside ? shopInsideId : null;
        if (at != was)
        {
            if (was != null) Ledger.ExitShop(was);
            PlayerInside = at != null;
            if (at != null) { shopInsideId = at; Ledger.EnterShop(at); }
        }
        interactor.Suspended = UI.AnyScreenOpen;
        if (movement) movement.enabled = !UI.AnyScreenOpen;
        if (!UI.AnyScreenOpen && interactor.Target)
        {
            if (GameInput.Pressed(GameAction.Interact)) Use(interactor.Target, Guid.NewGuid().ToString("N"));
            else if (GameInput.Pressed(GameAction.Reload)) PutBack(interactor.Target, Guid.NewGuid().ToString("N"));
        }

        Ledger.Tick(Time.unscaledDeltaTime);
        _poseTimer += Time.deltaTime;
        if (_poseTimer > 2f) { _poseTimer = 0f; SavePose(); }
    }

    // ------------------------------------------------------------------ home storage: what is stored shows at its slot

    readonly Dictionary<string, GameObject> _shownStored = new Dictionary<string, GameObject>();
    Dictionary<string, Renderer> _lookByItem;

    /// <summary>A shop unit's renderer for each product (the first shelf mesh of it): stored items are shown with the
    /// same mesh and material as on the shop shelf (shared, never copied).</summary>
    Renderer LookFor(string itemId)
    {
        if (_lookByItem == null)
        {
            _lookByItem = new Dictionary<string, Renderer>();
            foreach (var t in Targets)
                if (t.kind == ShopTarget.Kind.ShelfSlot && t.shown != null && t.shown.Length > 0 && t.shown[0] && !_lookByItem.ContainsKey(t.itemId))
                    _lookByItem[t.itemId] = t.shown[0];
            foreach (var t in Targets)
                if (t.kind == ShopTarget.Kind.Household && t.shown != null && t.shown.Length > 0 && t.shown[0])
                    _lookByItem[ItemFor(t)] = t.shown[0];
        }
        return _lookByItem.TryGetValue(itemId, out var r) ? r : null;
    }

    void ShowStored(ShopTarget unit)
    {
        var want = new HashSet<string>();
        foreach (var o in Ledger.StoredIn(unit.targetId))
        {
            int k = ShopLedger.SlotOfLocation(o.location);
            if (k < 0 || k >= unit.slotAnchors.Length || !unit.slotAnchors[k]) continue;
            string key = unit.targetId + "#" + k + "#" + o.itemId;
            want.Add(key);
            if (_shownStored.ContainsKey(key)) continue;
            var look = LookFor(o.itemId);
            if (!look) continue;
            var mf = look.GetComponent<MeshFilter>();
            if (!mf) continue;
            var go = new GameObject("Stored_" + o.itemId + "_" + k, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = look.sharedMaterials;
            // the shelf unit's mesh sits about its own bounds; move it so its base centre stands on the anchor
            var b = mf.sharedMesh.bounds;
            var a = unit.slotAnchors[k];
            go.transform.SetParent(a, false);
            go.transform.localRotation = Quaternion.Inverse(a.rotation) * look.transform.rotation;
            go.transform.localScale = look.transform.lossyScale;
            go.transform.position = a.position;
            go.transform.position += a.position - go.GetComponent<MeshRenderer>().bounds.center + Vector3.up * (go.GetComponent<MeshRenderer>().bounds.extents.y);
            _shownStored[key] = go;
        }
        var drop = new List<string>();
        foreach (var kv in _shownStored) if (kv.Key.StartsWith(unit.targetId + "#") && !want.Contains(kv.Key)) drop.Add(kv.Key);
        foreach (var k in drop) { if (_shownStored[k]) Destroy(_shownStored[k]); _shownStored.Remove(k); }
    }

    /// <summary>How many stored items are on show now in one unit (the tests compare this with the ledger).</summary>
    public int ShownStoredCount(string unitId)
    {
        int n = 0;
        foreach (var kv in _shownStored) if (kv.Key.StartsWith(unitId + "#") && kv.Value && kv.Value.GetComponent<Renderer>().enabled) n++;
        return n;
    }

    void SavePose() { if (player) Ledger.SetPose(player.position, player.eulerAngles.y, true); }
    void OnApplicationQuit() => SavePose();

    /// <summary>What the prompt shows for a target, and whether there is an action on it (false: a statement only).
    /// A shelf column with a unit of this visit to put back also offers <paramref name="second"/> (Reload's key).</summary>
    public string PromptFor(ShopTarget t, out bool actionable) => PromptFor(t, out actionable, out _);

    public string PromptFor(ShopTarget t, out bool actionable, out string second)
    {
        actionable = true; second = "";
        switch (t.kind)
        {
            case ShopTarget.Kind.ShelfSlot:
                if (!t.DoorsOpen) { actionable = false; return ""; }                  // stock behind a shut lid: the lid answers first
                var s = Ledger.SlotOf(t.targetId);
                bool back = s != null && Ledger.ReturnableFromSlot(t.targetId) != null;
                if (back) second = $"Put back {t.label}";          // Reload's key only: a second E never undoes a pickup
                if (s == null || s.count <= 0) { actionable = false; return $"No {t.label} available"; }
                var item = Ledger.ItemOf(s.itemId);
                return $"Pick up {t.label} · {item.unitPrice} credits";
            case ShopTarget.Kind.Checkout:
                return "Use self-checkout";
            case ShopTarget.Kind.Storage:
                if (!t.DoorsOpen) { actionable = false; return ""; }                  // a cabinet's own doors answer first
                if (!string.IsNullOrEmpty(t.doorId) && !Ledger.DoorOpen(t.doorId)) { actionable = false; return ""; }   // the door answers first
                return $"Use {t.label} · {Ledger.StoredIn(t.targetId).Count}/{Mathf.Max(1, t.slotAnchors.Length)}";
            case ShopTarget.Kind.Door:
                return Ledger.DoorOpen(t.targetId) ? $"Close {t.label}" : $"Open {t.label}";
            default:
                var f = Ledger.FixtureOf(t.targetId);
                if (f == null || !f.present) { actionable = false; return ""; }
                return f.ownerId == ShopLedger.PlayerId ? $"Take {t.label}" : $"Take {t.label} · Patel family's";
        }
    }

    /// <summary>One press on a target that passed this frame's reach checks: at most one ledger request.</summary>
    public string Use(ShopTarget t, string requestId)
    {
        PromptFor(t, out bool actionable);
        if (!actionable) return LastResult = "refused:no action";
        switch (t.kind)
        {
            case ShopTarget.Kind.ShelfSlot:
                LastResult = Ledger.TakeFromSlot(requestId, t.targetId);
                break;
            case ShopTarget.Kind.Household: LastResult = Ledger.TakeFixture(requestId, t.targetId); break;
            case ShopTarget.Kind.Door: Ledger.SetDoor(t.targetId, !Ledger.DoorOpen(t.targetId)); LastResult = "ok:door"; break;
            case ShopTarget.Kind.Storage: UI.OpenStorage(t.targetId); LastResult = "ok:storage"; break;
            default: UI.OpenCheckout(t.shopId); LastResult = "ok:checkout"; break;
        }
        return LastResult;
    }

    /// <summary>The second action on a shelf column: put back one unit of this visit that came from it.</summary>
    public string PutBack(ShopTarget t, string requestId)
    {
        if (t.kind != ShopTarget.Kind.ShelfSlot || !t.DoorsOpen) return LastResult = "refused:no action";
        return LastResult = Ledger.ReturnToSlot(requestId, t.targetId);
    }
}
