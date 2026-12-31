using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// One co-op world as the host keeps it (M1.5): its WorldId, the roster (PlayerId -> CharacterId), every character's
/// true position, facing, account and progress, the shared NPCs, shared object state (doors, lights), stock, one-time
/// rewards, and the ledger of requests already decided, so a resent request is answered again and never applied twice,
/// even after the host restarts (Docs/MULTIPLAYER.md "Simultaneous purchases", "Reconnecting"). Money, property and
/// progress stay with this world (his decision 2026-12-06). Plain C#: no rendering, no NGO, so a dedicated server or a
/// test runs it as it is.
///
/// Saved as one JSON file in the host's world folder with an atomic write (temporary file, then replace); a bad file is
/// kept as .bad. This is the M1.5 slice of save v2 (WORLD_ARCHITECTURE.md), separate from world.json and PlayerPrefs:
/// it never touches the single-player wallet, world save or SaveMigration. Not thread-safe; the host calls it from the
/// main thread.
/// </summary>
[Serializable]
public class CoopWorld
{
    public const int Version = 1;
    public const string FileName = "coop_world.json";
    public const int StartingBalance = 1000;     // test credits of this world; currency names are still his decision
    public const int XpPerLevel = 100;
    /// <summary>Longest item, reward or state name the host accepts from a client; longer is refused unrecorded.</summary>
    public const int MaxName = 64;
    /// <summary>A teleport is granted only to within this many metres of one of the world's places.</summary>
    public const float PlaceRadius = 5f;

    /// <summary>Where a new character first stands, true coordinates (inside the first test tile).</summary>
    public static readonly Vector3 SpawnTrue = new Vector3(50f, 1f, 50f);
    /// <summary>The seeded test station, far from the start (another 256 m tile), where a teleport may go.</summary>
    public static readonly Vector3 TestStation = new Vector3(420f, 1f, 420f);

    [Serializable] public class Character
    {
        public string characterId = "", playerId = "", name = "";
        public bool npc;
        public Vector3 truePosition;
        public float yaw;
        public long balance;
        public int xp;
        public bool dormant;
        public int joins;

        public int Level => xp / XpPerLevel;
    }

    [Serializable] public class Entry { public string key = ""; public int value; }

    /// <summary>A reward that exists once in this world (a crate, a bounty): whoever claims it first has it.</summary>
    [Serializable] public class Reward { public string id = ""; public int coins, xp; public string claimedBy = ""; }

    /// <summary>Who owns a one-of-a-kind thing (stock that was limited when bought): one record per item, ever.</summary>
    [Serializable] public class Owned { public string item = "", characterId = "", requestId = ""; }

    [Serializable] public class Decided
    {
        public string requestId = "", characterId = "", action = "", item = "", result = "";
        public long amount, balanceAfter;
        public int xpAfter;
    }

    public int version = Version;
    public string worldId = "";
    public List<Character> characters = new List<Character>();
    public List<Entry> state = new List<Entry>();
    public List<Entry> stock = new List<Entry>();
    public List<Reward> rewards = new List<Reward>();
    public List<Decided> ledger = new List<Decided>();
    public List<Owned> property = new List<Owned>();
    /// <summary>
    /// Places a teleport may be granted to (true coordinates): way-ins, stations, doors between districts. M1.5 seeds the
    /// start and one test station; the game will list its own.
    /// </summary>
    public List<Vector3> places = new List<Vector3>();

    [NonSerialized] public string path;

    // ------------------------------------------------------------------ load / save

