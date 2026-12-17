using UnityEngine;

/// <summary>
/// One building type as the Kesar scene shows it (WORLD-002, WORLD-003): what is drawn near and far, what is solid, and the
/// full-detail version when there is one. Tiles hold only copies that point here, so a finished building replaces a
/// stand-in by changing this asset: the scene, the plot and every other building stay as they are. Made by FPSKitKesar.
/// </summary>
public sealed class KesarDesign : ScriptableObject
{
    [Tooltip("The design's permanent id in WorldPlan (design.*).")] public string design = "";
    public string title = "";
    [Tooltip("Roof parts this version leaves out (the map's per-copy overrides, WORLD-003).")] public string[] without = new string[0];
    [Header("Drawn")]
    public Mesh near;
    public Material[] nearMaterials = new Material[0];
    [Tooltip("The far version (at most 160 triangles): joined into a block with its neighbours at run time.")] public Mesh far;
    [Tooltip("The full-detail version with doors and rooms; none for a stand-in, whose doors stay shut.")] public GameObject full;
    [Header("A finished building's own distance versions (none on a stand-in)")]
    [Tooltip("The whole outside as modelled, its doors joined to it and the rooms dark: between the full version and the near one.")] public Mesh street;
    public Material[] streetMaterials = new Material[0];
    [Tooltip("The simple outside, drawn between the near version and the joined blocks.")] public Mesh beyond;
    public Material[] beyondMaterials = new Material[0];
    [Header("The plot, in the building's own space (x across, street towards +z)")]
    public Vector2 plotMin, plotMax;
    public float height;
    public Vector3[] entrances = new Vector3[0];
    [Tooltip("Street shutters start rolled up (a shop that trades).")] public bool trades;
    [HideInInspector] public string madeFrom = "";
    [Tooltip("Nobody can open this one's street doors (the closed shops).")] public bool closed;
}
