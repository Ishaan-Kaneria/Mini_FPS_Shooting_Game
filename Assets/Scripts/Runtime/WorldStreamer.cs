using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Streams a district's 256 m tiles around the player and keeps the world near the origin
/// (Docs/PHASE1_DESIGN.md section 1; the phase 2b prototype on a 2 x 2 desert patch).
///
/// <b>Tiles.</b> Each tile is an additive scene (FPSKitStreamSlice cuts them from the built district). A tile loads
/// when the player comes within <see cref="loadRadius"/> of its square and unloads beyond <see cref="unloadRadius"/>
/// (the gap between the two keeps a tile from flickering at its border). One load or unload at a time, async, so a
/// crossing costs no more than one tile's activation in a frame.
///
/// <b>Never fall through.</b> While the tile under the player is not loaded the player is held where they stand
/// (on foot; a car is not held in this prototype). That covers the first frame of a district, a respawn, a
/// continue from a save and any teleport.
///
/// <b>Floating origin.</b> Past <see cref="originShiftDistance"/> from the origin, every loaded scene's roots, the
/// navmesh and every agent move back by the player's offset, which is added to <see cref="Origin"/>. True world
/// coordinates are <c>local + Origin</c>: the save stores true coordinates (<see cref="ToTrue"/>,
/// <see cref="ToLocal"/>), tiles are laid out in true coordinates, and a tile loaded after a shift is moved into
/// place as it arrives. Baked light probes and APV do not move with a shift (Unity offers no way to move them).
///
/// Holds no static state except <see cref="Instance"/>, cleared in its hook.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-900)]
public class WorldStreamer : MonoBehaviour
{
    [Serializable]
    public class Tile
    {
        [Tooltip("The tile's scene, by name. It must be in Build Settings.")]
        public string scene = "";

        [Tooltip("The scene's asset path. Only the editor uses it: pressing Play loads the tile by path, so generated tiles need no entry in the tracked Build Settings.")]
        public string path = "";

        [Tooltip("The tile's square in true world coordinates: x and z of its south-west corner.")]
        public Vector2 min;

        [Tooltip("Side of the square, metres.")]
        public float size = 256f;

        public bool Contains(Vector3 truePos) =>
            truePos.x >= min.x && truePos.x < min.x + size && truePos.z >= min.y && truePos.z < min.y + size;

        /// <summary>Distance on the ground from a true position to the square (0 inside it).</summary>
        public float DistanceTo(Vector3 truePos)
        {
            float dx = Mathf.Max(min.x - truePos.x, 0f, truePos.x - (min.x + size));
            float dz = Mathf.Max(min.y - truePos.z, 0f, truePos.z - (min.y + size));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }

    public static WorldStreamer Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    [Tooltip("The tiles this district streams.")]
    public Tile[] tiles = new Tile[0];

    [Tooltip("A tile loads when the player is this close to its square, metres.")]
    public float loadRadius = 64f;

    [Tooltip("A loaded tile unloads when the player is further than this from its square. Must be more than Load Radius.")]
    public float unloadRadius = 96f;

    [Tooltip("Tiles are also loaded for where the player will be after this many seconds at the present speed: nothing on foot, a whole street ahead in a car.")]
    public float lookAheadSeconds = 4f;

    [Tooltip("The world shifts back to the origin when the player is this far from it, metres. Physics and animation jitter past about 5 km.")]
    public float originShiftDistance = 2000f;

    [Tooltip("Shifts are made in whole steps of this many metres, so terrains stay on whole-metre positions.")]
    public float originStep = 1f;

    [Tooltip("The local origin at the start, in true coordinates. Scenes are authored in true coordinates; on Awake everything loaded moves back by this, so the player starts near zero.")]
    public Vector3 startOrigin;

    /// <summary>The true position of the local origin. True = local + Origin.</summary>
    public Vector3 Origin { get; private set; }

    /// <summary>Shifts made since the district loaded.</summary>
    public int Shifts { get; private set; }

