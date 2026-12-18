using UnityEngine;

/// <summary>
/// The land and the streets of the whole district, always in memory: buildings, plants and collision come and go with the tiles, the
/// ground you see does not, so a street can never appear, vanish or stand unfinished while something loads. Nine tiles of it are a few
/// megabytes. What the haze hides anyway is not drawn. Filled by the scene builder (FPSKitKesarMain.cs).
/// </summary>
public class KesarGroundLayer : MonoBehaviour
{
    [Tooltip("The land and the street surface of every tile.")]
    public Renderer[] parts = new Renderer[0];
    [Tooltip("Metres past the haze's end at which a tile's ground is still drawn. Large enough that the switch is never seen, also from a fast car.")]
    public float marginM = 60f;

    float _next;

    void Update()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.25f;
        var cam = Camera.main; if (!cam) return;
        var haze = AtmosphericVisibility.Active; float far = haze && haze.hazeOn ? haze.EffectiveRadius + marginM : float.MaxValue; var eye = cam.transform.position;
        foreach (var r in parts)
        {
            if (!r) continue; var b = r.bounds; float x = Mathf.Max(0, Mathf.Abs(eye.x - b.center.x) - b.extents.x), z = Mathf.Max(0, Mathf.Abs(eye.z - b.center.z) - b.extents.z);
            bool on = x * x + z * z < far * far || far == float.MaxValue; if (r.enabled != on) r.enabled = on;
        }
    }
}
