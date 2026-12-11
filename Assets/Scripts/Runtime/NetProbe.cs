using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The M1.5 two-process check (Docs/MULTIPLAYER.md "M1.5"), run by Tools/net-test.sh on a small headless Linux build
/// (FPSKitBatch.BuildNetTest). Does nothing without <c>-fpskitnet</c>. Roles:
/// <list type="bullet">
/// <item><c>-fpskitnet host -fpskitnetphase 1</c>: hosts a new world and runs the checks with client phase A, a refused
/// client and client phase B, then closes the world and opens and closes it twice more in the same process;</item>
/// <item><c>-fpskitnet host -fpskitnetphase 2</c>: a new host process on the same world folder (save and reload),
/// checked with client phase C;</item>
/// <item><c>-fpskitnet client -fpskitnetphase A|B|C</c>: A runs identities, movement, streaming, shared state, money,
/// rewards and refused requests and is then killed with SIGKILL; B is the same profile restarted (rejoin) and stays
/// until the host closes; C joins the restarted host and leaves on purpose;</item>
/// <item><c>-fpskitnet badclient</c>: a client of another game version, which must be refused at the door.</item>
/// </list>
/// Also: <c>-fpskitnetdir</c> profile folder (its own PlayerId), <c>-fpskitnetout</c> report file,
/// <c>-fpskitnetport</c> the port a client dials (a lossy relay in between for the lossy run). The host decides every
/// check and writes PASS/FAIL lines; a client reports what it saw through the session's report message, so a check
/// passes only if it held on both machines. Holds no static state.
/// </summary>
public class NetProbe : MonoBehaviour
{
    public const ushort Port = CoopSession.DefaultPort;
    public static string[] TileNames => new[] { "NetTile_00", "NetTile_10", "NetTile_01", "NetTile_11" };
    public static Vector3 FarSpot => CoopWorld.TestStation;     // inside NetTile_11, far from NetTile_00: a place of the world

    const ulong Unset = ulong.MaxValue;
    string _role, _out, _phase, _dir;
    ushort _dial = Port;
    readonly List<string> _lines = new List<string>();
    CoopSession _s;
    WorldStreamer _streamer;
    Transform _avatar;
    static CultureInfo Inv => CultureInfo.InvariantCulture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var a = Environment.GetCommandLineArgs();
        string Arg(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        var role = Arg("-fpskitnet");
        if (role == null) return;
        var go = new GameObject("NetProbe");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<NetProbe>();
        p._role = role; p._out = Arg("-fpskitnetout") ?? "net-report.txt"; p._phase = Arg("-fpskitnetphase") ?? "A"; p._dir = NetIds.ProfileRoot();
        if (ushort.TryParse(Arg("-fpskitnetport"), out var port)) p._dial = port;
    }

    // ------------------------------------------------------------------ reporting

