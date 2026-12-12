using UnityEngine;

/// <summary>v5e (his brief: never keep pickable stock or tickets live from the street): each shop's stock units and
/// price strips sit under one holder, active only while the player is within <see cref="range"/> of the shop room.
/// A column's own count (ShopTarget.ShowCount) keeps working on an inactive holder; the ledger is untouched.</summary>
public class InspectionStock : MonoBehaviour
{
    [System.Serializable]
    public class Shop { public GameObject holder; public Bounds room; }

    public Shop[] shops = new Shop[0];
    public Transform player;
    [Tooltip("The stock shows when the player is this close to the shop room (metres).")]
    public float range = 7f;
    [Tooltip("And hides beyond this (metres), so a doorway walk does not flicker it.")]
    public float hideRange = 9f;

    public int ActiveCount { get; private set; }

    void Start() => Refresh();
    void LateUpdate() => Refresh();

    /// <summary>Runs every frame (a handful of box distances): a teleport is caught before the next frame draws.</summary>
    public void Refresh()
    {
        if (!player) return;
        Vector3 p = player.position; int n = 0;
        foreach (var s in shops)
        {
            if (!s.holder) continue;
            float d = Mathf.Sqrt(s.room.SqrDistance(p));
            bool on = s.holder.activeSelf ? d < hideRange : d < range;
            if (on != s.holder.activeSelf) s.holder.SetActive(on);
            if (on) n++;
        }
        ActiveCount = n;
    }
}
