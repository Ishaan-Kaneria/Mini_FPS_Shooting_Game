using System;
using UnityEngine;

/// <summary>
/// The player's arms as seen in first person (PT-1b Build A, Ishaan 2026-12-27: "the hands are still missing from the normal forward-
/// facing first-person experience"). Visual only, and never a second pair of arms: the player body's own arms (<see cref="KesarPlayerBody"/>),
/// posed after its walk clip each frame, so the sleeves, skin and hands are the body's own and cannot come apart from it. The shadow is the
/// body's shadow copy, which keeps the natural walk.
/// - **Hands are placed where an eye sees them**, in the camera's frame: idle low and relaxed with breathing; walking, a gentle alternating
///   swing that reaches the lower corners; running, clearly visible; sprinting, pumping with bent elbows; in the air, out for balance, and
///   a dip on landing. The swing follows the legs' own clip (its cycle), and every change of speed is blended.
/// - **Two-bone reach** (shoulder, elbow, wrist) with the elbow kept down and out; the hand keeps its own turn on the forearm.
/// - **Relaxed fingers** through the humanoid muscles (any of the four bodies, any future body), not a pose per model.
/// - **Looking down**, the arms go back to the walk clip, so the approved view of the chest, arms, legs and shoes is unchanged.
/// - **Prepared actions** (<see cref="Hold"/>): fists, punch, block, reach, carry, throw, door, handgun, rifle, reload, steer, each a pair of
///   hand places and a finger curl in <see cref="poses"/>; the systems that own those actions call it (doors already do).
/// Never closer to the camera than <see cref="minFromEye"/>, so a hand never fills or cuts the view.
/// </summary>
[Serializable]
public sealed class KesarArmPose
{
    public string name = "";
    [Tooltip("Right hand, metres in the camera's frame (x right, y up, z ahead).")] public Vector3 right;
    [Tooltip("Left hand, metres in the camera's frame.")] public Vector3 left;
    [Tooltip("Finger curl: 0 relaxed, 1 a closed fist.")] [Range(0f, 1f)] public float curl;
}

