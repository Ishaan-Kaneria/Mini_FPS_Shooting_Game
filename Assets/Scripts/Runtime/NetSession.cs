using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>
/// The network layer, and the one answer to "may this machine decide that?".
///
/// <b>Single player is a host with nobody joined</b> (Docs/PHASE1_DESIGN.md section 5): the open world starts a
/// Netcode for GameObjects host on this machine, listening on the loopback only, so the one code path that will
/// carry friends later is the one played every day, and cannot break quietly while nobody is testing multiplayer.
/// Relay (friend codes) and the dedicated server replace the loopback transport in the multiplayer phase.
///
/// Everything that decides an outcome (spawning, damage, money, the Sovereign's Offer) asks <see cref="IsAuthority"/>
/// first. It is true when this machine is the server, and also when no network is running at all (a level, a
/// test, the editor without the world), so asking never breaks a mode that has no network.
///
/// Scene management is off: scenes are loaded the way they always were, and districts stream on each machine.
/// Holds no state of its own beyond the NetworkManager it made, which is destroyed with the session.
/// </summary>
public static class NetSession
{
    /// <summary>The loopback port the solo host listens on. Nothing outside this machine can reach it.</summary>
    public const ushort SoloPort = 47_777;

    static NetworkManager _made;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _made = null;

    /// <summary>True while a host, server or client is running.</summary>
    public static bool Running
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }
    }

    /// <summary>True when this machine decides outcomes: it is the server, or there is no network at all.</summary>
    public static bool IsAuthority
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm == null || !nm.IsListening || nm.IsServer;
        }
    }

    /// <summary>Players connected, host included. One in single player.</summary>
    public static int PlayerCount
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsServer ? nm.ConnectedClientsIds.Count : (Running ? 1 : 0);
        }
    }

    /// <summary>
    /// Starts the single-player host on the loopback. Returns false, and leaves the game running with no network
    /// (still the authority), if the host cannot start: a port taken by another copy of the game must not stop
    /// anyone playing alone.
    /// </summary>
    public static bool StartSolo()
    {
        if (Running) return true;

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            var go = new GameObject("NetSession");
            Object.DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig ??= new NetworkConfig();
            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.EnableSceneManagement = false;
            nm.NetworkConfig.ConnectionApproval = false;
            _made = nm;
        }

        // Offline play never leaves the device (2026-12-07, his rule): listen on the loopback only, so no other device can
        // reach it, and approve no connection but the host's own, so no other app on this device can join either.
        // Online play starts only from an explicit multiplayer choice, through its own entry point, never from here.
        if (nm.NetworkConfig.NetworkTransport is UnityTransport utp)
            utp.SetConnectionData(Loopback, SoloPort, Loopback);
        nm.NetworkConfig.ConnectionApproval = true;
        nm.ConnectionApprovalCallback = ApproveOnlySelf;

        bool started;
        try { started = nm.StartHost(); }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[NetSession] The solo host did not start ({e.Message}); playing with no network.");
            started = false;
        }

        if (!started)
        {
            Debug.LogWarning("[NetSession] The solo host did not start (is another copy of the game running?); playing with no network.");
            Stop();
        }
        return started;
    }

    /// <summary>The only address the solo host binds and listens on.</summary>
    public const string Loopback = "127.0.0.1";

    /// <summary>The solo host admits its own player and nobody else (another app on the device included).</summary>
    public static void ApproveOnlySelf(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId;
        response.CreatePlayerObject = false;
        response.Pending = false;
        if (!response.Approved) response.Reason = "single player: this game is not open to other connections";
    }

    /// <summary>Stops whatever is running and destroys the NetworkManager this class made.</summary>
    public static void Stop()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening) nm.Shutdown();
        if (_made != null) Object.Destroy(_made.gameObject);
        _made = null;
    }
}
