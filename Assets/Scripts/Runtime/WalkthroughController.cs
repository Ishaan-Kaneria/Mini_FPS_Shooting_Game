using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The stand-in first-person controller of the isolated building walkthrough (BuildingApproval/WALKTHROUGH_PROPOSAL.md, W1).
/// Not the game's player: a CharacterController with the player's size (radius 0.3, height 1.63, step 0.35, slope 50) and
/// jump (1.5 m, two jumps, gravity -24), so walls, doors, stairs and barriers feel the way they will in the game. Only
/// FPSKitWalkthrough's test scene uses it. Keyboard-only turning is offered too (arrow keys), as holding a key while moving
/// a touchpad pointer is not possible, and run is tap-to-latch. Reads the Input System directly: the walkthrough has no
/// GameInput or ControlSettings. Logs position jumps, falls through floors and stalls to the player log for the review
/// pass; with -wtAutoWalk it walks the building's player route by itself, then quits. Holds no static state.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class WalkthroughController : MonoBehaviour
{
    [Header("View")]
    [Tooltip("The camera, a child at eye height (1.48 m).")]
    public Transform view;
    [Tooltip("Degrees per mouse count.")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("Degrees per second when turning with the arrow keys.")]
    public float keyTurnSpeed = 110f;

    [Header("Movement")]
    public float walkSpeed = 4f;
    public float runSpeed = 6.5f;
    [Tooltip("Apex rise of a jump, metres (the game's PlayerMotor.jumpHeight).")]
    public float jumpHeight = 1.5f;
    public float gravity = -24f;
    [Tooltip("Jumps before landing again (the game's maxJumps: a second jump in the air).")]
    public int maxJumps = 2;

    [Header("Review")]
    [Tooltip("The building's player route (street to roof), in order: walked by -wtAutoWalk.")]
    public Vector3[] route;
    [Tooltip("Below this height the player has fallen through something: logged and put back at the start.")]
    public float killY = -3f;

    CharacterController _cc;
    Vector3 _spawnPos;
    Quaternion _spawnRot;
    float _yaw, _pitch, _vy;
    int _jumps;
    bool _run, _help = true;
    Vector3 _last;
    bool _teleported;

    // auto walk
    bool _auto;
    int _next;
    float _stallTimer, _shotTimer;
    Vector3 _stallFrom;
    string _shots;
    int _shotIndex;

    void Start()
    {
        _cc = GetComponent<CharacterController>();
        _spawnPos = transform.position;
        _spawnRot = transform.rotation;
        _yaw = transform.eulerAngles.y;
        _last = transform.position;
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-wtAutoWalk") _auto = route != null && route.Length > 1;
            if (args[i] == "-wtShots" && i + 1 < args.Length) _shots = args[i + 1];
        }
        if (_auto) { _help = false; _stallFrom = transform.position; Debug.Log($"[Walkthrough] auto walk: {route.Length} points"); }
        else Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
    }

    void Update()
    {
        var kb = Keyboard.current;
        float dt = Time.deltaTime;
        Vector2 move = Vector2.zero;
        bool jump = false;

        if (_auto) AutoSteer(ref move, dt);
        else if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState != CursorLockMode.Locked && kb.qKey.wasPressedThisFrame) Application.Quit();
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
            if (kb.f1Key.wasPressedThisFrame) _help = !_help;
            if (kb.rKey.wasPressedThisFrame) Respawn("R pressed");
            if (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame) _run = !_run;

            move.y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
            move.x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
            jump = kb.spaceKey.wasPressedThisFrame;

            _yaw += ((kb.rightArrowKey.isPressed ? 1 : 0) - (kb.leftArrowKey.isPressed ? 1 : 0)) * keyTurnSpeed * dt;
            _pitch -= ((kb.upArrowKey.isPressed ? 1 : 0) - (kb.downArrowKey.isPressed ? 1 : 0)) * keyTurnSpeed * 0.6f * dt;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
                if (d == Vector2.zero) d = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;   // Linux/X11 reads zero while locked
                _yaw += d.x * mouseSensitivity;
                _pitch -= d.y * mouseSensitivity;
            }
        }
        _pitch = Mathf.Clamp(_pitch, -85f, 85f);
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        if (view) view.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

        if (_cc.isGrounded) { _jumps = 0; if (_vy < 0f) _vy = -2f; }
        if (jump && _jumps < maxJumps) { _vy = Mathf.Sqrt(-2f * gravity * jumpHeight); _jumps++; }
        _vy += gravity * dt;
        Vector3 v = transform.TransformDirection(new Vector3(move.x, 0f, move.y));
        if (v.sqrMagnitude > 1f) v.Normalize();
        v *= _run ? runSpeed : walkSpeed;
        v.y = _vy;
        _cc.Move(v * dt);

        float step = (transform.position - _last).magnitude;
        if (!_teleported && step > Mathf.Max(1.0f, (runSpeed + 30f) * dt))
            Debug.LogWarning($"[Walkthrough] POSITION JUMP {step:0.00} m from {_last:F2} to {transform.position:F2}");
        _teleported = false;
        _last = transform.position;
        if (transform.position.y < killY) Respawn($"FELL THROUGH near {_last:F2}");
    }

    void AutoSteer(ref Vector2 move, float dt)
    {
        if (_next >= route.Length) { Debug.Log("[Walkthrough] auto walk: arrived at the end of the route"); Shot("end"); Application.Quit(); _auto = false; return; }
        Vector3 to = route[_next] - transform.position; to.y = 0f;
        if (to.magnitude < 0.3f)
        {
            if (_next % 8 == 0) Shot($"p{_next:000}");
            _next++; _stallTimer = 0f; _stallFrom = transform.position; return;
        }
        _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 360f * dt);
        _pitch = Mathf.MoveTowards(_pitch, 0f, 90f * dt);
        move = new Vector2(0f, Mathf.Abs(Mathf.DeltaAngle(_yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) < 60f ? 1f : 0.2f);
        _stallTimer += dt;
        if (_stallTimer > 2.5f)
        {
            if ((transform.position - _stallFrom).magnitude < 0.25f)
            {
                Debug.LogWarning($"[Walkthrough] STUCK at {transform.position:F2} on the way to route point {_next} {route[_next]:F2}; placed there");
                Shot($"stuck{_next:000}");
                _cc.enabled = false; transform.position = route[_next] + Vector3.up * 0.1f; _cc.enabled = true; _teleported = true;
            }
            _stallTimer = 0f; _stallFrom = transform.position;
        }
    }

    void Shot(string name)
    {
        if (string.IsNullOrEmpty(_shots)) return;
        System.IO.Directory.CreateDirectory(_shots);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(_shots, $"{_shotIndex++:00}_{name}.png"));
    }

    void Respawn(string why)
    {
        Debug.LogWarning($"[Walkthrough] respawn: {why}");
        _cc.enabled = false;
        transform.SetPositionAndRotation(_spawnPos, _spawnRot);
        _cc.enabled = true;
        _yaw = _spawnRot.eulerAngles.y; _pitch = 0f; _vy = 0f; _teleported = true;
    }

    void OnGUI()
    {
        var p = transform.position;
        GUI.Label(new Rect(10, 8, 700, 22), $"Kesar Bungalow v2 walkthrough   x {p.x:0.0}  y {p.y:0.00}  z {p.z:0.0}   {(_run ? "RUN" : "walk")}   F1 help");
        if (!_help) return;
        GUI.Box(new Rect(10, 32, 380, 170),
            "WASD move    Space jump (twice in the air)\n" +
            "Mouse or arrow keys look\n" +
            "Shift (tap) walk / run\n" +
            "R back to the street\n" +
            "Esc free the mouse; click to take it back\n" +
            "Q (mouse free) quit\n" +
            "F1 hide this");
    }
}
