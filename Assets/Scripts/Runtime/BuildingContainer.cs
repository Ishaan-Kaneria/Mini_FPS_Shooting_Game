using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A fridge, cupboard or other store inside a building prefab. Its stable local id (e.g. kitchen_fridge) never
/// changes; the world identifies it as <c>&lt;buildingInstanceId&gt;/&lt;localContainerId&gt;</c>.</summary>
public class BuildingContainer : MonoBehaviour
{
    [Tooltip("Stable within the building type: kitchen_fridge, bedroom1_almirah. Never rename one in use.")]
    public string localContainerId;
    public string kind = "fridge";
    public int slots = 6;
    public string[] accepts = { "drink", "dairy", "food" };
    [Tooltip("Where stored items stand, slot 0 first.")]
    public Transform[] slotAnchors = new Transform[0];
    public BuildingInstance Building => GetComponentInParent<BuildingInstance>();
    public string GlobalId => (Building ? Building.buildingInstanceId : "?") + "/" + localContainerId;
}

