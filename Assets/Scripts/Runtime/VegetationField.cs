using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A tile's basic vegetation (G4): every tree is a placement with a stable id (its 7 m grid cell), drawn from one shared
/// mesh and one material per part with GPU instancing, in batches, only within <see cref="drawDistanceM"/> of the camera
/// (distance management; the atmospheric radius, WORLD-009, is the candidate to set this once approved). Trunks collide
/// through one merged collider per tile (made by the generator); canopies do not collide. Nothing here is saved state: the
/// trees are generated content, regenerated identically from the plan.
/// </summary>
public sealed class VegetationField : MonoBehaviour
{
    [Header("Trees")]
    [Tooltip("The shared tree mesh: sub-mesh 0 trunk, sub-mesh 1 canopy.")]
    public Mesh mesh;
    [Tooltip("One material per sub-mesh, GPU instancing on.")]
    public Material[] materials = new Material[0];
    [Tooltip("Tree ids (stable: the grid cell they grow in), one per instance.")]
    public string[] ids = new string[0];
    [Tooltip("Tree transforms in world space, one per id.")]
    public Matrix4x4[] matrices = new Matrix4x4[0];
    [Tooltip("Where this object stood when the tree positions were written; the trees move with it (floating origin).")]
    public Vector3 builtAt;
    [Header("Distance")]
    [Tooltip("Trees farther than this from the camera (metres) are not drawn.")]
    public float drawDistanceM = 200f;
    [Tooltip("Shadows only within this distance (metres); 0 = never.")]
    public float shadowDistanceM = 40f;

    /// <summary>Global scale on the draw distance (quality tier and the atmospheric prototype).</summary>
    public static float DistanceScale = 1f;
    /// <summary>Atmospheric visibility (WORLD-009 prototype): trees are not drawn beyond this (metres; negative = no cap).</summary>
    public static float DistanceCapM = -1f;
    /// <summary>Trees drawn in the last frame across every field (tests and the bench).</summary>
    public static int DrawnLastFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { DistanceScale = 1f; DistanceCapM = -1f; DrawnLastFrame = 0; _frame = -1; }

    readonly List<Matrix4x4> _near = new List<Matrix4x4>(), _far = new List<Matrix4x4>();
    Bounds _bounds; bool _hasBounds;
    RenderParams[] _rp;

    Matrix4x4[] _placed; Vector3 _placedAt;

    void OnEnable() => Place();

    void Place()
    {
        _placedAt = transform.position;
        var by = _placedAt - builtAt;
        _placed = matrices;
        if (by != Vector3.zero) { _placed = new Matrix4x4[matrices.Length]; for (int i = 0; i < matrices.Length; i++) { var m = matrices[i]; m.m03 += by.x; m.m13 += by.y; m.m23 += by.z; _placed[i] = m; } }
        _hasBounds = false;
        foreach (var m in _placed)
        {
            var p = m.GetColumn(3);
            if (!_hasBounds) { _bounds = new Bounds(p, Vector3.one * 12f); _hasBounds = true; } else _bounds.Encapsulate(new Bounds(p, Vector3.one * 12f));
        }
        _rp = null;
    }

    /// <summary>The instances within reach of <paramref name="eye"/>: near ones (with shadows) and far ones.</summary>
    public int Select(Vector3 eye, List<Matrix4x4> near, List<Matrix4x4> far)
    {
        near.Clear(); far.Clear();
        if (_placed == null || _placedAt != transform.position) Place();
        float d = drawDistanceM * Mathf.Max(0.01f, DistanceScale); if (DistanceCapM > 0) d = Mathf.Min(d, DistanceCapM);
        float d2 = d * d, s2 = shadowDistanceM * shadowDistanceM;
        if (_hasBounds && _bounds.SqrDistance(eye) > d2) return 0;
        foreach (var m in _placed)
        {
            var p = (Vector3)m.GetColumn(3);
            float q = (p - eye).sqrMagnitude;
            if (q > d2) continue;
            (q <= s2 ? near : far).Add(m);
        }
        return near.Count + far.Count;
    }

    void Update()
    {
        var cam = Camera.main;
        // a device without instancing (a headless test, a very old GPU) draws no grass rather than throwing every frame
        if (cam == null || mesh == null || materials.Length == 0 || !SystemInfo.supportsInstancing) return;
        if (Time.frameCount != _frame) { _frame = Time.frameCount; DrawnLastFrame = 0; }
        DrawnLastFrame += Select(cam.transform.position, _near, _far);
        if (_rp == null)
        {
            _rp = new RenderParams[materials.Length * 2];
            for (int i = 0; i < materials.Length; i++)
            {
                _rp[2 * i] = new RenderParams(materials[i]) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, layer = gameObject.layer };
                _rp[2 * i + 1] = new RenderParams(materials[i]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer };
            }
        }
        for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
        {
            if (_near.Count > 0) Graphics.RenderMeshInstanced(_rp[2 * i], mesh, i, _near);
            if (_far.Count > 0) Graphics.RenderMeshInstanced(_rp[2 * i + 1], mesh, i, _far);
        }
    }
    static int _frame = -1;
}
