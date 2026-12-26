using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Save v2 (Docs/proposals/SAVE_V2_PROPOSAL.md, approved 2026-12-13): one folder per world under
/// persistentDataPath/worlds/&lt;WorldId&gt;/, in versioned sections, holding only what play changed, keyed by stable ids
/// (WORLD-005). The manifest is the commit point: a save writes each changed section to a new generation file, then swaps
/// the manifest atomically, then removes files no manifest names. A crash at any moment leaves the previous save or the
/// new one, never a mix. A section that fails its hash is kept as .bad and the rest loads. A manifest newer than this code
/// opens read-only. Only the authority writes (IDENTITY-004: the host's world save is the only authority in its world).
/// Save v1 (world.json, PlayerPrefs) is never written or converted here; SaveMigration.Version is untouched.
/// </summary>
public static partial class SaveV2
{
    /// <summary>The newest manifest this code reads. It writes 1, or <see cref="VehiclesManifest"/> for a world with vehicles
    /// (<see cref="WrittenVersion"/>), so saves that do not need it stay readable by older builds.</summary>
    public const int ManifestVersion = 2;
    public const string Folder = "worlds";
    public const string ManifestFile = "manifest.json";

    /// <summary>Tests point the store at an isolated folder. Null = persistentDataPath/worlds.</summary>
    public static string RootOverride;
    /// <summary>Fault injection for the interrupted-write tests: called before each file step with its label; throwing
    /// there stops the save exactly as a crash would.</summary>
    public static Action<string> BeforeStep;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearStatics() { RootOverride = null; BeforeStep = null; }

    public static string Root => RootOverride ?? Path.Combine(Application.persistentDataPath, Folder);

    // ================================================================== records (section contents)

    [Serializable] public class KV { public string key; public float value; }

    [Serializable] public class Meta
    {
        public string worldId, baseline = "m4-approved 7cc1c6cf", createdUtc, migratedFrom = "";
        public int seed = 230012;
        /// <summary>The world clock in game days (TIME-001 gives the length of one).</summary>
        public double gameDay;
        /// <summary>gameDay has been written by a clock (older saves have 0 there, which is not midnight of day 1 but "never set").</summary>
        public bool clockSet;
        /// <summary>The host's day length in real minutes (TIME-001); 0 = the rule's default.</summary>
        public double dayMinutes;
        /// <summary>The real time of the save (TIME-004 keeps it for TIME-002's later catch-up; nothing reads it for time yet).</summary>
        public string lastSeenUtc = "";
        public long saves;
        public List<KV> generatorVersions = new List<KV>();
    }

    [Serializable] public class RosterEntry { public string playerId, characterId; }
    [Serializable] public class Roster { public List<RosterEntry> players = new List<RosterEntry>(); }

    [Serializable] public class Relationship { public string otherId, kind; public float value; }

    [Serializable] public class Character
    {
        public string id, name, appearance = "";
        public string district = "";
        public bool hasPosition;
        /// <summary>True world metres (never origin-shifted).</summary>
        public double x, y, z;
        public float yaw, humanity;
        public List<KV> skills = new List<KV>(), needs = new List<KV>();
        public List<Relationship> relationships = new List<Relationship>();
        /// <summary>Item instance ids carried (the items live in a region file or here as character-held records).</summary>
        public List<Item> inventory = new List<Item>();
        public string moneyAccount = "";
    }

    [Serializable] public class Account { public string id, owner; public long balance; }
    [Serializable] public class Transaction { public string id, from, to, reason; public long amount; public double gameDay; }
    [Serializable] public class Ledger
    {
        public List<Account> accounts = new List<Account>();
        public List<Transaction> transactions = new List<Transaction>();

        public Account AccountFor(string id, string owner)
        {
            var a = accounts.FirstOrDefault(x => x.id == id);
            if (a == null) { a = new Account { id = id, owner = owner }; accounts.Add(a); }
            return a;
        }

        /// <summary>Applies a transaction once: a replayed id (a resent co-op intent) changes nothing (MULTIPLAYER.md).</summary>
        public bool Apply(Transaction t)
        {
            if (string.IsNullOrEmpty(t.id) || transactions.Any(x => x.id == t.id)) return false;
            if (!string.IsNullOrEmpty(t.from)) AccountFor(t.from, "").balance -= t.amount;
            if (!string.IsNullOrEmpty(t.to)) AccountFor(t.to, "").balance += t.amount;
            transactions.Add(t);
            return true;
        }
    }

