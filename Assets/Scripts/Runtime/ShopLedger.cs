using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The one authoritative record of the Kesar kirana prototype (his brief 2026-12-09): shelf stock, the player's
/// inventory, shop bills, payments and receipts, the test balances and household-theft incidents. Shelf meshes, prompts
/// and transactions all read this record and nothing else, so what the shelf shows, what the prompt offers and what
/// the till charges can never disagree.
///
/// Rules it keeps (each has a check in <see cref="KiranaProtoTests"/>):
/// - Money is integer (<c>long</c>) in the country's smallest unit; tax is per line, rounded half up (ECONOMY.md).
/// - Every change that a press makes carries a request id. The same id applied twice returns the first answer and
///   changes nothing, so a held key, a resent request or a reload never makes a second item or a second charge.
/// - A slot is one shelf column: <c>count</c> of <c>capacity</c> units, the front one first. Taking one lowers the
///   count by one and makes one unpaid line for that shop.
/// - Put back (his brief, v3): one unit of a line taken on the current visit, still in the shop and unpaid, goes back
///   to the exact column it came from; the unit leaves the inventory and the line's charge and tax are reversed
///   together (the line is kept as Returned, never billed). Earlier unpaid exits, paid lines and household items are
///   never eligible. The shelf and the basket use the one operation, <see cref="ReturnLine"/>. Payment refuses whole:
///   with too little money the balances and the bill are untouched.
/// - Leaving a shop turns this visit's unpaid lines into unpaid exits; crossing again finds none and adds nothing.
/// - Unpaid-shop offences, per country: one per full 1,000 of outstanding tax-inclusive value from unpaid exits.
///   Goods still inside the shop (this visit) never count. Paying recalculates at once (it is derived, never stored).
/// - Taking a resident's item records one household-theft incident naming the owner; taking the player's own item
///   records none. Shop payments never touch incidents.
/// - Saved after every change by an atomic write (temp file, then rename) into an isolated profile folder; the
///   game's own PlayerPrefs and world save are never read or written.
/// Holds no static state.
/// </summary>
public class ShopLedger
{
    public const string PlayerId = "player.local";
    public const int FormatVersion = 1;

    public enum LineState { InShop = 0, Exited = 1, Paid = 2, Returned = 3 }
    public enum Method { Cash = 0, Card = 1 }

    [Serializable] public class Item { public string itemId, name, category = "", size = ""; public long unitPrice; }
    /// <summary>A home storage piece (fridge, cupboard): a fixed number of slots, the item categories it takes, the
    /// door that must be open to use it. Defined by the scene; its contents live on each <see cref="Owned"/>.</summary>
    [Serializable] public class StorageUnit { public string unitId, name, homeId, ownerId, doorId, kind; public int slots; public List<string> accepts = new List<string>(); }
    /// <summary>One door change with the in-game minute it happened at (his brief 2026-12-11: saved state and time).</summary>
    /// <summary>A household (his brief 2026-12-11): its members (NPCs or players) and the building it lives in now.
    /// Occupancy only: what each member owns is on the item (<see cref="Owned.owner"/>), where it is kept is the item's
    /// location; moving a household changes neither.</summary>
    [Serializable] public class Household { public string householdId, name, buildingId; public List<string> members = new List<string>(); public List<string> playerMembers = new List<string>(); }
    [Serializable] public class DoorEvent { public string doorId; public bool open; public long gameMinute, seq; }
    [Serializable] public class Shop { public string shopId, name, country; }
    [Serializable] public class Country { public string countryId, name, currency; public int taxBasisPoints; public string taxName; }
    [Serializable] public class Slot
    {
        public string slotId, shopId, itemId, pickupId;
        public bool stocked;                       // count > 0, kept for a v2 profile
        public int count, capacity;
    }
    [Serializable] public class Fixture { public string pickupId, itemId, ownerId, placeId; public bool present; }
    /// <summary>A transferable thing the player holds. Exactly one current location: "" (the bag) or
    /// "store:&lt;unitId&gt;#&lt;slot&gt;". Ownership (owner), payment status and the source shop stay with it wherever it is.</summary>
    [Serializable] public class Owned { public string pickupId, itemId, status, shopId, lineId, fromPlace, location = "", owner = ""; public long seq, movedMinute; }
    [Serializable] public class Line
    {
        public string lineId, shopId, country, itemId, pickupId, receiptId;
        public long unit, tax, visit, takenSeq, exitSeq, paidSeq, returnSeq;
        public LineState state;
        public long Total => unit + tax;
    }
    [Serializable] public class Receipt
    {
        public string receiptId, shopId, country, method;
        public long subtotal, tax, total, seq;
        public List<string> lineIds = new List<string>();
        public int earlierLines;
    }
    [Serializable] public class Incident { public string incidentId, kind, playerId, pickupId, itemId, ownerId, placeId; public long seq; }
    [Serializable] public class Request { public string requestId, result; }

