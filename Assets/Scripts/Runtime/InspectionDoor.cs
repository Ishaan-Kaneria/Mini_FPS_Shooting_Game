using UnityEngine;

/// <summary>
/// Anything that opens in the Kesar inspection walkthrough (test scene only): a hinged door or gate, a sliding gate on its
/// track, a rolling shutter (its curtain rises into the drum) or a toilet seat or lid. The Blender export gives both poses
/// (the leaf's own and a SHUT_/OPEN_ marker), so this only blends between two transforms: no axis or sign is guessed, and
/// a leaf's colliders move with it. A locked one (the closed shop's shutter) never opens and says so. Holds no static state.
/// </summary>
public class InspectionDoor : MonoBehaviour
{
    public enum Kind { Hinge, Slide, Roll, Seat }

    public Kind kind;
    public Vector3 openPosition, closedPosition;
    public Quaternion openRotation, closedRotation;
    public Vector3 openScale = Vector3.one, closedScale = Vector3.one;
    public bool startsShut;
    [Tooltip("The two poses are in the parent's space (a shared building type: a placed copy stands anywhere), not the world's.")]
    public bool localPose;
    [Tooltip("A locked leaf never opens; the prompt says whose and why.")]
    public bool locked;
    [Tooltip("What the prompt calls it when locked (e.g. 'Closed shop').")]
    public string lockedLabel = "Locked";
    [Tooltip("Seconds for a full open or close: hinges and seats are quick, a rolling shutter or a sliding gate slower.")]
    public float seconds = 0.45f;
    public bool IsOpen { get; private set; } = true;
    public string Label => name.Contains("_") ? name.Substring(name.IndexOf('_') + 1) : name;
    float _t = 1f;

    /// <summary>The prompt's noun.</summary>
    public string Noun => kind == Kind.Roll ? "shutter" : kind == Kind.Slide ? "gate" : kind == Kind.Seat ? (name.StartsWith("TLID_") ? "lid" : "seat")
        : name.Contains("_cab_") ? (name.Contains("fridge") ? (name.EndsWith("_freezer") ? "freezer" : "fridge") : name.Contains("visi_cooler") ? "cooler" : name.Contains("freezer_chest") ? "freezer" : "cupboard")
        : name.Contains("Gate") ? "gate" : "door";

    public string Prompt => locked ? $"{lockedLabel} · locked" : kind == Kind.Seat ? (IsOpen ? $"Lower {Noun}" : $"Lift {Noun}") :
        kind == Kind.Roll ? (IsOpen ? "Pull the shutter down" : "Roll the shutter up") : (IsOpen ? $"Close {Noun}" : $"Open {Noun}");

    void Awake() { if (startsShut) IsOpen = false; _t = IsOpen ? 1f : 0f; Apply(); enabled = false; }

    public void Toggle() { if (locked) return; IsOpen = !IsOpen; enabled = true; }

    /// <summary>Open at once (the tour, before walking the plans' routes).</summary>
    public void OpenNow() { if (locked) return; IsOpen = true; _t = 1f; Apply(); enabled = false; }

    /// <summary>Shut at once (the tour's closed-door route walk).</summary>
    public void CloseNow() { IsOpen = false; _t = 0f; Apply(); enabled = false; }

    void Apply()
    {
        float e = _t * _t * (3f - 2f * _t);                                       // eased: starts and stops softly
        if (localPose) transform.SetLocalPositionAndRotation(Vector3.Lerp(closedPosition, openPosition, e), Quaternion.Slerp(closedRotation, openRotation, e));
        else transform.SetPositionAndRotation(Vector3.Lerp(closedPosition, openPosition, e), Quaternion.Slerp(closedRotation, openRotation, e));
        transform.localScale = Vector3.Lerp(closedScale, openScale, e);
    }

    void Update()
    {
        float goal = IsOpen ? 1f : 0f;
        _t = Mathf.MoveTowards(_t, goal, Time.deltaTime / Mathf.Max(0.05f, seconds));
        Apply();
        if (Mathf.Approximately(_t, goal)) enabled = false;
    }
}
