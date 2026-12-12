using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[Serializable]
public class InspectionRoom
{
    public string building, boardId, level, levelName, id, label, kind;
    public Bounds bounds;
    public bool Outdoor => kind == "street" || kind == "paving" || kind == "garden" || kind == "court" || kind == "void" || kind == "covered";
}

[Serializable]
public class InspectionSpot
{
    public string label, room;
    public Vector3 pos;
    public float yaw;
}

[Serializable]
public class InspectionEntry
{
    public string id, title, address, use, note, buildingKey, roomsOf;
    public bool playable;
    public Vector3 spawn, doorInside;
    public float yaw;
    public List<InspectionSpot> rooms = new List<InspectionSpot>();
}

[Serializable]
public class InspectionRoute
{
    public string label;
    public List<Vector3> points = new List<Vector3>();
}

[Serializable]
public class InspectionClipStep
{
    [Tooltip("Frames this step lasts.")] public int frames = 1;
    [Tooltip("World metres the feet move per frame.")] public Vector3 move;
    [Tooltip("Degrees per frame (yaw, pitch).")] public float turn, tilt;
    [Tooltip("Press the walkthrough's E (door, gate, shutter, seat, garment) on this step's first frame.")] public bool use;
    [Tooltip("Press the drop key (G) on this step's first frame.")] public bool drop;
}

/// <summary>The JSON form of Tools/inspection_checks.json (plan poses), read by the generator and by -insChecks.</summary>
[Serializable] public class InspectionCheckJsonStep { public int frames = 1; public float[] move; public float turn, tilt; public bool use, drop; }
[Serializable] public class InspectionCheckJson { public string id, title, building; public float[] at; public float yaw, pitch; public bool shut; public List<InspectionCheckJsonStep> clip; }
[Serializable] public class InspectionChecksJson { public List<InspectionCheckJson> checks; }

/// <summary>One of the repeatable checks (Tools/inspection_checks.json): a named pose, and for a clip the steps after it.</summary>
[Serializable]
public class InspectionCheck
{
    public string id, title, building;
    public Vector3 feet;
    public float yaw, pitch;
    [Tooltip("Shut every leaf of the building first (a door to be opened in the clip).")] public bool shut;
    public List<InspectionClipStep> clip = new List<InspectionClipStep>();
}

[Serializable]
public class InspectionBuilding
{
    public string key, title;
    [Tooltip("Plan metres in the world: origin and unit axes (x east, y away from the street).")]
    public Vector3 planO, planX, planY;
    public GameObject root;
    public Bounds bounds;
    public bool cullRenderers = true;
    public Light[] lights;
    public Renderer[] renderers;
    public List<InspectionRoute> routes = new List<InspectionRoute>();
}

/// <summary>
/// The Kesar inspection walkthrough's player tools (test scene only, built by FPSKitInspection): a directory with the
/// finishing-pass board's names and a "Go to entrance" button per entry (and a button per finished room), a small
/// where-am-I line (board id, building, floor, room) for precise reports, door and gate leaves that open and close (E),
/// and keeping only nearby buildings drawn and lit. Keys: M directory, O where-am-I line, F1 hide every overlay (for
/// screenshots), E door. The kirana's own keys (E, R, B, H, Tab) still belong to the v3 shop. Holds no static state.
/// </summary>
[DefaultExecutionOrder(20)]
public class InspectionWalk : MonoBehaviour
{
    public KiranaProtoController controller;
    public CharacterController cc;
    public Transform eye;
    public ReachInteractor reach;
    public List<InspectionEntry> entries = new List<InspectionEntry>();
    public List<InspectionBuilding> buildings = new List<InspectionBuilding>();
    public List<InspectionRoom> rooms = new List<InspectionRoom>();
    public List<InspectionCheck> checks = new List<InspectionCheck>();
    [Tooltip("Buildings farther than this (metres from their bounds) are not drawn.")]
    public float drawDistance = 110f;
    [Tooltip("Room lamps of buildings farther than this are off.")]
    public float lightDistance = 8f;                                   // v5d: room lamps only within 8 m of the building (was 18)
    [Tooltip("How far E reaches for a door, shutter, seat or garment, in metres from the eye (v5: his brief, arm's length). The first solid surface in the way blocks it (line of sight).")]
    public float doorReach = 2.2f;
    [Tooltip("Reach for a wide compound gate (a Gate_ leaf, or any leaf wider than 1.8 m).")]
    public float gateReach = 2.8f;
    [Tooltip("Drying-line slots a carried garment can be hung on (LINESLOT_ empties).")]
    public List<Transform> lineSlots = new List<Transform>();
    public List<InspectionGarment> garments = new List<InspectionGarment>();
    [Tooltip("v5: loads a destination's interior before a teleport lands there.")]
    public InspectionStreamer streamer;
    public InspectionGarment Held { get; private set; }
    float _nextGarmentSave;

