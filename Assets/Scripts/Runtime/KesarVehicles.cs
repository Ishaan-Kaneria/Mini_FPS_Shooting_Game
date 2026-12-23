using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kesar's cars as everyone else sees them (M1 workstream A, Ishaan 2026-12-23, Option A): where each moving or parked car is, how
/// fast and which way it goes, how big it is, who drives it, and every horn. Pedestrians (NPC-011, workstream C) read this to get out
/// of the way; AI drivers (NPC-010, <see cref="KesarCarBrain"/>) read it for each other; the player's horn (NPC-012) goes through it.
/// One owner of the list: <see cref="DrivableCar"/> keeps it (enabled cars); this only reads it, so nothing here can disagree with it.
/// </summary>
/// <remarks>
/// Use from workstream C:
/// <code>
/// for (int i = 0; i &lt; KesarVehicles.Count; i++) { var v = KesarVehicles.Get(i); ... v.position, v.velocity, v.forward, v.halfLength, v.halfWidth, v.driver ... }
/// KesarVehicles.Honked += (in KesarVehicles.Horn h) =&gt; { ... h.position, h.forward, h.reach, h.time, h.car ... };
/// KesarVehicles.TimeToReach(v, point, out lateral) // seconds until the car's front reaches the point along its path, and how far to the side it passes
/// </code>
/// Positions are scene (local) coordinates, like every Transform; add WorldStreamer's origin for true ones. Velocities need no change.
/// </remarks>
public static class KesarVehicles
{
    public enum Driver { Parked, Player, World }

    /// <summary>One car at this moment.</summary>
    public struct Vehicle
    {
        public DrivableCar car;
        public Vector3 position, velocity, forward;
        /// <summary>Half the body's length and width, metres (the bounds of its own collider box when it has one).</summary>
        public float halfLength, halfWidth;
        public Driver driver;
        /// <summary>Speed along its nose, m/s, negative backing up.</summary>
        public float speed;
    }

    /// <summary>A horn sounded.</summary>
    public struct Horn
    {
        public DrivableCar car;
        public Vector3 position, forward;
        /// <summary>Metres within which a person hears it as meant for them (ahead of the car mostly; see <see cref="Meant"/>).</summary>
        public float reach;
        public float time;
        public Driver driver;
    }

    public delegate void HornHandler(in Horn horn);
    /// <summary>Every horn, as it sounds.</summary>
    public static event HornHandler Honked;
    /// <summary>The last horns (up to 8), for a reader that polls instead of listening.</summary>
    public static IReadOnlyList<Horn> Recent => _recent;

