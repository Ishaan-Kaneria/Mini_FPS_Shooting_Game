using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Inspection v5 (his brief 2026-12-10: low-end devices): each building's interior (furniture, props, utilities, room
/// finishes) is its own additive scene, loaded when the player comes within <see cref="loadDistance"/> of the building
/// and unloaded beyond <see cref="unloadDistance"/> (the gap stops a player on the boundary from thrashing it). The shell
/// (walls, floors, roofs, doors, shop goods, kiosks, signs, garments, colliders) stays loaded, so nothing a system holds
/// a reference to ever goes away. A teleport loads the destination's interior at once (<see cref="LoadNear"/>).
/// Freed meshes and textures are returned with Resources.UnloadUnusedAssets after a batch of unloads. Holds no statics.
/// </summary>
public class InspectionStreamer : MonoBehaviour
{
    [System.Serializable]
    public class Interior
    {
        public string key, scene;
        public Bounds bounds;
        [System.NonSerialized] public bool loaded, busy;
    }

    public List<Interior> interiors = new List<Interior>();
    [Tooltip("An interior loads when the player is this close to its building's bounds (metres).")]
    public float loadDistance = 8f;     // v5c: 1-3 neighbours (24 kept 10-15 loaded)
    [Tooltip("And unloads beyond this (metres); larger than loadDistance so a boundary walk does not thrash.")]
    public float unloadDistance = 14f;
    [Tooltip("Seconds between distance checks.")]
    public float interval = 0.4f;
    [Tooltip("Off: every interior loads at start and stays (the v4 behaviour, for comparisons).")]
    public bool streaming = true;
    public Transform player;

    float _next;
    int _unloadsSinceSweep;
    public int LoadedCount { get; private set; }

    void Start()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-insNoStream") >= 0) streaming = false;
        if (!streaming)
            foreach (var i in interiors) Load(i, true);
        else if (player) LoadNear(player.position);
    }

    /// <summary>True when the building has no streamed interior, or its interior is in memory (its lamps may light).</summary>
    public bool IsLoaded(string key)
    {
        foreach (var i in interiors) if (i.key == key) return i.loaded;
        return true;
    }

    float Dist(Interior i, Vector3 p) => Mathf.Sqrt(i.bounds.SqrDistance(p));

    /// <summary>Loads (now, before the next frame draws) every interior near a point: the directory and the scripted
    /// shots call it before placing the player.</summary>
    public void LoadNear(Vector3 p)
    {
        foreach (var i in interiors)
            if (Dist(i, p) < loadDistance) Load(i, true);
    }

    void Load(Interior i, bool now)
    {
        if (i.loaded || i.busy) return;
        if (SceneManager.GetSceneByName(i.scene).isLoaded) { i.loaded = true; return; }
        if (now) { SceneManager.LoadScene(i.scene, LoadSceneMode.Additive); i.loaded = true; LoadedCount++; return; }
        i.busy = true;
        var op = SceneManager.LoadSceneAsync(i.scene, LoadSceneMode.Additive);
        op.completed += _ => { i.busy = false; i.loaded = true; LoadedCount++; };
    }

    void Unload(Interior i)
    {
        if (!i.loaded || i.busy) return;
        var s = SceneManager.GetSceneByName(i.scene);
        if (!s.isLoaded) { i.loaded = false; return; }
        i.busy = true;
        var op = SceneManager.UnloadSceneAsync(s);
        if (op == null) { i.busy = false; return; }
        op.completed += _ =>
        {
            i.busy = false; i.loaded = false; LoadedCount--;
            if (++_unloadsSinceSweep >= 2) { _unloadsSinceSweep = 0; Resources.UnloadUnusedAssets(); }
        };
    }

    void Update()
    {
        if (!streaming || !player || Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + interval;
        var p = player.position;
        foreach (var i in interiors)
        {
            float d = Dist(i, p);
            if (d < loadDistance) Load(i, false);
            else if (d > unloadDistance) Unload(i);
        }
    }
}
