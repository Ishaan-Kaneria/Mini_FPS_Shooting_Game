using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>
/// Private co-op over Netcode for GameObjects, first slice (M1.5, Docs/MULTIPLAYER.md). The host decides everything;
/// clients send requests and their own movement, never results:
/// <list type="bullet">
/// <item>a client says who it is in its connection request (PlayerId and game version). The host refuses a bad id,
/// another version, its own PlayerId or a full world before the connection exists, then binds the connection to the
/// CharacterId its world holds for that PlayerId (made on first join). A newer connection of the same PlayerId replaces
/// the old one: one character, never two. Nothing a client sends can name another character;</item>
/// <item>positions and facing travel as <see cref="WorldPos"/> (true coordinates), so each machine's floating origin
/// stays its own. The host refuses movement faster than anything in the game (<see cref="MaxSpeed"/>) unless it granted
/// that teleport, and corrects the client;</item>
/// <item>everyone else is drawn as a proxy (spawned when they appear, removed when they leave), placed from true
/// coordinates every frame and interpolated <see cref="interpolationDelay"/> behind the newest position;</item>
/// <item>the host streams tiles round every remote player too (<see cref="WorldStreamer.ExtraAnchors"/>), so its
/// physics and NPCs are real there; each client streams only round itself;</item>
/// <item>shared state (doors, lights) changes only on the host, by request, and is broadcast;</item>
/// <item>purchases and rewards are requests with a request id, decided once by <see cref="CoopWorld"/>, even across a
/// host restart;</item>
/// <item>a dropped character stays in the world, dormant, and the same PlayerId rebinds it on return.</item>
/// </list>
/// Named messages, not NetworkObjects: the slice needs no prefabs and no NetworkTransform (which sends local
/// positions). Offline play is untouched: <see cref="NetSession.StartSolo"/> is separate, and this starts only from an
/// explicit multiplayer choice, on the loopback for M1.5 (Relay is a later decision). Holds no static state except
/// <see cref="Instance"/>, cleared in its hook.
/// </summary>
public class CoopSession : MonoBehaviour
{
    public static CoopSession Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    public const ushort DefaultPort = 47_790;
    public const string Loopback = "127.0.0.1";
    public const int MaxPlayers = 8;
    /// <summary>Metres per second: the fastest thing in the game (a car flat out) with room to spare.</summary>
    public const float MaxSpeed = 60f;
    /// <summary>The basin is +-12.5 km; nothing true is further out than this.</summary>
    public const float WorldLimit = 13_000f;
    const string P = "coop.";
    const int HistoryLength = 600;
    /// <summary>Requests (buy, claim, state, teleport) a character may make: a burst of this many, refilled at RequestRate a second.</summary>
    public const float RequestBurst = 20f, RequestRate = 10f;
    const int MaxRefusals = 512, MaxReports = 256, MaxReportLength = 16 * 1024;

    [Header("Network")]
    [Tooltip("Seconds between position messages, each way.")]
    public float sendInterval = 0.05f;

    [Tooltip("Remote players are drawn this many seconds behind their newest position, so they move smoothly between messages.")]
    public float interpolationDelay = 0.1f;

    [Tooltip("Seconds between the host's saves of everyone's position.")]
    public float saveInterval = 5f;

    [Header("First slice")]
    [Tooltip("The host walks the shared NPC round a 20 m square, so its state visibly changes; off, it stands still.")]
    public bool npcPatrol = true;

    public NetworkManager Net { get; private set; }
    public UnityTransport Transport { get; private set; }
    public bool IsHost => Net != null && Net.IsServer;
    public bool Running => Net != null && Net.IsListening;
    public CoopWorld World { get; private set; }                 // host only
    public string PlayerId { get; private set; } = "";
    public string CharacterId { get; private set; } = "";        // this machine's own character, once welcomed
    public string WorldId { get; private set; } = "";
    public string NpcId { get; private set; } = "";
    public long Balance { get; private set; }
    public int Xp { get; private set; }
    public WorldPos WelcomePosition { get; private set; }
    public float WelcomeYaw { get; private set; }
    public bool Welcomed { get; private set; }
    public bool Returning { get; private set; }
    /// <summary>Client: the host went away (or refused us); <see cref="LostReason"/> says why.</summary>
    public bool HostLost { get; private set; }
    public string LostReason { get; private set; } = "";
    /// <summary>Host: connections replaced by a newer one of the same player.</summary>
    public int StaleReplaced { get; private set; }
    /// <summary>Client: how many times the host put this machine's character back.</summary>
    public int Corrections { get; private set; }

    /// <summary>The transform whose position is this machine's own character.</summary>
    public Transform Avatar;

    public struct Snap { public double at; public Vector3 truePos; public float yaw; }

    /// <summary>Someone else in the world, as this machine knows them.</summary>
    public class Remote
    {
        public string characterId = "";
        public WorldPos pos;
        public float yaw;
        public double hostTime;
        public GameObject proxy;
        public readonly List<Snap> snaps = new List<Snap>();
        public Vector3 True => pos.True;
    }

    public readonly Dictionary<string, Remote> Remotes = new Dictionary<string, Remote>();      // characterId -> remote
    public readonly Dictionary<string, int> State = new Dictionary<string, int>();               // this machine's copy of shared state
    public readonly List<string> Refusals = new List<string>();                                   // what was refused, and why
    public readonly Dictionary<ulong, string> Bound = new Dictionary<ulong, string>();            // host: ConnectionId -> CharacterId
    public readonly Dictionary<string, string> Results = new Dictionary<string, string>();        // client: requestId -> result
    public readonly Dictionary<string, string> Reports = new Dictionary<string, string>();        // host: what a client reported

    /// <summary>Host: every poses message it sent (host time -> each character's true position).</summary>
    public readonly List<KeyValuePair<double, Dictionary<string, Vector3>>> PoseHistory = new List<KeyValuePair<double, Dictionary<string, Vector3>>>();
    /// <summary>Client: every poses message it received, as received.</summary>
    public readonly List<KeyValuePair<double, Dictionary<string, Vector3>>> SeenHistory = new List<KeyValuePair<double, Dictionary<string, Vector3>>>();
    /// <summary>Host: each client's accepted positions by its sequence number.</summary>
    public readonly Dictionary<string, Dictionary<int, Vector3>> Received = new Dictionary<string, Dictionary<int, Vector3>>();
    /// <summary>Client: what it sent, by sequence number.</summary>
    public readonly Dictionary<int, Vector3> Sent = new Dictionary<int, Vector3>();
    public int LastSeq { get; private set; }