    [Serializable]
    public class Data
    {
        public int version = FormatVersion;
        public long seq, visitCounter, cash, card;
        public string currentShop = "";
        public long currentVisit;
        public float px, py, pz, yaw;
        public bool hasPose;
        public List<Item> items = new List<Item>();
        public List<Country> countries = new List<Country>();
        public List<Shop> shops = new List<Shop>();
        public List<Slot> slots = new List<Slot>();
        public List<Fixture> fixtures = new List<Fixture>();
        public List<Owned> inventory = new List<Owned>();
        public List<Line> lines = new List<Line>();
        public List<Receipt> receipts = new List<Receipt>();
        public List<Incident> incidents = new List<Incident>();
        public List<Request> requests = new List<Request>();
        public List<string> openDoors = new List<string>();
        public List<StorageUnit> storage = new List<StorageUnit>();
        public List<DoorEvent> doorLog = new List<DoorEvent>();
        public List<Household> households = new List<Household>();
        public string profileName = "";
        /// <summary>In-game clock, minutes since day 1 00:00 (starts at 08:00; one real second is one game minute).</summary>
        public long gameMinutes = 8 * 60;
        public float minuteCarry;
    }

    public Data D { get; private set; } = new Data();
    public string ProfileFile { get; private set; }
    /// <summary>Raised after every change, with what changed in words (for the status panel and the log).</summary>
    public event Action<string> Changed;
    public bool SaveEnabled = true;

    public ShopLedger(string profileFolder)
    {
        if (!string.IsNullOrEmpty(profileFolder)) ProfileFile = Path.Combine(profileFolder, "kirana_profile.json");
    }

    // ------------------------------------------------------------------ setup (idempotent: a loaded profile keeps its state)

    public void DefineCountry(string id, string name, string currency, int taxBasisPoints, string taxName)
    {
        if (D.countries.Exists(c => c.countryId == id)) return;
        D.countries.Add(new Country { countryId = id, name = name, currency = currency, taxBasisPoints = taxBasisPoints, taxName = taxName });
    }
    public void DefineShop(string id, string name, string country)
    {
        if (!D.shops.Exists(s => s.shopId == id)) D.shops.Add(new Shop { shopId = id, name = name, country = country });
    }
    public void DefineItem(string id, string name, long unitPrice, string category = "", string size = "")
    {
        var it = ItemOf(id);
        if (it == null) D.items.Add(new Item { itemId = id, name = name, unitPrice = unitPrice, category = category ?? "", size = size ?? "" });
        else if (string.IsNullOrEmpty(it.category) && !string.IsNullOrEmpty(category)) { it.category = category; it.size = size ?? ""; }   // an older profile learns categories
    }
    public void DefineStorage(string unitId, string name, string homeId, string ownerId, string doorId, string kind, int slots, params string[] accepts)
    {
        if (StorageOf(unitId) != null) return;
        D.storage.Add(new StorageUnit { unitId = unitId, name = name, homeId = homeId, ownerId = ownerId, doorId = doorId ?? "", kind = kind, slots = Mathf.Max(1, slots), accepts = new List<string>(accepts) });
    }
    /// <summary>A shelf column full (capacity units), only the first time the profile sees it. A v2 profile's one-unit
    /// slot keeps whether it was taken: stocked becomes full, taken becomes one short.</summary>
    public void DefineSlot(string slotId, string shopId, string itemId, string pickupId, int capacity = 1)
    {
        capacity = Mathf.Max(1, capacity);
        var s = SlotOf(slotId);
        if (s == null)
            D.slots.Add(new Slot { slotId = slotId, shopId = shopId, itemId = itemId, pickupId = pickupId, stocked = true, count = capacity, capacity = capacity });
        else if (s.capacity == 0) { s.capacity = capacity; s.count = s.stocked ? capacity : capacity - 1; s.stocked = s.count > 0; }
    }
    public void DefineFixture(string pickupId, string itemId, string ownerId, string placeId)
    {
        if (!D.fixtures.Exists(f => f.pickupId == pickupId))
            D.fixtures.Add(new Fixture { pickupId = pickupId, itemId = itemId, ownerId = ownerId, placeId = placeId, present = true });
    }
    public void SetOpeningBalances(long cash, long card)
    {
        if (D.seq != 0) return;                       // only a fresh profile
        D.cash = cash; D.card = card;
    }