    /// <summary>True while the player is held because the ground under them is not loaded.</summary>
    public bool Holding { get; private set; }

    /// <summary>Seconds from asking for the last tile to it arriving in place (the async load plus its activation frame).</summary>
    public float LastLoadSeconds { get; private set; }

    /// <summary>Tiles that have arrived since the district loaded.</summary>
    public int LoadsCompleted { get; private set; }

    /// <summary>
    /// More places, true coordinates, whose tiles load and stay as the player's own do (M1.5: a co-op host keeps the
    /// world real round every remote player, <see cref="CoopSession"/>). Empty in single player, so nothing changes there.
    /// The origin still follows this machine's own player only.
    /// </summary>
    public readonly List<Vector3> ExtraAnchors = new List<Vector3>();

    /// <summary>Ground distance from the nearest place whose tiles are wanted: the player, or any extra anchor.</summary>
    float WantedDistance(Tile t, Vector3 playerTrue)
    {
        float d = Mathf.Min(t.DistanceTo(playerTrue), t.DistanceTo(playerTrue + _going * lookAheadSeconds));
        foreach (var a in ExtraAnchors) d = Mathf.Min(d, t.DistanceTo(a));
        return d;
    }

    /// <summary>Raised after a tile has loaded and been put in place, and after one has unloaded.</summary>
    public event Action<string, bool> TileChanged;

    /// <summary>Raised after an origin shift, with the local offset everything was moved by.</summary>
    public event Action<Vector3> Shifted;

    /// <summary>How the player moves over the ground, metres a second, smoothed. A jump (a respawn, a test) is not a speed.</summary>
    Vector3 _going, _was;
    bool _hasWas;

    void Follow(Vector3 truePos)
    {
        float dt = Time.deltaTime; Vector3 step = truePos - _was; step.y = 0; bool known = _hasWas; _was = truePos; _hasWas = true;
        if (!known || dt <= 0) return;
        if (step.magnitude > Mathf.Max(5f, 80f * dt)) { _going = Vector3.zero; return; }
        _going = Vector3.Lerp(_going, step / dt, 1f - Mathf.Exp(-3f * dt));
    }

    readonly Dictionary<string, Scene> _loaded = new Dictionary<string, Scene>();
    readonly HashSet<string> _busy = new HashSet<string>();
    AsyncOperation _op;
    float _opStartedAt;
    string _opScene;
    bool _opLoading;

    Transform _player;
    PlayerMotor _motor;
    Vector3 _holdAt;
    float _holdYaw;

    public static Vector3 ToTrue(Vector3 local) => Instance != null ? local + Instance.Origin : local;
    public static Vector3 ToLocal(Vector3 truePos) => Instance != null ? truePos - Instance.Origin : truePos;

    /// <summary>Is this tile's scene loaded and in place?</summary>
    public bool IsLoaded(string scene) => _loaded.ContainsKey(scene);

