using UnityEngine;

/// <summary>
/// Something in the kirana prototype the player can use: a shelf slot holding one unit, the self-checkout screen, or a
/// household item. Holds identity and where it may be used from; what it currently shows and offers is read from the
/// <see cref="ShopLedger"/> through <see cref="KiranaProtoGame"/>, never stored here. The collider is a trigger that
/// stays when the slot is empty, so aiming at an empty slot still says what is missing. Holds no static state.
/// </summary>
public class ShopTarget : MonoBehaviour
{
    public enum Kind { ShelfSlot, Checkout, Household, Door, Storage }

    public Kind kind;
    [Tooltip("Stable id: the slot id for a shelf slot, the pickup id for a household item, the shop id for checkout.")]
    public string targetId;
    [Tooltip("The shop this belongs to (slots and checkout).")]
    public string shopId;
    [Tooltip("Short noun for prompts: soap, Vara tea, TV.")]
    public string label;
    [Tooltip("Shelf slots: the product id (shop atlas pack id), its name and its unit price in the country's smallest unit.")]
    public string itemId;
    public string itemName;
    public long price;
    [Tooltip("Where the player's feet must be to use this: the customer side, in world space.")]
    public Bounds access;
    [Tooltip("The meshes that show the units, one per unit, front first; a unit taken hides from the front.")]
    public Renderer[] shown;
    [Tooltip("The horizontal direction the target faces the customer in (world); zero: work it out from the access box.")]
    public Vector3 facing;
    [Tooltip("Shelf columns: units when full (the front pack and the packs behind it).")]
    public int capacity = 1;
    [Tooltip("Shelf columns: rack/shelf/run, the columns one price ticket covers.")]
    public string ticketGroup = "";
    [Tooltip("Doors: the hinge that turns, and which way opens toward the customer (+1 or -1).")]
    public Transform hinge;
    public float openSign = 1f;
    public float openDegrees = 100f;
    [Tooltip("Storage (fridge, cupboard): one anchor per slot, slot 0 first; a stored item is shown at its slot's anchor.")]
    public Transform[] slotAnchors = new Transform[0];
    [Tooltip("Storage: its display name, kind (fridge, cupboard), home, door target id and the categories it takes.")]
    public string storageKind = "";
    public string homeId = "", doorId = "";
    public string[] accepts = new string[0];
    [Tooltip("Storage in a shared building type, or shop stock behind a lid: the cabinet's own doors or lid (its movers); none open, it offers nothing.")]
    public InspectionDoor[] openWith = new InspectionDoor[0];
    public bool DoorsOpen
    {
        get
        {
            if (openWith == null || openWith.Length == 0) return true;
            foreach (var d in openWith) if (d && d.IsOpen) return true;
            return false;
        }
    }
    Quaternion _closed; bool _haveClosed;

    Collider _col;
    public Collider Col => _col ? _col : (_col = GetComponent<Collider>());

    /// <summary>Where the prompt hangs: the top centre of what is (or was) on show.</summary>
    public Vector3 PromptAnchor
    {
        get
        {
            var b = Col ? Col.bounds : new Bounds(transform.position, Vector3.zero);
            float y = b.min.y;
            // a store's prompt hangs under its lowest place, so a bottle standing there stays in view (his note 2026-12-11)
            if (kind == Kind.Storage && slotAnchors != null)
                foreach (var a in slotAnchors) if (a) y = Mathf.Min(y, a.position.y - 0.06f);
            return new Vector3(b.center.x, y, b.center.z);
        }
    }

    /// <summary>Toward the customer: the exported facing, else the access box's side (dominant axis).</summary>
    public Vector3 Out
    {
        get
        {
            if (facing.sqrMagnitude > 0.5f) return facing;
            Vector3 d = access.center - (Col ? Col.bounds.center : transform.position); d.y = 0f;
            return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(d.z));
        }
    }

    public void SetShown(bool on)
    {
        if (shown == null) return;
        foreach (var r in shown) if (r) r.enabled = on;
    }

    /// <summary>Shows the last <paramref name="count"/> units: the ones taken first are the front ones.</summary>
    public void ShowCount(int count)
    {
        if (shown == null) return;
        int n = shown.Length;
        for (int k = 0; k < n; k++) if (shown[k]) shown[k].enabled = k >= n - count;
    }

    public void SetDoor(bool open)
    {
        if (!hinge) return;
        if (!_haveClosed) { _closed = hinge.rotation; _haveClosed = true; }
        hinge.rotation = open ? Quaternion.AngleAxis(openSign * openDegrees, Vector3.up) * _closed : _closed;
        Physics.SyncTransforms();
    }
}