    [Serializable] public class DistrictState { public string key = ""; public float control; public int kills; }
    [Serializable] public class Story
    {
        public string planet = "Earth";
        public int deaths;
        public float playSeconds;
        public List<string> flags = new List<string>();
        public List<DistrictState> districts = new List<DistrictState>();
    }

    /// <summary>Jobs the player takes and finishes (LIFE-008, the Kesar demo). Saved only when used, so a world without jobs writes no such
    /// file. The money a job pays is a ledger transaction with the job's own id, written in the same save as this.</summary>
    [Serializable] public class Jobs
    {
        public string current = "", stage = "";
        [Tooltip("The parcel held (a job id), or empty; and where it goes (a placement id).")] public string parcel = "", destination = "";
        public List<string> done = new List<string>();
        public List<KV> counts = new List<KV>();
        public bool finished;
        [Tooltip("Seconds played in this game (not paused).")] public double playedSeconds;
        /// <summary>The demo credits and every payment (ECON-004), in this same section: a delivery's payment, the job done and the next stage are
        /// one write, so no damaged or older part can ever hold one without the other.</summary>
        public Ledger money = new Ledger();
        public bool Used => current.Length + stage.Length + done.Count + counts.Count > 0 || finished || money.transactions.Count > 0;
    }

    [Serializable] public class Building { public string slot, owner = "", designVersionSeen = ""; public long rent; public bool locked; public float damage; }
    [Serializable] public class Household { public string id, homeSlot, moneyAccount = ""; public float standing; public List<string> members = new List<string>(); }
    [Serializable] public class Door { public string slot, part; public bool open, locked, broken; public List<string> keyHolders = new List<string>(); }
    [Serializable] public class Container { public string slot, part; public bool locked; public int version; public List<Item> items = new List<Item>(); }
    [Serializable] public class Furniture { public string slot, part; public bool moved, broken, powered, removed; public float lx, ly, lz, lyaw; }

    /// <summary>An item instance. On the ground it is in its region's file with a region-local position and the game day
    /// it was dropped (ITEM-004).</summary>
    [Serializable] public class Item
    {
        public string instanceId, itemId, owner = "", category = "";
        public int count = 1;
        public float condition = 1;
        /// <summary>Marked valuable (weapons, money and phones are valuable by category too: ITEM-004).</summary>
        public bool valuable, food;
        public float lx, ly, lz;
        public double droppedGameDay;
    }

    [Serializable] public class Region
    {
        public string region;
        public List<Building> buildings = new List<Building>();
        public List<Household> households = new List<Household>();
        public List<Door> doors = new List<Door>();
        public List<Container> containers = new List<Container>();
        public List<Furniture> furniture = new List<Furniture>();
        /// <summary>Items lying on the ground in this region (not in storage: ITEM-004).</summary>
        public List<Item> ground = new List<Item>();
        public bool Empty => buildings.Count + households.Count + doors.Count + containers.Count + furniture.Count + ground.Count == 0;
    }

    [Serializable] public class Npc
    {
        public string id, homeSlot = "", jobSlot = "", region = "";
        public bool alive = true, persistent;
        /// <summary>Why it is persistent (NPC-006): property, employed, mission, crime, injury, relationship.</summary>
        public List<string> reasons = new List<string>();
        public float lx, ly, lz;
        public List<KV> needs = new List<KV>();
        public List<Relationship> relationships = new List<Relationship>();
        public List<Item> inventory = new List<Item>();
        public string schedule = "";
    }
    [Serializable] public class NpcRegion { public string region; public List<Npc> npcs = new List<Npc>(); }