    public event Action<ulong, string> ClientBound;      // host: connection, characterId
    public event Action<ulong, string> ClientLeft;       // host
    public event Action<ulong, string, string> Message;  // host: connection, report key, value (tests pace on it)
    public event Action<string, string> Said;            // client: what the host said (tests)

    readonly Dictionary<ulong, string> _pending = new Dictionary<ulong, string>();          // host: approved, not yet connected
    readonly Dictionary<string, Snap> _accepted = new Dictionary<string, Snap>();           // host: last accepted position per character
    readonly Dictionary<string, Snap> _grants = new Dictionary<string, Snap>();             // host: granted teleports (at = expiry)
    readonly Dictionary<string, double> _nextCorrection = new Dictionary<string, double>();
    float _nextSend, _nextSave;
    bool _cleanupPending;

    static readonly Vector3 NpcHome = CoopWorld.SpawnTrue + new Vector3(12f, 0f, 8f);

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Stop();
    }

    // ------------------------------------------------------------------ starting and stopping

    /// <summary>
    /// Test diagnostics: connection events go to the player log, and Netcode logs at Developer level. Off in the game;
    /// the net test turns it on (a reconnect under packet loss that never completed, 2026-12-08, left no trace).
    /// </summary>
    [NonSerialized] public bool Trace;
    void T(string s) { if (Trace) Debug.Log($"[CoopTrace] {Time.realtimeSinceStartup:0.00} {s}"); }

    NetworkManager MakeManager(string address, ushort port)
    {
        var go = new GameObject("CoopNet");
        DontDestroyOnLoad(go);
        var utp = go.AddComponent<UnityTransport>();
        var nm = go.AddComponent<NetworkManager>();
        nm.NetworkConfig ??= new NetworkConfig();
        nm.NetworkConfig.NetworkTransport = utp;
        nm.NetworkConfig.EnableSceneManagement = false;
        nm.NetworkConfig.ConnectionApproval = true;          // part of the config hash: host and client both set it
        if (Trace) nm.LogLevel = LogLevel.Developer;
        utp.SetConnectionData(address, port, Loopback);      // M1.5: the loopback only (no LAN, no internet)
        Net = nm;
        Transport = utp;
        HostLost = false;
        LostReason = "";
        _cleanupPending = false;                          // nothing queued by a previous manager acts on this one
        return nm;
    }

    /// <summary>Hosts the world kept in <paramref name="worldFolder"/>; the host's own character joins at once.</summary>
    public bool StartHost(ushort port, string worldFolder)
    {
        if (Running) return false;
        PlayerId = NetIds.PlayerId();
        World = CoopWorld.LoadOrCreate(worldFolder);
        var nm = MakeManager(Loopback, port);
        nm.ConnectionApprovalCallback = Approve;
        nm.OnClientConnectedCallback += id => { if (Current(nm, "connect", id)) OnClientConnected(id); };
        nm.OnClientDisconnectCallback += id => { if (Current(nm, "disconnect", id)) OnClientDisconnected(id); };
        bool ok;
        try { ok = nm.StartHost(); }
        catch (Exception e) { Debug.LogWarning($"[CoopSession] host did not start: {e.Message}"); ok = false; }
        if (!ok) { Stop(); return false; }
        Register();
        var me = World.Join(PlayerId, Avatar != null ? TrueOf(Avatar.position) : CoopWorld.SpawnTrue);
        Bound[nm.LocalClientId] = me.characterId;
        CharacterId = me.characterId; WorldId = World.worldId; Balance = me.balance; Xp = me.xp;
        NpcId = World.Npcs.First().characterId;
        WelcomePosition = WorldPos.FromTrue(me.truePosition); WelcomeYaw = me.yaw;
        Welcomed = true;
        foreach (var e in World.state) State[e.key] = e.value;
        _nextSave = Time.unscaledTime + saveInterval;
        return true;
    }

    /// <summary>
    /// A connection attempt that has not connected after this long is abandoned and made again on a fresh transport
    /// connection. Unity Transport (Unity 6.6, package 6.6.0) can strand a client for good: when the host's connection
    /// accept is lost and another host packet (a heartbeat) arrives before the client's own retry, its fallback completes
    /// the client's outgoing connection as an *incoming* one (IsLocal is set only by the accept), and a client driver,
    /// which is not listening, disconnects incoming connections at once. The client then gets no connect and no disconnect
    /// event, ever (2026-12-10, relay trace of seed 701). A normal connect takes under a second even at 160 ms round trip.
    /// </summary>
    public const float ConnectStallSeconds = 6f;
    /// <summary>Fresh attempts before the client gives up and reports the host unreachable.</summary>
    public const int ConnectAttempts = 4;
    string _dialAddress, _dialVersion;
    ushort _dialPort;
    int _dialAttempt;
    double _dialStarted;
    /// <summary>
    /// A client of another version is let through the transport but never given a character: the host tells it why with
    /// its own reliable message and keeps the connection open until the client acknowledges it, or this many seconds.
    /// Netcode's own approval refusal sends its reason and closes the connection on the next frame, so a lost reason
    /// can never be resent (NetworkConnectionManager.HandleConnectionDisconnect; check 8c failed 4 of 13 lossy runs).
    /// </summary>
    public const float RefusalHoldSeconds = 5f;
    readonly Dictionary<ulong, (string why, double until)> _refusing = new Dictionary<ulong, (string, double)>();
    /// <summary>True only when the host said, in its refusal message, that the versions differ (the client's evidence).</summary>
    public bool RefusedForVersion { get; private set; }
    /// <summary>Refusal connections the host closed: acknowledged by the client, or after the hold ran out.</summary>
    public int RefusalsAcknowledged { get; private set; }
    public int RefusalsTimedOut { get; private set; }

    /// <summary>Connection attempts abandoned by the stall watchdog in this session (tests read it).</summary>
    public int StalledAttempts { get; private set; }
    /// <summary>Transport connection attempts made for the current join, the first included (tests read it).</summary>
    public int DialCount { get; private set; }
    /// <summary>The last join: attempts it took and seconds from its first attempt to the welcome (-1 before one).</summary>
    public int JoinAttempts { get; private set; }
    public double JoinSeconds { get; private set; } = -1;
    /// <summary>Events from an abandoned attempt's manager that were ignored (tests read it).</summary>
    public int StaleEventsIgnored { get; private set; }
    double _joinStarted;
    bool _refused;

    /// <summary>
    /// An abandoned attempt's manager lives on for a second (its shutdown flushes): its late connect or disconnect must not
    /// act on the session, or an old attempt's disconnect would tear down the new, good connection.
    /// </summary>
    bool Current(NetworkManager from, string what, ulong id)
    {
        if (from == Net) return true;
        StaleEventsIgnored++;
        T($"ignored a late {what} ({id}) from an abandoned attempt's manager");
        return false;
    }

    /// <summary>Joins a host. <paramref name="versionOverride"/> is for tests (a client of another version).</summary>
    public bool StartClient(string address, ushort port, string versionOverride = null)
    {
        if (Running) return false;
        _dialAddress = address; _dialPort = port; _dialVersion = versionOverride; _dialAttempt = 1;
        DialCount = 0; _refused = false; RefusedForVersion = false; _joinStarted = Now;
        return Dial();
    }

    bool Dial()
    {
        string address = _dialAddress; ushort port = _dialPort; string versionOverride = _dialVersion;
        _dialStarted = Now;
        DialCount++;
        PlayerId = NetIds.PlayerId();
        var nm = MakeManager(address, port);
        nm.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(PlayerId + "|" + (versionOverride ?? Application.version));
        nm.OnClientConnectedCallback += id => { if (Current(nm, "connect", id)) OnClientConnected(id); };
        nm.OnClientDisconnectCallback += id => { if (Current(nm, "disconnect", id)) OnClientDisconnected(id); };
        bool ok;
        T($"client start towards {address}:{port} (attempt {_dialAttempt})");
        try { ok = nm.StartClient(); }
        catch (Exception e) { Debug.LogWarning($"[CoopSession] client did not start: {e.Message}"); ok = false; }
        if (!ok) { Stop(); return false; }
        Register();
        return true;
    }

    /// <summary>
    /// Ends the session on this machine: the host saves its world and tells everyone why; the network shuts down and
    /// every proxy goes. Safe to call twice; a new session can start afterwards.
    /// </summary>
    public void Stop(string reason = "the host closed the world")
    {
        if (Net != null && Net.IsListening && Net.IsServer && World != null)
        {
            SendAll("bye", w => w.WriteValueSafe(reason));
            // Each client is also told by Netcode itself (its DisconnectReason), in case the bye races the disconnect.
            foreach (var id in Bound.Keys.Where(k => k != Net.LocalClientId).ToArray()) Net.DisconnectClient(id, reason);
        }
        if (World != null)
        {
            SavePositions();
            // The world is closing: everyone in it (the host too) is dormant where they stand until they join again.
            foreach (var c in World.Players) c.dormant = true;
            World.Save();
        }
        var old = Net;
        Net = null;                                       // first: the old manager's shutdown events are then stale (Current)
        if (old != null)
        {
            if (old.IsListening) old.Shutdown();          // queued messages (the bye) are flushed first
            Destroy(old.gameObject, 1f);                  // after the shutdown has run
        }
        Transport = null;
        World = null;
        foreach (var r in Remotes.Values) if (r.proxy != null) Destroy(r.proxy);
        Remotes.Clear(); Bound.Clear(); _pending.Clear(); _accepted.Clear(); _grants.Clear(); _nextCorrection.Clear(); _bucket.Clear(); _held.Clear(); HoldItem = null;
        Received.Clear(); PoseHistory.Clear(); SeenHistory.Clear(); State.Clear();
        Welcomed = false;
        if (WorldStreamer.Instance != null) WorldStreamer.Instance.ExtraAnchors.Clear();
    }

    /// <summary>Client: leave on purpose (the host marks the character dormant at once), then stop.</summary>
    public void Leave()
    {
        if (Running && !IsHost) Send("leave", NetworkManager.ServerClientId, w => w.WriteValueSafe(""));
        Stop("left");
    }

    void Register()
    {
        var m = Net.CustomMessagingManager;
        if (Net.IsServer)
        {
            m.RegisterNamedMessageHandler(P + "pos", OnPos);
            m.RegisterNamedMessageHandler(P + "tpreq", OnTeleportRequest);
            m.RegisterNamedMessageHandler(P + "statereq", OnStateRequest);
            m.RegisterNamedMessageHandler(P + "buy", OnBuy);
            m.RegisterNamedMessageHandler(P + "claim", OnClaim);
            m.RegisterNamedMessageHandler(P + "report", OnReport);
            m.RegisterNamedMessageHandler(P + "leave", OnLeave);
            m.RegisterNamedMessageHandler(P + "doorack", (id, r) =>
            {
                if (!_refusing.Remove(id)) return;
                RefusalsAcknowledged++;
                T($"connection {id}: refusal acknowledged, closed");
                Net.DisconnectClient(id);
            });
            foreach (var hostOnly in new[] { "welcome", "poses", "state", "result", "refused", "door", "correct", "tpgrant", "say", "bye" })
            {
                string n = hostOnly;
                m.RegisterNamedMessageHandler(P + n, (id, r) => Refuse(id, $"connection {id} sent '{n}', which only the host sends"));
            }
        }
        else
        {
            m.RegisterNamedMessageHandler(P + "welcome", OnWelcome);
            m.RegisterNamedMessageHandler(P + "poses", OnPoses);
            m.RegisterNamedMessageHandler(P + "state", (id, r) => { r.ReadValueSafe(out string k); r.ReadValueSafe(out int v); State[k] = v; });
            m.RegisterNamedMessageHandler(P + "result", (id, r) =>
            {
                r.ReadValueSafe(out string req); r.ReadValueSafe(out string res); r.ReadValueSafe(out long bal); r.ReadValueSafe(out int xp);
                Results[req] = res; Balance = bal; Xp = xp;
            });
            m.RegisterNamedMessageHandler(P + "refused", (id, r) => { r.ReadValueSafe(out string why); Note(why); });
            m.RegisterNamedMessageHandler(P + "door", (id, r) =>
            {
                // Turned away at the door: final, never retried. The host closes the connection once this is acknowledged.
                r.ReadValueSafe(out string why);
                if (Welcomed) return;
                _refused = true;
                RefusedForVersion = why.StartsWith("version ");
                LostReason = (RefusedForVersion ? "version mismatch: " : "refused: ") + why;
                T($"refused at the door: {why}");
                Send("doorack", NetworkManager.ServerClientId, w => w.WriteValueSafe(""));
            });
            m.RegisterNamedMessageHandler(P + "correct", (id, r) =>
            {
                r.ReadValueSafe(out WorldPos at); r.ReadValueSafe(out float yaw);
                Corrections++;
                if (Avatar != null) Avatar.SetPositionAndRotation(at.Local, Quaternion.Euler(0f, yaw, 0f));
            });
            m.RegisterNamedMessageHandler(P + "tpgrant", (id, r) =>
            {
                r.ReadValueSafe(out string req); r.ReadValueSafe(out WorldPos to); r.ReadValueSafe(out bool ok);
                Results[req] = ok ? "granted" : "refused";
                if (ok && Avatar != null) Avatar.position = to.Local;
            });
            m.RegisterNamedMessageHandler(P + "say", (id, r) => { r.ReadValueSafe(out string k); r.ReadValueSafe(out string v); Said?.Invoke(k, v); });
            m.RegisterNamedMessageHandler(P + "bye", (id, r) => { r.ReadValueSafe(out string why); LostReason = why; });
        }
    }

    // ------------------------------------------------------------------ host: who may connect

    static string Clip(string s) => s == null ? "" : s.Length > 48 ? s.Substring(0, 48) + "..." : s;

    void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.CreatePlayerObject = false;
        response.Pending = false;
        if (request.ClientNetworkId == NetworkManager.ServerClientId) { response.Approved = true; return; }

        string why = null, playerId = null;
        var payload = request.Payload;
        if (payload == null || payload.Length == 0 || payload.Length > 256) why = "no identity in the connection request";
        else
        {
            var parts = Encoding.UTF8.GetString(payload).Split('|');
            if (parts.Length != 2) why = "the identity in the connection request is malformed";
            else
            {
                playerId = parts[0];
                string version = parts[1];
                bool known = World.ByPlayer(playerId) != null && Bound.Values.Any(ch => World.ByCharacter(ch)?.playerId == playerId);
                if (!NetIds.IsValid(playerId, "pl_")) why = $"PlayerId {Clip(playerId)} is not valid";
                else if (version != Application.version) why = $"version {Clip(version)} is not the host's {Application.version}";
                else if (playerId == PlayerId) why = "that PlayerId is the host's own";
                else if (!known && Bound.Count + _pending.Count >= MaxPlayers) why = $"the world is full ({MaxPlayers} players)";
            }
        }
        bool versionRefusal = why != null && why.StartsWith("version ");
        response.Approved = why == null || versionRefusal;
        T($"approve connection {request.ClientNetworkId} player {Clip(playerId ?? "")}: {(why ?? "approved")}{(versionRefusal ? " (held open to deliver the refusal)" : "")}");
        if (versionRefusal) { _refusing[request.ClientNetworkId] = (why, double.MaxValue); Note($"connection {request.ClientNetworkId} refused: {why}"); }
        else if (why != null) { response.Reason = why; Note($"connection {request.ClientNetworkId} refused: {why}"); }
        else _pending[request.ClientNetworkId] = playerId;
    }

    void OnClientConnected(ulong id)
    {
        if (!Net.IsServer || id == Net.LocalClientId) { T($"connected as client {id}"); return; }
        T($"connection {id} connected (pending {_pending.ContainsKey(id)}, bound {Bound.Count})");
        if (_refusing.TryGetValue(id, out var refusal))
        {
            // No character, no world: only the reason, reliably, while the connection is still open.
            _refusing[id] = (refusal.why, Now + RefusalHoldSeconds);
            Send("door", id, w => w.WriteValueSafe(refusal.why));
            T($"connection {id}: refusal sent, held open up to {RefusalHoldSeconds} s for its acknowledgement");
            return;
        }
        if (!_pending.TryGetValue(id, out var playerId)) { Note($"connection {id} connected without approval"); Net.DisconnectClient(id, "no identity"); return; }
        _pending.Remove(id);

        // The same person back before the old connection timed out (a killed game, a dropped network): the old
        // connection is closed and the character moves to the new one. One character, never two.
        foreach (var stale in Bound.Where(b => b.Key != id && World.ByCharacter(b.Value)?.playerId == playerId).Select(b => b.Key).ToList())
        {
            Bound.Remove(stale);
            StaleReplaced++;
            T($"connection {stale} replaced by {id}");
            Net.DisconnectClient(stale, "replaced by a newer connection of the same player");
        }

        bool returning = World.ByPlayer(playerId) != null;
        var spawn = CoopWorld.SpawnTrue + new Vector3(4f * World.Players.Count(), 0f, 0f);
        var c = World.Join(playerId, spawn);
        Bound[id] = c.characterId;
        _accepted[c.characterId] = new Snap { at = Now, truePos = c.truePosition, yaw = c.yaw };
        Send("welcome", id, w =>
        {
            w.WriteValueSafe(World.worldId); w.WriteValueSafe(c.characterId); w.WriteValueSafe(WorldPos.FromTrue(c.truePosition));
            w.WriteValueSafe(c.yaw); w.WriteValueSafe(c.balance); w.WriteValueSafe(c.xp);
            w.WriteValueSafe(World.Npcs.First().characterId); w.WriteValueSafe(returning);
        });
        foreach (var e in World.state) Send("state", id, w => { w.WriteValueSafe(e.key); w.WriteValueSafe(e.value); });
        ClientBound?.Invoke(id, c.characterId);
    }

    void OnClientDisconnected(ulong id)
    {
        T($"disconnected {id} (server {Net != null && Net.IsServer}, reason \"{Net?.DisconnectReason}\")");
        if (Net == null) return;
        if (!Net.IsServer)
        {
            // The client side: the host is gone (or refused us). Cleaned up in Update, outside Netcode's callback.
            HostLost = true;
            if (string.IsNullOrEmpty(LostReason))
                LostReason = string.IsNullOrEmpty(Net.DisconnectReason) ? "disconnected"
                           : !Welcomed && Net.DisconnectReason.StartsWith("[Disconnect Event]") ? "the host closed the connection without saying why"
                           : Net.DisconnectReason;
            // A reason from the host's approval (not a transport event) is a refusal: final, never retried.
            if (!Welcomed && !string.IsNullOrEmpty(Net.DisconnectReason) && !Net.DisconnectReason.StartsWith("[Disconnect Event]")) _refused = true;
            _cleanupPending = true;
            return;
        }
        _pending.Remove(id);
        _refusing.Remove(id);
        if (!Bound.TryGetValue(id, out var ch)) return;     // a replaced connection: its character lives on elsewhere
        Bound.Remove(id);
        DropCharacter(ch);
        ClientLeft?.Invoke(id, ch);
    }

    void DropCharacter(string ch)
    {
        World.Leave(ch);                                    // dormant, kept, saved where it stood
        _accepted.Remove(ch);
        _grants.Remove(ch);
        if (Remotes.TryGetValue(ch, out var r)) { if (r.proxy != null) Destroy(r.proxy); Remotes.Remove(ch); }
    }

    // ------------------------------------------------------------------ host: requests

    string Who(ulong id, string what)
    {
        if (Bound.TryGetValue(id, out var ch)) return ch;
        Note($"'{what}' from connection {id}, which is not bound to a character: dropped");
        return null;
    }

    /// <summary>Remembers a refusal (the newest <see cref="MaxRefusals"/>, so a misbehaving client cannot grow it without end).</summary>
    void Note(string why)
    {
        Refusals.Add(why);
        if (Refusals.Count > MaxRefusals) Refusals.RemoveRange(0, Refusals.Count - MaxRefusals);
    }

    void Refuse(ulong id, string why)
    {
        Note(why);
        if (Net != null && id != Net.LocalClientId) Send("refused", id, w => w.WriteValueSafe(why));
    }

    readonly Dictionary<string, Snap> _bucket = new Dictionary<string, Snap>();   // host: request tokens per character (yaw = tokens)

    /// <summary>
    /// Host: true if this character may make another request now (a token bucket). Over the limit the request is dropped
    /// unrecorded, and the client hears so at most once a second: a client cannot grow the world file or the host's
    /// memory by sending requests in a loop.
    /// </summary>
    bool Allow(ulong id, string ch, string what)
    {
        double now = Now;
        var b = _bucket.TryGetValue(ch, out var x) ? x : new Snap { at = now, yaw = RequestBurst };
        b.yaw = Mathf.Min(RequestBurst, b.yaw + (float)(now - b.at) * RequestRate);
        b.at = now;
        bool ok = b.yaw >= 1f;
        if (ok) b.yaw -= 1f;
        _bucket[ch] = b;
        if (!ok && (!_nextCorrection.TryGetValue("rate:" + ch, out var next) || now >= next))
        {
            _nextCorrection["rate:" + ch] = now + 1.0;
            Refuse(id, $"{ch} '{what}' refused: too many requests (more than {RequestRate} a second)");
        }
        return ok;
    }

    static double Now => Time.realtimeSinceStartupAsDouble;

    static bool Plausible(Vector3 p) =>
        !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z) &&
        Mathf.Abs(p.x) <= WorldLimit && Mathf.Abs(p.z) <= WorldLimit && p.y > -1000f && p.y < 10000f;

    void OnPos(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "pos") is string ch)) return;
        r.ReadValueSafe(out int seq); r.ReadValueSafe(out WorldPos p); r.ReadValueSafe(out float yaw);
        var c = World.ByCharacter(ch);
        var to = p.True;
        double now = Now;
        bool granted = _grants.TryGetValue(ch, out var g) && now < g.at && Vector3.Distance(g.truePos, to) < 2f;
        string bad = !Plausible(to) ? "outside the world" : float.IsNaN(yaw) || float.IsInfinity(yaw) ? "facing is not a number" : null;
        if (bad == null && !granted && _accepted.TryGetValue(ch, out var last))
        {
            float allowed = MaxSpeed * (float)(now - last.at + 0.5) + 2f, moved = Vector3.Distance(last.truePos, to);
            if (moved > allowed) bad = $"moved {moved:0.0} m in {now - last.at:0.00} s (more than {allowed:0.0} m allowed)";
        }
        if (bad != null)
        {
            // Not accepted: the character stays where it was, and the client is put back (at most twice a second).
            if (!_nextCorrection.TryGetValue(ch, out var next) || now >= next)
            {
                _nextCorrection[ch] = now + 0.5;
                Refuse(id, $"{ch} position refused: {bad}; corrected");
                var back = _accepted.TryGetValue(ch, out var a) ? a.truePos : c.truePosition;
                Send("correct", id, w => { w.WriteValueSafe(WorldPos.FromTrue(back)); w.WriteValueSafe(c.yaw); });
            }
            return;
        }
        if (granted) _grants.Remove(ch);
        _accepted[ch] = new Snap { at = now, truePos = to, yaw = yaw };
        c.truePosition = to;
        c.yaw = yaw;
        if (!Received.TryGetValue(ch, out var got)) Received[ch] = got = new Dictionary<int, Vector3>();
        got[seq] = to;
        if (got.Count > HistoryLength) got.Remove(got.Keys.Min());
        Remember(ch, p, yaw, now);
    }

    void OnTeleportRequest(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "tpreq") is string ch) || !Allow(id, ch, "tpreq")) return;
        r.ReadValueSafe(out string req); r.ReadValueSafe(out WorldPos to);
        // Only to one of the world's own places (a way in, a station): otherwise a teleport would get round the speed check.
        bool inside = Plausible(to.True), ok = inside && World.IsPlace(to.True);
        if (ok) _grants[ch] = new Snap { at = Now + 5.0, truePos = to.True };
        else Refuse(id, inside ? $"{ch} asked to teleport to {to}: not a place of this world" : $"{ch} asked to teleport outside the world");
        req = Clip(req);
        Send("tpgrant", id, w => { w.WriteValueSafe(req); w.WriteValueSafe(to); w.WriteValueSafe(ok); });
    }

    void OnStateRequest(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "statereq") is string ch) || !Allow(id, ch, "statereq")) return;
        r.ReadValueSafe(out string req); r.ReadValueSafe(out string key); r.ReadValueSafe(out int value);
        if (!CoopWorld.MayRequest(key)) { Refuse(id, $"{ch} asked to set '{Clip(key)}': not shared state"); return; }
        HostSetState(key, value);
    }

    /// <summary>The host changes shared state (its own action, or a granted request) and everyone hears it.</summary>
    public void HostSetState(string key, int value)
    {
        World.Set(key, value);
        State[key] = value;
        SendAll("state", w => { w.WriteValueSafe(key); w.WriteValueSafe(value); });
    }

    /// <summary>The answer carries the request id as the client sent it (clipped), so even a refusal is matched up.</summary>
    void Answer(ulong id, string req, CoopWorld.Decided d) =>
        Send("result", id, w => { w.WriteValueSafe(Clip(req)); w.WriteValueSafe(d.result); w.WriteValueSafe(d.balanceAfter); w.WriteValueSafe(d.xpAfter); });

    struct HeldBuy { public ulong id; public string ch, req, item; public long price; public double at; }
    readonly List<HeldBuy> _held = new List<HeldBuy>();

    /// <summary>
    /// Host, for the M1.5 race test only: purchases of this item wait (in arrival order) instead of being decided, until
    /// <see cref="ReleaseHeld"/> decides them all in one host frame. Null (always, in the game): decided on arrival. Only
    /// the host's own code can set it; nothing a client sends changes it.
    /// </summary>
    public string HoldItem { get; set; }
    public int HeldCount => _held.Count;
    /// <summary>The held purchases' characters, in arrival order.</summary>
    public IEnumerable<string> HeldOrder => _held.Select(h => h.ch);

    /// <summary>Decides every held purchase now, in arrival order or reversed; returns the characters in the order decided.</summary>
    public List<string> ReleaseHeld(bool reversed)
    {
        var order = reversed ? Enumerable.Reverse(_held).ToList() : _held.ToList();
        _held.Clear();
        HoldItem = null;
        foreach (var h in order) Decide(h.id, h.ch, h.req, h.item, h.price);
        return order.Select(h => h.ch).ToList();
    }

    void Decide(ulong id, string ch, string req, string item, long price)
    {
        var d = World.Buy(req, ch, item, price);
        if (d.result.StartsWith("refused")) Note($"{ch} buy {Clip(req)}: {d.result}");
        Answer(id, req, d);
    }

    void OnBuy(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "buy") is string ch) || !Allow(id, ch, "buy")) return;
        r.ReadValueSafe(out string req); r.ReadValueSafe(out string claimed); r.ReadValueSafe(out string item); r.ReadValueSafe(out long price);
        if (!string.IsNullOrEmpty(claimed) && claimed != ch) { Refuse(id, $"{ch} asked to buy as {Clip(claimed)}: not theirs"); return; }
        if (HoldItem != null && item == HoldItem) { _held.Add(new HeldBuy { id = id, ch = ch, req = req, item = item, price = price, at = Now }); return; }
        Decide(id, ch, req, item, price);
    }

    void OnClaim(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "claim") is string ch) || !Allow(id, ch, "claim")) return;
        r.ReadValueSafe(out string req); r.ReadValueSafe(out string reward);
        var d = World.Claim(req, ch, reward);
        if (d.result.StartsWith("refused")) Note($"{ch} claim {Clip(req)}: {d.result}");
        Answer(id, req, d);
    }

    void OnReport(ulong id, FastBufferReader r)
    {
        if (Who(id, "report") == null) return;
        r.ReadValueSafe(out string k); r.ReadValueSafe(out string v);
        if (k.Length > CoopWorld.MaxName || v.Length > MaxReportLength || (!Reports.ContainsKey(k) && Reports.Count >= MaxReports)) { Note($"connection {id}: report '{Clip(k)}' too large, dropped"); return; }
        Reports[k] = v;
        Message?.Invoke(id, k, v);
    }

    void OnLeave(ulong id, FastBufferReader r)
    {
        if (!(Who(id, "leave") is string ch)) return;
        Bound.Remove(id);
        DropCharacter(ch);
        ClientLeft?.Invoke(id, ch);
        Net.DisconnectClient(id, "left");
    }

    /// <summary>The host's own purchase: the same ledger and rules as a client's.</summary>
    public CoopWorld.Decided HostBuy(string requestId, string item, long price)
    {
        var d = World.Buy(requestId, CharacterId, item, price);
        var me = World.ByCharacter(CharacterId); Balance = me.balance; Xp = me.xp;
        return d;
    }

    /// <summary>The host's own reward claim: the same ledger and rules as a client's.</summary>
    public CoopWorld.Decided HostClaim(string requestId, string reward)
    {
        var d = World.Claim(requestId, CharacterId, reward);
        var me = World.ByCharacter(CharacterId); Balance = me.balance; Xp = me.xp;
        return d;
    }

    /// <summary>Host: tell one client something (tests use it to pace the steps).</summary>
    public void Say(ulong id, string key, string value) => Send("say", id, w => { w.WriteValueSafe(key); w.WriteValueSafe(value); });

    /// <summary>Host: what it told everyone about a character at a given poses time (exact, from its own record).</summary>
    public bool PoseAt(double hostTime, string characterId, out Vector3 truePos)
    {
        truePos = default;
        foreach (var kv in PoseHistory)
            if (Math.Abs(kv.Key - hostTime) < 1e-9) return kv.Value.TryGetValue(characterId, out truePos);
        return false;
    }

    // ------------------------------------------------------------------ client: requests

    void OnWelcome(ulong id, FastBufferReader r)
    {
        r.ReadValueSafe(out string world); r.ReadValueSafe(out string ch); r.ReadValueSafe(out WorldPos at); r.ReadValueSafe(out float yaw);
        r.ReadValueSafe(out long bal); r.ReadValueSafe(out int xp); r.ReadValueSafe(out string npc); r.ReadValueSafe(out bool returning);
        WorldId = world; CharacterId = ch; WelcomePosition = at; WelcomeYaw = yaw; Balance = bal; Xp = xp; NpcId = npc; Returning = returning;
        if (Avatar != null) Avatar.SetPositionAndRotation(at.Local, Quaternion.Euler(0f, yaw, 0f));
        if (Remotes.TryGetValue(ch, out var self)) { if (self.proxy != null) Destroy(self.proxy); Remotes.Remove(ch); }   // never a proxy of itself
        JoinAttempts = DialCount; JoinSeconds = Now - _joinStarted;
        T($"welcomed after {JoinSeconds:0.00} s on attempt {JoinAttempts} (stalled attempts so far {StalledAttempts})");
        Welcomed = true;
    }

    void OnPoses(ulong id, FastBufferReader r)
    {
        // Poses are unreliable, the welcome is reliable: with delay and loss together the welcome's resend arrives a round
        // trip after poses that already list this client. Before the welcome this client cannot tell itself from the
        // others, and drew itself as a stranger that never went away (2026-12-08 condition matrix). Nothing before it.
        if (!Welcomed) return;
        r.ReadValueSafe(out double hostTime); r.ReadValueSafe(out int n);
        if (n < 0 || n > 4096) return;
        var seen = new Dictionary<string, Vector3>();
        double now = Now;
        for (int i = 0; i < n; i++)
        {
            r.ReadValueSafe(out string ch); r.ReadValueSafe(out WorldPos p); r.ReadValueSafe(out float yaw);
            seen[ch] = p.True;
            if (ch == CharacterId) continue;
            if (!Remotes.TryGetValue(ch, out var rem)) Remotes[ch] = rem = new Remote { characterId = ch };
            rem.hostTime = hostTime;
            Remember(ch, p, yaw, now);
        }
        // Absent from the newest list: left (dormant). Its proxy goes.
        foreach (var gone in Remotes.Keys.Where(k => !seen.ContainsKey(k)).ToList())
        {
            if (Remotes[gone].proxy != null) Destroy(Remotes[gone].proxy);
            Remotes.Remove(gone);
        }
        SeenHistory.Add(new KeyValuePair<double, Dictionary<string, Vector3>>(hostTime, seen));
        if (SeenHistory.Count > HistoryLength) SeenHistory.RemoveAt(0);
    }

    void Remember(string ch, WorldPos p, float yaw, double now)
    {
        if (!Remotes.TryGetValue(ch, out var rem)) Remotes[ch] = rem = new Remote { characterId = ch };
        rem.pos = p;
        rem.yaw = yaw;
        rem.snaps.Add(new Snap { at = now, truePos = p.True, yaw = yaw });
        while (rem.snaps.Count > 2 && rem.snaps[0].at < now - 2.0) rem.snaps.RemoveAt(0);
    }

    public void RequestState(string requestId, string key, int value) =>
        Send("statereq", NetworkManager.ServerClientId, w => { w.WriteValueSafe(requestId); w.WriteValueSafe(key); w.WriteValueSafe(value); });

    public void Buy(string requestId, string item, long expectedPrice, string claimedCharacter = "") =>
        Send("buy", NetworkManager.ServerClientId, w => { w.WriteValueSafe(requestId); w.WriteValueSafe(claimedCharacter); w.WriteValueSafe(item); w.WriteValueSafe(expectedPrice); });

    public void Claim(string requestId, string reward) =>
        Send("claim", NetworkManager.ServerClientId, w => { w.WriteValueSafe(requestId); w.WriteValueSafe(reward); });

    public void RequestTeleport(string requestId, Vector3 trueTarget) =>
        Send("tpreq", NetworkManager.ServerClientId, w => { w.WriteValueSafe(requestId); w.WriteValueSafe(WorldPos.FromTrue(trueTarget)); });

    public void Report(string key, string value) =>
        Send("report", NetworkManager.ServerClientId, w => { w.WriteValueSafe(key); w.WriteValueSafe(value); });

    /// <summary>For tests only: a client sending a message only the host may send.</summary>
    public void SendForbidden(string name) => Send(name, NetworkManager.ServerClientId, w => { w.WriteValueSafe("door:1"); w.WriteValueSafe(7); });

    // ------------------------------------------------------------------ every frame

    static Vector3 TrueOf(Vector3 local) => WorldStreamer.ToTrue(local);

    void Update()
    {
        if (_cleanupPending) { _cleanupPending = false; string why = LostReason; Stop(); HostLost = true; LostReason = why; return; }
        if (!Running) return;
        if (!Net.IsServer && !Net.IsConnectedClient && !HostLost && !_refused && Now - _dialStarted > ConnectStallSeconds)
        {
            // Stalled: no connect and no disconnect (see ConnectStallSeconds). A fresh attempt, or give up.
            StalledAttempts++;
            int attempt = _dialAttempt;
            T($"connection attempt {attempt} stalled after {ConnectStallSeconds} s with no event: {(attempt < ConnectAttempts ? "trying again" : "giving up")}");
            var (address, port, version) = (_dialAddress, _dialPort, _dialVersion);
            Stop("connection attempt stalled");
            if (attempt < ConnectAttempts && !_refused)
            {
                _dialAddress = address; _dialPort = port; _dialVersion = version; _dialAttempt = attempt + 1;
                if (Dial()) return;
            }
            HostLost = true;
            LostReason = $"could not reach the host ({attempt} attempts)";
            return;
        }
        double now = Now;
        if (IsHost) HostTick(now);
        PlaceProxies(now);

        if (Time.unscaledTime < _nextSend) return;
        _nextSend = Time.unscaledTime + sendInterval;
        if (IsHost) SendPoses(now);
        else if (Welcomed && Avatar != null)
        {
            int seq = ++LastSeq;
            var p = WorldPos.FromLocal(Avatar.position);
            float yaw = Avatar.eulerAngles.y;
            Sent[seq] = p.True;
            if (Sent.Count > HistoryLength) Sent.Remove(seq - HistoryLength);
            Send("pos", NetworkManager.ServerClientId, w => { w.WriteValueSafe(seq); w.WriteValueSafe(p); w.WriteValueSafe(yaw); }, NetworkDelivery.UnreliableSequenced);
        }
    }

    void HostTick(double now)
    {
        foreach (var r in _refusing.Where(r => now > r.Value.until).Select(r => r.Key).ToList())
        {
            _refusing.Remove(r); RefusalsTimedOut++;
            T($"connection {r}: refusal not acknowledged in {RefusalHoldSeconds} s, closed");
            Net.DisconnectClient(r);
        }
        var me = World.ByCharacter(CharacterId);
        if (Avatar != null && me != null) { me.truePosition = TrueOf(Avatar.position); me.yaw = Avatar.eulerAngles.y; }

        var npc = World.Npcs.FirstOrDefault();
        if (npc != null && npcPatrol)
        {
            // Round a 20 m square at 1.5 m/s: a host-owned NPC whose state changes all the time.
            float s = (float)(now * 1.5 % 80.0), f = s % 20f;
            int side = (int)(s / 20f);
            var off = side == 0 ? new Vector3(f, 0f, 0f) : side == 1 ? new Vector3(20f, 0f, f) : side == 2 ? new Vector3(20f - f, 0f, 20f) : new Vector3(0f, 0f, 20f - f);
            npc.truePosition = NpcHome + off;
            npc.yaw = 90f * side;
        }

        // The host keeps the world real round every remote player: their tiles stream in here too.
        var ws = WorldStreamer.Instance;
        if (ws != null)
        {
            ws.ExtraAnchors.Clear();
            foreach (var ch in Bound.Values)
                if (ch != CharacterId && World.ByCharacter(ch) is CoopWorld.Character c) ws.ExtraAnchors.Add(c.truePosition);
        }

        if (Time.unscaledTime >= _nextSave) { _nextSave = Time.unscaledTime + saveInterval; SavePositions(); World.Save(); }
    }

    void SavePositions()
    {
        if (World == null || Avatar == null) return;
        var me = World.ByCharacter(CharacterId);
        if (me != null) { me.truePosition = TrueOf(Avatar.position); me.yaw = Avatar.eulerAngles.y; }
    }

    void SendPoses(double now)
    {
        var live = World.characters.Where(c => c.npc || !c.dormant).ToList();
        var record = new Dictionary<string, Vector3>();
        foreach (var c in live) record[c.characterId] = WorldPos.FromTrue(c.truePosition).True;   // exactly what goes out
        PoseHistory.Add(new KeyValuePair<double, Dictionary<string, Vector3>>(now, record));
        if (PoseHistory.Count > HistoryLength) PoseHistory.RemoveAt(0);
        SendAll("poses", w =>
        {
            w.WriteValueSafe(now);
            w.WriteValueSafe(live.Count);
            foreach (var c in live) { w.WriteValueSafe(c.characterId); w.WriteValueSafe(WorldPos.FromTrue(c.truePosition)); w.WriteValueSafe(c.yaw); }
        }, NetworkDelivery.UnreliableSequenced);
    }

    /// <summary>Every proxy, placed from true coordinates in this machine's frame, <see cref="interpolationDelay"/> behind.</summary>
    void PlaceProxies(double now)
    {
        foreach (var rem in Remotes.Values)
        {
            if (rem.snaps.Count == 0) continue;
            if (rem.proxy == null)
            {
                rem.proxy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                rem.proxy.name = "Remote " + rem.characterId;
                var col = rem.proxy.GetComponent<Collider>();
                if (col != null) Destroy(col);     // people never collide as solids in this slice
            }
            Sample(rem.snaps, now - interpolationDelay, out var at, out var yaw);
            rem.proxy.transform.SetPositionAndRotation(WorldStreamer.ToLocal(at), Quaternion.Euler(0f, yaw, 0f));
        }
    }

    static void Sample(List<Snap> snaps, double t, out Vector3 at, out float yaw)
    {
        var last = snaps[snaps.Count - 1];
        if (t >= last.at || snaps.Count == 1) { at = last.truePos; yaw = last.yaw; return; }
        for (int i = snaps.Count - 1; i > 0; i--)
        {
            var a = snaps[i - 1]; var b = snaps[i];
            if (t >= a.at)
            {
                float k = b.at > a.at ? (float)((t - a.at) / (b.at - a.at)) : 1f;
                at = Vector3.Lerp(a.truePos, b.truePos, k);
                yaw = Mathf.LerpAngle(a.yaw, b.yaw, k);
                return;
            }
        }
        at = snaps[0].truePos; yaw = snaps[0].yaw;
    }

    /// <summary>The proxy's true position as drawn now (tests compare it with the real one).</summary>
    public bool ProxyTrue(string characterId, out Vector3 truePos)
    {
        truePos = default;
        if (!Remotes.TryGetValue(characterId, out var r) || r.proxy == null) return false;
        truePos = WorldStreamer.ToTrue(r.proxy.transform.position);
        return true;
    }

    /// <summary>Round-trip time to the host (client) or to a client (host), milliseconds; 0 if unknown.</summary>
    public ulong RttMs(ulong clientId) => Transport != null ? Transport.GetCurrentRtt(clientId) : 0;

    // ------------------------------------------------------------------ sending
    // Reliable messages go as ReliableFragmentedSequenced: Unity Transport sends it on the same ordered pipeline as
    // ReliableSequenced, but Netcode refuses a ReliableSequenced message over about 1.3 KB (a test report, a long state list).

    void Send(string name, ulong to, Action<FastBufferWriter> write, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced)
    {
        if (Net == null || !Net.IsListening) return;
        if (Net.IsServer && to == Net.LocalClientId) return;    // the host does not message itself
        if (Net.IsServer && !Net.ConnectedClients.ContainsKey(to)) return;   // gone (an answer decided after its client left)
        var w = new FastBufferWriter(256, Allocator.Temp, 64 * 1024);
        try { write(w); Net.CustomMessagingManager.SendNamedMessage(P + name, to, w, delivery); }
        finally { w.Dispose(); }
    }

    void SendAll(string name, Action<FastBufferWriter> write, NetworkDelivery delivery = NetworkDelivery.ReliableFragmentedSequenced)
    {
        if (Net == null || !Net.IsListening || !Net.IsServer) return;
        foreach (var id in Net.ConnectedClientsIds.ToArray()) if (id != Net.LocalClientId && Bound.ContainsKey(id)) Send(name, id, write, delivery);
    }
}
