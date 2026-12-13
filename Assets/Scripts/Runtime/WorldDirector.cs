using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The open world in a district scene: puts the player where they left off, hosts the network session, saves
/// at safe points, and turns a death into a respawn instead of a level ending.
///
/// Added by <see cref="LevelManager"/> when <see cref="WorldSession.Active"/>, so every district already built
/// becomes playable as the world with no scene rebuilt. The population itself (who is out there to fight) is
/// LevelManager's world loop, which reuses its spawn ring, path rule and leash (LevelManager.World.cs).
///
/// Safe points bank carried coins into the <see cref="Wallet"/> through <see cref="WorldSession.BankCarried"/>:
/// an autosave (no loss), a death (<see cref="WorldSession.DeathCashShare"/> lost), the pause menu's return to
/// the way in (no loss), and leaving (no loss).
/// </summary>
[DisallowMultipleComponent]
public class WorldDirector : MonoBehaviour
{
    public static WorldDirector Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    [Tooltip("Seconds between autosaves. Each one banks the cash carried, so a closed window loses at most this much play.")]
    public float autosaveInterval = 90f;

    [Tooltip("Seconds between dying and waking at the district's way in. Long enough to see what killed you.")]
    public float respawnDelay = 3f;

    [Tooltip("How far from a saved position a walkable spot may be found. Further than this and the player starts at the way in instead.")]
    public float placeSearch = 3f;

    /// <summary>The district's way in, in true world coordinates (<see cref="WorldStreamer.ToTrue"/>): where the scene put the player before anything moved them.</summary>
    public Vector3 StartPoint { get; private set; }
    public float StartYaw { get; private set; }

    /// <summary>True between a death and the respawn.</summary>
    public bool Respawning { get; private set; }

    /// <summary>True when the solo network host is running (false means it could not start and the game plays offline).</summary>
    public bool Hosting { get; private set; }

    PlayerMotor _motor;
    Health _health;
    WorldStreamer _streamer;   // this district's streamer, kept past its destruction: see TrueOf
    GameDirector _director;
    float _nextAutosave;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void Start()
    {
        _director = GameDirector.Ensure();
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            _motor = player.GetComponentInParent<PlayerMotor>();
            _health = player.GetComponentInParent<Health>();
        }

        var root = _motor != null ? _motor.transform : player != null ? player.transform : null;
        if (root != null)
        {
            StartPoint = TrueOf(root.position);
            StartYaw = root.eulerAngles.y;
        }

        Hosting = NetSession.StartSolo();
        PlaceFromSave();
        _nextAutosave = Time.unscaledTime + autosaveInterval;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        // The scene went without passing through LeaveWorld (the app closed, a test unloaded it): keep what we can.
        if (WorldSession.Active) SaveNow(bank: true);
        Instance = null;
    }

    // Quitting (and leaving play mode in the editor) comes here before any object is destroyed, so the GameDirector
    // holding the carried cash still exists; OnDestroy's order across objects is not defined.
    void OnApplicationQuit()
    {
        if (WorldSession.Active) SaveNow(bank: true);
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && WorldSession.Active) SaveNow(bank: true);
    }

    void Update()
    {
        if (!WorldSession.Active) return;
        WorldSave.Current.playSeconds += Time.unscaledDeltaTime;
        if (!Respawning && Time.unscaledTime >= _nextAutosave)
        {
            _nextAutosave = Time.unscaledTime + autosaveInterval;
            SaveNow(bank: true);
        }
    }

    /// <summary>The saved spot if it is still walkable ground in this district, else the way in.</summary>
    void PlaceFromSave()
    {
        var state = WorldSave.Current;
        if (_motor == null || !state.hasPosition || state.district != WorldSession.District) return;

        // Saved in true coordinates; the origin may have moved since (a streamed district shifts it).
        if (NavMesh.SamplePosition(WorldStreamer.ToLocal(state.position), out var hit, placeSearch, NavMesh.AllAreas))
        {
            _motor.Teleport(hit.position + Vector3.up * 0.05f, state.yaw);
            if (WorldStreamer.Instance != null) WorldStreamer.Instance.HoldHere();
        }
    }

    /// <summary>
    /// True world coordinates of a local position. Not <see cref="WorldStreamer.ToTrue"/> alone: when the scene unloads,
    /// Unity may destroy the streamer before this director (the order is not defined), its OnDestroy clears
    /// <see cref="WorldStreamer.Instance"/>, and ToTrue would hand back the local position for <see cref="OnDestroy"/>'s
    /// save to store as true (2026-12-07: a reload after 7 origin shifts came back 219.59 m away, the origin's offset).
    /// The destroyed component's Origin is a plain C# value and still readable.
    /// </summary>
    Vector3 TrueOf(Vector3 local)
    {
        if (WorldStreamer.Instance != null) _streamer = WorldStreamer.Instance;
        return (object)_streamer != null ? local + _streamer.Origin : local;
    }

    /// <summary>Writes where the player is (and, with <paramref name="bank"/>, banks the cash they carry).</summary>
    public void SaveNow(bool bank)
    {
        var state = WorldSave.Current;
        state.district = WorldSession.District;
        if (_motor != null && !Respawning && (_health == null || !_health.IsDead))
        {
            state.hasPosition = true;
            state.position = TrueOf(_motor.transform.position);
            state.yaw = _motor.transform.eulerAngles.y;
        }
        if (bank) WorldSession.BankCarried(_director != null ? _director : GameDirector.Instance, 0f);
        WorldSave.Save();
        SaveV2Live.AtSafePoint(NetSession.IsAuthority);   // Save v2 mirror: v1 above stays the reader
    }

    /// <summary>Leaving to the menu: bank everything, save, stop hosting, end the session. Called by GameDirector.</summary>
    public static void LeaveWorld()
    {
        if (Instance != null) Instance.SaveNow(bank: true);
        else { WorldSave.Save(); SaveV2Live.AtSafePoint(NetSession.IsAuthority); }
        NetSession.Stop();
        WorldSession.Leave();
    }

    /// <summary>The player died. LevelManager calls this instead of ending a level.</summary>
    public void OnPlayerDied()
    {
        if (Respawning || !isActiveAndEnabled) return;
        StartCoroutine(Respawn());
    }

    IEnumerator Respawn()
    {
        Respawning = true;
        PlayerMotor.InputEnabled = false;

        yield return new WaitForSecondsRealtime(respawnDelay);

        int lost = WorldSession.BankCarried(_director != null ? _director : GameDirector.Instance, WorldSession.DeathCashShare);
        WorldSession.NoteDeath(lost);
        MoveToStart();

        Respawning = false;
        PlayerMotor.InputEnabled = true;
        SaveNow(bank: false);
    }

    /// <summary>The pause menu's restart in the world: back to the way in, cash banked, nothing lost.</summary>
    public void ReturnToStart()
    {
        if (Respawning) return;
        WorldSession.BankCarried(_director != null ? _director : GameDirector.Instance, 0f);
        MoveToStart();
        SaveNow(bank: false);
    }

    void MoveToStart()
    {
        if (DrivableCar.Driving != null) DrivableCar.Driving.ForceOut();
        if (_motor != null) _motor.Teleport(WorldStreamer.ToLocal(StartPoint), StartYaw);
        if (WorldStreamer.Instance != null) WorldStreamer.Instance.HoldHere();
        if (_health != null) _health.ResetHealth();
        var level = FindAnyObjectByType<LevelManager>();
        if (level != null) level.ClearForRespawn();
    }
}