    /// <summary>A whole world in memory.</summary>
    public class World
    {
        public string worldId;
        public Meta meta = new Meta();
        public Roster roster = new Roster();
        public Dictionary<string, Character> characters = new Dictionary<string, Character>(StringComparer.Ordinal);
        public Ledger ledger = new Ledger();
        public Story story = new Story();
        public Jobs jobs = new Jobs();
        public Vehicles vehicles = new Vehicles();
        public Dictionary<string, Region> regions = new Dictionary<string, Region>(StringComparer.Ordinal);
        public Dictionary<string, NpcRegion> npcs = new Dictionary<string, NpcRegion>(StringComparer.Ordinal);
        /// <summary>Opened from a newer manifest: never written by this code.</summary>
        public bool readOnly;
        /// <summary>Sections that failed their hash or would not parse (kept as .bad; loaded as empty).</summary>
        public List<string> badSections = new List<string>();
        public long seq;

        public Region RegionFor(string id) { if (!regions.TryGetValue(id, out var r)) regions[id] = r = new Region { region = id }; return r; }
        public NpcRegion NpcsFor(string id) { if (!npcs.TryGetValue(id, out var r)) npcs[id] = r = new NpcRegion { region = id }; return r; }
    }

    // ================================================================== manifest

    [Serializable] public class Entry { public string section, file, sha256; public int version = 1; public long bytes; }
    [Serializable] public class Manifest
    {
        public int version = ManifestVersion;
        public string worldId, writtenUtc;
        public long seq;
        public List<Entry> sections = new List<Entry>();
    }

    /// <summary>Section versions: each section has its own migration chain (proposal section 2.4).</summary>
    public const int SectionVersion = 1;

    public static string WorldDir(string worldId) => Path.Combine(Root, worldId);