    public bool DirectoryOpen => _dir && _dir.gameObject.activeSelf;
    public bool OverlayOn { get; private set; } = true;
    public bool AllHidden { get; private set; }
    public string WhereText { get; private set; } = "";
    public InspectionRoom CurrentRoom { get; private set; }

    UITheme T => UITheme.Active;
    RectTransform _root, _dir, _where, _keys, _promptPlate;
    TextMeshProUGUI _whereText, _doorPrompt, _toast;
    float _toastUntil, _nextCull;
    readonly List<Canvas> _hiddenCanvases = new List<Canvas>();

    void Start()
    {
        // v5c (low end): real-time sun shadows to 40 m in two cascades. Player builds only: in the editor this would write
        // the shared URP tier asset, which only FPSKitQualityTiers may change.
        if (!Application.isEditor && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
        { urp.shadowDistance = 40f; urp.shadowCascadeCount = 2; urp.maxAdditionalLightsCount = 2; }   // v5d: two lights per object
        LoadGarments();
        BuildUi();
        Cull(true);
    }

    // ------------------------------------------------------------------ moving the player
    /// <summary>Puts the player's feet at <paramref name="feet"/> facing <paramref name="yaw"/> (degrees).</summary>
    public void GoTo(Vector3 feet, float yaw) => GoTo(feet, yaw, 0f);

    public void GoTo(Vector3 feet, float yaw, float pitch)
    {
        if (streamer) streamer.LoadNear(feet);
        cc.enabled = false;
        controller.transform.position = feet;
        controller.SetLook(yaw, pitch);
        cc.enabled = true;
        Physics.SyncTransforms();
        Cull(true);
    }

    /// <summary>A free standing spot near <paramref name="p"/> on a floor no higher than <paramref name="floorY"/> + 0.3 (so
    /// not on a bed or a table): the first clear one of the point and rings around it. Returns false if none was found.</summary>
    public static bool SafeSpot(Vector3 p, float floorY, out Vector3 spot) => SafeSpot(p, floorY, null, out spot);

    /// <summary>As above, kept inside <paramref name="within"/> (a room's box) when given.</summary>
    public static bool SafeSpot(Vector3 p, float floorY, Bounds? within, out Vector3 spot)
    {
        for (int ring = 0; ring <= 4; ring++)
        {
            int n = ring == 0 ? 1 : 10;
            for (int k = 0; k < n; k++)
            {
                float a = k * Mathf.PI * 2f / n, r = ring * 0.4f;
                var q = p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (within.HasValue)
                {
                    var w = within.Value;
                    if (q.x < w.min.x + 0.35f || q.x > w.max.x - 0.35f || q.z < w.min.z + 0.35f || q.z > w.max.z - 0.35f) continue;
                }
                if (!Physics.Raycast(new Vector3(q.x, floorY + 1.6f, q.z), Vector3.down, out var hit, 2.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y > floorY + 0.3f || hit.point.y < floorY - 0.6f) continue;
                var f = hit.point + Vector3.up * 0.04f;
                if (Physics.CheckCapsule(f + Vector3.up * 0.34f, f + Vector3.up * 1.3f, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                spot = f;
                return true;
            }
        }
        spot = p;
        return false;
    }

    /// <summary>Plan poses (the checks JSON) as world poses: feet on the floor under the plan point, yaw from the plan
    /// direction, clip moves in world metres. Physics must be ready (colliders in place).</summary>
    public static List<InspectionCheck> ChecksFromJson(string json, IList<InspectionBuilding> info)
    {
        var list = new List<InspectionCheck>();
        var cj = JsonUtility.FromJson<InspectionChecksJson>(json);
        foreach (var c in cj.checks)
        {
            InspectionBuilding b = null;
            foreach (var k in info) if (k.key == c.building) b = k;
            if (b == null) throw new Exception($"check {c.id}: no building {c.building}");
            Vector3 X = b.planX, Y = b.planY;
            var p = b.planO + c.at[0] * X + c.at[1] * Y + Vector3.up * c.at[2];
            if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.6f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * 0.04f;
            float a = c.yaw * Mathf.Deg2Rad;
            var d = Mathf.Cos(a) * Y.normalized + Mathf.Sin(a) * X.normalized;
            var ic = new InspectionCheck { id = c.id, title = c.title, building = c.building, shut = c.shut, feet = p, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, pitch = c.pitch };
            if (c.clip != null)
                foreach (var st in c.clip)
                    ic.clip.Add(new InspectionClipStep { frames = Mathf.Max(1, st.frames), turn = st.turn, tilt = st.tilt, use = st.use, drop = st.drop,
                        move = st.move != null && st.move.Length == 2 ? st.move[0] * X + st.move[1] * Y : Vector3.zero });
            list.Add(ic);
        }
        return list;
    }

    public void GoToEntry(InspectionEntry e) { GoTo(e.spawn, e.yaw); Toast($"{e.address}: {e.title}"); }

    // ------------------------------------------------------------------ where am I
    public InspectionRoom RoomAt(Vector3 feet)
    {
        InspectionRoom best = null;
        float bestVol = float.MaxValue;
        var p = feet + Vector3.up * 0.15f;
        foreach (var r in rooms)
        {
            var b = r.bounds;
            if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z || p.y < b.min.y - 0.25f || p.y > b.max.y) continue;
            float v = b.size.x * b.size.z + (r.Outdoor ? 1e5f : 0f);          // indoor rooms win over the site under them
            if (v < bestVol) { bestVol = v; best = r; }
        }
        return best;
    }

    public string Describe(InspectionRoom r) => r == null
        ? "Street (Bazaar Row north, Mill Road south)"
        : $"{r.boardId} · {r.building}  →  {r.levelName}  →  {r.label}  ({r.id})";

    // ------------------------------------------------------------------ frame
    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.mKey.wasPressedThisFrame) SetDirectory(!DirectoryOpen);
            else if (DirectoryOpen && kb.escapeKey.wasPressedThisFrame) SetDirectory(false);
            if (kb.oKey.wasPressedThisFrame) { OverlayOn = !OverlayOn; _where.gameObject.SetActive(OverlayOn && !AllHidden); }
            if (kb.f1Key.wasPressedThisFrame) HideAll(!AllHidden);
        }
        CurrentRoom = RoomAt(controller.transform.position);
        WhereText = Describe(CurrentRoom);
        if (_whereText) _whereText.text = WhereText;

        string prompt = Interaction(out Action act);
        if (_doorPrompt)
        {
            _promptPlate.gameObject.SetActive(prompt.Length > 0 && !DirectoryOpen && !AllHidden);
            if (prompt.Length > 0) _doorPrompt.text = prompt;
        }
        PromptText = prompt;
        if (act != null && !DirectoryOpen && GameInput.Pressed(GameAction.Interact)) act();
        if (Time.unscaledTime > _nextGarmentSave && garments.Count > 0) { _nextGarmentSave = Time.unscaledTime + 3f; SaveGarments(); }
        if (_toast) _toast.gameObject.SetActive(Time.unscaledTime < _toastUntil && !AllHidden);
        if (Time.unscaledTime >= _nextCull) Cull(false);
    }

