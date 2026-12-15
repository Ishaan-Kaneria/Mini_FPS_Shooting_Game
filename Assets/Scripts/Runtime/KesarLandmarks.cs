using System;
using UnityEngine;

/// <summary>
/// Vara Spire, Kesar Qila and the mountains on the horizon (WORLD-009, proposed): far beyond the area, each is drawn on a shell
/// round the eye at its true bearing and true angular size from wherever the player stands, after the haze, as a faint outline.
/// </summary>
[DefaultExecutionOrder(900)]
public sealed class KesarLandmarks : MonoBehaviour
{
    [Serializable] public struct Landmark { public Transform shape; [Tooltip("True world position of its base, metres.")] public Vector3 at; }
    public Landmark[] landmarks = new Landmark[0];
    [Tooltip("The mountains' ring, centred on the eye.")] public Transform mountains;
    [Tooltip("The mountains' ring was measured from this height.")] public float mountainsEyeY;
    public float shellM = 900f;

    void LateUpdate() { var c = Camera.main; if (c) Place(c.transform.position); }

    public void Place(Vector3 eye)
    {
        var t = WorldStreamer.ToTrue(eye);
        foreach (var l in landmarks)
        {
            if (!l.shape) continue;
            var d = l.at - t; float flat = new Vector2(d.x, d.z).magnitude, k = shellM / Mathf.Max(1f, flat);
            l.shape.position = eye + d * k; l.shape.localScale = Vector3.one * k;
        }
        if (mountains) mountains.position = new Vector3(eye.x, eye.y, eye.z);
    }
}
