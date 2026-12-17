using UnityEngine;

/// <summary>
/// One building standing in Kesar: its permanent placement id (WORLD-006) and the type it is a copy of. The object carries the
/// near version only; <see cref="KesarBuildings"/> swaps in the full version close by and the joined far block further off.
/// Changes to one copy come from WorldPlan/kesar_changes.json by id, never from edits to the generated scene.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class KesarBuilding : MonoBehaviour
{
    [Tooltip("The slot's permanent id (SLT-...).")] public string id = "";
    [Tooltip("The slot's name in the plan.")] public string key = "";
    public KesarDesign design;
    [Tooltip("This copy's own colour, multiplied over the type's (white = as designed).")] public Color tint = Color.white;
    [Tooltip("This copy's street doors stay shut and locked.")] public bool closed;

    [Tooltip("Shut street doors and gates: solid while the near version is drawn, off while the full version's own doors are out.")] public Collider leaves;

    [Tooltip("This copy's wall, band and roof colour as the shader reads them, from its permanent id (KesarPaint); 0 = as designed.")] public uint paint;

    MeshRenderer _renderer; MeshFilter _filter;
    public MeshRenderer Renderer => _renderer ? _renderer : _renderer = GetComponent<MeshRenderer>();
    public MeshFilter Filter => _filter ? _filter : _filter = GetComponent<MeshFilter>();

    void OnEnable() { if (design && design.street) { KesarPaint.Use(); Renderer.SetShaderUserValue(paint); } }

    /// <summary>Metres on the ground from a point to the plot (0 on it).</summary>
    public float PlotDistance(Vector3 point)
    {
        var p = transform.InverseTransformPoint(point);
        float dx = Mathf.Max(design.plotMin.x - p.x, 0f, p.x - design.plotMax.x), dz = Mathf.Max(design.plotMin.y - p.z, 0f, p.z - design.plotMax.y);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