[DisallowMultipleComponent]
public sealed class KesarFirstPersonArms : MonoBehaviour
{
    [Header("Hands in view (metres in the camera's frame)")]
    [Tooltip("Idle: low beside the hips, mostly out of view.")] public Vector3 idle = new Vector3(0.24f, -0.55f, 0.16f);
    [Tooltip("Walking: the hand at the front of its swing (the lower corner of the view).")] public Vector3 walkFront = new Vector3(0.23f, -0.21f, 0.30f);
    [Tooltip("Walking: the hand at the back of its swing.")] public Vector3 walkBack = new Vector3(0.24f, -0.55f, 0.00f);
    [Tooltip("Running: the front of the swing.")] public Vector3 runFront = new Vector3(0.20f, -0.18f, 0.28f);
    [Tooltip("Running: the back of the swing.")] public Vector3 runBack = new Vector3(0.24f, -0.48f, -0.04f);
    [Tooltip("Sprinting: the front of the pump, elbow bent, hand high.")] public Vector3 sprintFront = new Vector3(0.15f, -0.10f, 0.24f);
    [Tooltip("Sprinting: the back of the pump.")] public Vector3 sprintBack = new Vector3(0.24f, -0.40f, -0.06f);
    [Tooltip("In the air: out to the sides for balance.")] public Vector3 air = new Vector3(0.34f, -0.22f, 0.18f);
    [Header("Feel")]
    [Tooltip("Metres the hands rise and fall with a breath at rest.")] public float breath = 0.008f;
    [Tooltip("Metres the hands dip on landing from a jump.")] public float landDip = 0.09f;
    [Tooltip("Pitch (degrees down) where the arms start going back to the walk clip, and where they have.")] public Vector2 lookDownFade = new Vector2(25f, 55f);
    [Tooltip("Seconds to blend between speeds and actions.")] public float blendSeconds = 0.18f;
    [Tooltip("No hand closer to the camera than this, metres.")] public float minFromEye = 0.22f;
    [Header("Fingers (humanoid muscles: 1 straight, -1 curled)")]
    [Tooltip("Relaxed fingers, joints 1 to 3 (index to little).")] public Vector3 relaxed = new Vector3(-0.35f, -0.45f, -0.35f);
    [Tooltip("Share of a fist the fingers close to when sprinting (runners' loose fists).")] [Range(0f, 1f)] public float sprintCurl = 0.45f;
    [Tooltip("A closed fist, joints 1 to 3.")] public Vector3 fist = new Vector3(-0.9f, -1f, -1f);
    [Tooltip("Spread between the fingers (0 together).")] public float spread = -0.4f;
    [Tooltip("The thumb, relaxed.")] public float thumb = -0.2f;
    [Header("Hand turn (camera frame)")]
    [Tooltip("Where the fingers point when moving: ahead, a little down and in.")] public Vector3 fingersWay = new Vector3(-0.25f, -0.45f, 0.85f);
    [Tooltip("Where the palm faces: in, towards the other hand, a little down.")] public Vector3 palmWay = new Vector3(-0.9f, -0.35f, 0.1f);
    [Header("Actions")]
    public KesarArmPose[] poses =
    {
        new KesarArmPose { name = "fists",   right = new Vector3(0.17f, -0.17f, 0.28f), left = new Vector3(-0.15f, -0.14f, 0.32f), curl = 1f },
        new KesarArmPose { name = "punch",   right = new Vector3(0.07f, -0.09f, 0.40f), left = new Vector3(-0.15f, -0.14f, 0.28f), curl = 1f },
        new KesarArmPose { name = "block",   right = new Vector3(0.10f, -0.05f, 0.26f), left = new Vector3(-0.10f, -0.05f, 0.26f), curl = 1f },
        new KesarArmPose { name = "reach",   right = new Vector3(0.12f, -0.30f, 0.38f), left = new Vector3(-0.24f, -0.52f, 0.14f), curl = 0.2f },
        new KesarArmPose { name = "carry",   right = new Vector3(0.19f, -0.27f, 0.32f), left = new Vector3(-0.19f, -0.27f, 0.32f), curl = 0.6f },
        new KesarArmPose { name = "throw",   right = new Vector3(0.30f, 0.02f, 0.00f), left = new Vector3(-0.17f, -0.20f, 0.32f), curl = 0.6f },
        new KesarArmPose { name = "door",    right = new Vector3(0.15f, -0.17f, 0.38f), left = new Vector3(-0.24f, -0.55f, 0.14f), curl = 0.5f },
        new KesarArmPose { name = "handgun", right = new Vector3(0.05f, -0.15f, 0.36f), left = new Vector3(0.00f, -0.18f, 0.33f), curl = 0.85f },
        new KesarArmPose { name = "rifle",   right = new Vector3(0.12f, -0.17f, 0.24f), left = new Vector3(-0.04f, -0.19f, 0.40f), curl = 0.8f },
        new KesarArmPose { name = "reload",  right = new Vector3(0.10f, -0.24f, 0.30f), left = new Vector3(-0.02f, -0.30f, 0.27f), curl = 0.6f },
        new KesarArmPose { name = "steer",   right = new Vector3(0.19f, -0.24f, 0.34f), left = new Vector3(-0.19f, -0.24f, 0.34f), curl = 0.8f },
    };

    Animator _an; Transform[] _r = new Transform[3], _l = new Transform[3]; HumanPoseHandler _poser; HumanPose _pose; int[] _fingerMuscles, _fingerJoint; bool[] _thumbMuscle, _spreadMuscle;
    Vector3 _rFingers, _rPalm, _lFingers, _lPalm; bool _handAxes;
    float _weight, _air, _dip, _dipVel, _actionW; string _action = ""; float _actionUntil; KesarArmPose _current;

    /// <summary>How much the arms are posed for the eye now (0 the walk clip's own, 1 fully): the checks.</summary>
    public float Weight => _weight;
    public string Action => _actionW > 0.01f ? _action : "";
    public Transform RightHand => _r[2];
    public Transform LeftHand => _l[2];
    /// <summary>The last frame's right arm, for the checks: the hand's target and where it came to (camera frame), the shoulder there, the arm's length.</summary>
    public string Last { get; private set; } = "";

    /// <summary>Holds an action's pose (<see cref="poses"/>) for <paramref name="seconds"/> (negative: until <see cref="Release"/>).</summary>
    public bool Hold(string pose, float seconds = -1f)
    {
        var p = Array.Find(poses, x => x.name == pose); if (p == null) return false;
        _current = p; _action = pose; _actionUntil = seconds < 0f ? float.PositiveInfinity : Time.time + seconds; return true;
    }
    public void Release() { _actionUntil = 0f; }

