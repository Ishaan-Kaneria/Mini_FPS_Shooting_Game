using System;
using UnityEngine;

/// <summary>
/// The root of one streamed Kesar tile (256 m). Its children are the named groups: ground, streets, buildings, plants,
/// collision, navigation, placeholders. Everything in it is generated (FPSKitKesar) and stands in true world coordinates.
/// </summary>
public sealed class KesarTile : MonoBehaviour
{
    [Serializable] public struct Plot { public string id, key, kind; public Vector3 at; }

    [Tooltip("The world grid's name for this tile (T_...).")] public string tile = "";
    public KesarBuilding[] buildings = new KesarBuilding[0];
    [Tooltip("Plots that are still empty (WORLD-004), in the tile's own space.")] public Plot[] plots = new Plot[0];
    [Tooltip("The tile's plot signs, one mesh; drawn only close by.")] public Renderer[] signs = new Renderer[0];
}