    /// <summary>The loaded tiles, by scene name.</summary>
    public IEnumerable<string> LoadedTiles => _loaded.Keys;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Origin = startOrigin;
        if (startOrigin != Vector3.zero)
        {
            // Before anything else wakes (this runs first): the whole scene, and any tile already open in the editor.
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded && scene != gameObject.scene) continue;
                foreach (var root in scene.GetRootGameObjects()) root.transform.position -= startOrigin;
            }
            Physics.SyncTransforms();
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>Tiles opened in the editor beside the main scene are already here when Play starts: they are taken over as
    /// loaded tiles, not loaded a second time.</summary>
    void Start()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !IsTile(scene.name) || _loaded.ContainsKey(scene.name)) continue;
            _loaded[scene.name] = scene;
            Reseat(scene);
            TileChanged?.Invoke(scene.name, true);
        }
        ConnectTerrains();
    }

    /// <summary>Puts a tile's navmesh back at the tile's present place (baked data does not follow its object).</summary>
    static void Reseat(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var nav in root.GetComponentsInChildren<WorldTileNavMesh>()) nav.Reseat();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    Transform Player()
    {
        if (_player != null) return _player;
        var go = GameObject.FindGameObjectWithTag("Player");
        if (go == null) return null;
        _motor = go.GetComponentInParent<PlayerMotor>();
        _player = _motor != null ? _motor.transform : go.transform;
        return _player;
    }

    void Update()
    {
        var player = Player();
        if (player == null) return;

        Vector3 truePos = player.position + Origin;
        Follow(truePos);
        FinishOperation();
        UpdateHold(truePos);
        if (_op == null) StartNextOperation(truePos);
        if (!Holding && new Vector2(player.position.x, player.position.z).magnitude > originShiftDistance) ShiftOrigin(player.position);
    }

    // ------------------------------------------------------------------ holding

    Tile TileAt(Vector3 truePos)
    {
        foreach (var t in tiles) if (t != null && t.Contains(truePos)) return t;
        return null;
    }

    void UpdateHold(Vector3 truePos)
    {
        bool inCar = DrivableCar.Driving != null;
        var under = TileAt(truePos);
        bool need = !inCar && under != null && !_loaded.ContainsKey(under.scene);

        if (need && !Holding)
        {
            Holding = true;
            _holdAt = _player.position;
            _holdYaw = _player.eulerAngles.y;
        }
        else if (!need && Holding)
        {
            Holding = false;
            if (_motor != null) _motor.Teleport(_holdAt, _holdYaw);   // released with no fall speed built up
        }

        if (Holding && _motor != null) _motor.Teleport(_holdAt, _player.eulerAngles.y);
    }

    /// <summary>A teleport (respawn, continue): hold here until the ground under it is loaded.</summary>
    public void HoldHere()
    {
        if (Player() == null) return;
        _holdAt = _player.position;
        _holdYaw = _player.eulerAngles.y;
        var under = TileAt(_player.position + Origin);
        Holding = under != null && !_loaded.ContainsKey(under.scene);
    }

    // ------------------------------------------------------------------ loading

    void StartNextOperation(Vector3 truePos)
    {
        // The tile under the player first, then the nearest wanted, then unloads.
        Tile best = null;
        float bestDistance = float.MaxValue;
        foreach (var t in tiles)
        {
            if (t == null || string.IsNullOrEmpty(t.scene) || _loaded.ContainsKey(t.scene) || _busy.Contains(t.scene)) continue;
            float d = WantedDistance(t, truePos);
            if (d <= loadRadius && d < bestDistance) { best = t; bestDistance = d; }
        }
        if (best != null)
        {
            bool listed = Application.CanStreamedLevelBeLoaded(best.scene);
#if UNITY_EDITOR
            if (!listed && !string.IsNullOrEmpty(best.path))
            {
                _op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(best.path, new LoadSceneParameters(LoadSceneMode.Additive));
                _opStartedAt = Time.realtimeSinceStartup; _opScene = best.scene; _opLoading = true; _busy.Add(best.scene);
                return;
            }
#endif
            if (!listed)
            {
                Debug.LogError($"[WorldStreamer] {best.scene} is not in Build Settings; the tile cannot load.", this);
                _busy.Add(best.scene);   // asked once, not every frame
                return;
            }
            _op = SceneManager.LoadSceneAsync(best.scene, LoadSceneMode.Additive);
            _opStartedAt = Time.realtimeSinceStartup;
            _opScene = best.scene;
            _opLoading = true;
            _busy.Add(best.scene);
            return;
        }

        foreach (var t in tiles)
        {
            if (t == null || !_loaded.TryGetValue(t.scene, out var scene)) continue;
            if (WantedDistance(t, truePos) <= Mathf.Max(unloadRadius, loadRadius + 1f)) continue;
            _loaded.Remove(t.scene);
            _op = SceneManager.UnloadSceneAsync(scene);
            _opScene = t.scene;
            _opLoading = false;
            _busy.Add(t.scene);
            return;
        }
    }

    void FinishOperation()
    {
        if (_op == null || !_op.isDone) return;
        string scene = _opScene;
        bool loading = _opLoading;
        _op = null;
        _opScene = null;
        _busy.Remove(scene);
        if (!loading) TileChanged?.Invoke(scene, false);
    }

    /// <summary>A tile arrived: move it into place for the current origin, join its terrain to its neighbours.</summary>
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive || !IsTile(scene.name)) return;
        if (_loaded.ContainsKey(scene.name))
        {
            // Never two of one tile: a second copy is unloaded at once and reported.
            Debug.LogError($"[WorldStreamer] {scene.name} loaded twice; the second copy is unloaded.", this);
            SceneManager.UnloadSceneAsync(scene);
            return;
        }

        if (Origin != Vector3.zero)
            foreach (var root in scene.GetRootGameObjects()) root.transform.position -= Origin;
        Reseat(scene);

        _loaded[scene.name] = scene;
        LastLoadSeconds = Time.realtimeSinceStartup - _opStartedAt;
        LoadsCompleted++;
        Physics.SyncTransforms();
        ConnectTerrains();
        TileChanged?.Invoke(scene.name, true);
    }

    bool IsTile(string scene)
    {
        foreach (var t in tiles) if (t != null && t.scene == scene) return true;
        return false;
    }

    /// <summary>Joins the loaded tiles' terrains so their level-of-detail seams match.</summary>
    void ConnectTerrains()
    {
        var byPos = new Dictionary<Vector2Int, Terrain>();
        foreach (var t in tiles)
        {
            if (t == null || !_loaded.TryGetValue(t.scene, out var scene)) continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var terrain in root.GetComponentsInChildren<Terrain>())
                    byPos[new Vector2Int(Mathf.RoundToInt(t.min.x / t.size), Mathf.RoundToInt(t.min.y / t.size))] = terrain;
        }
        foreach (var kv in byPos)
        {
            byPos.TryGetValue(kv.Key + Vector2Int.left, out var left);
            byPos.TryGetValue(kv.Key + Vector2Int.up, out var top);
            byPos.TryGetValue(kv.Key + Vector2Int.right, out var right);
            byPos.TryGetValue(kv.Key + Vector2Int.down, out var bottom);
            kv.Value.SetNeighbors(left, top, right, bottom);
        }
    }

    // ------------------------------------------------------------------ origin

    /// <summary>
    /// Moves everything loaded back by the player's position (in whole <see cref="originStep"/>s), so the player
    /// is near the origin again. Public so a test can force one.
    /// </summary>
    public void ShiftOrigin(Vector3 localPlayer)
    {
        float step = Mathf.Max(0.01f, originStep);
        var by = new Vector3(Mathf.Round(localPlayer.x / step) * step, 0f, Mathf.Round(localPlayer.z / step) * step);
        if (by == Vector3.zero) return;

        // The navmesh comes off first and goes back on at its moved surface, then every agent is put back on it.
        var surfaces = FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
        foreach (var s in surfaces) s.RemoveData();
        var tileNavs = FindObjectsByType<WorldTileNavMesh>(FindObjectsSortMode.None);
        foreach (var t in tileNavs) t.Remove();

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (var root in scene.GetRootGameObjects()) root.transform.position -= by;
        }
        // Objects kept across scenes (the network host, the director) sit in DontDestroyOnLoad: nothing there is placed in the world.

        foreach (var s in surfaces) s.AddData();
        foreach (var t in tileNavs) if (t.isActiveAndEnabled) t.Add();
        Physics.SyncTransforms();

        foreach (var agent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            if (agent.enabled && agent.gameObject.activeInHierarchy) agent.Warp(agent.transform.position);

        _holdAt -= by;
        Origin += by;
        Shifts++;
        Shifted?.Invoke(by);
    }
}