    public static IEnumerable<string> Worlds() =>
        Directory.Exists(Root) ? Directory.GetDirectories(Root).Where(d => File.Exists(Path.Combine(d, ManifestFile))).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal) : Enumerable.Empty<string>();

    static string Sha(string s) { using var h = SHA256.Create(); return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }

    static void Step(string label) => BeforeStep?.Invoke(label);

    /// <summary>The world's sections as (name, json), in a fixed order. Empty regions are not saved (absent = generated).</summary>
    public static List<(string name, string json)> Sections(World w)
    {
        var l = new List<(string, string)>
        {
            ("meta", JsonUtility.ToJson(w.meta, true)),
            ("roster", JsonUtility.ToJson(w.roster, true)),
            ("ledger", JsonUtility.ToJson(w.ledger, true)),
            ("story", JsonUtility.ToJson(w.story, true)),
        };
        if (w.jobs.Used) l.Add(("jobs", JsonUtility.ToJson(w.jobs, true)));
        if (w.vehicles.Used) l.Add(("vehicles", JsonUtility.ToJson(w.vehicles, true)));
        foreach (var c in w.characters.Values.OrderBy(c => c.id, StringComparer.Ordinal)) l.Add(("characters/" + c.id, JsonUtility.ToJson(c, true)));
        foreach (var r in w.regions.Values.Where(r => !r.Empty).OrderBy(r => r.region, StringComparer.Ordinal)) l.Add(("buildings/" + r.region, JsonUtility.ToJson(r, true)));
        foreach (var r in w.npcs.Values.Where(r => r.npcs.Count > 0).OrderBy(r => r.region, StringComparer.Ordinal)) l.Add(("npcs/" + r.region, JsonUtility.ToJson(r, true)));
        return l;
    }

    static Manifest ReadManifest(string dir)
    {
        string p = Path.Combine(dir, ManifestFile);
        if (!File.Exists(p)) return null;
        return JsonUtility.FromJson<Manifest>(File.ReadAllText(p));
    }

    /// <summary>Writes the world (only sections that changed get new files). Refused unless this process is the authority
    /// (IDENTITY-004) and the world is not read-only. Returns the new manifest sequence.</summary>
    public static long Write(World w, bool authority)
    {
        if (!authority) throw new InvalidOperationException("SaveV2: only the authority writes the world save (IDENTITY-004)");
        if (w.readOnly) throw new InvalidOperationException($"SaveV2: {w.worldId} was written by a newer version; opened read-only");
        if (string.IsNullOrEmpty(w.worldId)) throw new ArgumentException("SaveV2: world has no id");
        string dir = WorldDir(w.worldId);
        Directory.CreateDirectory(dir);
        var old = ReadManifest(dir);
        if (old != null && old.version > ManifestVersion) throw new InvalidOperationException("SaveV2: newer manifest on disk; refusing to downgrade");
        long seq = (old?.seq ?? 0) + 1;
        w.meta.worldId = w.worldId; w.meta.saves = seq;
        var man = new Manifest { version = WrittenVersion(w), worldId = w.worldId, seq = seq, writtenUtc = DateTime.UtcNow.ToString("o") };
        foreach (var (name, json) in Canonical(w))
        {
            string sha = Sha(json);
            var prev = old?.sections.FirstOrDefault(e => e.section == name);
            if (prev != null && prev.sha256 == sha && File.Exists(Path.Combine(dir, prev.file))) { man.sections.Add(prev); continue; }
            string file = $"{name}.{seq:D6}.json";
            string full = Path.Combine(dir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            Step("section:" + name);
            File.WriteAllText(full, json);
            man.sections.Add(new Entry { section = name, file = file, sha256 = sha, version = SectionVersion, bytes = Encoding.UTF8.GetByteCount(json) });
        }
        // the commit point: manifest written aside, then swapped in one rename
        string mp = Path.Combine(dir, ManifestFile), tmp = mp + ".tmp";
        Step("manifest-write");
        File.WriteAllText(tmp, JsonUtility.ToJson(man, true));
        Step("manifest-swap");
        if (File.Exists(mp)) File.Replace(tmp, mp, null); else File.Move(tmp, mp);
        w.seq = seq;
        Step("cleanup");
        Collect(dir, man);
        return seq;
    }

    /// <summary>Removes generation files no manifest names (older generations, and orphans of an interrupted save).
    /// .bad copies and the manifest are kept.</summary>
    static void Collect(string dir, Manifest man)
    {
        var keep = new HashSet<string>(man.sections.Select(e => Path.GetFullPath(Path.Combine(dir, e.file))));
        foreach (var f in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
        {
            string name = Path.GetFileName(f);
            if (name == ManifestFile || name.EndsWith(".bad.json", StringComparison.Ordinal)) continue;
            if (!keep.Contains(Path.GetFullPath(f))) File.Delete(f);
        }
        foreach (var f in Directory.GetFiles(dir, "*.tmp", SearchOption.AllDirectories)) File.Delete(f);
    }

    /// <summary>Loads a world; null if it has no manifest. A section that fails its hash or will not parse is copied to
    /// &lt;section&gt;.bad.json, recorded in badSections, and loads empty; the rest loads.</summary>
    public static World Load(string worldId)
    {
        string dir = WorldDir(worldId);
        Manifest man;
        try { man = ReadManifest(dir); }
        catch (Exception) { return null; }
        if (man == null) return null;
        var w = new World { worldId = worldId, seq = man.seq, readOnly = man.version > ManifestVersion };
        foreach (var e in man.sections)
        {
            string full = Path.Combine(dir, e.file);
            try
            {
                if (!File.Exists(full)) throw new FileNotFoundException(e.file);
                string json = File.ReadAllText(full);
                if (Sha(json) != e.sha256) throw new InvalidDataException("hash mismatch");
                if (e.version > SectionVersion) { w.readOnly = true; }
                Apply(w, e.section, json);
            }
            catch (Exception ex)
            {
                w.badSections.Add(e.section);
                Debug.LogWarning($"[SaveV2] {worldId}/{e.section} could not be read ({ex.Message}); kept as .bad, the rest loads");
                try { if (File.Exists(full)) File.Copy(full, Path.Combine(dir, e.section + ".bad.json"), true); } catch (Exception) { }
            }
        }
        if (string.IsNullOrEmpty(w.meta.worldId)) w.meta.worldId = worldId;
        return w;
    }

    /// <summary>Whether a section name has a reader (M0 save guard): a section written with no reader would be dropped on the next load.</summary>
    public static bool Reads(string section) => section is "meta" or "roster" or "ledger" or "story" or "jobs" or "vehicles"
        || section.StartsWith("characters/", StringComparison.Ordinal) || section.StartsWith("buildings/", StringComparison.Ordinal) || section.StartsWith("npcs/", StringComparison.Ordinal);

    static void Apply(World w, string section, string json)
    {
        if (section == "meta") w.meta = Parse<Meta>(json);
        else if (section == "roster") w.roster = Parse<Roster>(json);
        else if (section == "ledger") w.ledger = Parse<Ledger>(json);
        else if (section == "story") w.story = Parse<Story>(json);
        else if (section == "jobs") w.jobs = Parse<Jobs>(json);
        else if (section == "vehicles") w.vehicles = Parse<Vehicles>(json);
        else if (section.StartsWith("characters/", StringComparison.Ordinal)) { var c = Parse<Character>(json); w.characters[c.id] = c; }
        else if (section.StartsWith("buildings/", StringComparison.Ordinal)) { var r = Parse<Region>(json); w.regions[r.region] = r; }
        else if (section.StartsWith("npcs/", StringComparison.Ordinal)) { var r = Parse<NpcRegion>(json); w.npcs[r.region] = r; }
    }

    /// <summary>Settles the world to exactly what the text format holds: a number JSON cannot carry to the last bit (a
    /// float position widened to double, a fractional game day) is replaced by the value it reads back as, so the saved
    /// world, the world in memory and the world loaded again are identical. Found by VerifyWorldFlow 2026-12-13: live values
    /// read back a few digits short. Refuses (never writes) if the format does not settle.</summary>
    static List<(string name, string json)> Canonical(World w)
    {
        var s = Sections(w);
        foreach (var (name, _) in s) if (!Reads(name)) throw new InvalidDataException($"SaveV2: section '{name}' has no reader; nothing written");
        for (int pass = 0; pass < 4; pass++)
        {
            foreach (var (name, json) in s) Apply(w, name, json);
            var again = Sections(w);
            if (again.SequenceEqual(s)) return s;
            s = again;
        }
        throw new InvalidDataException("SaveV2: the world's numbers do not settle in JSON; nothing written");
    }

    static T Parse<T>(string json) where T : class
    {
        var v = JsonUtility.FromJson<T>(json);
        if (v == null) throw new InvalidDataException("empty section");
        return v;
    }

    /// <summary>The world's sections serialised: two worlds with equal sections are the same save (tests, verification).</summary>
    public static string Fingerprint(World w) => Sha(string.Join("\n", Sections(w).Select(s => s.name + "=" + Sha(s.json))));

    /// <summary>Slots with any saved state (owner, household, door, contents, moved furniture, items in storage): the
    /// generator must never drop or shrink them (proposal section 4, "occupied-slot protection").</summary>
    public static SortedSet<string> OccupiedSlots(World w)
    {
        var s = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var r in w.regions.Values)
        {
            foreach (var b in r.buildings) s.Add(b.slot);
            foreach (var h in r.households) s.Add(h.homeSlot);
            foreach (var d in r.doors) s.Add(d.slot);
            foreach (var c in r.containers) s.Add(c.slot);
            foreach (var f in r.furniture) s.Add(f.slot);
        }
        foreach (var n in w.npcs.Values) foreach (var p in n.npcs) { if (!string.IsNullOrEmpty(p.homeSlot)) s.Add(p.homeSlot); if (!string.IsNullOrEmpty(p.jobSlot)) s.Add(p.jobSlot); }
        s.Remove(""); s.Remove(null);
        return s;
    }
}

