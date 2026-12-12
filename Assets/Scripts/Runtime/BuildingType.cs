using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A building type shared by every address that uses it (his brief 2026-12-11, before repeated bungalows and shops go
/// across the city): the shared prefab and its named finish slots, each with the type's default material. A placed
/// building (<see cref="BuildingInstance"/>) inherits every slot unless that address overrides it, so a later
/// improvement to the type (a new door, a better default paint) reaches every address that has not overridden that
/// slot, and only that slot. Which renderer sub-meshes belong to a slot is decided by material name when the prefab is
/// made (<see cref="Slot.matchMaterials"/>, <see cref="Slot.matchObjects"/>) and recorded on the prefab (<see cref="BuildingFinishSlots"/>).
/// </summary>
[CreateAssetMenu(menuName = "FPSKit/Building Type", fileName = "BuildingType")]
public class BuildingType : ScriptableObject
{
    [Serializable]
    public class Slot
    {
        [Tooltip("Stable slot name, e.g. exterior_paint, front_door, trim. Never rename one in use: addresses override by it.")]
        public string name;
        [Tooltip("The type's default for this slot; every address that does not override the slot shows this.")]
        public Material defaultMaterial;
        [Tooltip("Source material names (from the Blender export) whose sub-meshes this slot paints.")]
        public string[] matchMaterials = new string[0];
        [Tooltip("Object names (contained) whose every sub-mesh this slot paints, e.g. _Exterior_Walls.")]
        public string[] matchObjects = new string[0];
        [Tooltip("A finish shared with other building types (e.g. the checkout sign every trade shows). Used instead of the default when set.")]
        public SharedFinish shared;
        [Tooltip("Default text for a sign slot when no shared finish is set.")]
        public string defaultText = "";
    }

    [Tooltip("Stable type id, e.g. kesar.bungalow.v7.")]
    public string typeId;
    public string displayName;
    [Tooltip("The shared prefab every address of this type places.")]
    public GameObject prefab;
    public List<Slot> slots = new List<Slot>();

    public Slot SlotNamed(string n) => slots.Find(s => s.name == n);
}