    public static CoopWorld LoadOrCreate(string folder)
    {
        Directory.CreateDirectory(folder);
        string p = Path.Combine(folder, FileName);
        CoopWorld w = null;
        if (File.Exists(p))
        {
            try { w = JsonUtility.FromJson<CoopWorld>(File.ReadAllText(p)); }
            catch (Exception e) { Debug.LogWarning($"[CoopWorld] {p} unreadable ({e.Message}); kept as .bad"); File.Copy(p, p + ".bad", true); }
        }
        if (w == null || !NetIds.IsValid(w.worldId, "wd_"))
        {
            w = new CoopWorld { worldId = NetIds.New("wd_") };
            w.characters.Add(new Character { characterId = NetIds.New("ch_"), name = "Vendor", npc = true, truePosition = SpawnTrue + new Vector3(12f, 0f, 8f) });
            w.stock.Add(new Entry { key = "item:bread", value = -1 });          // -1: unlimited
            w.stock.Add(new Entry { key = "item:unique_car", value = 1 });
            w.rewards.Add(new Reward { id = "reward:crate_1", coins = 50, xp = 40 });
            w.rewards.Add(new Reward { id = "reward:crate_2", coins = 25, xp = 70 });
            w.places.Add(SpawnTrue);
            w.places.Add(TestStation);
        }
        w.path = p;
        return w;
    }

    public static void WriteAtomic(string path, string text)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    public void Save() => WriteAtomic(path, JsonUtility.ToJson(this, true));

    // ------------------------------------------------------------------ roster

    public Character ByCharacter(string id) => characters.FirstOrDefault(c => c.characterId == id);
    public Character ByPlayer(string playerId) => characters.FirstOrDefault(c => !c.npc && c.playerId == playerId);
    public IEnumerable<Character> Npcs => characters.Where(c => c.npc);
    public IEnumerable<Character> Players => characters.Where(c => !c.npc);

    /// <summary>The character of this PlayerId in this world, made on first join. Never by index.</summary>
    public Character Join(string playerId, Vector3 spawnTrue)
    {
        var c = ByPlayer(playerId);
        if (c == null)
        {
            c = new Character { characterId = NetIds.New("ch_"), playerId = playerId, name = "Player", truePosition = spawnTrue, balance = StartingBalance };
            characters.Add(c);
        }
        c.dormant = false;
        c.joins++;
        Save();
        return c;
    }

    /// <summary>The character's player left: it stays in the world, dormant, where it stood.</summary>
    public void Leave(string characterId)
    {
        var c = ByCharacter(characterId);
        if (c == null) return;
        c.dormant = true;
        Save();
    }

    // ------------------------------------------------------------------ shared state

    public static string[] SharedPrefixes => new[] { "door:", "light:" };
    public static bool MayRequest(string key) => key != null && key.Length <= MaxName && SharedPrefixes.Any(key.StartsWith);

    /// <summary>True if <paramref name="truePos"/> is one of the world's places (a teleport may be granted there).</summary>
    public bool IsPlace(Vector3 truePos) => places.Any(p => Vector3.Distance(p, truePos) <= PlaceRadius);

    public Owned OwnerOf(string item) => property.FirstOrDefault(o => o.item == item);

    public int Get(string key) => state.FirstOrDefault(e => e.key == key)?.value ?? 0;

    public void Set(string key, int value)
    {
        var e = state.FirstOrDefault(x => x.key == key);
        if (e == null) state.Add(e = new Entry { key = key });
        e.value = value;
        Save();
    }

    // ------------------------------------------------------------------ decisions (money, rewards)

    /// <summary>
    /// A request already decided: its first answer again, prefixed "repeat:", changing nothing. Null if it is new.
    /// A request id that belongs to another character is refused ("not yours"), so nobody can learn or replay
    /// another player's decisions.
    /// </summary>
    Decided Repeat(string requestId, string characterId, string action)
    {
        var done = ledger.FirstOrDefault(d => d.requestId == requestId);
        if (done == null) return null;
        var c = ByCharacter(characterId);
        if (done.characterId != characterId)
            return new Decided { requestId = requestId, characterId = characterId, action = done.action, result = "refused: request id not yours", balanceAfter = c?.balance ?? 0, xpAfter = c?.xp ?? 0 };
        if (done.action != action)
            return new Decided { requestId = requestId, characterId = characterId, action = action, result = "refused: request id used for another action", balanceAfter = c?.balance ?? 0, xpAfter = c?.xp ?? 0 };
        return new Decided { requestId = done.requestId, characterId = done.characterId, action = done.action, item = done.item, amount = 0, balanceAfter = c?.balance ?? 0, xpAfter = c?.xp ?? 0, result = "repeat:" + done.result };
    }

