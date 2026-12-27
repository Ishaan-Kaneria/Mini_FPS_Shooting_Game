using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The player's own visible body in Kesar (PT-1b Build A, Ishaan 2026-12-27): one of the four approved civilian bodies, chosen at random
/// at a new game and kept on the player's character record (<see cref="KesarSave.Appearance"/>, "body:MaleA;seed:1234", so clothing can
/// add its own keys later), walking with the same clips and dress as the people of Kesar. A presentation only: the player's identity,
/// movement, colliders and health stay on the player (PlayerMotor, CharacterController, Health); every collider of the body is off.
///
/// First person (his review of the first build, 2026-12-27: hair and the inside of the head in front of the camera, the camera inside the
/// shirt looking down):
/// - **Everything on the head is taken out of the eye's view, whatever the model wears**, in two general ways and never by mesh name:
///   any mesh that sits above the neck (head, hair, eyes, brows, beard, hat, a future accessory) is not drawn to the eye, and the head
///   bone itself is collapsed, so any head part inside a body mesh goes too. A second, shadow-only copy of the body follows the same
///   pose each frame, so the shadow is always the whole person.
/// - **The camera is at the body's own eyes:** the eye height is measured from the model (its eye mesh, or the head bone), and the body
///   is placed every frame from its animated head, not by a fixed offset, so a run's lean or a stride never brings the shirt into the
///   camera; looking down, the body slides back (as a real head goes forward over the chest), so the chest, arms, legs and shoes are seen.
/// Third person: the camera over the shoulder, pulled in by a sphere cast so it never goes into a wall; pulled in close to the head, the
/// head is taken out of the view again, so the camera never shows the inside of the skull.
/// The view key is the car's view key (<see cref="ControlSettings.carView"/>, C). In a car the body is hidden (the seated driver is the car's).
/// The arenas' soldier body (<see cref="PlayerBody"/>) is left alone: this is added only by <see cref="KesarPlayer"/>.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(400)]   // after the motor (0), the eye camera (150) and the view model (200)
public sealed class KesarPlayerBody : MonoBehaviour
{
    [Header("First person")]
    [Tooltip("Metres the eye stands in front of the body's own eyes looking straight ahead.")]
    public float eyeAhead = 0.08f;
    [Tooltip("Metres more the body slides back when looking straight down, so the eye is over the chest, not in it.")]
    public float lookDownBack = 0.22f;
    [Tooltip("Metres behind the eye the shoulders may be at most (so the arms can reach into the view).")]
    public float shoulderBack = 0.16f;
    [Tooltip("Share of the walk and run clips' forward lean taken out of the spine in first person (0 none, 1 upright).")]
    [Range(0f, 1f)] public float unlean = 0.85f;
    [Tooltip("Metres behind the eye the neck stays at least.")]
    public float neckClear = 0.06f;
    [Tooltip("Degrees the body may turn under the camera towards a sideways step (legs walk the way they go).")]
    public float firstPersonTurn = 40f;
    [Header("Third person")]
    [Tooltip("Metres behind the eye the third-person camera stands, before walls pull it in.")]
    public float thirdDistance = 2.8f;
    [Tooltip("Metres to the right of the eye (over the right shoulder).")]
    public float thirdSide = 0.45f;
    [Tooltip("Metres the camera keeps from any wall (the sphere cast's radius).")]
    public float wallGap = 0.25f;
    [Tooltip("Seconds the camera takes to move between first and third person.")]
    public float switchSeconds = 0.3f;
    [Tooltip("Metres from the eye inside which the head is never drawn to the camera (the skull's own size and a margin).")]
    public float headClear = 0.45f;
    [Tooltip("Degrees the body may turn towards a sideways step in third person.")]
    public float thirdPersonTurn = 70f;

    PlayerMotor _motor; CharacterController _cc; Transform _cam; Camera _camera;
    KesarCitizen _body, _shadow; Transform _head, _neck, _lShoulder, _rShoulder, _spine, _hips; Transform[] _bones, _shadowBones; Renderer[] _aboveNeck; Renderer[] _drawn, _shadowDrawn;
    bool _third, _hidden, _headShown = true, _measured; int _posed; float _k, _yaw, _yawVel, _eyeOffsetWas = -1f; Vector3 _eyeLocal;
    string _name; uint _seed;