    /// <summary>The prompt on the plate this frame.</summary>
    public string PromptText { get; private set; } = "";

    public InspectionDoor DoorInView() => Aimed(out _, out _) as InspectionDoor;

    /// <summary>What the eye aims at: the first solid surface along the view (a door's leaf, any part of it, or anything
    /// else that then blocks), or a garment's trigger in front of that surface; null when nothing usable is in view.</summary>
    public Component Aimed(out RaycastHit solid, out bool hitSolid)
    {
        solid = default; hitSolid = false;
        if (!eye) return null;
        if (reach != null && reach.Target != null) return null;                  // the shop's own target comes first
        return AimedAlong(new Ray(eye.position, eye.forward), out solid, out hitSolid);
    }

    /// <summary>The same rule along any ray (the tour's reach-leak check aims from many places).</summary>
    public Component AimedAlong(Ray ray, out RaycastHit solid, out bool hitSolid)
    {
        hitSolid = FirstSolid(ray, gateReach, out solid);
        float far = hitSolid ? solid.distance : gateReach;
        InspectionGarment best = null; float bd = far;
        if (Held == null)
            foreach (var h in Physics.RaycastAll(ray, Mathf.Min(far, doorReach), ~0, QueryTriggerInteraction.Collide))
            {
                if (!h.collider.isTrigger) continue;
                var g = h.collider.GetComponent<InspectionGarment>();
                if (g && h.distance < bd) { best = g; bd = h.distance; }
            }
        if (best) return best;
        if (!hitSolid) return null;
        if (solid.collider.GetComponentInParent<CharacterController>()) return null;
        var door = solid.collider.GetComponentInParent<InspectionDoor>();
        if (door) return solid.distance <= ReachFor(door) ? door : null;
        if (solid.distance > doorReach) return null;
        // a toilet's seat and lid sit inside the plan's furniture box: aiming at the toilet reaches them (the lid first)
        InspectionDoor lid = null, seat = null;
        foreach (var c in Physics.OverlapSphere(solid.point, 0.45f, ~0, QueryTriggerInteraction.Ignore))
        {
            var d = c.GetComponentInParent<InspectionDoor>();
            if (!d || d.kind != InspectionDoor.Kind.Seat) continue;
            if (d.name.StartsWith("TLID_")) lid = d; else seat = d;
        }
        if (lid && seat)
        {
            if (!lid.IsOpen) return lid;                                          // the lid covers the seat
            Vector3 at = solid.point;
            float Dist(InspectionDoor d) { float m = 9f; foreach (var c in d.GetComponentsInChildren<Collider>()) m = Mathf.Min(m, (c.ClosestPoint(at) - at).magnitude); return m; }
            return Dist(lid) < Dist(seat) - 0.02f ? lid : seat;                   // the lifted lid stands at the back: aim high for it
        }
        return lid ? (InspectionDoor)lid : seat;
    }

