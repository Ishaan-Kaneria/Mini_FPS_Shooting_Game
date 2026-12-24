using UnityEngine;

/// <summary>
/// A storage part of a placed building in the scene (a fridge, an almirah, a cupboard, a shelf): it ties the part's doors and its
/// inside to the part's storage record (<see cref="KesarStorageRecord"/>, keyed by placement and part, WORLD-007). It holds no
/// contents: what is inside is each object's one location in <see cref="KesarObjectRegistry"/>. Its inside is a trigger box (the
/// <see cref="BoxCollider"/> on this object), so a query can tell that a point is in it without any static list, in a streamed tile
/// or a test scene alike, and its box moves with the building on an origin shift. Doors: any of <see cref="openWith"/> open makes it
/// open (as Kirana v3's ShopTarget.DoorsOpen); none listed is an open shelf. Holds no static state.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class KesarContainer : MonoBehaviour
{
    [Header("Identity (stable; never rename one a save holds)")]
    [Tooltip("The placement id of the building copy (SLT-001154). Two copies of one design are two placements, so two storages.")]
    public string placementId;
    [Tooltip("The part id within the design (kitchen_fridge, bedroom1_almirah), stable across design versions.")]
    public string partId;

    [Header("What it is")]
    [Tooltip("fridge, almirah, cupboard or shelf (KesarObjects.json storage_kinds: slots and categories).")]
    public string kind = "fridge";
    [Tooltip("What the prompt calls it. Empty: the kind.")]
    public string displayName = "";
    [Tooltip("Slots; 0 = the kind's number.")]
    public int slots;

    [Header("Ownership (first definition only; afterwards the saved record decides)")]
    [Tooltip("The owning character id, or empty.")]
    public string owner = "";
    [Tooltip("The owning household id, or empty.")]
    public string household = "";
    [Tooltip("Anyone may use it (a shop's customer-side shelf).")]
    public bool shared;

    [Header("Doors and places")]
    [Tooltip("The doors or lid; any one open makes it open. None: an open shelf.")]
    public InspectionDoor[] openWith = new InspectionDoor[0];
    [Tooltip("Where each slot's object stands, slot 0 first. Missing ones fall back to the middle of the inside's floor.")]
    public Transform[] slotAnchors = new Transform[0];

    public string StorageId => KesarStorageRecord.IdOf(placementId, partId);
    BoxCollider _inside;
    public BoxCollider Inside { get { if (!_inside) { _inside = GetComponent<BoxCollider>(); _inside.isTrigger = true; } return _inside; } }

    public bool DoorsOpen
    {
        get
        {
            if (openWith == null || openWith.Length == 0) return true;
            foreach (var d in openWith) if (d && d.IsOpen) return true;
            return false;
        }
    }

    public bool Locked
    {
        get
        {
            if (openWith == null || openWith.Length == 0) return false;
            foreach (var d in openWith) if (d && !d.locked) return false;
            return true;
        }
    }

    /// <summary>Declares its record (once) and brings the record's open/locked state up to the doors'.</summary>
    public KesarStorageRecord Sync(KesarObjectRegistry r)
    {
        if (r == null) return null;
        var s = r.Storage(StorageId) ?? r.DefineStorage(placementId, partId, kind, displayName, slots, owner, household, shared);
        r.SetStorageState(StorageId, DoorsOpen, Locked);
        return s;
    }

    /// <summary>Whether a point (Unity space) is inside it.</summary>
    public bool Holds(Vector3 point)
    {
        var b = Inside;
        Vector3 p = transform.InverseTransformPoint(point) - b.center, h = b.size * 0.5f;
        return Mathf.Abs(p.x) <= h.x && Mathf.Abs(p.y) <= h.y && Mathf.Abs(p.z) <= h.z;
    }

    /// <summary>Where an object of this height stands in a slot (Unity space): its anchor, or the inside's floor.</summary>
    public Vector3 SlotPosition(int slot, float height)
    {
        if (slotAnchors != null && slot >= 0 && slot < slotAnchors.Length && slotAnchors[slot]) return slotAnchors[slot].position + Vector3.up * (height * 0.5f);
        var b = Inside;
        return transform.TransformPoint(b.center - new Vector3(0f, b.size.y * 0.5f, 0f)) + Vector3.up * (height * 0.5f + 0.005f);
    }

    /// <summary>The container whose inside holds a point (Unity space), if any. Triggers only; never a static list.</summary>
    public static KesarContainer Around(Vector3 point)
    {
        foreach (var c in Physics.OverlapSphere(point, 0.01f, ~0, QueryTriggerInteraction.Collide))
        {
            if (!c.isTrigger) continue;
            var k = c.GetComponent<KesarContainer>();
            if (k && k.Holds(point)) return k;
        }
        return null;
    }
}