    /// <summary>The approved body the player has (MaleA, MaleB, FemaleA or FemaleB), empty until made.</summary>
    public string BodyName => _name ?? "";
    public uint Seed => _seed;
    public bool ThirdPerson => _third;
    public KesarCitizen Body => _body;
    /// <summary>The head (and everything above the neck) is drawn to the camera now.</summary>
    public bool HeadShown => _headShown;
    /// <summary>The meshes taken out of the eye's view in first person (the checks).</summary>
    public IReadOnlyList<Renderer> AboveNeck => _aboveNeck;
    /// <summary>The body's own eye height over its soles, metres (measured from the model).</summary>
    public float EyeHeight { get; private set; }
    /// <summary>The body's head bone (the checks measure the camera against it).</summary>
    public Transform Head => _head;
    /// <summary>What the third-person camera's wall cast last met, and where the switch is (0 first person, 1 third): the checks.</summary>
    public string LastCast { get; private set; } = "";
    public float Blend => _k;
    /// <summary>The checks only: the shadow copy switched off (to measure what it costs), and the time its pose copy took.</summary>
    [System.NonSerialized] public bool ShadowCopyOff;
    [System.NonSerialized] public long CopyTicks; [System.NonSerialized] public int CopyFrames;
    /// <summary>Bones the shadow copy follows each frame, and the triangles it draws into the shadows.</summary>
    public int CopyBones => _shadowBones != null ? _shadowBones.Length : 0;
    /// <summary>Times the view was switched (the checks).</summary>
    public int Switches { get; private set; }

    public static string Field(string appearance, string key)
    {
        if (string.IsNullOrEmpty(appearance)) return "";
        foreach (var part in appearance.Split(';')) { int i = part.IndexOf(':'); if (i > 0 && part.Substring(0, i) == key) return part.Substring(i + 1); }
        return "";
    }

    KesarFirstPersonArms _arms;
    /// <summary>The first-person arms (the body's own arms posed for the eye; actions call <see cref="KesarFirstPersonArms.Hold"/>).</summary>
    public KesarFirstPersonArms Arms => _arms;

    void Start()
    {
        _motor = GetComponent<PlayerMotor>(); _cc = GetComponent<CharacterController>();
        _arms = GetComponent<KesarFirstPersonArms>(); if (!_arms) _arms = gameObject.AddComponent<KesarFirstPersonArms>();
        if (_motor) _motor.Landed += OnLanded;
    }

    void OnLanded(float speed) { if (_arms) _arms.Landed(speed); }

    void OnDestroy() { if (_motor) { _motor.Landed -= OnLanded; if (_eyeOffsetWas >= 0f) _motor.eyeOffsetFromTop = _eyeOffsetWas; } }

    bool Make()
    {
        var save = KesarSave.Instance; if (!save) return false;
        string look = save.Appearance, name = Field(look, "body"); uint.TryParse(Field(look, "seed"), out uint seed);
        if (System.Array.IndexOf(KesarPeople.Bodies, name) < 0)
        {
            // a new game: one of the four at random, kept from now on
            name = KesarPeople.Bodies[Random.Range(0, KesarPeople.Bodies.Length)]; seed = (uint)Random.Range(1, int.MaxValue);
            save.Appearance = $"body:{name};seed:{seed}";
        }
        return Dress(name, seed);
    }

