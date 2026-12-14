using UnityEngine;

/// <summary>
/// Sets a building's LODGroup switch points from distances in metres rather than screen heights (D Shop-House pilot; the
/// defaults are perf.json's bands: full detail to 12 m, LOD1 to 60 m, LOD2 to 150 m, the stand-in beyond, culled past
/// <see cref="cullM"/>). Unity's LODGroup works in screen heights, which depend on the camera's field of view, so they are
/// recomputed when the camera's field of view changes. All distances are configurable per tier and at run time.
/// </summary>
[RequireComponent(typeof(LODGroup))]
public sealed class BuildingLodDistances : MonoBehaviour
{
    [Header("LOD distances (metres)")]
    [Tooltip("Up to this distance the detailed (Low-phone or original) version is drawn.")]
    public float lod0M = 12f;
    [Tooltip("Up to this distance LOD1 (shell, windows as cards) is drawn.")]
    public float lod1M = 60f;
    [Tooltip("Up to this distance LOD2 (massing) is drawn; beyond it the stand-in.")]
    public float lod2M = 150f;
    [Tooltip("Beyond this distance nothing is drawn (the atmospheric radius decides this once WORLD-009 is approved).")]
    public float cullM = 400f;
    [Tooltip("Cross-fade width as a fraction of each band (0 = hard switch).")]
    [Range(0f, 0.5f)] public float fade = 0.1f;

    /// <summary>Pilot bench and tests: a scale applied to every band (1 = as set).</summary>
    public static float BandScale = 1f;
    /// <summary>Atmospheric visibility (WORLD-009 prototype): ordinary buildings are culled no farther than this (metres;
    /// negative = no cap), where the haze is already complete.</summary>
    public static float CullCapM = -1f;
    float _fov = -1f, _scale = -1f, _cap = -2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { BandScale = 1f; CullCapM = -1f; }

    void OnEnable() => Apply(Camera.main ? Camera.main.fieldOfView : 60f);

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null && (!Mathf.Approximately(cam.fieldOfView, _fov) || !Mathf.Approximately(BandScale, _scale) || !Mathf.Approximately(CullCapM, _cap))) Apply(cam.fieldOfView);
    }

    /// <summary>Screen-relative height of an object of LODGroup size <paramref name="size"/> at distance <paramref name="d"/>.</summary>
    public static float ScreenHeight(float size, float d, float fovDeg) => size / (2f * Mathf.Max(0.01f, d) * Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad));

    public void Apply(float fovDeg)
    {
        _fov = fovDeg; _scale = BandScale; _cap = CullCapM;
        var g = GetComponent<LODGroup>();
        var lods = g.GetLODs();
        if (lods.Length == 0) return;
        float s = g.size, k = Mathf.Max(0.01f, BandScale);
        float cull = CullCapM > 0 ? Mathf.Min(cullM * k, CullCapM) : cullM * k;
        float[] at = { Mathf.Min(lod0M * k, cull * 0.97f), Mathf.Min(lod1M * k, cull * 0.98f), Mathf.Min(lod2M * k, cull * 0.99f), cull };
        for (int i = 0; i < lods.Length; i++)
        {
            float d = at[Mathf.Min(i, at.Length - 1)];
            if (i == lods.Length - 1) d = at[3];
            lods[i].screenRelativeTransitionHeight = Mathf.Clamp01(ScreenHeight(s, d, fovDeg));
            lods[i].fadeTransitionWidth = fade;
        }
        for (int i = 1; i < lods.Length; i++)   // strictly decreasing, as LODGroup requires
            lods[i].screenRelativeTransitionHeight = Mathf.Min(lods[i].screenRelativeTransitionHeight, lods[i - 1].screenRelativeTransitionHeight * 0.999f);
        g.SetLODs(lods);
    }
}