    const float DefaultReach = 30f;
    static readonly List<Horn> _recent = new List<Horn>();
    static readonly Dictionary<DrivableCar, Vector2> _size = new Dictionary<DrivableCar, Vector2>();
    static readonly Dictionary<DrivableCar, Vector3> _centre = new Dictionary<DrivableCar, Vector3>();
    static AudioClip _hornA, _hornB;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Honked = null; _recent.Clear(); _size.Clear(); _centre.Clear(); _hornA = _hornB = null; }

    public static int Count => DrivableCar.All.Count;

    public static Vehicle Get(int i)
    {
        var c = DrivableCar.All[i]; var rb = c.Body; var t = c.transform;
        var size = SizeOf(c);
        return new Vehicle
        {
            car = c, position = CentreOf(c), forward = t.forward, velocity = rb != null && !rb.isKinematic ? rb.linearVelocity : Vector3.zero,
            halfLength = size.y, halfWidth = size.x, speed = c.ForwardSpeed,
            driver = DrivableCar.Driving == c ? Driver.Player : c.aiDriver != null ? Driver.World : Driver.Parked,
        };
    }

    /// <summary>The middle of the car's body in the scene: its body box's centre (the model's pivot is not the middle of the body:
    /// the box sits forward or back of it, and the bumper is measured from here).</summary>
    public static Vector3 CentreOf(DrivableCar c)
    {
        if (!_centre.TryGetValue(c, out var local)) { var box = c.GetComponent<BoxCollider>(); local = box != null ? new Vector3(0f, 0f, box.center.z) : Vector3.zero; _centre[c] = local; }
        return c.transform.TransformPoint(local);
    }

    /// <summary>Half width (x) and half length (y) of a car's body, measured once from its colliders.</summary>
    public static Vector2 SizeOf(DrivableCar c)
    {
        if (_size.TryGetValue(c, out var s)) return s;
        var box = c.GetComponent<BoxCollider>();
        if (box != null) s = new Vector2(box.size.x * 0.5f * c.transform.lossyScale.x, box.size.z * 0.5f * c.transform.lossyScale.z);
        else s = new Vector2(0.9f, 2.3f);
        _size[c] = s; return s;
    }

    /// <summary>
    /// Seconds until <paramref name="v"/>'s front reaches <paramref name="point"/> on its present heading and speed (infinity if it is
    /// going away or standing), and <paramref name="lateral"/>: how far to the side of the car's centre line the point is (positive = right).
    /// </summary>
    public static float TimeToReach(in Vehicle v, Vector3 point, out float lateral)
    {
        var d = point - v.position; d.y = 0f;
        var f = v.speed < -0.2f ? -v.forward : v.forward; f.y = 0f; f.Normalize();
        float along = Vector3.Dot(d, f) - v.halfLength; lateral = Vector3.Dot(d, Vector3.Cross(Vector3.up, f));
        float pace = Mathf.Abs(v.speed);
        if (along < 0f) return along > -2f * v.halfLength ? 0f : float.PositiveInfinity;
        return pace < 0.2f ? float.PositiveInfinity : along / pace;
    }

    /// <summary>Whether a horn is for someone standing at <paramref name="at"/>: within its reach, and ahead of the car or close beside it.</summary>
    public static bool Meant(in Horn h, Vector3 at)
    {
        var d = at - h.position; d.y = 0f; float m = d.magnitude;
        if (m > h.reach) return false;
        return m < 6f || Vector3.Dot(d / Mathf.Max(0.01f, m), h.forward) > 0.3f;
    }

    /// <summary>Sounds <paramref name="car"/>'s horn (the player's key, or an AI driver after its wait). Heard by everyone through <see cref="Honked"/>.</summary>
    public static void Honk(DrivableCar car, float reach = DefaultReach)
    {
        if (car == null) return;
        var t = car.transform;
        var src = car.GetComponent<KesarHornSource>() ?? car.gameObject.AddComponent<KesarHornSource>();
        _hornA ??= Resources.Load<AudioClip>("Audio/CarHorn_A"); _hornB ??= Resources.Load<AudioClip>("Audio/CarHorn_B");
        src.Play(_hornA != null && _hornB != null ? ((car.name.GetHashCode() & 1) == 0 ? _hornA : _hornB) : _hornA ?? _hornB);
        var h = new Horn { car = car, position = t.position, forward = t.forward, reach = reach, time = Time.time,
                           driver = DrivableCar.Driving == car ? Driver.Player : car.aiDriver != null ? Driver.World : Driver.Parked };
        _recent.Add(h); if (_recent.Count > 8) _recent.RemoveAt(0);
        Honked?.Invoke(h);
    }
}

/// <summary>The horn's own sound on a car: one 3D source, made the first time it sounds.</summary>
public sealed class KesarHornSource : MonoBehaviour
{
    AudioSource _a;
    /// <summary>Seconds the horn sounds when held (a press is one blast).</summary>
    public float Playing => _a != null && _a.isPlaying ? _a.time : -1f;
    public void Play(AudioClip clip)
    {
        if (clip == null) return;
        if (_a == null)
        {
            _a = gameObject.AddComponent<AudioSource>();
            _a.spatialBlend = 1f; _a.minDistance = 8f; _a.maxDistance = 90f; _a.rolloffMode = AudioRolloffMode.Linear; _a.playOnAwake = false;
        }
        _a.PlayOneShot(clip, KesarAudio.Instance != null ? KesarAudio.Instance.L.effects : 1f);   // the player's effects level
    }
}