    /// <summary>Puts the player in body <paramref name="name"/> dressed by <paramref name="seed"/> (a new game, later the wardrobe; the checks
    /// try all four). The save is not changed here.</summary>
    public bool Dress(string name, uint seed)
    {
        var prefab = Resources.Load<GameObject>("KesarPeople/" + name); if (!prefab) { enabled = false; return false; }
        if (_body) Destroy(_body.gameObject); if (_shadow) Destroy(_shadow.gameObject);
        _name = name; _seed = seed; _measured = false; _posed = 0;
        _body = Make(prefab, "Player body " + name, false); _shadow = Make(prefab, "Player shadow " + name, true);
        _bones = _body.GetComponentsInChildren<Transform>(true); _shadowBones = _shadow.GetComponentsInChildren<Transform>(true);
        _head = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.Head) : null;
        _neck = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.Neck) : null;
        _spine = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.Spine) : null;
        _hips = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.Hips) : null;
        _lShoulder = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
        _rShoulder = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
        _drawn = _body.levels.Length > 0 ? _body.levels[0].renderers : new Renderer[0];
        _shadowDrawn = _shadow.levels.Length > 0 ? _shadow.levels[0].renderers : new Renderer[0];
        if (_motor && _motor.cameraHolder) { _camera = _motor.cameraHolder.GetComponentInChildren<Camera>(); _cam = _camera ? _camera.transform : null; }
        _aboveNeck = new Renderer[0]; _headShown = true;
        if (_arms) _arms.Bind(_body.animator);
        return true;
    }

    KesarCitizen Make(GameObject prefab, string label, bool shadow)
    {
        var go = Instantiate(prefab, transform); go.name = label;
        var c = go.GetComponent<KesarCitizen>();
        foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;   // never in the way of the player's own rays
        c.Show(0);
        if (KesarPeople.Instance) c.Dress(_seed, KesarPeople.Instance.ShirtKinds, KesarPeople.Instance.TrouserKinds);
        if (c.levels.Length > 0) foreach (var r in c.levels[0].renderers) if (r) { r.updateWhenOffscreen = true; r.shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On; }
        if (c.animator) { c.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; if (shadow) c.animator.enabled = false; }   // the shadow copies the body's pose
        return c;
    }

    /// <summary>First or third person (the view key, a menu or the checks).</summary>
    public void SetView(bool third) { if (third != _third) { _third = third; Switches++; } }

    void Update()
    {
        if (_body == null) { if (!Make()) return; }
        bool inCar = DrivableCar.Driving != null;
        if (inCar != _hidden) { _hidden = inCar; _body.gameObject.SetActive(!inCar); _shadow.gameObject.SetActive(!inCar); if (!inCar) _headShown = !ShowHead(false); }
        if (inCar || Time.timeScale <= 0f) return;
        var keys = _motor ? _motor.controls : null;
        if (keys != null && ControlSettings.Pressed(keys.carView)) SetView(!_third);
    }

    // measured once the animator has posed the body: the eye height, the eye's place on the head, and which meshes sit above the neck
    void Measure()
    {
        _measured = true; var root = _body.transform; float sole = root.position.y - _body.soleLift;
        var neck = _body.animator ? _body.animator.GetBoneTransform(HumanBodyBones.Neck) : null;
        float neckY = neck ? neck.position.y : (_head ? _head.position.y - 0.1f : sole + _body.height * 0.85f);
        // the eyes: the mesh between the head bone and the top of the head that is smallest (an eye mesh is the smallest thing on a head)
        Renderer eyes = null; float least = float.MaxValue; var above = new List<Renderer>();
        foreach (var r in _drawn)
        {
            // above the neck: centred there (head, eyes, brows, beard), or reaching over the top of the head (hair of any length, a hat)
            if (!r) continue; var b = r.bounds; if (b.center.y <= neckY && !(_head && b.max.y > _head.position.y + 0.12f)) continue;
            above.Add(r);
            if (_head && b.center.y > _head.position.y && b.size.sqrMagnitude < least) { least = b.size.sqrMagnitude; eyes = r; }
        }
        _aboveNeck = above.ToArray();
        Vector3 eyeWorld = eyes ? eyes.bounds.center : (_head ? _head.position + Vector3.up * 0.09f + root.forward * 0.09f : root.position + Vector3.up * _body.height * 0.93f);
        if (_head) _eyeLocal = _head.InverseTransformPoint(eyeWorld);
        EyeHeight = eyeWorld.y - sole;
        // the camera at this body's own eyes (one movement controller: only where it holds the camera changes)
        if (_motor && _cc) { if (_eyeOffsetWas < 0f) _eyeOffsetWas = _motor.eyeOffsetFromTop; _motor.eyeOffsetFromTop = Mathf.Clamp(_motor.standHeight - EyeHeight, 0.05f, 0.6f); }
    }

    /// <summary>Takes the head out of the camera's view (or back). Returns whether it is now hidden.</summary>
    bool ShowHead(bool show)
    {
        _headShown = show;
        foreach (var r in _aboveNeck) if (r) r.enabled = show;
        return !show;
    }

    void LateUpdate()
    {
        if (_body == null || _hidden) return;
        var root = _body.transform; float feet = _cc ? _cc.center.y - _cc.height * 0.5f : 0f;
        _k = Mathf.MoveTowards(_k, _third ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, switchSeconds));
        float fp = 1f - _k;

        // walking: the people's own locomotion, backwards played in reverse (Way), the body turned towards a sideways step
        var v = _motor ? _motor.Velocity : Vector3.zero; v.y = 0f; float legs = _motor && _motor.IsGrounded ? v.magnitude : 0f; bool run = legs > 3f;
        var lv = transform.InverseTransformDirection(v); bool back = legs > 0.15f && lv.z < -0.25f * legs;
        float want = legs > 0.15f ? Mathf.Atan2(back ? -lv.x : lv.x, back ? -lv.z : lv.z) * Mathf.Rad2Deg : 0f;
        float limit = Mathf.Lerp(firstPersonTurn, thirdPersonTurn, _k); want = Mathf.Clamp(want, -limit, limit);
        _yaw = Mathf.SmoothDampAngle(_yaw, want, ref _yawVel, 0.18f);
        var an = _body.animator;
        if (an)
        {
            an.SetFloat(KesarCitizen.SpeedId, legs < 0.15f ? 0f : run ? 4.8f : 1.4f);
            an.speed = legs < 0.15f ? 1f : Mathf.Clamp(legs / (run ? _body.runClipSpeed : _body.walkClipSpeed), 0.5f, 2f);
            an.SetFloat(KesarCitizen.WayId, back ? -1f : 1f);
        }
        root.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        root.localPosition = new Vector3(0f, feet + _body.soleLift, 0f);
        if (!_measured) { if (++_posed < 3) return; Measure(); }   // after the animator has posed it for a few frames

        // first person: the run clip's forward lean taken mostly out of the spine (from the clip the head is ~0.3 m ahead of the shoulders,
        // so no arm could reach into the view); third person and the shadow keep the clip's own lean
        if (_spine && _hips && _neck && fp > 0f)
        {
            var right = root.right; var up = Vector3.ProjectOnPlane(_neck.position - _hips.position, right);
            float lean = Vector3.SignedAngle(Vector3.up, up, right);
            _spine.rotation = Quaternion.AngleAxis(-lean * unlean * fp, right) * _spine.rotation;
        }

        // first person: the body placed from its animated head so its eyes are just behind the camera, and back as the view goes down
        if (_head && _cam && fp > 0f && _motor && _motor.cameraHolder)
        {
            var holder = _motor.cameraHolder; float down = Mathf.Clamp01(Vector3.Dot(holder.forward, Vector3.down));
            var flat = Vector3.ProjectOnPlane(holder.forward, Vector3.up); flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : transform.forward;
            var eye = _head.TransformPoint(_eyeLocal);
            var target = holder.position - flat * (eyeAhead + lookDownBack * down);
            var shift = target - eye; shift.y = 0f;
            root.position += shift * fp;
            // a run leans the head well ahead of the shoulders: the shoulders are kept within an arm's reach of the view (the first arms
            // run, 2026-12-27: 0.42 m behind the eye, so no hand could come into sight), never bringing the neck nearer the eye than neckClear
            if (_lShoulder && _rShoulder && _neck)
            {
                float sz = Vector3.Dot((_lShoulder.position + _rShoulder.position) * 0.5f - holder.position, flat), nz = Vector3.Dot(_neck.position - holder.position, flat);
                float forward = Mathf.Min(Mathf.Max(0f, -shoulderBack - sz), Mathf.Max(0f, -neckClear - nz));
                root.position += flat * forward * fp;
            }
        }

        // the third-person camera, over the shoulder and pulled in by walls
        float camFromEye = 0f;
        if (_cam != null && _k > 0f && _motor && _motor.cameraHolder)
        {
            var holder = _motor.cameraHolder; var eye = holder.position;
            var wantCam = eye - holder.forward * thirdDistance + holder.right * thirdSide + Vector3.up * 0.15f; var dir = wantCam - eye; float len = dir.magnitude;
            if (len > 1e-3f && Physics.SphereCast(eye, wallGap, dir / len, out var hit, len, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
            { wantCam = eye + dir / len * Mathf.Max(0f, hit.distance - 0.05f); LastCast = $"{hit.collider.name} at {hit.distance:0.00} m (layer {LayerMask.LayerToName(hit.collider.gameObject.layer)})"; }
            else LastCast = "clear";
            _cam.position = Vector3.Lerp(_cam.position, wantCam, _k);
            camFromEye = Vector3.Distance(_cam.position, _head ? _head.TransformPoint(_eyeLocal) : eye);
        }

        // the head: drawn only when the camera is well outside it; collapsed (with anything inside a body mesh fixed to it) otherwise
        bool show = _k > 0f && camFromEye > headClear;
        if (show != _headShown) ShowHead(show);
        if (_head) _head.localScale = show ? Vector3.one : Vector3.one * 1e-3f;

        // the shadow: the whole person, in the body's pose (only needed while the body's own head is out of the view)
        bool shadowNeeded = !show && !ShadowCopyOff;
        foreach (var r in _shadowDrawn) if (r) r.enabled = shadowNeeded;
        foreach (var r in _drawn) if (r) r.shadowCastingMode = shadowNeeded ? ShadowCastingMode.Off : ShadowCastingMode.On;
        if (shadowNeeded)
        {
            var sr = _shadow.transform; sr.localPosition = root.localPosition; sr.localRotation = root.localRotation;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int n = Mathf.Min(_bones.Length, _shadowBones.Length);
            for (int i = 1; i < n; i++) _shadowBones[i].SetLocalPositionAndRotation(_bones[i].localPosition, _bones[i].localRotation);
            CopyTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; CopyFrames++;
        }

        // the arms for the eye, after the shadow has the walk (the shadow keeps natural arms)
        if (_arms && _motor && _motor.cameraHolder)
        {
            float pitchDown = Mathf.Asin(Mathf.Clamp(Vector3.Dot(_motor.cameraHolder.forward, Vector3.down), -1f, 1f)) * Mathf.Rad2Deg;
            _arms.Pose(_cam, pitchDown, legs, _motor.IsGrounded, _motor.IsSprinting, fp, Time.deltaTime);
        }
    }
}