    // ------------------------------------------------------------------ lookups

    public Item ItemOf(string id) => D.items.Find(i => i.itemId == id);
    public Shop ShopOf(string id) => D.shops.Find(s => s.shopId == id);
    public Country CountryOf(string id) => D.countries.Find(c => c.countryId == id);
    public Slot SlotOf(string id) => D.slots.Find(s => s.slotId == id);
    public Fixture FixtureOf(string id) => D.fixtures.Find(f => f.pickupId == id);
    public StorageUnit StorageOf(string id) => D.storage.Find(u => u.unitId == id);
    public Household HouseholdOf(string id) => D.households.Find(h => h.householdId == id);
    public List<Household> HouseholdsAt(string buildingId) => D.households.FindAll(h => h.buildingId == buildingId);

    public void DefineHousehold(string id, string name, string buildingId, IEnumerable<string> npcMembers, IEnumerable<string> players)
    {
        if (HouseholdOf(id) != null) return;
        D.households.Add(new Household { householdId = id, name = name, buildingId = buildingId,
            members = new List<string>(npcMembers ?? new string[0]), playerMembers = new List<string>(players ?? new string[0]) });
        Commit(null, "");
    }

    /// <summary>Moves a household to another building: occupancy only. Items keep their owner and their location.</summary>
    public void MoveHousehold(string id, string buildingId)
    {
        var h = HouseholdOf(id);
        if (h == null || h.buildingId == buildingId) return;
        D.seq++; h.buildingId = buildingId;
        Commit(null, $"{h.name} moved");
    }

    /// <summary>Gives an item straight to an owner's bag (the two-house test's drink; a gift or a delivery later).</summary>
    public string Grant(string requestId, string itemId, string owner, string status = "own")
    {
        if (Seen(requestId, out var prior)) return prior;
        D.seq++;
        D.inventory.Add(new Owned { pickupId = $"grant.{D.seq:000000}", itemId = itemId, status = status, shopId = "", lineId = "", fromPlace = "", owner = owner, seq = D.seq, movedMinute = D.gameMinutes });
        return Commit(Remember(requestId, "ok:grant"), "");
    }
    /// <summary>What is in the bag now (stored items excluded).</summary>
    public List<Owned> Bag() => D.inventory.FindAll(o => string.IsNullOrEmpty(o.location));
    public List<Owned> StoredIn(string unitId) => D.inventory.FindAll(o => UnitOfLocation(o.location) == unitId);
    public static string UnitOfLocation(string loc)
    {
        if (string.IsNullOrEmpty(loc) || !loc.StartsWith("store:")) return null;
        int h = loc.IndexOf('#');
        return h < 0 ? loc.Substring(6) : loc.Substring(6, h - 6);
    }
    public static int SlotOfLocation(string loc) { int h = loc == null ? -1 : loc.IndexOf('#'); return h < 0 ? -1 : int.Parse(loc.Substring(h + 1)); }
    /// <summary>"Day 1, 08:14" for the in-game clock value.</summary>
    public static string ClockText(long minutes) => $"Day {minutes / 1440 + 1}, {(minutes % 1440) / 60:00}:{minutes % 60:00}";
    /// <summary>Why an item cannot go in a unit (empty string: it can, a slot is free and the door is open).</summary>
    public string WhyNotStore(string unitId, string itemId)
    {
        var u = StorageOf(unitId); var it = ItemOf(itemId);
        if (u == null) return "unknown storage";
        if (it == null) return "unknown item";
        if (!u.accepts.Contains(it.category))
            return it.size == "large" ? $"The {it.name} is too big for the {u.name}; it stays in your bag."
                                      : $"The {u.name} is not for {(string.IsNullOrEmpty(it.category) ? "this" : it.category)}; the {it.name} stays in your bag.";
        if (!string.IsNullOrEmpty(u.doorId) && !DoorOpen(u.doorId)) return $"Open the {u.name} first.";
        if (FreeSlot(u) < 0) return $"The {u.name} is full.";
        return "";
    }
    int FreeSlot(StorageUnit u)
    {
        for (int k = 0; k < u.slots; k++)
        {
            string loc = $"store:{u.unitId}#{k}";
            if (!D.inventory.Exists(o => o.location == loc)) return k;
        }
        return -1;
    }
    public long TaxOn(long unit, string country)
    {
        var c = CountryOf(country);
        int bp = c != null ? c.taxBasisPoints : 0;
        return (unit * bp + 5000) / 10000;          // half up, integer only
    }
    public string Currency(string country) => CountryOf(country)?.currency ?? "credits";
    public long Balance(Method m) => m == Method.Cash ? D.cash : D.card;

