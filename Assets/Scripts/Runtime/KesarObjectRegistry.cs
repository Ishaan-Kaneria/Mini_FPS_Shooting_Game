using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The one authoritative table of object instances and their locations for the Kesar game (lane E1, 2026-12-24; design
/// Docs/OBJECT_INTERACTION_AND_STORAGE.md sections 3, 4 and 7). Physics bodies and renderers read it; they never hold the
/// truth (<see cref="KesarObjectBody"/>).
/// - Every instance has a permanent id <c>I-&lt;world&gt;-&lt;counter&gt;</c>, never reused, even after it is retired (WORLD-006).
/// - Every instance is in exactly one place (<see cref="KesarObjectLocation"/>). A move is one operation that takes it out of one
///   place and puts it in the next, so no saved state can ever show it in two places or in none.
/// - Every change carries a request id; the same id twice returns the first answer and changes nothing (a held key, a resent
///   co-op intent). Only the authority applies a change (<see cref="NetSession.IsAuthority"/>: true in single player, which is a
///   host); a client's intent goes to the host. An intent that names where the object was is refused when it is no longer there
///   ("someone took it").
/// - Storage parts are records keyed by placement and part (WORLD-007, <see cref="KesarStorageRecord"/>); a move into or out of one
///   is refused while it is closed, locked, full, not for that category, or not the actor's (<see cref="KesarStorageAccess"/>).
/// - <see cref="Capture"/> and <see cref="Restore"/> give the whole table as plain data. Restoring a snapshot that names an id twice
///   (two save sections that disagree) keeps the copy with more moves and reports the other, never both.
/// Not wired into Save v2: the fields it needs there are a proposal for Ishaan (Docs/direction/e1/SAVE_PROPOSAL.md).
/// The current table is <see cref="Current"/>, cleared on subsystem registration.
/// </summary>
public sealed class KesarObjectRegistry
{
    [Serializable]
    public class Instance
    {
        public string instanceId, defId, owner = "";
        public int count = 1;
        public float condition = 1f;
        /// <summary>The one place it is now.</summary>
        public KesarObjectLocation at;
        /// <summary>Where it was before its last move: where Put back returns it.</summary>
        public KesarObjectLocation from;
        /// <summary>How many times it has moved: the newer copy wins at a duplicate check.</summary>
        public long moves;
        /// <summary>Game day it was last put on the ground (ITEM-004 expiry reads it).</summary>
        public double droppedGameDay;
    }

    [Serializable]
    public class Snapshot
    {
        public int version = 1;
        public string world = "";
        public long counter;
        public List<Instance> objects = new List<Instance>();
        public List<string> retired = new List<string>();
        public List<KesarStorageRecord> storage = new List<KesarStorageRecord>();
    }

    /// <summary>The table in use, or null.</summary>
    public static KesarObjectRegistry Current { get; set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Current = null; }

    public string WorldId { get; private set; }
    /// <summary>Whether this machine decides outcomes. Default: the network session's answer (true with no network).</summary>
    public Func<bool> Authority = () => NetSession.IsAuthority;
    /// <summary>The game day now, for ITEM-004 (set by whoever owns the clock).</summary>
    public Func<double> GameDay = () => 0.0;
    /// <summary>Whether a character is a member of a household (the household owner sets it).</summary>
    public Func<string, string, bool> IsMember = (h, c) => false;

    /// <summary>After every applied move: the instance, where it was, where it is now, and why.</summary>
    public event Action<Instance, KesarObjectLocation, KesarObjectLocation, string> Moved;

    readonly Dictionary<string, Instance> _objects = new Dictionary<string, Instance>();
    readonly HashSet<string> _retired = new HashSet<string>();
    readonly Dictionary<string, KesarStorageRecord> _storage = new Dictionary<string, KesarStorageRecord>();
    readonly Dictionary<string, string> _requests = new Dictionary<string, string>();
    long _counter;

    public KesarObjectRegistry(string worldId) { WorldId = string.IsNullOrEmpty(worldId) ? "W" : worldId; }

    public int Count => _objects.Count;
    public IEnumerable<Instance> All => _objects.Values;
    public Instance Get(string id) => id != null && _objects.TryGetValue(id, out var i) ? i : null;
    public bool IsRetired(string id) => _retired.Contains(id);
    public KesarStorageRecord Storage(string id) => id != null && _storage.TryGetValue(id, out var s) ? s : null;

    /// <summary>What is in a character's hand, or null.</summary>
    public Instance InHand(string character)
    {
        foreach (var i in _objects.Values) if (i.at.place == KesarPlace.Hand && i.at.holder == character) return i;
        return null;
    }

    public List<Instance> In(string storageId)
    {
        var r = new List<Instance>();
        foreach (var i in _objects.Values) if (i.at.place == KesarPlace.Container && i.at.holder == storageId) r.Add(i);
        r.Sort((a, b) => a.at.slot.CompareTo(b.at.slot));
        return r;
    }

    public int FreeSlot(string storageId)
    {
        var s = Storage(storageId); if (s == null) return -1;
        for (int k = 0; k < s.slots; k++)
        {
            bool used = false;
            foreach (var i in _objects.Values) if (i.at.place == KesarPlace.Container && i.at.holder == storageId && i.at.slot == k) { used = true; break; }
            if (!used) return k;
        }
        return -1;
    }

    // ------------------------------------------------------------------ storage records

    /// <summary>Declares a storage part once (the scene or the world data). A second declaration keeps the saved ownership and
    /// state and takes only the shape (slots, kind, accepts) from the design.</summary>
    public KesarStorageRecord DefineStorage(string placement, string part, string kind, string name = "", int slots = 0, string owner = "", string household = "", bool shared = false)
    {
        string id = KesarStorageRecord.IdOf(placement, part);
        var k = KesarObjectCatalog.StorageKind(kind);
        int n = slots > 0 ? slots : k != null ? k.slots : 1;
        if (_storage.TryGetValue(id, out var s)) { s.kind = kind; s.slots = n; if (!string.IsNullOrEmpty(name)) s.name = name; return s; }
        s = new KesarStorageRecord { storageId = id, placement = placement, part = part, kind = kind, name = name, slots = n, owner = owner ?? "", household = household ?? "", shared = shared };
        _storage[id] = s;
        return s;
    }

    /// <summary>The scene's doors say whether it is open (<see cref="KesarContainer.Sync"/>).</summary>
    public void SetStorageState(string storageId, bool open, bool locked)
    {
        var s = Storage(storageId); if (s == null) return;
        s.open = open; s.locked = locked;
    }

    /// <summary>Why an actor cannot reach into a storage part now (closed, locked, not theirs); empty when they can.</summary>
    public string WhyNotReach(string storageId, string actor) => KesarStorageAccess.WhyNot(Storage(storageId), actor, IsMember);

    /// <summary>Why an instance cannot go into a storage slot now; empty when it can. Slot -1: any free one.</summary>
    public string WhyNotStore(string instanceId, string storageId, int slot, string actor) => WhyNotStore(Get(instanceId), storageId, slot, actor);

    string WhyNotStore(Instance i, string storageId, int slot, string actor)
    {
        var s = Storage(storageId);
        if (i == null) return "unknown object";
        if (s == null) return "unknown storage";
        string why = WhyNotReach(storageId, actor); if (why.Length > 0) return why;
        var d = KesarObjectCatalog.Def(i.defId);
        if (d == null) return "unknown object";
        if (!s.Takes(d.category)) return $"The {s.Noun} is not for {d.category}.";
        if (slot < 0) return FreeSlot(storageId) < 0 ? $"The {s.Noun} is full." : "";
        if (slot >= s.slots) return "no such slot";
        foreach (var o in _objects.Values) if (o != i && o.at.place == KesarPlace.Container && o.at.holder == storageId && o.at.slot == slot) return "That place is taken.";
        return "";
    }

    // ------------------------------------------------------------------ requests

    bool Seen(string requestId, out string prior) => _requests.TryGetValue(requestId, out prior);
    string Remember(string requestId, string result) { _requests[requestId] = result; return result; }

    string NextId() { _counter++; return $"I-{WorldId}-{_counter:000000}"; }

    /// <summary>Makes a new instance in one place. "ok:&lt;instanceId&gt;" or "refused:&lt;why&gt;".</summary>
    public string Create(string requestId, string defId, KesarObjectLocation at, string owner = "", string actor = "")
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        if (!Authority()) return "refused:not the host";
        if (KesarObjectCatalog.Def(defId) == null) return Remember(requestId, "refused:unknown definition " + defId);
        if (at.place == KesarPlace.None) return Remember(requestId, "refused:nowhere");
        string id = NextId();
        var i = new Instance { instanceId = id, defId = defId, owner = owner ?? "", at = at, from = at, droppedGameDay = at.place == KesarPlace.Ground ? GameDay() : 0 };
        string why = WhyNotEnter(i, at, actor);
        if (why.Length > 0) { _counter--; return Remember(requestId, "refused:" + why); }
        _objects[id] = i;
        Moved?.Invoke(i, KesarObjectLocation.Nowhere, at, "created");
        return Remember(requestId, "ok:" + id);
    }

    /// <summary>Moves an instance that is at <paramref name="expectedFrom"/> to <paramref name="to"/>, for <paramref name="actor"/>.
    /// "ok:moved" or "refused:&lt;why&gt;". The same request id twice changes nothing.</summary>
    public string Move(string requestId, string instanceId, KesarObjectLocation expectedFrom, KesarObjectLocation to, string actor, string why = "")
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        if (!Authority()) return "refused:not the host";
        if (IsRetired(instanceId)) return Remember(requestId, "refused:gone");
        var i = Get(instanceId);
        if (i == null) return Remember(requestId, "refused:unknown object");
        if (!i.at.SameSpot(expectedFrom)) return Remember(requestId, "refused:someone took it");
        if (to.place == KesarPlace.None) return Remember(requestId, "refused:nowhere");
        if (i.at.place == KesarPlace.Container)
        {
            string out_ = WhyNotReach(i.at.holder, actor);
            if (out_.Length > 0) return Remember(requestId, "refused:" + out_);
        }
        string w = WhyNotEnter(i, to, actor);
        if (w.Length > 0) return Remember(requestId, "refused:" + w);
        var was = i.at;
        i.from = was; i.at = to; i.moves++;
        if (to.place == KesarPlace.Ground) i.droppedGameDay = GameDay();
        Moved?.Invoke(i, was, to, why);
        return Remember(requestId, "ok:moved");
    }

    string WhyNotEnter(Instance i, KesarObjectLocation to, string actor)
    {
        switch (to.place)
        {
            case KesarPlace.Hand:
                var held = InHand(to.holder);
                if (held != null && held != i) return "hands full";
                var d = KesarObjectCatalog.Def(i.defId);
                if (d != null && !d.grabbable) return "too heavy or fixed to lift";
                return "";
            case KesarPlace.Container:
                if (to.slot < 0) return "no slot named";
                return WhyNotStore(i, to.holder, to.slot, actor);
            default: return "";
        }
    }

    /// <summary>A body at rest on the ground has a new pose (it rolled, it was knocked): updates the record without a request, on
    /// the authority only. Crossing into another region is recorded the same way: still one place.</summary>
    public bool NoteRest(string instanceId, KesarObjectLocation ground)
    {
        var i = Get(instanceId);
        if (i == null || ground.place != KesarPlace.Ground || i.at.place != KesarPlace.Ground || !Authority()) return false;
        bool region = i.at.holder != ground.holder;
        var was = i.at; i.at = ground;
        if (region) { i.moves++; Moved?.Invoke(i, was, ground, "rolled into another region"); }
        return true;
    }

    /// <summary>Ownership changes (a payment, a gift): the hook a payment calls once it has been applied. "ok:owner" or "refused:..".</summary>
    public string SetOwner(string requestId, string instanceId, string owner, string why = "")
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        if (!Authority()) return "refused:not the host";
        var i = Get(instanceId);
        if (i == null) return Remember(requestId, "refused:unknown object");
        i.owner = owner ?? "";
        return Remember(requestId, "ok:owner");
    }

    /// <summary>The instance is used up or destroyed: its id is retired and never given again (WORLD-006).</summary>
    public string Retire(string requestId, string instanceId, string why = "")
    {
        if (string.IsNullOrEmpty(requestId)) return "refused:no request id";
        if (Seen(requestId, out var prior)) return prior;
        if (!Authority()) return "refused:not the host";
        var i = Get(instanceId);
        if (i == null) return Remember(requestId, "refused:unknown object");
        _objects.Remove(instanceId); _retired.Add(instanceId);
        Moved?.Invoke(i, i.at, KesarObjectLocation.Nowhere, "retired " + why);
        return Remember(requestId, "ok:retired");
    }

    // ------------------------------------------------------------------ the invariant

    /// <summary>Everything that breaks "one instance, one place": an instance nowhere, two in one storage slot, two in one hand, a
    /// slot outside its storage, unknown storage, a live id also retired, a counter behind an id it issued. Empty when sound.</summary>
    public List<string> Problems()
    {
        var r = new List<string>();
        var slots = new Dictionary<string, string>(); var hands = new Dictionary<string, string>();
        foreach (var i in _objects.Values)
        {
            if (i.at.place == KesarPlace.None) r.Add($"{i.instanceId} is nowhere");
            if (_retired.Contains(i.instanceId)) r.Add($"{i.instanceId} is live and retired");
            if (i.at.place == KesarPlace.Container)
            {
                var s = Storage(i.at.holder);
                if (s == null) r.Add($"{i.instanceId} is in unknown storage {i.at.holder}");
                else if (i.at.slot < 0 || i.at.slot >= s.slots) r.Add($"{i.instanceId} is in slot {i.at.slot} of {s.storageId} ({s.slots} slots)");
                string key = i.at.holder + "#" + i.at.slot;
                if (slots.TryGetValue(key, out var other)) r.Add($"{i.instanceId} and {other} share {key}"); else slots[key] = i.instanceId;
            }
            if (i.at.place == KesarPlace.Hand)
            {
                if (hands.TryGetValue(i.at.holder, out var other)) r.Add($"{i.instanceId} and {other} are both in {i.at.holder}'s hand"); else hands[i.at.holder] = i.instanceId;
            }
            long n = CounterOf(i.instanceId);
            if (n > _counter) r.Add($"{i.instanceId} is past the counter {_counter}");
        }
        return r;
    }

    long CounterOf(string id)
    {
        string pre = $"I-{WorldId}-";
        return id != null && id.StartsWith(pre, StringComparison.Ordinal) && long.TryParse(id.Substring(pre.Length), out long n) ? n : 0;
    }

    // ------------------------------------------------------------------ snapshot

    public Snapshot Capture()
    {
        var s = new Snapshot { world = WorldId, counter = _counter };
        foreach (var i in _objects.Values) s.objects.Add(JsonUtility.FromJson<Instance>(JsonUtility.ToJson(i)));
        s.objects.Sort((a, b) => string.CompareOrdinal(a.instanceId, b.instanceId));
        s.retired.AddRange(_retired); s.retired.Sort(string.CompareOrdinal);
        foreach (var st in _storage.Values) s.storage.Add(JsonUtility.FromJson<KesarStorageRecord>(JsonUtility.ToJson(st)));
        s.storage.Sort((a, b) => string.CompareOrdinal(a.storageId, b.storageId));
        return s;
    }

    /// <summary>Replaces the table with a snapshot. An id named twice keeps the copy with more moves (the later one on a tie) and
    /// reports the other; a retired id that also appears live stays retired. Returns what it repaired (empty when the snapshot was
    /// sound). The counter never goes back below an id it holds.</summary>
    public List<string> Restore(Snapshot s)
    {
        var repaired = new List<string>();
        _objects.Clear(); _retired.Clear(); _storage.Clear(); _requests.Clear();
        if (s == null) return repaired;
        WorldId = string.IsNullOrEmpty(s.world) ? WorldId : s.world;
        _counter = s.counter;
        foreach (var r in s.retired ?? new List<string>()) if (!string.IsNullOrEmpty(r)) _retired.Add(r);
        foreach (var st in s.storage ?? new List<KesarStorageRecord>()) if (st != null && !string.IsNullOrEmpty(st.storageId)) _storage[st.storageId] = st;
        foreach (var i in s.objects ?? new List<Instance>())
        {
            if (i == null || string.IsNullOrEmpty(i.instanceId)) continue;
            if (_retired.Contains(i.instanceId)) { repaired.Add($"{i.instanceId}: retired, its live copy at {i.at} dropped"); continue; }
            if (_objects.TryGetValue(i.instanceId, out var had))
            {
                var keep = i.moves >= had.moves ? i : had; var lose = keep == i ? had : i;
                _objects[i.instanceId] = keep;
                repaired.Add($"{i.instanceId}: in two places; kept {keep.at} (moves {keep.moves}), dropped {lose.at} (moves {lose.moves})");
                continue;
            }
            _objects[i.instanceId] = i;
            _counter = Math.Max(_counter, CounterOf(i.instanceId));
        }
        foreach (var r in _retired) _counter = Math.Max(_counter, CounterOf(r));
        return repaired;
    }
}
