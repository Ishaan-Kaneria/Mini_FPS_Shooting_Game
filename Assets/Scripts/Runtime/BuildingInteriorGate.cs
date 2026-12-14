using UnityEngine;

/// <summary>
/// Interior visibility for an optimised building (D Shop-House pilot, ASSET_OPTIMIZATION.md "Buildings"): the interior's
/// renderers are drawn only while the camera is within <see cref="radiusM"/> of one of the building's entrances
/// (perf.json interior_load_radius_m), with a small hysteresis so standing at the edge does not flicker. Rendering only:
/// colliders, doors, storage and saved state stay as they are. Checked a few times a second, staggered by instance.
/// </summary>
public sealed class BuildingInteriorGate : MonoBehaviour
{
    [Header("Interior visibility")]
    [Tooltip("Within this distance of any entrance (metres) the interior is drawn.")]
    public float radiusM = 25f;
    [Tooltip("The interior hides again only beyond radius plus this margin (metres), so it does not flicker at the edge.")]
    public float hysteresisM = 3f;
    [Tooltip("Entrance points, in this building's own space.")]
    public Vector3[] entrances = new Vector3[0];
    [Tooltip("The interior's renderers (merged static interior and its interactive parts).")]
    public Renderer[] interior = new Renderer[0];

    bool _shown = true;
    float _next;

    /// <summary>Global override for tests and the pilot bench: radius in metres, or a negative value to use each gate's own.</summary>
    public static float RadiusOverride = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => RadiusOverride = -1f;

    void OnEnable() { _next = Time.unscaledTime + ((transform.position.x * 7.3f + transform.position.z) % 8f + 8f) % 8f * 0.03f; }   // staggered by position

    void LateUpdate()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.25f;
        var cam = Camera.main;
        if (cam == null) return;
        Refresh(cam.transform.position);
    }

    /// <summary>Shows or hides the interior for a viewer at <paramref name="viewer"/> (world space). Returns whether it is shown.</summary>
    public bool Refresh(Vector3 viewer)
    {
        float r = RadiusOverride >= 0f ? RadiusOverride : radiusM;
        float best = float.MaxValue;
        foreach (var e in entrances) best = Mathf.Min(best, (transform.TransformPoint(e) - viewer).sqrMagnitude);
        best = Mathf.Sqrt(best);
        bool show = _shown ? best <= r + hysteresisM : best <= r;
        if (show != _shown)
        {
            _shown = show;
            foreach (var x in interior) if (x) x.enabled = show;
        }
        return _shown;
    }
}
