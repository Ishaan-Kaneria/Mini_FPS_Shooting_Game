using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// A garment on a Kesar drying line (inspection walkthrough, v4: his brief 2026-12-09). Authored in Blender (roof_kit.py)
/// with folds, a hem and pegs; its top row of vertices is pinned to the line. Near the player (<see cref="clothRange"/>)
/// its own mesh copy is deformed each frame: the pinned row still, the breeze rippling the cloth more toward the hem, and
/// the player's body pushing it away on a damped spring (it swings back); farther off the shared mesh is drawn and the
/// whole sheet only sways from the line on a sine (no per-vertex work at a distance). E picks it up (carried in front of the eye), E again hangs it on the free line slot
/// the player aims at, or drops it: it falls, lands and settles flat. Where every garment is (line slot, or a resting pose)
/// is saved by its stable id (the Blender object name) in the walkthrough's test profile (never the player's save), so a
/// reload puts it back and leaves no copy on the line. Holds no static state.
/// </summary>
public class InspectionGarment : MonoBehaviour
{
    public enum State { Hanging, Held, Falling, Resting }

    [Tooltip("The line slot it hangs from (LINESLOT_ name); empty when it is not on a line.")]
    public string slot = "";
    [Tooltip("The kind, for prompts: shirt, kurta, towel, saree, dupatta, frock, trousers.")]
    public string kind = "garment";
    [Tooltip("Cloth simulation runs only within this distance of the player (metres).")]
    public float clothRange = 8f;                                 // v5d: frozen beyond 8 m (was 14)
    public CapsuleCollider body;
    [Tooltip("The slot it was authored on: fixes how it sits on any slot of a line.")]
    public Transform homeSlot;
    Quaternion _onSlot = Quaternion.identity;
    public State state { get; private set; } = State.Hanging;
    public string Id => name;
    public string Prompt => state == State.Held ? "" : $"Pick up the {kind}";

    Rigidbody _rb;
    BoxCollider _hit;
    Quaternion _hangRot;
    float _phase;
    Transform _player;
    MeshFilter _mf;
    Mesh _shared, _live;
    Vector3[] _rest, _work;
    float[] _w;                       // 0 at the pinned top row .. 1 at the hem
    Vector3 _bump, _bumpVel;          // the player's push, a damped spring (world metres)