    public List<Line> LinesOf(string shopId, LineState state) => D.lines.FindAll(l => l.shopId == shopId && l.state == state);
    public List<Line> Unpaid(string shopId) => D.lines.FindAll(l => l.shopId == shopId && (l.state == LineState.InShop || l.state == LineState.Exited));

    /// <summary>Lines that may be put back now: taken at this shop on the current visit, still in the shop, unpaid,
    /// still held, and with room in the column they came from. Newest first.</summary>
    public List<Line> Returnable(string shopId)
    {
        var r = new List<Line>();
        if (D.currentShop != shopId || D.currentVisit == 0) return r;
        for (int i = D.lines.Count - 1; i >= 0; i--)
        {
            var l = D.lines[i];
            if (l.shopId != shopId || l.state != LineState.InShop || l.visit != D.currentVisit) continue;
            var inv = D.inventory.Find(o => o.lineId == l.lineId && string.IsNullOrEmpty(o.location));
            var s = inv != null ? SlotOf(inv.fromPlace) : null;
            if (s != null && s.count < s.capacity) r.Add(l);
        }
        return r;
    }
    public Line ReturnableFromSlot(string slotId)
    {
        var s = SlotOf(slotId);
        return s == null ? null : Returnable(s.shopId).Find(l => D.inventory.Find(o => o.lineId == l.lineId)?.fromPlace == slotId);
    }
    public bool DoorOpen(string id) => D.openDoors.Contains(id);

    /// <summary>Outstanding tax-inclusive value from unpaid exits in a country (this visit's goods excluded).</summary>
    public long OutstandingExited(string country)
    {
        long sum = 0;
        foreach (var l in D.lines) if (l.country == country && l.state == LineState.Exited) sum += l.Total;
        return sum;
    }
    /// <summary>Shops in a country holding an unpaid-exit bill.</summary>
    public List<string> OpenBills(string country)
    {
        var shops = new List<string>();
        foreach (var l in D.lines)
            if (l.country == country && l.state == LineState.Exited && !shops.Contains(l.shopId)) shops.Add(l.shopId);
        return shops;
    }
    public long ActiveOffences(string country) => OutstandingExited(country) / 1000;

    // ------------------------------------------------------------------ requests (each idempotent by its id)

    bool Seen(string requestId, out string result)
    {
        var r = D.requests.Find(x => x.requestId == requestId);
        result = r?.result;
        return r != null;
    }
    string Remember(string requestId, string result)
    {
        D.requests.Add(new Request { requestId = requestId, result = result });
        return result;
    }

