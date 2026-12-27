using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The player's own visible body in Kesar (PT-1b Build A, Ishaan 2026-12-27): one of the four approved civilian bodies, chosen at random
/// at a new game and kept on the player's character record (<see cref="KesarSave.Appearance"/>, "body:MaleA;seed:1234", so clothing can
/// add its own keys later), walking with the same clips and dress as the people of Kesar.
/// - **First person:** the body stands under the camera, set a little back so the eye is just in front of the face; the head is drawn
///   only into the shadows, so looking down shows the chest, arms and feet and never the inside of the head.
/// - **Third person:** the camera stands behind the shoulder, pulled in by a sphere cast so it never goes into a wall.
/// - The view key is the car's view key (<see cref="ControlSettings.carView"/>, C): one key for the view on foot and in a car.
/// - In a car the body is hidden (the seated driver is the car's own, DrivableCar). Its colliders are off: nothing the player does hits it.
/// The arenas' soldier body (<see cref="PlayerBody"/>) is left alone: this is added only by <see cref="KesarPlayer"/>.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(400)]   // after the motor (0), the eye camera (150) and the view model (200)
public sealed class KesarPlayerBody : MonoBehaviour
{
    [Header("First person")]
    [Tooltip("Metres the body stands behind the camera, so the eye is in front of the face and the chest is seen looking down.")]
    public float eyeBack = 0.16f;
    [Header("Third person")]
    [Tooltip("Metres behind the eye the third-person camera stands, before walls pull it in.")]
    public float thirdDistance = 2.8f;
    [Tooltip("Metres to the right of the eye (over the right shoulder).")]
    public float thirdSide = 0.45f;
    [Tooltip("Metres the camera keeps from any wall (the sphere cast's radius).")]
    public float wallGap = 0.25f;
    [Tooltip("Seconds the camera takes to move between first and third person.")]
    public float switchSeconds = 0.25f;

    PlayerMotor _motor; CharacterController _cc; Transform _cam; KesarCitizen _body; Renderer[] _head; bool _third, _hidden; float _k;
    string _name; uint _seed;

    /// <summary>The approved body the player has (MaleA, MaleB, FemaleA or FemaleB), empty until made.</summary>
    public string BodyName => _name ?? "";
    public uint Seed => _seed;
    public bool ThirdPerson => _third;
    public KesarCitizen Body => _body;
    /// <summary>Times the view was switched (the checks).</summary>
    public int Switches { get; private set; }

    public static string Field(string appearance, string key)
    {
        if (string.IsNullOrEmpty(appearance)) return "";
        foreach (var part in appearance.Split(';')) { int i = part.IndexOf(':'); if (i > 0 && part.Substring(0, i) == key) return part.Substring(i + 1); }
        return "";
    }

    void Start() { _motor = GetComponent<PlayerMotor>(); _cc = GetComponent<CharacterController>(); }

    bool Make()
    {
        var save = KesarSave.Instance; if (!save) return false;
        string look = save.Appearance, name = Field(look, "body"); uint.TryParse(Field(look, "seed"), out _seed);
        if (System.Array.IndexOf(KesarPeople.Bodies, name) < 0)
        {
            // a new game: one of the four at random, kept from now on
            name = KesarPeople.Bodies[Random.Range(0, KesarPeople.Bodies.Length)]; _seed = (uint)Random.Range(1, int.MaxValue);
            save.Appearance = $"body:{name};seed:{_seed}";
        }
        var prefab = Resources.Load<GameObject>("KesarPeople/" + name); if (!prefab) { enabled = false; return false; }
        _name = name;
        var go = Instantiate(prefab, transform); go.name = "Player body " + name;
        _body = go.GetComponent<KesarCitizen>();
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;   // never in the way of the player's own rays
        _body.Show(0);
        if (KesarPeople.Instance) _body.Dress(_seed, KesarPeople.Instance.ShirtKinds, KesarPeople.Instance.TrouserKinds);
        _head = _body.faces;
        if (_motor && _motor.cameraHolder) { var cam = _motor.cameraHolder.GetComponentInChildren<Camera>(); _cam = cam ? cam.transform : null; }
        View(false, true);
        return true;
    }

    /// <summary>First or third person (the view key, a menu or the checks).</summary>
    public void SetView(bool third) { if (third != _third) { View(third, false); Switches++; } }

    void View(bool third, bool now)
    {
        _third = third; if (now) _k = third ? 1f : 0f;
        foreach (var r in _head) if (r) r.shadowCastingMode = third ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
    }

    void Update()
    {
        if (_body == null) { if (!Make()) return; }
        bool inCar = DrivableCar.Driving != null;
        if (inCar != _hidden) { _hidden = inCar; _body.gameObject.SetActive(!inCar); }
        if (inCar || Time.timeScale <= 0f) return;
        var keys = _motor ? _motor.controls : null;
        if (keys != null && ControlSettings.Pressed(keys.carView)) SetView(!_third);
    }

    void LateUpdate()
    {
        if (_body == null || _hidden) return;
        // the feet on the controller's foot, the body turned with the player; back a little in first person
        var t = _body.transform; float feet = _cc ? _cc.center.y - _cc.height * 0.5f : 0f;
        _k = Mathf.MoveTowards(_k, _third ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, switchSeconds));
        t.localPosition = new Vector3(0f, feet + _body.soleLift, -eyeBack * (1f - _k)); t.localRotation = Quaternion.identity;
        // walking: the people's own locomotion (walk 1.4, run 4.8 m/s clips), played at the speed the player moves
        var v = _motor ? _motor.Velocity : Vector3.zero; v.y = 0f; float legs = _motor && _motor.IsGrounded ? v.magnitude : 0f; bool run = legs > 3f;
        var an = _body.animator;
        if (an)
        {
            an.SetFloat(KesarCitizen.SpeedId, legs < 0.15f ? 0f : run ? 4.8f : 1.4f);
            an.speed = legs < 0.15f ? 1f : Mathf.Clamp(legs / (run ? _body.runClipSpeed : _body.walkClipSpeed), 0.5f, 2f);
            an.SetFloat(KesarCitizen.WayId, 1f);
        }
        // the third-person camera, over the shoulder and pulled in by walls
        if (_cam != null && _k > 0f && _motor && _motor.cameraHolder)
        {
            var holder = _motor.cameraHolder; var eye = holder.position;
            var want = eye - holder.forward * thirdDistance + holder.right * thirdSide + Vector3.up * 0.15f; var dir = want - eye; float len = dir.magnitude;
            if (len > 1e-3f && Physics.SphereCast(eye, wallGap, dir / len, out var hit, len, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore))
                want = eye + dir / len * Mathf.Max(0f, hit.distance - 0.05f);
            _cam.position = Vector3.Lerp(_cam.position, want, _k);
        }
    }
}