/// <summary>NPC-006: which NPCs persist. The single owner of the decision; others report interactions to it.</summary>
public static class NpcPersistence
{
    public enum Interaction { Trade, Crime, Injury, Relationship, Dialogue }

    /// <summary>NPC-006: a crime by or against it, an injury, or a relationship is meaningful; everyday buying and
    /// selling is not.</summary>
    public static bool IsMeaningful(Interaction i) => i == Interaction.Crime || i == Interaction.Injury || i == Interaction.Relationship;

    /// <summary>NPC-006: persistent when it owns property, is employed, takes part in a mission, or has had a meaningful
    /// interaction with a player.</summary>
    public static bool ShouldPersist(bool ownsProperty, bool employed, bool inMission, bool meaningfulInteraction) =>
        ownsProperty || employed || inMission || meaningfulInteraction;

    /// <summary>Records a reason; the first one makes the NPC persistent. Nothing ever makes it ambient again (NPC-006).</summary>
    public static void Note(SaveV2.Npc n, string reason)
    {
        if (string.IsNullOrEmpty(reason)) return;
        if (!n.reasons.Contains(reason)) n.reasons.Add(reason);
        n.persistent = true;
    }

    public static void NoteInteraction(SaveV2.Npc n, Interaction i) { if (IsMeaningful(i)) Note(n, i.ToString().ToLowerInvariant()); }