    readonly RaycastHit[] _aimHits = new RaycastHit[24];

    /// <summary>The first solid surface along the ray that is not the player's own body. Fix 2026-12-11 (v5f trace,
    /// F Pol Khadki house 2): looking down at a low cabinet or a toilet (about 45 degrees), the view ray met the player's
    /// own collider 2 cm from the eye first, so nothing was aimed at although the leaf was the next surface.</summary>
    bool FirstSolid(Ray ray, float max, out RaycastHit best)
    {
        best = default; bool any = false;
        int n = Physics.RaycastNonAlloc(ray, _aimHits, max, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var h = _aimHits[i];
            if (controller && h.collider.transform.IsChildOf(controller.transform)) continue;
            if (h.collider.GetComponentInParent<CharacterController>()) continue;
            if (!any || h.distance < best.distance) { best = h; any = true; }
        }
        return any;
    }

    /// <summary>Arm's length for this leaf: a wide gate a little more (the player stands back from its swing).</summary>
    public float ReachFor(InspectionDoor d)
    {
        if (!d) return doorReach;
        foreach (var t in d.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Gate_")) return gateReach;
        foreach (var r in d.GetComponentsInChildren<Renderer>()) if (r.bounds.size.x > 1.8f || r.bounds.size.z > 1.8f) return gateReach;
        return doorReach;
    }

    /// <summary>The prompt for what is aimed at and the action E would take.</summary>
    public string Interaction(out Action act)
    {
        act = null;
        var k = InputPrompts.For(GameAction.Interact);
        string key = $"[{(string.IsNullOrEmpty(k) ? "E" : k)}]  ";
        var target = Aimed(out var hit, out bool solid);
        if (Held != null)
        {
            var slot = SlotNear(hit, solid);
            var held = Held;
            if (slot) { act = () => { held.Hang(slot); Held = null; SaveGarments(); }; return key + $"Hang the {held.kind} on the line"; }
            act = () => { held.Drop(); Held = null; };
            return key + $"Drop the {held.kind}";
        }
        if (target is InspectionGarment g) { act = () => { g.PickUp(eye); Held = g; }; return key + g.Prompt; }
        if (target is InspectionDoor d)
        {
            if (d.locked) return d.Prompt;
            act = d.Toggle; return key + d.Prompt;
        }
        return "";
    }

    /// <summary>A free line slot near where the player aims (within 0.6 m of the aimed point or the ray, 4 m at most).</summary>
    Transform SlotNear(RaycastHit hit, bool solid)
    {
        Transform best = null; float bd = 0.6f;
        var ray = new Ray(eye.position, eye.forward);
        foreach (var s in lineSlots)
        {
            if (!s) continue;
            Vector3 d = s.position - ray.origin;
            float t = Vector3.Dot(d, ray.direction);
            if (t < 0.2f || t > 4f || (solid && t > hit.distance + 0.3f)) continue;
            float off = (d - ray.direction * t).magnitude;
            if (off >= bd) continue;
            bool taken = false;
            foreach (var g in garments) if (g && g != Held && g.state == InspectionGarment.State.Hanging && g.slot == s.name) { taken = true; break; }
            if (!taken) { best = s; bd = off; }
        }
        return best;
    }

    /// <summary>Every garment's place, by its stable id, in the walkthrough's test profile.</summary>
    public void SaveGarments() => InspectionGarment.SaveAll(garments);

    public void LoadGarments()
    {
        var map = new Dictionary<string, Transform>();
        foreach (var s in lineSlots) if (s) map[s.name] = s;
        InspectionGarment.LoadAll(garments, map);
    }

    void OnApplicationQuit() { if (garments.Count > 0) SaveGarments(); }

    HashSet<Light> _stairLamps;
    /// <summary>The lamps baked with a shadow (the stair lamps), remembered before Cull first turns any off.</summary>
    HashSet<Light> StairLamps
    {
        get
        {
            if (_stairLamps != null) return _stairLamps;
            _stairLamps = new HashSet<Light>();
            foreach (var b in buildings) if (b.lights != null) foreach (var l in b.lights) if (l && l.shadows != LightShadows.None) _stairLamps.Add(l);
            return _stairLamps;
        }
    }

    void Cull(bool now)
    {
        _nextCull = Time.unscaledTime + 0.25f;
        var p = controller.transform.position;
        foreach (var b in buildings)
        {
            float d = Mathf.Sqrt(b.bounds.SqrDistance(p));
            bool draw = d < drawDistance, lit = d < lightDistance && (!streamer || streamer.IsLoaded(b.key));   // v5c: no fill light for a streamed-out interior
            if (b.cullRenderers && b.renderers != null && b.renderers.Length > 0 && b.renderers[0] && b.renderers[0].enabled != draw)
                foreach (var r in b.renderers) if (r) r.enabled = draw;
            if (b.lights != null && b.lights.Length > 0 && b.lights[0] && b.lights[0].enabled != lit)
                foreach (var l in b.lights) if (l) l.enabled = lit;
            // v5d: a stair lamp's soft shadow (six cube faces of casters, the indoor SetPass peak) only in the building
            // the player stands in
            if (b.lights != null)
                foreach (var l in b.lights)
                    if (l && StairLamps.Contains(l)) l.shadows = d < 0.5f ? LightShadows.Soft : LightShadows.None;
        }
    }

    public void Toast(string s) { if (!_toast) return; _toast.text = s; _toastUntil = Time.unscaledTime + 2.5f; }

    public void HideAll(bool hide)
    {
        AllHidden = hide;
        if (hide)
        {
            _hiddenCanvases.Clear();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.isRootCanvas && c.enabled && c.transform != _root) { c.enabled = false; _hiddenCanvases.Add(c); }
        }
        else foreach (var c in _hiddenCanvases) if (c) c.enabled = true;
        _where.gameObject.SetActive(OverlayOn && !hide);
        _keys.gameObject.SetActive(!hide);
        if (hide) SetDirectory(false);
    }

