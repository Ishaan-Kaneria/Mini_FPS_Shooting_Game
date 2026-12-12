using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The kirana prototype's first-person feet: a CharacterController with the player's size (radius 0.3, height 1.63,
/// eye 1.48) driven by the game's own bindings: movement keys from <see cref="ControlSettings"/> (arrows and WASD by
/// default, his remaps applied by <see cref="KeyBindings"/>), the pad's sticks through <see cref="GameInput"/>, sprint
/// as tap-to-latch (his touchpad: no hold-and-move), jump and look the game's way (mouse with the Linux zero-delta
/// fallback, the pad's right stick, and the optional keyboard look keys; J/L/I/K when those are unbound).
/// Not the game's PlayerMotor: no weapons, no HUD. Holds no static state.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-100)]
public class KiranaProtoController : MonoBehaviour
{
    public Transform view;
    public float walkSpeed = 3.2f;
    public float runSpeed = 6.0f;
    public float mouseSensitivity = 0.1f;
    public float keyTurnSpeed = 100f;
    public float padTurnSpeed = 160f;
    public float jumpHeight = 1.0f;
    public float gravity = -24f;

    public ControlSettings Controls { get; private set; }
    public bool Running { get; private set; }
    /// <summary>Tests drive movement through this instead of the keys (metres a second, local x/z).</summary>
    public Vector2? ScriptedMove;

    CharacterController _cc;
    float _yaw, _pitch, _vy;

    void Awake()
    {
        Controls = ControlSettings.CreateDefault();
        KeyBindings.Apply(Controls);
        GameInput.Bind(Controls);
    }

    void Start()
    {
        _cc = GetComponent<CharacterController>();
        _yaw = transform.eulerAngles.y;
        if (!Application.isBatchMode) Cursor.lockState = CursorLockMode.Locked;
    }

    void OnEnable() { if (!Application.isBatchMode && _cc) Cursor.lockState = CursorLockMode.Locked; }
    void OnDisable() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }

    public void SetLook(float yaw, float pitch) { _yaw = yaw; _pitch = pitch; Apply(); }
    public float Yaw => _yaw;

    void Apply()
    {
        transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
        if (view) view.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    static bool K(KeyCode bound, Key fallback, bool anyBound)
    {
        if (bound != KeyCode.None) return GameInput.KeyHeld(bound);
        var kb = Keyboard.current;
        return !anyBound && kb != null && kb[fallback].isPressed;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        var c = Controls;
        Vector2 move;
        if (ScriptedMove.HasValue) move = ScriptedMove.Value;
        else
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !Application.isBatchMode)
                Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = Cursor.lockState != CursorLockMode.Locked;

            Vector2 keys = new Vector2((c.MoveRightHeld ? 1 : 0) - (c.MoveLeftHeld ? 1 : 0), (c.MoveForwardHeld ? 1 : 0) - (c.MoveBackHeld ? 1 : 0));
            Vector2 pad = GameInput.PadMove;
            move = pad.sqrMagnitude > keys.sqrMagnitude ? pad : keys;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (GameInput.Pressed(GameAction.Sprint)) Running = !Running;
            if (move.sqrMagnitude < 0.01f) Running = false;
            move *= Running ? runSpeed : walkSpeed;

            bool anyLook = c.lookLeft != KeyCode.None || c.lookRight != KeyCode.None || c.lookUp != KeyCode.None || c.lookDown != KeyCode.None;
            float turn = (K(c.lookRight, Key.L, anyLook) ? 1 : 0) - (K(c.lookLeft, Key.J, anyLook) ? 1 : 0);
            float tilt = (K(c.lookUp, Key.I, anyLook) ? 1 : 0) - (K(c.lookDown, Key.K, anyLook) ? 1 : 0);
            _yaw += turn * keyTurnSpeed * dt;
            _pitch -= tilt * keyTurnSpeed * 0.6f * dt;
            Vector2 padLook = GameInput.PadLook;
            _yaw += padLook.x * padTurnSpeed * dt;
            _pitch -= padLook.y * padTurnSpeed * 0.7f * dt;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
                if (d == Vector2.zero) d = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;   // Linux/X11 reads zero while locked
                _yaw += d.x * mouseSensitivity;
                _pitch -= d.y * mouseSensitivity;
            }
            if (_cc.isGrounded && GameInput.Pressed(GameAction.Jump)) _vy = Mathf.Sqrt(-2f * gravity * jumpHeight);
        }
        _pitch = Mathf.Clamp(_pitch, -85f, 85f);
        Apply();

        if (_cc.isGrounded && _vy < 0f) _vy = -2f;
        _vy += gravity * dt;
        Vector3 v = transform.TransformDirection(new Vector3(move.x, 0f, move.y));
        v.y = _vy;
        _cc.Move(v * dt);
    }
}