    /// <summary>Takes the one unit in a slot into the player's inventory and opens an unpaid line for the shop.
    /// Returns "ok:&lt;lineId&gt;" or "refused:&lt;why&gt;".</summary>
    public string TakeFromSlot(string requestId, string slotId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var s = SlotOf(slotId);
        if (s == null) return Commit(Remember(requestId, "refused:unknown slot"), null);
        if (s.capacity == 0) { s.capacity = 1; s.count = s.stocked ? 1 : 0; }
        if (s.count <= 0) return Commit(Remember(requestId, "refused:empty"), null);
        var shop = ShopOf(s.shopId);
        var item = ItemOf(s.itemId);
        if (D.currentShop != s.shopId) StartVisit(s.shopId);
        D.seq++;
        s.count--; s.stocked = s.count > 0;
        var line = new Line
        {
            lineId = $"line.{D.seq:000000}", shopId = s.shopId, country = shop.country, itemId = s.itemId, pickupId = s.pickupId,
            unit = item.unitPrice, tax = TaxOn(item.unitPrice, shop.country), visit = D.currentVisit, takenSeq = D.seq,
            state = LineState.InShop, receiptId = "",
        };
        D.lines.Add(line);
        D.inventory.Add(new Owned { pickupId = s.pickupId, itemId = s.itemId, status = "unpaid", shopId = s.shopId, lineId = line.lineId, fromPlace = s.slotId, seq = D.seq, owner = PlayerId, movedMinute = D.gameMinutes });
        return Commit(Remember(requestId, "ok:" + line.lineId), $"Took {item.name}: {line.unit} + {line.tax} tax, not paid yet");
    }

    /// <summary>Puts back one unit of a line (the one operation behind the shelf's Put back and the basket's Put back
    /// one): the exact unit goes back to its column, leaves the inventory, and the line's price and tax are reversed
    /// together. "ok:returned:&lt;lineId&gt;" or "refused:&lt;why&gt;"; the same request id twice changes nothing.</summary>
    public string ReturnLine(string requestId, string lineId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var l = D.lines.Find(x => x.lineId == lineId);
        if (l == null) return Commit(Remember(requestId, "refused:unknown line"), null);
        if (l.state == LineState.Returned) return Commit(Remember(requestId, "refused:already returned"), null);
        if (l.state != LineState.InShop) return Commit(Remember(requestId, "refused:not this visit"), null);   // exits, paid
        if (D.currentShop != l.shopId || l.visit != D.currentVisit) return Commit(Remember(requestId, "refused:not this visit"), null);
        var inv = D.inventory.Find(o => o.lineId == lineId);
        if (inv == null) return Commit(Remember(requestId, "refused:not held"), null);
        if (!string.IsNullOrEmpty(inv.location)) return Commit(Remember(requestId, "refused:stored"), null);
        var s = SlotOf(inv.fromPlace);
        if (s == null) return Commit(Remember(requestId, "refused:unknown slot"), null);
        if (s.count >= s.capacity) return Commit(Remember(requestId, "refused:slot full"), null);
        D.seq++;
        D.inventory.Remove(inv);
        s.count++; s.stocked = true;
        l.state = LineState.Returned; l.returnSeq = D.seq;
        return Commit(Remember(requestId, "ok:returned:" + l.lineId), $"Put back {ItemOf(l.itemId)?.name ?? l.itemId}: {l.unit} + {l.tax} tax removed from the bill");
    }

    /// <summary>Put back one unit of an item from the basket (the newest eligible line of it).</summary>
    public string ReturnOneOf(string requestId, string shopId, string itemId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var l = Returnable(shopId).Find(x => x.itemId == itemId);
        return l == null ? Commit(Remember(requestId, "refused:nothing to put back"), null) : ReturnLine(requestId, l.lineId);
    }

    /// <summary>Put back into one shelf column the newest eligible unit that came from it.</summary>
    public string ReturnToSlot(string requestId, string slotId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var l = ReturnableFromSlot(slotId);
        return l == null ? Commit(Remember(requestId, "refused:nothing to put back"), null) : ReturnLine(requestId, l.lineId);
    }

    public void SetDoor(string id, bool open)
    {
        if (open == DoorOpen(id)) return;
        D.seq++;
        if (open) D.openDoors.Add(id); else D.openDoors.Remove(id);
        D.doorLog.RemoveAll(e => e.doorId == id);                 // the last change per door is what is kept
        D.doorLog.Add(new DoorEvent { doorId = id, open = open, gameMinute = D.gameMinutes, seq = D.seq });
        Commit(null, "");
    }
    public DoorEvent LastDoorChange(string id) => D.doorLog.Find(e => e.doorId == id);

    /// <summary>Advances the in-game clock by real seconds (one second, one minute). Not saved by itself: the next
    /// commit or pose save writes it.</summary>
    public void Tick(float realSeconds)
    {
        D.minuteCarry += realSeconds;
        if (D.minuteCarry < 1f) return;
        long whole = (long)D.minuteCarry;
        D.minuteCarry -= whole;
        D.gameMinutes += whole;
    }

