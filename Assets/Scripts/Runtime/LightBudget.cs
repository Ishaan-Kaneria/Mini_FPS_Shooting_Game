using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Distance-based activation of real-time local lights (M1.25 lighting pilot, Docs/ASSET_OPTIMIZATION.md "Lighting").
/// The desert scene carries 1,516 real-time lights; a phone can afford a handful near the player. Every
/// <see cref="interval"/> seconds this keeps on the <see cref="maxLights"/> nearest point and spot lights within
/// <see cref="maxDistance"/> of the camera and switches the rest off; lamps keep their emissive glow, so a far lamp still
/// reads as lit. Only lights that were on when found are managed (a lamp switched off by a day/night script stays its
/// script's), and they are switched back on when this component is disabled, so a future day/night cycle keeps control.
/// Holds no static state.
/// </summary>
[DisallowMultipleComponent]
public class LightBudget : MonoBehaviour
{
    [Tooltip("How many point and spot lights may be on at once, the nearest to the camera first.")]
    public int maxLights = 16;

    [Tooltip("Lights further than this from the camera are off whatever the count, metres.")]
    public float maxDistance = 60f;

    [Tooltip("Seconds between re-sorting the lights. Light changes are not per frame work.")]
    public float interval = 0.25f;

    /// <summary>Lights this component manages, and how many of them it has on right now.</summary>
    public int Managed => Lights.Count;
    public int OnNow { get; private set; }

    List<Light> _lights;
    List<Light> Lights => _lights ??= new List<Light>();
    List<(Light light, float d)> _sorted;
    List<(Light light, float d)> Sorted => _sorted ??= new List<(Light, float)>();
    bool _dirty = true;
    float _next;

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnLoaded;
        SceneManager.sceneUnloaded += OnUnloaded;
        _dirty = true;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneUnloaded -= OnUnloaded;
        foreach (var l in Lights) if (l != null) l.enabled = true;   // hand them back as found
        Lights.Clear();
    }

    void OnLoaded(Scene s, LoadSceneMode m) => _dirty = true;
    void OnUnloaded(Scene s) => _dirty = true;

    void Collect()
    {
        _dirty = false;
        var known = new HashSet<Light>(Lights);
        Lights.RemoveAll(l => l == null);
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.enabled && l.type != LightType.Directional && !known.Contains(l)) Lights.Add(l);
    }

    /// <summary>
    /// The rule, shared with the editor's lighting census: the <paramref name="max"/> lights nearest <paramref name="at"/>
    /// within <paramref name="maxDistance"/> stay on. Returns how many; switches the rest off when <paramref name="apply"/>.
    /// </summary>
    public static int Choose(IList<Light> lights, Vector3 at, int max, float maxDistance, bool apply)
    {
        var sorted = new List<(Light light, float d)>(lights.Count);
        foreach (var l in lights) if (l != null) sorted.Add((l, (l.transform.position - at).sqrMagnitude));
        sorted.Sort((a, b) => a.d.CompareTo(b.d));
        int on = 0;
        foreach (var (light, d) in sorted)
        {
            bool want = on < max && d <= maxDistance * maxDistance;
            if (want) on++;
            if (apply && light.enabled != want) light.enabled = want;
        }
        return on;
    }

    void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Mathf.Max(0.05f, interval);
        if (_dirty) Collect();
        var cam = Camera.main;
        if (cam == null) return;
        var at = cam.transform.position;

        Sorted.Clear();
        foreach (var l in Lights) if (l != null) Sorted.Add((l, (l.transform.position - at).sqrMagnitude));
        Sorted.Sort((a, b) => a.d.CompareTo(b.d));
        float max2 = maxDistance * maxDistance;
        int on = 0;
        for (int i = 0; i < Sorted.Count; i++)
        {
            bool want = on < maxLights && Sorted[i].d <= max2;
            if (want) on++;
            if (Sorted[i].light.enabled != want) Sorted[i].light.enabled = want;
        }
        OnNow = on;
    }
}