    /// <summary>The slice's price list: bread, and one-of-a-kind cars (any item:unique_car*).</summary>
    /// <summary>A request refused before it is decided: not recorded, and it carries the character's real balance and XP.</summary>
    Decided Refused(string characterId, string action, string why)
    {
        var c = ByCharacter(characterId);
        return new Decided { characterId = characterId, action = action, result = why, balanceAfter = c?.balance ?? 0, xpAfter = c?.xp ?? 0 };
    }

    public static int Price(string item) => item == "item:bread" ? 10 : item != null && item.StartsWith("item:unique_car") ? 500 : -1;

    /// <summary>
    /// One purchase request, decided once: refuse, charge, then grant. The buyer is the character bound to the sending
    /// connection, never a character named in the request.
    /// </summary>
    public Decided Buy(string requestId, string characterId, string item, long expectedPrice)
    {
        if (!NetIds.IsValid(requestId, "rq_")) return Refused(characterId, "buy", "refused: bad request id");
        if (item == null || item.Length > MaxName) return Refused(characterId, "buy", "refused: bad item");
        var again = Repeat(requestId, characterId, "buy");
        if (again != null) return again;
        var c = ByCharacter(characterId);
        var d = new Decided { requestId = requestId, characterId = characterId, action = "buy", item = item };
        int price = Price(item);
        var s = stock.FirstOrDefault(e => e.key == item);
        if (c == null || c.npc) d.result = "no such buyer";
        else if (price < 0 || s == null) d.result = "no such item";
        else if (price != expectedPrice) d.result = "price changed";
        else if (s.value == 0) d.result = "sold";
        else if (c.balance < price) d.result = "cannot afford";
        else
        {
            c.balance -= price;
            if (s.value > 0)
            {
                s.value--;
                // Limited stock is property: one owner per item, recorded with the sale in the same save.
                property.Add(new Owned { item = item, characterId = characterId, requestId = requestId });
            }
            d.amount = price;
            d.result = "bought";
        }
        d.balanceAfter = c?.balance ?? 0;
        d.xpAfter = c?.xp ?? 0;
        ledger.Add(d);
        Save();
        return d;
    }

    /// <summary>
    /// Claims a one-time reward for a character: its coins and XP are granted once, to the first claimer, ever. A second
    /// claim (by anyone) is "already claimed"; the same request again is a repeat that grants nothing.
    /// </summary>
    public Decided Claim(string requestId, string characterId, string rewardId)
    {
        if (!NetIds.IsValid(requestId, "rq_")) return Refused(characterId, "claim", "refused: bad request id");
        if (rewardId == null || rewardId.Length > MaxName) return Refused(characterId, "claim", "refused: bad reward");
        var again = Repeat(requestId, characterId, "claim");
        if (again != null) return again;
        var c = ByCharacter(characterId);
        var r = rewards.FirstOrDefault(x => x.id == rewardId);
        var d = new Decided { requestId = requestId, characterId = characterId, action = "claim", item = rewardId };
        if (c == null || c.npc) d.result = "no such claimer";
        else if (r == null) d.result = "no such reward";
        else if (!string.IsNullOrEmpty(r.claimedBy)) d.result = "already claimed";
        else
        {
            r.claimedBy = characterId;
            c.balance += r.coins;
            c.xp += r.xp;
            d.amount = r.coins;
            d.result = "claimed";
        }
        d.balanceAfter = c?.balance ?? 0;
        d.xpAfter = c?.xp ?? 0;
        ledger.Add(d);
        Save();
        return d;
    }
}