    void Awake()
    {
        _hangRot = transform.rotation;
        if (homeSlot) _onSlot = Quaternion.Inverse(homeSlot.rotation) * transform.rotation;
        _phase = (Mathf.Abs(name.GetHashCode()) % 1000) * 0.0063f;
        _mf = GetComponent<MeshFilter>();
        _shared = _mf ? _mf.sharedMesh : null;
        var rend = GetComponent<Renderer>();                  // a single sheet: draw both faces (the solver-free sway shows its back)
        if (rend) foreach (var m in rend.materials) { if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
        _hit = gameObject.AddComponent<BoxCollider>();        // a trigger for aiming at it (never blocks walking)
        _hit.isTrigger = true;
        if (_shared) { var b = _shared.bounds; _hit.center = b.center; _hit.size = b.size + Vector3.one * 0.04f; }
    }

    void Start() { _player = body ? body.transform : null; }

    /// <summary>The near version: its own copy of the mesh, deformed each frame (pins still, wind and the player's push
    /// growing toward the hem). Unity's cloth solver was tried and dropped: on these double-sided sheets it collapsed them.</summary>
    void Live(bool on)
    {
        if (!_mf || !_shared) return;
        if (on && !_live)
        {
            _live = Instantiate(_shared); _live.MarkDynamic(); _mf.sharedMesh = _live;
            _rest = _shared.vertices; _work = new Vector3[_rest.Length]; _w = new float[_rest.Length];
            float top = float.MinValue, bot = float.MaxValue;
            var wy = new float[_rest.Length];
            for (int i = 0; i < _rest.Length; i++) { wy[i] = transform.TransformPoint(_rest[i]).y; top = Mathf.Max(top, wy[i]); bot = Mathf.Min(bot, wy[i]); }
            float len = Mathf.Max(0.05f, top - bot);
            for (int i = 0; i < _rest.Length; i++) _w[i] = Mathf.Clamp01((top - wy[i]) / len);
        }
        else if (!on && _live) { _mf.sharedMesh = _shared; Destroy(_live); _live = null; }
    }

    void Update()
    {
        if (state == State.Hanging)
        {
            bool near = _player && (transform.position - _player.position).sqrMagnitude < clothRange * clothRange;
            Live(near);
            if (near) { transform.rotation = _hangRot; Deform(); }
            else                                                                 // cheap far sway: the sheet about its line
            {
                float a = Mathf.Sin(Time.time * 1.3f + _phase) * 6f + Mathf.Sin(Time.time * 2.9f + _phase * 3f) * 2f;
                transform.rotation = _hangRot * Quaternion.Euler(a, 0f, 0f);
            }
        }
        else
        {
            Live(false);
            if (state == State.Falling && _rb && (_rb.IsSleeping() || _rb.linearVelocity.sqrMagnitude < 0.0004f) && Time.time > _fallStart + 0.6f) Settle();
        }
    }

    void Deform()
    {
        // the player's body pushes the sheet away (a spring that swings back), the breeze ripples it
        Vector3 c = _hit.bounds.center;
        if (_player)
        {
            Vector3 d = c - (_player.position + Vector3.up * 0.9f); d.y = 0f;
            float r = 0.55f;
            if (d.magnitude < r && Mathf.Abs(c.y - (_player.position.y + 0.9f)) < 1.2f)
                _bumpVel += d.normalized * (r - d.magnitude) * 40f * Time.deltaTime;
        }
        _bumpVel += (-_bump * 30f - _bumpVel * 4f) * Time.deltaTime;
        _bump += _bumpVel * Time.deltaTime;
        _bump = Vector3.ClampMagnitude(_bump, 0.45f);
        float t = Time.time;
        Vector3 face = transform.TransformDirection(Vector3.forward); face.y = 0f;
        if (face.sqrMagnitude < 1e-4f) face = transform.TransformDirection(Vector3.up);
        face.Normalize();
        Vector3 along = Vector3.Cross(Vector3.up, face);
        for (int i = 0; i < _rest.Length; i++)
        {
            float w = _w[i], w2 = w * w;
            if (w <= 0.001f) { _work[i] = _rest[i]; continue; }
            Vector3 p = _rest[i];
            float k = p.x * 3.1f + p.y * 2.3f + p.z * 1.7f;
            float flap = Mathf.Sin(t * 2.4f + _phase + k) * 0.05f + Mathf.Sin(t * 4.1f + k * 1.9f) * 0.015f;
            Vector3 world = face * (flap * w + 0.06f * w2) + along * Mathf.Sin(t * 1.1f + _phase) * 0.03f * w2 + _bump * w2 + Vector3.up * (Vector3.Dot(_bump, _bump) * 0.3f * w);
            _work[i] = p + transform.InverseTransformVector(world);
        }
        _live.vertices = _work;
        _live.RecalculateNormals();
    }

    float _fallStart;

    /// <summary>Picked up: carried in front of the eye, cloth off.</summary>
    public void PickUp(Transform eye)
    {
        if (_rb) { Destroy(_rb); _rb = null; }
        slot = "";
        state = State.Held;
        transform.SetParent(eye, true);
        transform.localPosition = new Vector3(0.05f, 0.15f, 0.6f);
        transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        _hit.enabled = false;
    }

    /// <summary>Hung from a line slot: pinned again, the wind takes it.</summary>
    public void Hang(Transform lineSlot)
    {
        if (_rb) { Destroy(_rb); _rb = null; }
        transform.SetParent(lineSlot.parent, true);
        transform.SetPositionAndRotation(lineSlot.position, lineSlot.rotation * _onSlot);
        _hangRot = transform.rotation;
        slot = lineSlot.name;
        state = State.Hanging;
        _hit.enabled = true;
    }

    /// <summary>Let go: falls with a small light body, then lies flat where it lands.</summary>
    public void Drop()
    {
        transform.SetParent(null, true);
        state = State.Falling; _fallStart = Time.time;
        _hit.enabled = true; _hit.isTrigger = false;
        _rb = gameObject.AddComponent<Rigidbody>();
        _rb.mass = 0.3f; _rb.linearDamping = 1.5f; _rb.angularDamping = 2f;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void Settle()
    {
        if (_rb) { Destroy(_rb); _rb = null; }
        _hit.isTrigger = true;
        // lie flat on what it landed on: the sheet's face turned up, at the ground under its centre
        var b = _hit.bounds;
        float y = b.min.y;
        if (Physics.Raycast(b.center + Vector3.up * 0.5f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) y = h.point.y;
        transform.rotation = Quaternion.Euler(-90f, transform.eulerAngles.y, 0f);
        Physics.SyncTransforms();
        float lift = y + 0.01f - _hit.bounds.min.y;
        transform.position += Vector3.up * lift;
        state = State.Resting;
    }

    /// <summary>Puts it where the save says: on a slot, or resting at a pose.</summary>
    public void Restore(Entry e, Dictionary<string, Transform> slots)
    {
        if (!string.IsNullOrEmpty(e.slot) && slots.TryGetValue(e.slot, out var s)) { Hang(s); return; }
        if (_rb) { Destroy(_rb); _rb = null; }
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(new Vector3(e.px, e.py, e.pz), new Quaternion(e.qx, e.qy, e.qz, e.qw));
        slot = ""; state = State.Resting; _hit.isTrigger = true; _hit.enabled = true;
    }

    [Serializable] public class Entry { public string id, slot; public float px, py, pz, qx, qy, qz, qw; }
    [Serializable] public class SaveFile { public int version = 1; public List<Entry> garments = new List<Entry>(); }

    public Entry Snapshot()
    {
        var p = transform.position; var q = transform.rotation;
        return new Entry { id = Id, slot = state == State.Hanging ? slot : "", px = p.x, py = p.y, pz = p.z, qx = q.x, qy = q.y, qz = q.z, qw = q.w };
    }

    // ------------------------------------------------------------------ the save (the walkthrough's test profile only)
    public static string SavePath() => Path.Combine(KiranaProtoGame.ProfileFolder(), "garments.json");

    public static void SaveAll(IEnumerable<InspectionGarment> all)
    {
        var f = new SaveFile();
        foreach (var g in all) if (g && g.state != State.Held) f.garments.Add(g.Snapshot());
        string p = SavePath();
        Directory.CreateDirectory(Path.GetDirectoryName(p));
        File.WriteAllText(p + ".tmp", JsonUtility.ToJson(f, true));
        if (File.Exists(p)) File.Delete(p);
        File.Move(p + ".tmp", p);
    }

    public static void LoadAll(IEnumerable<InspectionGarment> all, Dictionary<string, Transform> slots)
    {
        string p = SavePath();
        if (!File.Exists(p)) return;
        SaveFile f;
        try { f = JsonUtility.FromJson<SaveFile>(File.ReadAllText(p)); } catch (Exception) { return; }
        if (f == null) return;
        var by = new Dictionary<string, Entry>();
        foreach (var e in f.garments) by[e.id] = e;
        foreach (var g in all) if (g && by.TryGetValue(g.Id, out var e)) g.Restore(e, slots);
    }
}