    /// <summary>Store one: moves one unit of an item from the bag into the first free compatible slot of a storage
    /// unit. It keeps its ownership, payment status, source shop and receipt; only its location changes. "ok:&lt;location&gt;"
    /// or "refused:&lt;reason in words&gt;" (a TV that does not fit stays in the bag, with the reason).</summary>
    public string StoreOne(string requestId, string unitId, string itemId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        Owned o = null;
        for (int i = D.inventory.Count - 1; i >= 0; i--)
            if (D.inventory[i].itemId == itemId && string.IsNullOrEmpty(D.inventory[i].location)) { o = D.inventory[i]; break; }
        if (o == null) return Commit(Remember(requestId, "refused:none in the bag"), null);
        var l = string.IsNullOrEmpty(o.lineId) ? null : D.lines.Find(x => x.lineId == o.lineId);
        if (l != null && l.state == LineState.InShop) return Commit(Remember(requestId, "refused:still in the shop"), null);
        string why = WhyNotStore(unitId, itemId);
        if (why.Length > 0) return Commit(Remember(requestId, "refused:" + why), null);
        var u = StorageOf(unitId);
        D.seq++;
        o.location = $"store:{u.unitId}#{FreeSlot(u)}";
        o.movedMinute = D.gameMinutes;
        return Commit(Remember(requestId, "ok:" + o.location), $"Stored {ItemOf(itemId)?.name ?? itemId} in the {u.name}");
    }

    /// <summary>Take one: the reverse of <see cref="StoreOne"/>, the newest stored unit of the item back to the bag.</summary>
    public string TakeOne(string requestId, string unitId, string itemId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var u = StorageOf(unitId);
        if (u == null) return Commit(Remember(requestId, "refused:unknown storage"), null);
        if (!string.IsNullOrEmpty(u.doorId) && !DoorOpen(u.doorId)) return Commit(Remember(requestId, $"refused:Open the {u.name} first."), null);
        Owned o = null;
        for (int i = D.inventory.Count - 1; i >= 0; i--)
            if (D.inventory[i].itemId == itemId && UnitOfLocation(D.inventory[i].location) == unitId) { o = D.inventory[i]; break; }
        if (o == null) return Commit(Remember(requestId, "refused:none stored here"), null);
        D.seq++;
        o.location = "";
        o.movedMinute = D.gameMinutes;
        return Commit(Remember(requestId, "ok:bag"), $"Took {ItemOf(itemId)?.name ?? itemId} from the {u.name}");
    }

    void StartVisit(string shopId)
    {
        D.visitCounter++;
        D.currentVisit = D.visitCounter;
        D.currentShop = shopId;
    }

    /// <summary>The player is inside a shop. Starts a visit unless one is already running there.</summary>
    public void EnterShop(string shopId)
    {
        if (D.currentShop == shopId) return;
        StartVisit(shopId);
        Commit(null, $"{ShopOf(shopId)?.name ?? "Shop"}");
    }

    /// <summary>The player left a shop: this visit's unpaid lines become unpaid exits, tied to the player, the shop and
    /// its country. Returns how many lines it turned; crossing again with the same goods turns none.</summary>
    public int ExitShop(string shopId)
    {
        int n = 0;
        D.seq++;
        foreach (var l in D.lines)
            if (l.shopId == shopId && l.state == LineState.InShop) { l.state = LineState.Exited; l.exitSeq = D.seq; n++; }
        bool wasIn = D.currentShop == shopId;
        if (wasIn) { D.currentShop = ""; D.currentVisit = 0; }
        if (n == 0 && !wasIn) { D.seq--; return 0; }
        Commit(null, n > 0 ? $"Left {ShopOf(shopId)?.name ?? "the shop"} with {n} unpaid item(s)" : "");
        return n;
    }