    public void Bind(Animator an)
    {
        _an = an; if (!an || !an.isHuman) { _an = null; return; }
        _r[0] = an.GetBoneTransform(HumanBodyBones.RightUpperArm); _r[1] = an.GetBoneTransform(HumanBodyBones.RightLowerArm); _r[2] = an.GetBoneTransform(HumanBodyBones.RightHand);
        _l[0] = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); _l[1] = an.GetBoneTransform(HumanBodyBones.LeftLowerArm); _l[2] = an.GetBoneTransform(HumanBodyBones.LeftHand);
        _poser = new HumanPoseHandler(an.avatar, an.transform); _pose = new HumanPose();
        var names = HumanTrait.MuscleName; var m = new System.Collections.Generic.List<int>(); var j = new System.Collections.Generic.List<int>();
        var th = new System.Collections.Generic.List<bool>(); var sp = new System.Collections.Generic.List<bool>();
        for (int i = 0; i < names.Length; i++)
        {
            string n = names[i]; bool finger = n.Contains("Thumb") || n.Contains("Index") || n.Contains("Middle") || n.Contains("Ring") || n.Contains("Little");
            if (!finger) continue;
            int joint = n.Contains(" 1 ") ? 0 : n.Contains(" 2 ") ? 1 : n.Contains(" 3 ") ? 2 : -1;
            m.Add(i); j.Add(joint); th.Add(n.Contains("Thumb")); sp.Add(n.Contains("Spread"));
        }
        // each hand's own axes (fingers, palm), measured from its finger bones so any body is aimed right
        _handAxes = Axes(an, true, out _rFingers, out _rPalm) & Axes(an, false, out _lFingers, out _lPalm);
        _fingerMuscles = m.ToArray(); _fingerJoint = j.ToArray(); _thumbMuscle = th.ToArray(); _spreadMuscle = sp.ToArray();
    }

    static bool Axes(Animator an, bool right, out Vector3 fingers, out Vector3 palm)
    {
        var hand = an.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        var mid = an.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        var index = an.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        var little = an.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
        fingers = palm = Vector3.zero; if (!hand || !mid || !index || !little) return false;
        var f = (mid.position - hand.position).normalized; var thumbSide = (index.position - little.position).normalized;
        var p = right ? Vector3.Cross(f, thumbSide) : Vector3.Cross(thumbSide, f);   // the palm's side (a palm-down T-pose: down)
        fingers = hand.InverseTransformDirection(f); palm = hand.InverseTransformDirection(p.normalized); return true;
    }

    /// <summary>Poses the arms for this frame. Called by the player body after the body is placed and its shadow has copied the walk.</summary>
    public void Pose(Transform cam, float pitchDown, float speed, bool grounded, bool sprinting, float firstPerson, float dt)
    {
        if (_an == null || cam == null || _r[0] == null || _l[0] == null) return;
        // the action: held, or let go
        float wantAction = Time.time < _actionUntil && _current != null ? 1f : 0f;
        _actionW = Mathf.MoveTowards(_actionW, wantAction, dt / Mathf.Max(0.01f, blendSeconds));
        // fingers first (they change the hand, not where it is)
        float curl = Mathf.Lerp(sprinting ? sprintCurl : 0f, _current != null ? _current.curl : 0f, _actionW);
        if (_poser != null)
        {
            _poser.GetHumanPose(ref _pose);
            for (int i = 0; i < _fingerMuscles.Length; i++)
            {
                int k = _fingerMuscles[i]; float want;
                if (_spreadMuscle[i]) want = spread * (1f - curl);
                else if (_thumbMuscle[i]) want = Mathf.Lerp(thumb, -0.6f, curl);
                else { int jt = Mathf.Max(0, _fingerJoint[i]); want = Mathf.Lerp(relaxed[jt], fist[jt], curl); }
                _pose.muscles[k] = want;
            }
            _poser.SetHumanPose(ref _pose);
        }
        // how much the arms are posed for the eye: first person, not looking down
        float look = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lookDownFade.x, lookDownFade.y, pitchDown));
        float target = firstPerson * Mathf.Max(look, _actionW);
        _weight = Mathf.MoveTowards(_weight, target, dt / Mathf.Max(0.01f, blendSeconds));
        if (_weight <= 0.001f) return;
        // where the swing is: the legs' clip's own cycle
        float cycle = _an.GetCurrentAnimatorStateInfo(0).normalizedTime; float s = Mathf.Sin(cycle * Mathf.PI * 2f);
        _air = Mathf.MoveTowards(_air, grounded ? 0f : 1f, dt / 0.15f);
        _dip = Mathf.SmoothDamp(_dip, 0f, ref _dipVel, 0.12f);
        float run = Mathf.InverseLerp(2.2f, 4.2f, speed), walk = Mathf.InverseLerp(0.15f, 1.2f, speed), sprint = sprinting ? 1f : 0f;
        float breathe = Mathf.Sin(Time.time * 1.6f) * breath;
        Vector3 Side(float swing, bool right)
        {
            var front = Vector3.Lerp(Vector3.Lerp(walkFront, runFront, run), sprintFront, sprint);
            var back = Vector3.Lerp(Vector3.Lerp(walkBack, runBack, run), sprintBack, sprint);
            var moving = Vector3.Lerp(back, front, swing * 0.5f + 0.5f);
            var p = Vector3.Lerp(idle + Vector3.up * breathe, moving, walk);
            p = Vector3.Lerp(p, air, _air); p.y -= _dip;
            if (!right) p.x = -p.x;
            return p;
        }
        var rp = Side(s, true); var lp = Side(-s, false);
        if (_actionW > 0f && _current != null) { rp = Vector3.Lerp(rp, _current.right, _actionW); lp = Vector3.Lerp(lp, _current.left, _actionW); }
        Reach(_r, cam, rp, _weight, true); Reach(_l, cam, lp, _weight, false);
        if (_handAxes) { Aim(_r[2], cam, _rFingers, _rPalm, true); Aim(_l[2], cam, _lFingers, _lPalm, false); }
        Last = $"weight {_weight:0.00}, right hand wanted {rp.ToString("0.00")} came to {cam.InverseTransformPoint(_r[2].position).ToString("0.00")}, shoulder {cam.InverseTransformPoint(_r[0].position).ToString("0.00")}, arm {(_r[1].position - _r[0].position).magnitude + (_r[2].position - _r[1].position).magnitude:0.00} m";
    }

    // the hand turned so its fingers and palm face the ways above (mirrored for the left), blended by the weight
    void Aim(Transform hand, Transform cam, Vector3 localFingers, Vector3 localPalm, bool right)
    {
        var fw = fingersWay; var pw = palmWay; if (!right) { fw.x = -fw.x; pw.x = -pw.x; }
        var wantF = cam.TransformDirection(fw.normalized); var wantP = cam.TransformDirection(pw.normalized);
        var want = Quaternion.LookRotation(wantF, wantP) * Quaternion.Inverse(Quaternion.LookRotation(localFingers, localPalm));
        hand.rotation = Quaternion.Slerp(hand.rotation, want, _weight);
    }

    /// <summary>A landing from <paramref name="speed"/> m/s: the hands dip and come back.</summary>
    public void Landed(float speed) { _dipVel = -Mathf.Clamp(speed, 0f, 8f) / 8f * landDip * 10f; }

    void Reach(Transform[] arm, Transform cam, Vector3 local, float w, bool right)
    {
        var shoulder = arm[0].position; var elbow = arm[1].position; var wrist = arm[2].position;
        // the hand's place in the camera's frame, kept clear of the eye
        var t = cam.TransformPoint(local); var fromEye = t - cam.position; if (fromEye.magnitude < minFromEye) t = cam.position + fromEye.normalized * minFromEye;
        t = Vector3.Lerp(wrist, t, w);
        float a = (elbow - shoulder).magnitude, b = (wrist - elbow).magnitude; var to = t - shoulder; float d = Mathf.Clamp(to.magnitude, 0.05f, a + b - 0.002f);
        var n = to.sqrMagnitude > 1e-6f ? to.normalized : cam.forward;
        // the elbow down and out
        var pole = (-cam.up * 0.8f + cam.right * (right ? 0.5f : -0.5f) - cam.forward * 0.2f).normalized;
        var perp = (pole - n * Vector3.Dot(pole, n)); perp = perp.sqrMagnitude > 1e-6f ? perp.normalized : -cam.up;
        float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f); float sinA = Mathf.Sqrt(1f - cosA * cosA);
        var wantElbow = shoulder + n * (a * cosA) + perp * (a * sinA);
        arm[0].rotation = Quaternion.FromToRotation(elbow - shoulder, wantElbow - shoulder) * arm[0].rotation;
        var nowElbow = arm[1].position; var nowWrist = arm[2].position;
        arm[1].rotation = Quaternion.FromToRotation(nowWrist - nowElbow, shoulder + n * d - nowElbow) * arm[1].rotation;
    }
}