    /// <summary>Only persistent NPCs are saved; ambient ones are regenerated from their seed.</summary>
    public static bool Saved(SaveV2.Npc n) => n.persistent;
}

/// <summary>ITEM-004: how long dropped items stay. Valuables stay forever; others are removed after dropped_item_days game
/// days (rule data). Food keeps its drop day and condition, so spoilage (ITEM-002, its owner) keeps running on it. Items
/// in storage are never dropped items.</summary>
public static class DroppedItems
{
    static readonly HashSet<string> ValuableCategories = new HashSet<string>(StringComparer.Ordinal) { "weapon", "money", "phone" };

    public static bool IsValuable(SaveV2.Item i) => i.valuable || ValuableCategories.Contains(i.category ?? "");

    /// <summary>ITEM-004 dropped_item_days, from the rule's data.</summary>
    public static double DroppedItemDays => RuleParams.Number("ITEM-004", "dropped_item_days");

    public static bool Expired(SaveV2.Item i, double nowGameDay) => !IsValuable(i) && nowGameDay - i.droppedGameDay >= DroppedItemDays;

    /// <summary>Removes expired ground items from every region; returns how many.</summary>
    public static int Prune(SaveV2.World w)
    {
        int n = 0;
        foreach (var r in w.regions.Values) n += r.ground.RemoveAll(i => Expired(i, w.meta.gameDay));
        return n;
    }
}

/// <summary>TIME-001: the world clock in game days from real play time.</summary>
public static class GameClock
{
    public static double RealMinutesPerGameDay => RuleParams.Number("TIME-001", "real_minutes_per_game_day");
    public static double GameDaysFromSeconds(double realSeconds) => realSeconds / 60.0 / RealMinutesPerGameDay;
}

/// <summary>IDENTITY-004: a character joining another host's world brings appearance, skills and relationships, never
/// items or money. The host's world save stays the only authority there (SaveV2.Write refuses a non-authority).</summary>
public static class PortableCharacter
{
    public static SaveV2.Character GuestCopy(SaveV2.Character c) => new SaveV2.Character
    {
        id = c.id, name = c.name, appearance = c.appearance, humanity = c.humanity,
        skills = c.skills.Select(k => new SaveV2.KV { key = k.key, value = k.value }).ToList(),
        relationships = c.relationships.Select(r => new SaveV2.Relationship { otherId = r.otherId, kind = r.kind, value = r.value }).ToList(),
        // never items or money; no position (the host places the guest)
        inventory = new List<SaveV2.Item>(), moneyAccount = "", hasPosition = false,
    };
}