    /// <summary>Pays everything unpaid at one shop (this visit and earlier exits) in one charge. "ok:&lt;receiptId&gt;",
    /// "refused:insufficient" (nothing changes) or "refused:nothing to pay".</summary>
    public string Pay(string requestId, string shopId, Method method)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var due = Unpaid(shopId);
        if (due.Count == 0) return Commit(Remember(requestId, "refused:nothing to pay"), null);
        long sub = 0, tax = 0;
        int earlier = 0;
        foreach (var l in due) { sub += l.unit; tax += l.tax; if (l.state == LineState.Exited) earlier++; }
        long total = sub + tax;
        if (Balance(method) < total) return Commit(Remember(requestId, "refused:insufficient"), null);
        D.seq++;
        if (method == Method.Cash) D.cash -= total; else D.card -= total;
        var shop = ShopOf(shopId);
        var r = new Receipt
        {
            receiptId = $"rcpt.{D.seq:000000}", shopId = shopId, country = shop.country, method = method.ToString().ToLowerInvariant(),
            subtotal = sub, tax = tax, total = total, seq = D.seq, earlierLines = earlier,
        };
        foreach (var l in due)
        {
            l.state = LineState.Paid; l.paidSeq = D.seq; l.receiptId = r.receiptId;
            r.lineIds.Add(l.lineId);
            var inv = D.inventory.Find(o => o.lineId == l.lineId);
            if (inv != null) inv.status = "paid";
        }
        D.receipts.Add(r);
        return Commit(Remember(requestId, "ok:" + r.receiptId), $"Paid {total} {Currency(shop.country)} by {r.method} at {shop.name}");
    }

    /// <summary>Takes a household item into the inventory. A resident's item records one household-theft incident naming
    /// the owner; the player's own item records none. "ok:theft:&lt;incidentId&gt;", "ok:own" or "refused:&lt;why&gt;".</summary>
    public string TakeFixture(string requestId, string pickupId)
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        var f = FixtureOf(pickupId);
        if (f == null) return Commit(Remember(requestId, "refused:unknown item"), null);
        if (!f.present) return Commit(Remember(requestId, "refused:gone"), null);
        D.seq++;
        f.present = false;
        bool own = f.ownerId == PlayerId;
        D.inventory.Add(new Owned { pickupId = pickupId, itemId = f.itemId, status = own ? "own" : "stolen", fromPlace = f.placeId, seq = D.seq, shopId = "", lineId = "", owner = f.ownerId, movedMinute = D.gameMinutes });
        if (own) return Commit(Remember(requestId, "ok:own"), $"Took your {ItemOf(f.itemId)?.name ?? "item"}");
        var inc = new Incident
        {
            incidentId = $"inc.{D.seq:000000}", kind = "household_theft", playerId = PlayerId, pickupId = pickupId,
            itemId = f.itemId, ownerId = f.ownerId, placeId = f.placeId, seq = D.seq,
        };
        D.incidents.Add(inc);
        return Commit(Remember(requestId, "ok:theft:" + inc.incidentId), $"Took the {ItemOf(f.itemId)?.name ?? "item"}: it belongs to the household (theft recorded)");
    }

    public void AddCash(long amount)
    {
        if (amount <= 0) return;
        D.seq++; D.cash += amount;
        Commit(null, $"Test cash +{amount}");
    }

    public void SetPose(Vector3 p, float yaw, bool save)
    {
        D.px = p.x; D.py = p.y; D.pz = p.z; D.yaw = yaw; D.hasPose = true;
        if (save) Save();
    }

    // ------------------------------------------------------------------ persistence

    string Commit(string result, string what)
    {
        Save();
        if (what != null) Changed?.Invoke(what);
        else Changed?.Invoke("");
        return result;
    }

    public void Save()
    {
        if (!SaveEnabled || ProfileFile == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(ProfileFile));
        string tmp = ProfileFile + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(D, true));
        if (File.Exists(ProfileFile)) File.Replace(tmp, ProfileFile, null);
        else File.Move(tmp, ProfileFile);
    }

    /// <summary>Loads the profile if there is one. A file that fails to read is kept as .bad and a fresh record starts.</summary>
    public bool Load()
    {
        if (ProfileFile == null || !File.Exists(ProfileFile)) return false;
        try
        {
            var d = JsonUtility.FromJson<Data>(File.ReadAllText(ProfileFile));
            if (d == null || d.version != FormatVersion) throw new InvalidDataException("unknown format");
            D = d;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Kirana] profile unreadable ({e.Message}); kept as .bad, starting fresh");
            File.Copy(ProfileFile, ProfileFile + ".bad", true);
            D = new Data();
            return false;
        }
    }

    public string Snapshot() => JsonUtility.ToJson(D, false);
}