    void Line(string s)
    {
        _lines.Add(s);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_out)));
        File.WriteAllLines(_out, _lines);
        Debug.Log("[NetProbe] " + s);
    }

    void Check(string id, bool ok, string what) => Line($"{(ok ? "PASS" : "FAIL")} {id}: {what}");

    static string V(Vector3 v) => string.Format(Inv, "{0:0.0000},{1:0.0000},{2:0.0000}", v.x, v.y, v.z);
    static string F(double d) => d.ToString("R", Inv);
    static Vector3 PV(string s) { var p = s.Split(','); return new Vector3(float.Parse(p[0], Inv), float.Parse(p[1], Inv), float.Parse(p[2], Inv)); }
    static string Cm(float metres) => (metres * 100f).ToString("0.000", Inv) + " cm";

    static string Stats(List<ulong> xs)
    {
        if (xs.Count == 0) return "no samples";
        var s = xs.OrderBy(x => x).ToList();
        return $"min {s[0]} / median {s[s.Count / 2]} / max {s[s.Count - 1]} ms ({s.Count} samples)";
    }

    // ------------------------------------------------------------------ the scene every role shares

    void Setup(Vector3 avatarTrue)
    {
        var sg = new GameObject("NetStreamer");
        _streamer = sg.AddComponent<WorldStreamer>();
        _streamer.tiles = new[]
        {
            new WorldStreamer.Tile { scene = "NetTile_00", min = new Vector2(0f, 0f) },
            new WorldStreamer.Tile { scene = "NetTile_10", min = new Vector2(256f, 0f) },
            new WorldStreamer.Tile { scene = "NetTile_01", min = new Vector2(0f, 256f) },
            new WorldStreamer.Tile { scene = "NetTile_11", min = new Vector2(256f, 256f) },
        };
        _streamer.originShiftDistance = 300f;     // low, so a walk across the patch shifts the origin for real
        _avatar = new GameObject("LocalAvatar") { tag = "Player" }.transform;
        _avatar.position = avatarTrue;
        _s = gameObject.AddComponent<CoopSession>();
        _s.Trace = true;
        _s.Avatar = _avatar;
    }

    string Loaded() => string.Join(" ", _streamer.LoadedTiles.OrderBy(n => n));

    IEnumerator Until(Func<bool> done, float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end) yield return null;
    }

    IEnumerator Start()
    {
        Application.targetFrameRate = 60;
        Application.runInBackground = true;
        if (_role == "host") yield return _phase == "2" ? Host2() : _phase == "3" ? RaceHost() : _phase == "4" ? RaceHost2() : Host1();
        else if (_role == "badclient") yield return BadClient();
        else if (_role == "unreachable") yield return Unreachable();
        else if (_role == "cancel") yield return CancelJoin();
        else if (_phase == "R") yield return RaceClient();
        else yield return Client();
    }

    // ================================================================== host, first process

    IEnumerator Host1()
    {
        Setup(CoopWorld.SpawnTrue + new Vector3(-10f, 0f, 0f));
        if (!_s.StartHost(Port, Path.Combine(_dir, "world"))) { Line("FAIL 0: the host did not start"); Quit(2); yield break; }
        Line($"host up on 127.0.0.1:{Port}: world {_s.WorldId}, host player {_s.PlayerId} -> character {_s.CharacterId}, npc {_s.NpcId}");
        yield return Until(() => _streamer.IsLoaded("NetTile_00"), 20f);
        Line($"host tiles at start: {Loaded()}");

        string clientChar = null, phaseAChar = null, carRequest = NetIds.New("rq_");
        ulong clientConn = Unset;            // 0 is a real id (the server's, on a client)
        long hostStart = _s.Balance;
        bool done = false;
        Vector3 phaseAPos = default; long phaseABalance = 0; int phaseAXp = 0; float phaseAYaw = 0f;
        var hostRtt = new List<ulong>();
        double phaseBAt = 0;

        _s.ClientBound += (id, ch) => { clientChar = ch; clientConn = id; Line($"client connection {id} bound to {ch} (stale connections replaced so far: {_s.StaleReplaced})"); };
        _s.ClientLeft += (id, ch) => { var c = _s.World?.ByCharacter(ch); Line($"client {ch} left; dormant at true {V(c?.truePosition ?? default)}, balance {c?.balance}, xp {c?.xp}"); };
        StartCoroutine(SampleRtt(() => clientConn, hostRtt, () => done));

        _s.Message += (id, k, v) =>
        {
            var me = _s.World.ByCharacter(_s.CharacterId);
            var them = clientChar != null ? _s.World.ByCharacter(clientChar) : null;
            var f = v.Split('|');
            switch (k)
            {
                case "ids":     // playerId|characterId|worldId|npcId|returning|proxies
                    if (f[4] == "False")
                    {
                        Check("1a", f[0] != _s.PlayerId && NetIds.IsValid(f[0], "pl_") && NetIds.IsValid(f[1], "ch_") && f[1] != _s.CharacterId && f[2] == _s.WorldId,
                              $"two identities from separate profile files: host {_s.PlayerId}/{_s.CharacterId}, client {f[0]}/{f[1]}, same world {f[2] == _s.WorldId}");
                        Check("1b", _s.Bound.TryGetValue(id, out var owner) && owner == f[1] && clientChar == f[1] && _s.World.ByCharacter(f[1])?.playerId == f[0],
                              $"ownership: connection {id} is bound to {f[1]}, which the world roster gives to {f[0]} (never by index)");
                    }
                    Check(f[4] == "False" ? "3a" : "3a'", f[3] == _s.NpcId, $"the shared NPC has one CharacterId on both ends ({f[3]})");
                    StartCoroutine(HostProxyCheck(clientChar, f[5], f[4] == "True"));
                    break;
                case "ready-move":
                    _s.Say(id, "go-move", "");
                    StartCoroutine(HostWalk());
                    break;
                case "moved":
                    CheckMovement(f, clientChar);
                    break;
                case "stream":
                    StartCoroutine(HostStreamCheck(f, clientChar));
                    break;
                case "ready-state":
                    Check("3b", _s.World.Get("door:1") == 1, $"the client's door request changed the host's state (door:1 = {_s.World.Get("door:1")})");
                    _s.HostSetState("light:1", 1);
                    break;
                case "saw-light":
                    Check("3c", v == "1", "a light the host switched on is on at the client");
                    break;
                case "bought-bread":
                    Check("4a", them != null && them.balance == CoopWorld.StartingBalance - 10 && me.balance == hostStart && f[0] == "bought",
                          $"own accounts: the client bought bread ({f[0]}); client {them?.balance}, host {me.balance} (unchanged)");
                    break;
                case "ready-race":
                {
                    _s.Say(id, "go-race", carRequest);
                    var mine = _s.HostBuy(carRequest, "item:unique_car", 500);
                    Line($"host bought the one car in the same moment: {mine.result}");
                    break;
                }
                case "race":
                {
                    int sold = _s.World.ledger.Count(d => d.item == "item:unique_car" && d.result == "bought");
                    long charged = (hostStart - me.balance) + (CoopWorld.StartingBalance - 10 - them.balance);
                    Check("4b", sold == 1 && charged == 500, $"two buyers, one car: {sold} sale, {charged} charged in all (client: {v})");
                    break;
                }
                case "resend":
                    Check("4c", f[0].StartsWith("repeat:") && _s.World.ledger.Count(d => d.item == "item:bread" && d.result == "bought") == 1 && them.balance == long.Parse(f[1]),
                          $"the same request sent again charged nothing ({f[0]}); bread sales in the ledger: {_s.World.ledger.Count(d => d.item == "item:bread" && d.result == "bought")}");
                    break;
                case "ready-claim":
                {
                    _s.Say(id, "go-claim", "");
                    var mine = _s.HostClaim(NetIds.New("rq_"), "reward:crate_1");
                    Line($"host claimed crate 1 in the same moment: {mine.result}");
                    break;
                }
                case "claims":   // crate1 result|crate2 result|crate2 resend|balance|xp
                {
                    var crate1 = _s.World.rewards.First(r => r.id == "reward:crate_1");
                    var crate2 = _s.World.rewards.First(r => r.id == "reward:crate_2");
                    int crate1Grants = _s.World.ledger.Count(d => d.item == "reward:crate_1" && d.result == "claimed");
                    bool hostWon = crate1.claimedBy == _s.CharacterId;
                    Check("5a", crate1Grants == 1 && (f[0] == "claimed") != hostWon && (f[0] == "claimed" || f[0] == "already claimed"),
                          $"two claimers, one crate: granted {crate1Grants} time(s), to the {(hostWon ? "host" : "client")}; client heard '{f[0]}'");
                    Check("5b", f[1] == "claimed" && crate2.claimedBy == clientChar && them.xp == int.Parse(f[4]) && them.balance == long.Parse(f[3]),
                          $"progression decided by the host: client xp {them.xp} (level {them.Level}) and balance {them.balance} on the host = {f[4]} / {f[3]} on the client");
                    Check("5c", f[2].StartsWith("repeat:") && _s.World.ledger.Count(d => d.item == "reward:crate_2" && d.result == "claimed") == 1,
                          $"the same claim sent again granted nothing ({f[2]})");
                    break;
                }
                case "illegal-sent":   // refusals heard|corrected|back error cm
                {
                    bool a = _s.Refusals.Any(r => r.Contains("sent 'state'")) && _s.Refusals.Any(r => r.Contains("sent 'welcome'"));
                    bool b = _s.Refusals.Any(r => r.Contains("money:"));
                    bool c = _s.Refusals.Any(r => r.Contains("buy as"));
                    bool d = _s.Refusals.Any(r => r.Contains("bad request id"));
                    bool e = _s.Refusals.Any(r => r.Contains("request id not yours"));
                    bool g = _s.Refusals.Any(r => r.Contains("position refused"));
                    bool h = _s.Refusals.Any(r => r.Contains("teleport outside the world"));
                    bool i = _s.Refusals.Any(r => r.Contains("not a place of this world"));
                    bool j = _s.Refusals.Any(r => r.Contains("refused: bad item"));
                    bool k2 = _s.Refusals.Any(r => r.Contains("used for another action"));
                    bool l = _s.Refusals.Any(r => r.Contains("too many requests"));
                    int floodDecided = _s.World.ledger.Count(x => x.item == "reward:none");
                    bool small = _s.World.ledger.All(x => x.item.Length <= CoopWorld.MaxName && x.requestId.Length <= 40);
                    bool unchanged = _s.World.Get("money:1") == 0 && _s.World.Get("door:1") == 1 && me.balance == _s.Balance && them.balance == long.Parse(f[3]);
                    Check("6", a && b && c && d && e && g && h && unchanged && int.Parse(f[1]) >= 1 && float.Parse(f[2], Inv) < 1f,
                          $"direct changes refused: host-only messages {Yes(a)}, non-shared key {Yes(b)}, buying as another character {Yes(c)}, malformed request id {Yes(d)}, " +
                          $"another character's request id {Yes(e)}, a jump faster than {CoopSession.MaxSpeed} m/s {Yes(g)} (client put back {f[2]} cm from where it was), " +
                          $"a teleport outside the world {Yes(h)}; world unchanged {unchanged}; client heard {f[0]} refusals");
                    Check("6b", i && j && k2 && l && small && floodDecided <= (int)CoopSession.RequestBurst + 2,
                          $"limits: a teleport to a spot that is no place of the world {Yes(i)}, a 5000-character item name {Yes(j)} and nothing that long recorded ({small}), " +
                          $"a buy request id reused as a claim {Yes(k2)}, a flood of 60 requests in one frame cut to {floodDecided} decided ({(l ? "the rest refused" : "NOT limited")})");
                    break;
                }
                case "phaseA":
                {
                    phaseAChar = clientChar; var t = _s.World.ByCharacter(clientChar);
                    phaseAPos = t.truePosition; phaseABalance = t.balance; phaseAXp = t.xp; phaseAYaw = t.yaw;
                    Line($"phase A done: client {phaseAChar} at true {V(phaseAPos)}, balance {phaseABalance}, xp {phaseAXp}; client RTT {v}; host RTT {Stats(hostRtt)}");
                    Line("waiting for the client to be killed, a client of another version to be refused, and the client to come back");
                    break;
                }
                case "phaseB":   // characterId|welcomePos|yaw|balance|xp|returning|proxies
                {
                    float err = Vector3.Distance(PV(f[1]), phaseAPos);
                    int players = _s.World.Players.Count();
                    Check("7a", f[0] == phaseAChar && clientChar == phaseAChar && err < 0.01f && Mathf.Abs(Mathf.DeltaAngle(float.Parse(f[2], Inv), phaseAYaw)) < 0.5f &&
                                long.Parse(f[3]) == phaseABalance && int.Parse(f[4]) == phaseAXp && f[5] == "True",
                          $"killed (SIGKILL) and restarted: same character {f[0] == phaseAChar}, placed {Cm(err)} from where it was, balance {f[3]} (was {phaseABalance}), xp {f[4]} (was {phaseAXp}), returning {f[5]}");
                    Check("7b", players == 2 && _s.Bound.Count == 2,
                          $"one character per person: {players} player characters in the roster, {_s.Bound.Count} live connections; stale connections replaced: {_s.StaleReplaced}");
                    bool versionRefused = _s.Refusals.Any(r => r.Contains("refused: version"));
                    Check("8", versionRefused && players == 2, $"a client of another version was refused at the door, before any character was made ({(versionRefused ? "refused" : "NOT refused")})");
                    phaseBAt = Time.realtimeSinceStartupAsDouble;
                    done = true;
                    break;
                }
            }
        };

        float until = Time.realtimeSinceStartup + 480f;
        while (!done && Time.realtimeSinceStartup < until) yield return null;
        if (!done) Line("FAIL 0: the client did not finish phases A and B in 480 s");
        yield return new WaitForSecondsRealtime(1.5f);

        // Save what host 2 must find after the restart.
        var summary = new StringBuilder();
        if (clientChar != null && _s.World != null)
        {
            var t = _s.World.ByCharacter(clientChar);
            summary.AppendLine($"world={_s.WorldId}").AppendLine($"client={clientChar}").AppendLine($"pos={V(t.truePosition)}")
                   .AppendLine($"balance={t.balance}").AppendLine($"xp={t.xp}").AppendLine($"ledger={_s.World.ledger.Count}")
                   .AppendLine($"characters={_s.World.characters.Count}").AppendLine($"host={_s.CharacterId}").AppendLine($"hostbalance={_s.Balance}");
        }
        Line($"host refusals: {string.Join(" | ", _s.Refusals)}");

        // Close the world: the client must hear it and clean up on its own.
        _s.Stop("test: the host closed the world");
        File.WriteAllText(Path.Combine(_dir, "host1.txt"), summary.ToString());
        yield return new WaitForSecondsRealtime(1.5f);
        int managers = FindObjectsByType<NetworkManager>().Length;
        Check("10a", !_s.Running && managers == 0, $"the host shut down: running {_s.Running}, network managers left {managers}");

        // Repeated sessions in one process: the same port opens again and closes cleanly, twice.
        bool again = true;
        for (int k = 0; k < 2; k++)
        {
            bool up = _s.StartHost(Port, Path.Combine(_dir, "world"));
            yield return new WaitForSecondsRealtime(0.5f);
            again &= up && _s.Running && _s.Bound.Count == 1 && _s.WorldId == ReadKey(summary.ToString(), "world");
            _s.Stop("test: repeated session " + (k + 1));
            yield return new WaitForSecondsRealtime(1.5f);
            again &= !_s.Running && FindObjectsByType<NetworkManager>().Length == 0;
        }
        Check("10b", again, "the world opened and closed twice more in the same process, on the same port, with the same world and nothing left behind");
        Line("END");
        yield return new WaitForSecondsRealtime(0.5f);
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    static string Yes(bool refused) => refused ? "refused" : "ACCEPTED";
    static string ReadKey(string text, string key) =>
        text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith(key + "=")).Select(l => l.Substring(key.Length + 1)).FirstOrDefault() ?? "";

    IEnumerator SampleRtt(Func<ulong> conn, List<ulong> into, Func<bool> stop)
    {
        while (!stop())
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (_s.Running && conn() != Unset) { ulong r = _s.RttMs(conn()); if (r > 0) into.Add(r); }
        }
    }

    IEnumerator HostProxyCheck(string clientChar, string clientProxies, bool returning)
    {
        yield return Until(() => _s.ProxyTrue(clientChar, out _), 5f);
        bool hostHas = _s.ProxyTrue(clientChar, out _);
        Check(returning ? "2-spawn'" : "2-spawn", hostHas && clientProxies == "2", $"proxies spawned: the host draws the client ({hostHas}); the client draws {clientProxies} others (the host and the NPC)");
    }

    /// <summary>The host walks a 3 m circle for 3 s, turning, while the client walks too.</summary>
    IEnumerator HostWalk()
    {
        var c = _avatar.position;
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 3f)
        {
            float a = (Time.realtimeSinceStartup - t0) * 2f;
            _avatar.SetPositionAndRotation(c + new Vector3(Mathf.Cos(a) * 3f - 3f, 0f, Mathf.Sin(a) * 3f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f));
            yield return null;
        }
    }

    void CheckMovement(string[] f, string clientChar)
    {
        // own true|own yaw|host seen true|host seen yaw|host proxy true|samples host (t:pos;..)|samples npc|sent (seq:pos;..)
        var clientSelf = PV(f[0]); float clientYaw = float.Parse(f[1], Inv);
        var seenHost = PV(f[2]); float seenHostYaw = float.Parse(f[3], Inv); var proxyHost = PV(f[4]);
        var hostTrue = WorldStreamer.ToTrue(_avatar.position); float hostYaw = _avatar.eulerAngles.y;
        var got = _s.World.ByCharacter(clientChar);
        bool hostDraws = _s.ProxyTrue(clientChar, out var proxyClient);
        float e1 = Vector3.Distance(clientSelf, got.truePosition), e2 = Vector3.Distance(seenHost, hostTrue);
        float e3 = Vector3.Distance(proxyHost, hostTrue), e4 = hostDraws ? Vector3.Distance(proxyClient, clientSelf) : float.PositiveInfinity;
        float y1 = Mathf.Abs(Mathf.DeltaAngle(clientYaw, got.yaw)), y2 = Mathf.Abs(Mathf.DeltaAngle(seenHostYaw, hostYaw));
        Check("2a", e1 < 0.01f && e2 < 0.01f && y1 < 0.5f && y2 < 0.5f,
              $"both moved at once, then stood: client at {V(clientSelf)}, host has it at {V(got.truePosition)} ({Cm(e1)}, facing {y1:0.00} deg off); " +
              $"host at {V(hostTrue)}, client has it at {V(seenHost)} ({Cm(e2)}, facing {y2:0.00} deg off)");
        Check("2b", e3 < 0.01f && e4 < 0.01f, $"drawn proxies settled on the true positions: host's proxy at the client {Cm(e3)} off, client's proxy at the host {Cm(e4)} off");

        // Mid-walk: every sample the client recorded must be exactly what the host sent at that host time.
        int n = 0, bad = 0, npcN = 0, npcBad = 0; float worst = 0f, npcWorst = 0f;
        foreach (var s in f[5].Split(';').Where(x => x.Contains(':')))
        {
            var kv = s.Split(':'); n++;
            if (!_s.PoseAt(double.Parse(kv[0], Inv), _s.CharacterId, out var sent)) { bad++; continue; }
            float e = Vector3.Distance(sent, PV(kv[1])); worst = Mathf.Max(worst, e); if (e > 0.001f) bad++;
        }
        foreach (var s in f[6].Split(';').Where(x => x.Contains(':')))
        {
            var kv = s.Split(':'); npcN++;
            if (!_s.PoseAt(double.Parse(kv[0], Inv), _s.NpcId, out var sent)) { npcBad++; continue; }
            float e = Vector3.Distance(sent, PV(kv[1])); npcWorst = Mathf.Max(npcWorst, e); if (e > 0.001f) npcBad++;
        }
        Check("2c", n >= 20 && bad == 0, $"host -> client while both walked: {n} samples, {bad} wrong, worst {Cm(worst)}");
        Check("3d", npcN >= 20 && npcBad == 0, $"NPC (host-owned, patrolling) -> client: {npcN} samples, {npcBad} wrong, worst {Cm(npcWorst)}");

        int sn = 0, missing = 0, wrong = 0; float sworst = 0f;
        _s.Received.TryGetValue(clientChar, out var rec);
        foreach (var s in f[7].Split(';').Where(x => x.Contains(':')))
        {
            var kv = s.Split(':'); sn++;
            if (rec == null || !rec.TryGetValue(int.Parse(kv[0], Inv), out var p)) { missing++; continue; }
            float e = Vector3.Distance(p, PV(kv[1])); sworst = Mathf.Max(sworst, e); if (e > 0.001f) wrong++;
        }
        Check("2d", sn >= 20 && wrong == 0 && missing < sn / 2, $"client -> host while both walked: {sn} sent, {sn - missing} arrived ({missing} lost on the unreliable channel), {wrong} wrong, worst {Cm(sworst)}");
    }

    IEnumerator HostStreamCheck(string[] f, string clientChar)
    {
        // client loaded|client origin|client shifts|client true|client sees host true|client proxy of host true
        yield return Until(() => _streamer.IsLoaded("NetTile_11"), 15f);
        var hostTrue = WorldStreamer.ToTrue(_avatar.position);
        string hostLoaded = Loaded();
        Check("2e", f[0] == "NetTile_11" && hostLoaded == "NetTile_00 NetTile_11" && int.Parse(f[2]) >= 1 && _streamer.Shifts == 0 && _streamer.Origin == Vector3.zero,
              $"each machine streams for itself: client has [{f[0]}] after {f[2]} origin shift(s) (origin {f[1]}); host has [{hostLoaded}] (its own tile, plus the remote player's), origin {V(_streamer.Origin)}, {_streamer.Shifts} shifts");
        var got = _s.World.ByCharacter(clientChar);
        float e1 = Vector3.Distance(PV(f[3]), got.truePosition), e2 = Vector3.Distance(PV(f[4]), hostTrue), e3 = Vector3.Distance(PV(f[5]), hostTrue);
        bool drawn = _s.ProxyTrue(clientChar, out var proxyClient);
        float e4 = drawn ? Vector3.Distance(proxyClient, got.truePosition) : float.PositiveInfinity;
        Check("2f", e1 < 0.01f && e2 < 0.01f && e3 < 0.01f && e4 < 0.01f,
              $"true positions agree across the client-only origin shift: client {Cm(e1)}, host as the client sees it {Cm(e2)}, the client's proxy of the host {Cm(e3)}, the host's proxy of the client {Cm(e4)} " +
              $"(client at true {f[3]}, {Vector3.Distance(PV(f[3]), hostTrue):0.0} m from the host)");
    }

    // ================================================================== host, second process (save and reload)

    IEnumerator Host2()
    {
        string before = File.Exists(Path.Combine(_dir, "host1.txt")) ? File.ReadAllText(Path.Combine(_dir, "host1.txt")) : "";
        Setup(CoopWorld.SpawnTrue + new Vector3(-10f, 0f, 0f));
        if (!_s.StartHost(Port, Path.Combine(_dir, "world"))) { Line("FAIL 0: the second host did not start"); Quit(2); yield break; }
        string clientChar = ReadKey(before, "client");
        var c = _s.World.ByCharacter(clientChar);
        float err = c != null ? Vector3.Distance(c.truePosition, PV(ReadKey(before, "pos"))) : float.PositiveInfinity;
        Check("9a", _s.WorldId == ReadKey(before, "world") && c != null && c.dormant && err < 0.01f && c.balance.ToString() == ReadKey(before, "balance") &&
                    c.xp.ToString() == ReadKey(before, "xp") && _s.World.ledger.Count.ToString() == ReadKey(before, "ledger") &&
                    _s.World.characters.Count.ToString() == ReadKey(before, "characters") && _s.CharacterId == ReadKey(before, "host"),
              $"a new host process reloaded the world file: same world {_s.WorldId == ReadKey(before, "world")}, host is the same character {_s.CharacterId == ReadKey(before, "host")}, " +
              $"client character dormant at {Cm(err)} from where it left, balance {c?.balance} (was {ReadKey(before, "balance")}), xp {c?.xp} (was {ReadKey(before, "xp")}), " +
              $"{_s.World.ledger.Count} decided requests (was {ReadKey(before, "ledger")}), {_s.World.characters.Count} characters (was {ReadKey(before, "characters")})");

        bool done = false; double reportAt = 0;
        _s.ClientLeft += (id, ch) => { if (reportAt > 0) Line($"client left {Time.realtimeSinceStartupAsDouble - reportAt:0.00} s after its last report"); done = true; };
        _s.Message += (id, k, v) =>
        {
            var f = v.Split('|');
            if (k == "phaseC")   // characterId|balance|xp|welcome pos|resend result|balance after
            {
                var t = _s.World.ByCharacter(clientChar);
                Check("9b", f[0] == clientChar && f[1] == ReadKey(before, "balance") && f[2] == ReadKey(before, "xp") && Vector3.Distance(PV(f[3]), PV(ReadKey(before, "pos"))) < 0.01f,
                      $"the client came back to the restarted host as the same character, with its balance {f[1]}, xp {f[2]} and place");
                Check("9c", f[4].StartsWith("repeat:") && f[5] == f[1] && t.balance.ToString() == f[1],
                      $"a request decided before the restart, sent again after it, charged nothing ({f[4]}, balance {f[5]})");
                reportAt = Time.realtimeSinceStartupAsDouble;
            }
        };
        float until = Time.realtimeSinceStartup + 120f;
        while (!done && Time.realtimeSinceStartup < until) yield return null;
        var after = _s.World?.ByCharacter(clientChar);
        Check("9d", done && after != null && after.dormant, $"the client left on purpose and its character went dormant at once ({(done ? "heard" : "NOT heard")})");
        _s.Stop("test: the second host closed the world");
        yield return new WaitForSecondsRealtime(1.5f);
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    // ================================================================== the purchase race (phases 3, 4 and R)
    // Two remote players buy the same one-of-a-kind car. The host decides everything on its main thread, so "at the same
    // time" can at most mean "decided in the same host frame": rounds B to D hold the purchases until all have arrived and
    // decide them in one frame, in arrival order, reversed, and with the host's own purchase first.

    static string[] Rounds => new[] { "A", "B", "C", "D" };
    static string RaceItem(string round) => "item:unique_car_" + round;
    const long RaceBalance = 5000, CarPrice = 500;

    IEnumerator RaceHost()
    {
        Setup(CoopWorld.SpawnTrue + new Vector3(-10f, 0f, 0f));
        string folder = Path.Combine(_dir, "world");
        if (!_s.StartHost(Port, folder)) { Line("FAIL 0: the race host did not start"); Quit(2); yield break; }
        foreach (var r in Rounds)
            if (!_s.World.stock.Any(e => e.key == RaceItem(r))) _s.World.stock.Add(new CoopWorld.Entry { key = RaceItem(r), value = 1 });
        Line($"race host up on 127.0.0.1:{Port}: world {_s.WorldId}, host {_s.CharacterId}; four one-of-a-kind cars in stock");

        var conn = new Dictionary<string, ulong>();
        var reports = new List<(ulong id, string k, string v)>();
        _s.ClientBound += (id, ch) => conn[ch] = id;
        _s.Message += (id, k, v) => reports.Add((id, k, v));
        string Ch(ulong id) => _s.Bound.TryGetValue(id, out var c) ? c : "?";
        yield return Until(() => reports.Count(x => x.k == "race-ready") >= 2, 90f);
        if (reports.Count(x => x.k == "race-ready") < 2) { Line("FAIL 0: two race clients did not arrive in 90 s"); Quit(2); yield break; }

        // Every buyer can afford every car, so a loser can only be told "sold".
        var buyers = conn.Keys.ToList();
        foreach (var ch in buyers.Append(_s.CharacterId)) _s.World.ByCharacter(ch).balance = RaceBalance;
        _s.World.Save();
        Line($"race buyers: {string.Join(", ", buyers)} and the host {_s.CharacterId}, {RaceBalance} each");

        foreach (var r in Rounds)
        {
            string item = RaceItem(r);
            var before = _s.World.characters.Where(c => !c.npc).ToDictionary(c => c.characterId, c => c.balance);
            int seen = reports.Count;
            List<string> arrival = null, decided = null;
            if (r != "A") _s.HoldItem = item;
            foreach (var ch in buyers) _s.Say(conn[ch], "race", $"{r}|{item}");      // both in the same host frame
            if (r != "A")
            {
                yield return Until(() => _s.HeldCount >= 2, 20f);
                arrival = _s.HeldOrder.ToList();
                if (r == "D")
                {
                    var mine = _s.HostBuy(NetIds.New("rq_"), item, CarPrice);       // the host's own, first, same frame
                    decided = new List<string> { _s.CharacterId };
                    decided.AddRange(_s.ReleaseHeld(reversed: false));
                    Line($"round D: the host's own purchase {mine.result}");
                }
                else decided = _s.ReleaseHeld(reversed: r == "C");
            }
            yield return Until(() => reports.Skip(seen).Count(x => x.k == "race-result") >= 2, 30f);
            var results = reports.Skip(seen).Where(x => x.k == "race-result").ToDictionary(x => Ch(x.id), x => x.v.Split('|'));

            var sales = _s.World.ledger.Where(d => d.item == item && d.result == "bought").ToList();
            var owners = _s.World.property.Where(o => o.item == item).ToList();
            string winner = sales.Count == 1 ? sales[0].characterId : "?";
            string expected = r == "A" ? winner : decided[0];
            long charged = before.Sum(kv => kv.Value - _s.World.ByCharacter(kv.Key).balance);
            bool winnerPaid = winner != "?" && before[winner] - _s.World.ByCharacter(winner).balance == CarPrice;
            bool clientsAgree = buyers.All(ch => results.TryGetValue(ch, out var f) && f.Length == 4 &&
                                                 f[2] == (ch == winner ? "bought" : "sold") && f[3] == _s.World.ByCharacter(ch).balance.ToString());
            bool stockOut = _s.World.stock.First(e => e.key == item).value == 0;
            Check($"R{Array.IndexOf(Rounds, r) + 1}", sales.Count == 1 && owners.Count == 1 && owners[0].characterId == winner && winner == expected &&
                                                     charged == CarPrice && winnerPaid && clientsAgree && stockOut,
                  $"round {r} ({(r == "A" ? "decided as they arrived" : r == "B" ? "held, decided in one frame in arrival order" : r == "C" ? "held, decided in one frame in REVERSE arrival order" : "the host's own purchase and both clients' in one frame")}): " +
                  $"{(arrival != null ? $"arrived {string.Join(" then ", arrival)}, decided {string.Join(" then ", decided)}; " : "")}" +
                  $"{sales.Count} sale, {owners.Count} owner ({winner}{(winner == expected ? ", as decided" : $", EXPECTED {expected}")}), {charged} charged in all, stock {(stockOut ? "0" : "NOT 0")}, " +
                  $"clients heard: {string.Join("; ", buyers.Select(ch => results.TryGetValue(ch, out var f) ? $"{f[2]} (balance {f[3]})" : "no answer"))}");
        }

        // A reconnect: both clients drop their connection, connect again (same PlayerId) and resend every race request.
        int ledgerBefore = _s.World.ledger.Count;
        var balances = _s.World.characters.Where(c => !c.npc).ToDictionary(c => c.characterId, c => c.balance);
        int seen2 = reports.Count;
        foreach (var ch in buyers) _s.Say(conn[ch], "reconnect", "");
        yield return Until(() => reports.Skip(seen2).Count(x => x.k == "retry") >= 2, 90f);
        var retries = reports.Skip(seen2).Where(x => x.k == "retry").ToList();
        bool allRepeat = retries.Count == 2 && retries.All(x => x.v.Split('|')[0].Split(',').All(t => t.StartsWith("repeat:")));
        bool unchanged = _s.World.ledger.Count == ledgerBefore && balances.All(kv => _s.World.ByCharacter(kv.Key).balance == kv.Value) && _s.World.property.Count == 4;
        Check("R5", allRepeat && unchanged && _s.Bound.Count == 3,
              $"after a reconnect both resent all four race requests: {string.Join(" / ", retries.Select(x => x.v.Split('|')[0]))}; nothing decided again ({_s.World.ledger.Count - ledgerBefore} new), balances and owners unchanged {unchanged}, {_s.Bound.Count} connections");

        // The world file as written, read back in this process.
        var disk = CoopWorld.LoadOrCreate(folder);
        bool same = disk.property.Count == 4 && Rounds.All(r => disk.OwnerOf(RaceItem(r))?.characterId == _s.World.OwnerOf(RaceItem(r))?.characterId) &&
                    disk.ledger.Count == _s.World.ledger.Count && _s.World.characters.All(c => disk.ByCharacter(c.characterId)?.balance == c.balance);
        Check("R6", same, $"the saved world file reads back the same: {disk.property.Count} owners, {disk.ledger.Count} decided requests, every balance");

        var summary = new StringBuilder();
        summary.AppendLine($"ledger={_s.World.ledger.Count}");
        foreach (var r in Rounds) summary.AppendLine($"owner_{r}={_s.World.OwnerOf(RaceItem(r))?.characterId}");
        foreach (var c in _s.World.characters.Where(c => !c.npc)) summary.AppendLine($"balance_{c.characterId}={c.balance}");
        File.WriteAllText(Path.Combine(_dir, "race1.txt"), summary.ToString());
        Line($"race host refusals: {string.Join(" | ", _s.Refusals)}");
        _s.Stop("test: the race host closed the world");
        yield return new WaitForSecondsRealtime(1.5f);
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    IEnumerator RaceHost2()
    {
        string before = File.Exists(Path.Combine(_dir, "race1.txt")) ? File.ReadAllText(Path.Combine(_dir, "race1.txt")) : "";
        Setup(CoopWorld.SpawnTrue + new Vector3(-10f, 0f, 0f));
        if (!_s.StartHost(Port, Path.Combine(_dir, "world"))) { Line("FAIL 0: the restarted race host did not start"); Quit(2); yield break; }
        var w = _s.World;
        bool owners = Rounds.All(r => w.OwnerOf(RaceItem(r))?.characterId == ReadKey(before, "owner_" + r) && w.property.Count(o => o.item == RaceItem(r)) == 1);
        bool balances = w.characters.Where(c => !c.npc).All(c => c.balance.ToString() == ReadKey(before, "balance_" + c.characterId));
        Check("R7", owners && balances && w.ledger.Count.ToString() == ReadKey(before, "ledger"),
              $"a new host process reloaded the race: one owner per car as before {owners}, every balance as before {balances}, {w.ledger.Count} decided requests (was {ReadKey(before, "ledger")})");

        var reports = new List<(ulong id, string k, string v)>();
        var left = new HashSet<string>();
        _s.Message += (id, k, v) => reports.Add((id, k, v));
        _s.ClientLeft += (id, ch) => left.Add(ch);
        yield return Until(() => reports.Count(x => x.k == "resend") >= 2, 120f);
        var resends = reports.Where(x => x.k == "resend").ToList();
        bool allRepeat = resends.Count == 2 && resends.All(x => x.v.Split('|')[0].Split(',').All(t => t.StartsWith("repeat:")));
        bool still = Rounds.All(r => w.OwnerOf(RaceItem(r))?.characterId == ReadKey(before, "owner_" + r)) && w.property.Count == 4 &&
                     w.ledger.Count.ToString() == ReadKey(before, "ledger") && w.characters.Where(c => !c.npc).All(c => c.balance.ToString() == ReadKey(before, "balance_" + c.characterId));
        Check("R8", allRepeat && still,
              $"after the host restart both reconnected by themselves and resent all four race requests: {string.Join(" / ", resends.Select(x => x.v.Split('|')[0]))}; owners, balances and the ledger unchanged {still}");
        if (!(allRepeat && still))
            Line($"R8 detail: {_s.Bound.Count} bound, resends from {resends.Count}, refusals: {(_s.Refusals.Count == 0 ? "none" : string.Join("; ", _s.Refusals.TakeLast(10)))}");
        foreach (var id in _s.Bound.Keys.Where(k => k != Net().LocalClientId).ToList()) _s.Say(id, "done", "");
        yield return Until(() => left.Count >= 2, 30f);
        Check("R9", left.Count == 2 && _s.World.characters.Where(c => !c.npc && c.characterId != _s.CharacterId).All(c => c.dormant),
              $"both race clients left on purpose and went dormant ({left.Count} heard)");
        _s.Stop("test: the restarted race host closed the world");
        yield return new WaitForSecondsRealtime(1.5f);
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    NetworkManager Net() => _s.Net;

    IEnumerator RaceClient()
    {
        Setup(CoopWorld.SpawnTrue);
        if (!_s.StartClient(CoopSession.Loopback, _dial)) { Line("FAIL 0: the race client did not start"); Quit(2); yield break; }
        yield return Until(() => _s.Welcomed || _s.HostLost, 60f);
        if (!_s.Welcomed) { Line($"FAIL 0: no welcome in 60 s ({_s.LostReason})"); Quit(2); yield break; }
        Line($"race client welcomed: {_s.PlayerId} -> {_s.CharacterId}");
        var mine = new Dictionary<string, string>();     // round -> request id
        string pending = null; bool reconnect = false, done = false;
        _s.Said += (k, v) =>
        {
            if (k == "race")
            {
                var f = v.Split('|');
                string req = NetIds.New("rq_");
                mine[f[0]] = req;
                _s.Buy(req, f[1], CarPrice);         // at once, inside the message handler
                pending = f[0];
            }
            else if (k == "reconnect") reconnect = true;
            else if (k == "done") done = true;
        };
        _s.Report("race-ready", "");

        IEnumerator ResendAll(string key)
        {
            foreach (var req in mine.Values) { _s.Results.Remove(req); }
            foreach (var r in Rounds.Where(mine.ContainsKey)) _s.Buy(mine[r], RaceItem(r), CarPrice);
            foreach (var req in mine.Values) yield return Result(req);
            string got = string.Join(",", Rounds.Where(mine.ContainsKey).Select(r => _s.Results[mine[r]]));
            _s.Report(key, $"{got}|{_s.Balance}");
            Line($"{key}: {got}, balance {_s.Balance}");
        }

        IEnumerator Rejoin(float seconds)
        {
            float start = Time.realtimeSinceStartup, end = start + seconds;
            int attempt = 0;
            while (Time.realtimeSinceStartup < end)
            {
                attempt++;
                float t0 = Time.realtimeSinceStartup;
                bool started = _s.Running || _s.StartClient(CoopSession.Loopback, _dial);
                // A start that failed has nothing to wait for (no welcome and no loss will come): try again shortly.
                if (started) yield return Until(() => _s.Welcomed || _s.HostLost || !_s.Running, 70f);
                Line($"rejoin attempt {attempt} at {t0 - start:0.0} s: started {started}, welcomed {_s.Welcomed}, lost {_s.HostLost} " +
                     $"(\"{_s.LostReason}\"), running {_s.Running}, connected {(_s.Net != null && _s.Net.IsConnectedClient)}, after {Time.realtimeSinceStartup - t0:0.0} s");
                if (_s.Welcomed) yield break;
                if (_s.Running) _s.Stop("rejoin attempt ended");
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        bool hostRestarted = false;
        float until = Time.realtimeSinceStartup + 400f;
        while (Time.realtimeSinceStartup < until)
        {
            if (pending != null && _s.Results.TryGetValue(mine[pending], out var res))
            {
                _s.Report("race-result", $"{pending}|{mine[pending]}|{res}|{_s.Balance}");
                Line($"round {pending}: {res}, balance {_s.Balance}");
                pending = null;
            }
            if (reconnect)
            {
                reconnect = false;
                _s.Stop("reconnecting");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Rejoin(30f);
                yield return ResendAll("retry");
            }
            if (_s.HostLost && !hostRestarted)
            {
                hostRestarted = true;
                Line($"the race host went away (\"{_s.LostReason}\"); connecting again until it is back");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Rejoin(120f);
                if (!_s.Welcomed) { Line("FAIL R8c: the restarted host never came back"); break; }
                yield return ResendAll("resend");
            }
            if (done) break;
            yield return null;
        }
        _s.Leave();
        yield return new WaitForSecondsRealtime(1.5f);
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    // ================================================================== a client of another version

    IEnumerator BadClient()
    {
        Setup(CoopWorld.SpawnTrue);
        if (!_s.StartClient(CoopSession.Loopback, _dial, versionOverride: "0.0.0-another-version")) { Line("FAIL 8c: the client did not start"); Quit(2); yield break; }
        yield return Until(() => _s.HostLost || _s.Welcomed, 30f);
        Check("8c", _s.HostLost && !_s.Welcomed && _s.RefusedForVersion && _s.LostReason.StartsWith("version mismatch") && _s.DialCount == 1,
              $"a client of another version was turned away at the door and was told why: \"{_s.LostReason}\" (from the host's message {_s.RefusedForVersion}, dials {_s.DialCount})");
        int dials = _s.DialCount;
        yield return new WaitForSecondsRealtime(2f * CoopSession.ConnectStallSeconds);
        Check("8d", !_s.Welcomed && !_s.Running && _s.DialCount == dials,
              $"a refusal stays refused: no redial in the {2f * CoopSession.ConnectStallSeconds:0} s after it (dials {dials} -> {_s.DialCount}, running {_s.Running}, welcomed {_s.Welcomed})");
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    /// <summary>Dials a port where nothing listens: the stall watchdog must give up at its limit, then stay quiet.</summary>
    IEnumerator Unreachable()
    {
        Setup(CoopWorld.SpawnTrue);
        float t0 = Time.realtimeSinceStartup;
        if (!_s.StartClient(CoopSession.Loopback, _dial)) { Line("FAIL W1: the client did not start"); Quit(2); yield break; }
        float limit = CoopSession.ConnectStallSeconds * CoopSession.ConnectAttempts;
        yield return Until(() => _s.HostLost || _s.Welcomed, limit + 15f);
        float took = Time.realtimeSinceStartup - t0;
        Check("W1", _s.HostLost && !_s.Welcomed && _s.LostReason.Contains("could not reach") && _s.DialCount == CoopSession.ConnectAttempts &&
                    _s.StalledAttempts == CoopSession.ConnectAttempts,
              $"an unreachable host: gave up after {_s.DialCount} attempts ({_s.StalledAttempts} stalled) in {took:0.0} s (limit {CoopSession.ConnectAttempts} x {CoopSession.ConnectStallSeconds} s): \"{_s.LostReason}\"");
        int dials = _s.DialCount;
        yield return new WaitForSecondsRealtime(2f * CoopSession.ConnectStallSeconds);
        Check("W1b", _s.DialCount == dials && !_s.Running, $"after giving up nothing redials: dials {dials} -> {_s.DialCount}, running {_s.Running}");
        Line($"late events ignored from abandoned attempts: {_s.StaleEventsIgnored}");
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    /// <summary>Starts a join that cannot complete, then cancels it: no later attempt may follow.</summary>
    IEnumerator CancelJoin()
    {
        Setup(CoopWorld.SpawnTrue);
        if (!_s.StartClient(CoopSession.Loopback, _dial)) { Line("FAIL W2: the client did not start"); Quit(2); yield break; }
        yield return new WaitForSecondsRealtime(3f);
        _s.Leave();
        yield return new WaitForSecondsRealtime(2f * CoopSession.ConnectStallSeconds + 2f);
        Check("W2", _s.DialCount == 1 && _s.StalledAttempts == 0 && !_s.Running && !_s.Welcomed,
              $"a cancelled join stays cancelled: dials {_s.DialCount}, stalled {_s.StalledAttempts}, running {_s.Running} in the {2f * CoopSession.ConnectStallSeconds + 2f:0} s after cancelling");
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    // ================================================================== client

    [Serializable] class PhaseA { public string characterId = "", breadRequest = ""; public Vector3 truePosition; public long balance; public int xp; }

    IEnumerator Client()
    {
        Setup(CoopWorld.SpawnTrue);
        string phaseFile = Path.Combine(_dir, "phaseA.json");
        if (!_s.StartClient(CoopSession.Loopback, _dial)) { Line("FAIL 0: the client did not start"); Quit(2); yield break; }
        yield return Until(() => _s.Welcomed || _s.HostLost, 30f);
        if (!_s.Welcomed) { Line($"FAIL 0: no welcome in 30 s ({_s.LostReason})"); Quit(2); yield break; }
        Line($"welcomed: {_s.PlayerId} -> {_s.CharacterId} in {_s.WorldId}, returning {_s.Returning}, at {_s.WelcomePosition}, balance {_s.Balance}, xp {_s.Xp}");
        var rtt = new List<ulong>();
        bool stop = false;
        StartCoroutine(SampleRtt(() => NetworkManager.ServerClientId, rtt, () => stop));
        yield return Until(() => _s.Remotes.Count >= 2 && _s.Remotes.Values.All(r => r.proxy != null), 10f);
        _s.Report("ids", $"{_s.PlayerId}|{_s.CharacterId}|{_s.WorldId}|{_s.NpcId}|{_s.Returning}|{_s.Remotes.Values.Count(r => r.proxy != null)}");

        if (_phase == "B") { yield return ClientB(); yield break; }
        if (_phase == "C") { yield return ClientC(phaseFile); yield break; }

        string hostChar = _s.Remotes.Keys.First(k => k != _s.NpcId);

        // -- movement: both walk at once, turning; samples are taken while they move
        bool go = false; string carRequestOfHost = "";
        _s.Said += (k, v) => { if (k.StartsWith("go-")) go = true; if (k == "go-race") carRequestOfHost = v; };
        _s.Report("ready-move", "");
        yield return Until(() => go, 10f);
        int seqFrom = _s.LastSeq + 1; double hostFrom = _s.SeenHistory.Count > 0 ? _s.SeenHistory[_s.SeenHistory.Count - 1].Key : 0;
        var start = _avatar.position;
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 3f)
        {
            float k = Time.realtimeSinceStartup - t0;
            _avatar.SetPositionAndRotation(start + new Vector3(k * 2f, 0f, Mathf.Sin(k * 3f)), Quaternion.Euler(0f, 90f + k * 40f, 0f));
            yield return null;
        }
        int seqTo = _s.LastSeq;
        yield return new WaitForSecondsRealtime(1.5f);      // standing: the newest positions reach both ends
        var hostSeen = _s.Remotes[hostChar];
        _s.ProxyTrue(hostChar, out var proxyHost);
        string hostSamples = string.Join(";", _s.SeenHistory.Where(h => h.Key > hostFrom && h.Value.ContainsKey(hostChar)).Take(40).Select(h => F(h.Key) + ":" + V(h.Value[hostChar])));
        string npcSamples = string.Join(";", _s.SeenHistory.Where(h => h.Key > hostFrom && h.Value.ContainsKey(_s.NpcId)).Take(40).Select(h => F(h.Key) + ":" + V(h.Value[_s.NpcId])));
        string sent = string.Join(";", Enumerable.Range(seqFrom, Math.Max(0, seqTo - seqFrom + 1)).Where(_s.Sent.ContainsKey).Take(40).Select(q => q + ":" + V(_s.Sent[q])));
        _s.Report("moved", $"{V(WorldStreamer.ToTrue(_avatar.position))}|{_avatar.eulerAngles.y.ToString("0.000", Inv)}|{V(hostSeen.True)}|{hostSeen.yaw.ToString("0.000", Inv)}|{V(proxyHost)}|{hostSamples}|{npcSamples}|{sent}");

        // -- streaming: a granted teleport to the far tile; this machine streams and shifts for itself
        string tp = NetIds.New("rq_");
        _s.RequestTeleport(tp, FarSpot);
        yield return Until(() => _s.Results.ContainsKey(tp), 10f);
        yield return Until(() => _streamer.IsLoaded("NetTile_11") && !_streamer.IsLoaded("NetTile_00") && _streamer.Shifts >= 1, 20f);
        var walkFrom = _avatar.position;
        t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 2f) { _avatar.position = walkFrom + new Vector3(0f, 0f, (Time.realtimeSinceStartup - t0) * 1.5f); yield return null; }
        yield return new WaitForSecondsRealtime(1.5f);
        _s.ProxyTrue(hostChar, out proxyHost);
        _s.Report("stream", $"{Loaded()}|{V(_streamer.Origin)}|{_streamer.Shifts}|{V(WorldStreamer.ToTrue(_avatar.position))}|{V(_s.Remotes[hostChar].True)}|{V(proxyHost)}");
        Line($"teleport {(_s.Results.TryGetValue(tp, out var tpr) ? tpr : "no answer")}; tiles here: {Loaded()}; origin {V(_streamer.Origin)} after {_streamer.Shifts} shift(s)");

        // -- shared state
        _s.RequestState(NetIds.New("rq_"), "door:1", 1);
        yield return new WaitForSecondsRealtime(0.5f);
        _s.Report("ready-state", "");
        yield return Until(() => _s.State.TryGetValue("light:1", out int l) && l == 1, 10f);
        _s.Report("saw-light", _s.State.TryGetValue("light:1", out int seen) ? seen.ToString() : "none");

        // -- money
        string bread = NetIds.New("rq_");
        _s.Buy(bread, "item:bread", 10);
        yield return Result(bread);
        _s.Report("bought-bread", $"{_s.Results[bread]}|{_s.Balance}");
        go = false;
        _s.Report("ready-race", "");
        yield return Until(() => go, 10f);
        string car = NetIds.New("rq_");
        _s.Buy(car, "item:unique_car", 500);
        yield return Result(car);
        _s.Report("race", $"{_s.Results[car]}|{_s.Balance}");
        _s.Results.Remove(bread);
        _s.Buy(bread, "item:bread", 10);                    // the same request again, as after a lost answer
        yield return Result(bread);
        _s.Report("resend", $"{_s.Results[bread]}|{_s.Balance}");

        // -- rewards and progression
        go = false;
        _s.Report("ready-claim", "");
        yield return Until(() => go, 10f);
        string c1 = NetIds.New("rq_"), c2 = NetIds.New("rq_");
        _s.Claim(c1, "reward:crate_1");
        yield return Result(c1);
        _s.Claim(c2, "reward:crate_2");
        yield return Result(c2);
        string first2 = _s.Results[c2];
        _s.Results.Remove(c2);
        _s.Claim(c2, "reward:crate_2");
        yield return Result(c2);
        _s.Report("claims", $"{_s.Results[c1]}|{first2}|{_s.Results[c2]}|{_s.Balance}|{_s.Xp}");

        // -- things a client may not do
        int heardBefore = _s.Refusals.Count;
        _s.SendForbidden("state");
        _s.SendForbidden("welcome");
        _s.RequestState(NetIds.New("rq_"), "money:1", 5);
        _s.Buy(NetIds.New("rq_"), "item:bread", 10, hostChar);
        _s.Buy("rq_not-an-id", "item:bread", 10);
        _s.Buy(carRequestOfHost, "item:bread", 10);
        _s.RequestTeleport(NetIds.New("rq_"), new Vector3(90_000f, 0f, 0f));
        _s.RequestTeleport(NetIds.New("rq_"), new Vector3(300f, 1f, 300f));          // inside the world, but no place of it
        _s.Buy(NetIds.New("rq_"), "item:" + new string('x', 5000), 10);              // a name far longer than any item
        _s.Claim(bread, "reward:crate_1");                                            // the bread request id, as a claim
        for (int k = 0; k < 60; k++) _s.Claim(NetIds.New("rq_"), "reward:none");      // a flood of requests in one frame
        yield return new WaitForSecondsRealtime(0.5f);
        var before = WorldStreamer.ToTrue(_avatar.position);
        int corrections = _s.Corrections;
        _avatar.position += new Vector3(800f, 0f, 0f);       // a jump no one granted
        yield return Until(() => _s.Corrections > corrections, 5f);
        yield return new WaitForSecondsRealtime(1f);
        float back = Vector3.Distance(WorldStreamer.ToTrue(_avatar.position), before);
        _s.Report("illegal-sent", $"{_s.Refusals.Count - heardBefore}|{_s.Corrections - corrections}|{(back * 100f).ToString("0.000", Inv)}|{_s.Balance}");

        // -- phase A ends: stand still, record, wait to be killed
        yield return new WaitForSecondsRealtime(1.5f);
        var mine = new PhaseA { characterId = _s.CharacterId, breadRequest = bread, truePosition = WorldStreamer.ToTrue(_avatar.position), balance = _s.Balance, xp = _s.Xp };
        File.WriteAllText(phaseFile, JsonUtility.ToJson(mine));
        string rttText = Stats(rtt);
        _s.Report("phaseA", rttText);
        Line($"phase A done; RTT to the host {rttText}");
        File.WriteAllText(Path.Combine(_dir, "phaseA.done"), "done");
        while (true) yield return null;
    }

    IEnumerator ClientB()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        _s.Report("phaseB", $"{_s.CharacterId}|{V(_s.WelcomePosition.True)}|{_s.WelcomeYaw.ToString("0.000", Inv)}|{_s.Balance}|{_s.Xp}|{_s.Returning}|{_s.Remotes.Count}");
        Line("phase B reported; staying until the host closes the world");
        yield return Until(() => _s.HostLost, 120f);
        yield return null; yield return null;
        int proxies = FindObjectsByType<Transform>().Count(t => t.name.StartsWith("Remote "));
        Check("10c", _s.HostLost && _s.LostReason.Contains("closed") && !_s.Running && _s.Remotes.Count == 0,
              $"the client heard the host close (\"{_s.LostReason}\") and cleaned up: running {_s.Running}, remotes {_s.Remotes.Count}");
        yield return new WaitForSecondsRealtime(1.5f);
        proxies = FindObjectsByType<Transform>().Count(t => t.name.StartsWith("Remote "));
        int managers = FindObjectsByType<NetworkManager>().Length;
        Check("10d", proxies == 0 && managers == 0, $"nothing left on the client: {proxies} proxies, {managers} network managers");
        Line("END");
        Quit(_lines.Any(l => l.StartsWith("FAIL")) ? 1 : 0);
    }

    IEnumerator ClientC(string phaseFile)
    {
        var a = File.Exists(phaseFile) ? JsonUtility.FromJson<PhaseA>(File.ReadAllText(phaseFile)) : new PhaseA();
        _s.Results.Remove(a.breadRequest);
        _s.Buy(a.breadRequest, "item:bread", 10);           // decided before the host restarted
        yield return Result(a.breadRequest);
        _s.Report("phaseC", $"{_s.CharacterId}|{_s.Balance}|{_s.Xp}|{V(_s.WelcomePosition.True)}|{_s.Results[a.breadRequest]}|{_s.Balance}");
        yield return new WaitForSecondsRealtime(0.5f);
        _s.Leave();
        Line("phase C reported and left");
        yield return new WaitForSecondsRealtime(1.5f);
        Line("END");
        Quit(0);
    }

    IEnumerator Result(string req)
    {
        float until = Time.realtimeSinceStartup + 10f;
        while (!_s.Results.ContainsKey(req) && Time.realtimeSinceStartup < until) yield return null;
        if (!_s.Results.ContainsKey(req)) _s.Results[req] = "no answer";
    }

    void Quit(int code)
    {
        Debug.Log($"[NetProbe] quitting with {code}");
        Application.Quit(code);
    }
}