    public void SetDirectory(bool open)
    {
        if (!_dir) return;
        _dir.gameObject.SetActive(open);
        controller.enabled = !open;                                              // the controller re-locks the cursor when enabled
        if (open) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    // ------------------------------------------------------------------ interface
    void BuildUi()
    {
        if (!FindAnyObjectByType<EventSystem>())
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).transform.SetParent(transform, false);
        var cgo = new GameObject("InspectionCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        _root = (RectTransform)cgo.transform;

        var w = UIKit.Panel(_root, "Where", UIKit.PanelTone.Hud);
        _where = w.rectTransform;
        UIKit.Anchor(_where, 1f, 1f, 1f, 1f); _where.pivot = new Vector2(1f, 1f); _where.anchoredPosition = new Vector2(-20, -20);
        UIKit.Row(w, 0f, new RectOffset(14, 14, 7, 7), TextAnchor.MiddleRight);
        var wf = w.gameObject.AddComponent<ContentSizeFitter>(); wf.horizontalFit = wf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _whereText = UIKit.Text(_where, "Text", "", UIKit.TextRole.Caption, null, true);
        _whereText.color = T.textPrimary; _whereText.textWrappingMode = TextWrappingModes.NoWrap;

        var k = UIKit.Panel(_root, "Keys", UIKit.PanelTone.Hud);
        _keys = k.rectTransform;
        UIKit.Anchor(_keys, 1f, 0f, 1f, 0f); _keys.pivot = new Vector2(1f, 0f); _keys.anchoredPosition = new Vector2(-20, 18);
        UIKit.Row(k, 0f, new RectOffset(14, 14, 7, 7), TextAnchor.MiddleRight);
        var kf = k.gameObject.AddComponent<ContentSizeFitter>(); kf.horizontalFit = kf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var kt = UIKit.Text(_keys, "Text", "M directory    O where-am-I    F1 hide all    E use (doors, gates, shutters, seats, washing)", UIKit.TextRole.Caption, null, true);
        kt.color = T.textPrimary; kt.textWrappingMode = TextWrappingModes.NoWrap;

        var pp = UIKit.Panel(_root, "DoorPromptPlate", UIKit.PanelTone.Hud);         // a dark plate: readable on pale paint
        _promptPlate = pp.rectTransform;
        UIKit.Anchor(_promptPlate, 0.5f, 0.42f, 0.5f, 0.42f); _promptPlate.pivot = new Vector2(0.5f, 0.5f);
        pp.color = new Color(0.06f, 0.06f, 0.07f, 0.82f);
        UIKit.Row(pp, 0f, new RectOffset(18, 18, 8, 8), TextAnchor.MiddleCenter);
        var pf = pp.gameObject.AddComponent<ContentSizeFitter>(); pf.horizontalFit = pf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _doorPrompt = UIKit.Text(_promptPlate, "DoorPrompt", "", UIKit.TextRole.Body, null, true);
        _doorPrompt.alignment = TextAlignmentOptions.Center; _doorPrompt.color = Color.white; _doorPrompt.textWrappingMode = TextWrappingModes.NoWrap;
        _toast = UIKit.Text(_root, "Toast", "", UIKit.TextRole.Body, null, true);
        UIKit.Anchor(_toast.rectTransform, 0.5f, 0.2f, 0.5f, 0.2f); _toast.alignment = TextAlignmentOptions.Center;
        _toast.rectTransform.sizeDelta = new Vector2(1400, 40);

        BuildDirectory();
    }

    void BuildDirectory()
    {
        var d = UIKit.Panel(_root, "Directory", UIKit.PanelTone.Panel);
        d.borderColor = T.accent;
        _dir = d.rectTransform;
        UIKit.Anchor(_dir, 0.5f, 0.5f, 0.5f, 0.5f); _dir.sizeDelta = new Vector2(1500, 920);
        var head = UIKit.Text(_dir, "Head", $"Kesar finishing pass: {entries.Count} entries    (M or Esc to close)", UIKit.TextRole.Heading);
        UIKit.Anchor(head.rectTransform, 0f, 1f, 1f, 1f); head.rectTransform.pivot = new Vector2(0.5f, 1f);
        head.rectTransform.anchoredPosition = new Vector2(0, -18); head.rectTransform.sizeDelta = new Vector2(-60, 50);

        var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        vp.SetParent(_dir, false);
        vp.anchorMin = Vector2.zero; vp.anchorMax = Vector2.one; vp.offsetMin = new Vector2(24, 24); vp.offsetMax = new Vector2(-24, -84);
        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(vp, false);
        content.anchorMin = new Vector2(0f, 1f); content.anchorMax = new Vector2(1f, 1f); content.pivot = new Vector2(0.5f, 1f);
        var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
        col.spacing = 8f; col.childControlHeight = true; col.childControlWidth = true; col.childForceExpandHeight = false; col.childForceExpandWidth = true;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = _dir.gameObject.AddComponent<ScrollRect>();
        sr.viewport = vp; sr.content = content; sr.horizontal = false; sr.scrollSensitivity = 40f; sr.movementType = ScrollRect.MovementType.Clamped;

        foreach (var e in entries)
        {
            var row = UIKit.Panel(content, "Row_" + e.id, UIKit.PanelTone.Raised);
            var rl = UIKit.Column(row, 6f, new RectOffset(16, 16, 10, 10));
            rl.childControlHeight = true; rl.childForceExpandHeight = false;
            var t = UIKit.Text(row.rectTransform, "Title", $"<b>{e.id}</b>    {e.title}    <color=#{ColorUtility.ToHtmlStringRGB(T.textSecondary)}>{e.address}</color>", UIKit.TextRole.Body);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var u = UIKit.Text(row.rectTransform, "Use", (e.playable ? "PLAYABLE  " : "VISUAL  ") + e.use + (string.IsNullOrEmpty(e.note) ? "" : "   ·   " + e.note), UIKit.TextRole.Caption);
            u.color = e.playable ? T.accent : T.textSecondary;
            var btns = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            btns.SetParent(row.rectTransform, false);
            var bl = btns.gameObject.AddComponent<HorizontalLayoutGroup>();
            bl.spacing = 8f; bl.childControlWidth = true; bl.childControlHeight = true; bl.childForceExpandWidth = false;
            var le = btns.gameObject.AddComponent<LayoutElement>(); le.minHeight = 44f;
            var go = UIKit.Button(btns, "Go", "Go to entrance", FlatButton.Variant.Primary);
            var ent = e;
            go.onClick.AddListener(() => { SetDirectory(false); GoToEntry(ent); });
            foreach (var s in e.rooms)
            {
                var b = UIKit.Button(btns, "Room", s.label, FlatButton.Variant.Secondary);
                var spot = s;
                b.onClick.AddListener(() => { SetDirectory(false); GoTo(spot.pos, spot.yaw); Toast(spot.label); });
            }
        }
        if (checks.Count > 0)                                   // the repeatable checks (Tools/inspection_checks.json)
        {
            var row = UIKit.Panel(content, "Row_Checks", UIKit.PanelTone.Raised);
            var rl = UIKit.Column(row, 6f, new RectOffset(16, 16, 10, 10));
            rl.childControlHeight = true; rl.childForceExpandHeight = false;
            var t = UIKit.Text(row.rectTransform, "Title", "<b>Checks</b>    the repair brief's locations: each button stands you at the captured pose", UIKit.TextRole.Body);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var grid = new GameObject("Buttons", typeof(RectTransform)).GetComponent<RectTransform>();
            grid.SetParent(row.rectTransform, false);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(700, 44); gl.spacing = new Vector2(8, 8); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            foreach (var c in checks)
            {
                var b = UIKit.Button(grid, "Check", $"{c.id}  {c.title}", FlatButton.Variant.Secondary);
                var cc2 = c;
                b.onClick.AddListener(() => { SetDirectory(false); GoTo(cc2.feet, cc2.yaw, -cc2.pitch); Toast(cc2.title); });
            }
            row.transform.SetSiblingIndex(0);
        }
        _dir.gameObject.SetActive(false);
    }
}
