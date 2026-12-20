using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where Kesar's walkers may go (FP1.4 step 3), written by the Kesar builder from the walking graph (G3a) and checked on the baked
/// navmesh (G4): pavements, zebra crossings and the lanes without a pavement (galis, passages, squares, where everyone walks on the
/// lane). Doorways (entrance links) and ghat steps are left out. Along every link, each metre carries the band a walker may use, as
/// offsets to the left (+) and right (-) of the link's line: on the pavement (kerb_m clear of its edges), on the navmesh, and door_clear_m
/// clear of every entrance. Coordinates are true world metres (subtract the streamer's origin to place them), so the data does not
/// change when the floating origin moves. Pure data; <see cref="KesarPeople"/> walks it.
/// </summary>
[Serializable]
public sealed class KesarWalkGraph
{
    public const byte Footway = 0, Zebra = 1, Lane = 2;
    [Serializable] public struct Link { public int a, b; [Tooltip("Footway 0, Zebra 1, Lane 2.")] public byte kind; public float length; [Tooltip("First band sample, and how many (one a metre, ends included).")] public int band, bands; [Tooltip("Beside or along a bazaar street (the road data's pedestrian priority): a busy place, where more people walk.")] public bool bazaar; }

    public Vector3[] nodes = new Vector3[0];
    public Link[] links = new Link[0];
    [Tooltip("Per band sample: the lowest and highest offset a walker may use there (left of the link's line is +).")] public float[] lo = new float[0], hi = new float[0];
    [Tooltip("Every entrance (true coordinates): walkers keep door_clear_m away.")] public Vector3[] doors = new Vector3[0];
    public float doorClearM, kerbM;
    [Tooltip("What the builder found: links kept and left out, and why.")] public string summary = "";

    [NonSerialized] public List<int>[] at;

    public static KesarWalkGraph From(TextAsset file)
    {
        if (!file) return null;
        var g = JsonUtility.FromJson<KesarWalkGraph>(file.text); g.Index(); return g;
    }

    /// <summary>The links meeting at each node.</summary>
    public void Index()
    {
        at = new List<int>[nodes.Length]; for (int i = 0; i < at.Length; i++) at[i] = new List<int>(4);
        for (int i = 0; i < links.Length; i++) { at[links[i].a].Add(i); at[links[i].b].Add(i); }
    }

    /// <summary>The unit direction of a link (a to b), flat.</summary>
    public Vector3 Dir(int link) { var l = links[link]; var d = nodes[l.b] - nodes[l.a]; d.y = 0; return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward; }

    /// <summary>The point <paramref name="t"/> metres from the link's a end, <paramref name="side"/> to its left, in true coordinates (height
    /// from the graph: the ground under it is found by the walker).</summary>
    public Vector3 Point(int link, float t, float side)
    {
        var l = links[link]; var a = nodes[l.a]; var b = nodes[l.b]; float k = l.length > 1e-4f ? Mathf.Clamp01(t / l.length) : 0f; var d = Dir(link);
        return Vector3.Lerp(a, b, k) + new Vector3(-d.z, 0, d.x) * side;
    }

    /// <summary>The band a walker may use at <paramref name="t"/>: the narrower of the two samples either side (a band only narrows between them).</summary>
    public void Band(int link, float t, out float min, out float max)
    {
        var l = links[link]; int i = Mathf.Clamp(Mathf.FloorToInt(t), 0, l.bands - 1), j = Mathf.Min(i + 1, l.bands - 1);
        min = Mathf.Max(lo[l.band + i], lo[l.band + j]); max = Mathf.Min(hi[l.band + i], hi[l.band + j]);
    }

    /// <summary>The node at the other end of a link.</summary>
    public int Other(int link, int node) => links[link].a == node ? links[link].b : links[link].a;
}
