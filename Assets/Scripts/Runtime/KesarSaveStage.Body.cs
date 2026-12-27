using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// KS-BODY (PT-1b Build A, Ishaan 2026-12-27): the player's visible body. "new": a new game gives one of the four approved bodies, kept on
/// the character record; its colliders are off; in first person the head is drawn only into shadows and the camera is in no collider; the
/// view key's third person stands the camera behind and in no wall; walking plays the walk. "again" (the next process): the same body.
/// </summary>
public sealed partial class KesarSaveStage
{
    IEnumerator BodyCheck(string mode)
    {
        const string id = "KS-BODY"; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        var player = FindAnyObjectByType<KesarPlayer>(); var pb = player ? player.GetComponent<KesarPlayerBody>() : null;
        float t0 = Time.time; while (pb && pb.Body == null && Time.time - t0 < 8f) yield return null;
        if (!pb || pb.Body == null) { Say($"FAIL {id}-{mode} no player body (KesarPlayerBody {(pb ? "has no body" : "missing")})"); yield break; }
        var motor = player.GetComponent<PlayerMotor>(); var cc = player.GetComponent<CharacterController>();
        string look = KesarSave.Instance ? KesarSave.Instance.Appearance : "", file = Path.Combine(_dir, "body.txt");
        if (mode == "again")
        {
            string before = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
            Need(before == $"{pb.BodyName}:{pb.Seed}", $"after the quit the body is {pb.BodyName} (seed {pb.Seed}); it was {(before == "" ? "not recorded" : before)}");
            Say($"{(ok ? "PASS" : "FAIL")} {id}-again the same body after a quit and a continue ({log})"); yield break;
        }
        Need(System.Array.IndexOf(KesarPeople.Bodies, pb.BodyName) >= 0 && look.Contains("body:" + pb.BodyName), $"a new game gave {pb.BodyName}, kept on the character record as \"{look}\"");
        var cols = pb.Body.GetComponentsInChildren<Collider>(true); Need(cols.All(c => !c.enabled), $"the body's {cols.Length} colliders are off");
        float feet = cc.bounds.min.y, sole = pb.Body.transform.position.y - pb.Body.soleLift; Need(Mathf.Abs(sole - feet) < 0.08f, $"its feet {sole - feet:+0.00;-0.00} m from the controller's");
        var cam = motor.cameraHolder.GetComponentInChildren<Camera>().transform;
        bool InWall() { foreach (var c in Physics.OverlapSphere(cam.position, 0.12f, ~0, QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(player.transform)) return true; return false; }
        yield return Wait(0.5f);
        Need(!pb.HeadShown && pb.AboveNeck.Count > 0 && pb.AboveNeck.All(r => !r || !r.enabled), $"first person: the {pb.AboveNeck.Count} meshes above the neck are not drawn to the eye");
        Need(!InWall(), "first person: the camera is in no collider");
        // walking: the walk plays
        motor.AutoForward = true; yield return Wait(1.5f); float legs = pb.Body.animator ? pb.Body.animator.GetFloat(KesarCitizen.SpeedId) : -1f; float moved = new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude; motor.AutoForward = false;
        Need(legs > 0f && moved > 0.5f, $"walking at {moved:0.0} m/s plays the walk (Speed {legs:0.0})");
        yield return Wait(0.8f);
        pb.SetView(true); yield return Wait(0.8f);
        float back = Vector3.Distance(cam.position, motor.cameraHolder.position);
        Need(back > 0.6f && !InWall() && pb.HeadShown, $"third person: the camera {back:0.00} m from the eye, in no collider, the head drawn");
        pb.SetView(false); yield return Wait(0.8f);
        float fp = Vector3.Distance(cam.position, motor.cameraHolder.position); Need(fp < 0.3f, $"first person again: the camera {fp:0.00} m from the eye");
        File.WriteAllText(file, $"{pb.BodyName}:{pb.Seed}");
        Say($"{(ok ? "PASS" : "FAIL")} {id}-new the player's own body ({log})");
    }

    // ------------------------------------------------------------------ KS-BODYVIEW: what the camera sees (his review, 2026-12-27)

    /// <summary>
    /// KS-BODYVIEW, one body ("bodyview MaleA"), run with graphics: looking ahead, fully down, fully up, sprinting looking down, turning fast,
    /// switching views again and again, against a wall, two fields of view, into and out of the car. Each moment is a picture in the run's
    /// shots folder (looked at before anything is called fixed) and a set of measurements: nothing above the neck drawn to the eye, the
    /// camera at the body's own eyes and never inside its chest or neck, the shadow whole, the head never drawn with the camera inside it.
    /// </summary>
    IEnumerator BodyView(string body)
    {
        string id = "KS-BODYVIEW-" + body; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        var player = FindAnyObjectByType<KesarPlayer>(); var pb = player ? player.GetComponent<KesarPlayerBody>() : null;
        float t0 = Time.time; while (pb && pb.Body == null && Time.time - t0 < 8f) yield return null;
        if (!pb || pb.Body == null) { Say($"FAIL {id} no player body"); yield break; }
        var motor = player.GetComponent<PlayerMotor>(); var cam = motor.cameraHolder.GetComponentInChildren<Camera>(); var ct = cam.transform;
        string shots = Path.Combine(_dir, "shots"); Directory.CreateDirectory(shots);
        uint seed = (uint)(body.GetHashCode() & 0x7fffffff) | 1u; pb.Dress(body, seed); pb.SetView(false); yield return Wait(1.5f);
        var an = pb.Body.animator;
        Transform B(HumanBodyBones b) => an ? an.GetBoneTransform(b) : null;
        var chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest); var neck = B(HumanBodyBones.Neck); var hips = B(HumanBodyBones.Hips);
        float SegDist(Vector3 p, Vector3 a, Vector3 b) { var ab = b - a; float u = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return (a + ab * u - p).magnitude; }
        float Inside() => chest && neck && hips ? Mathf.Min(SegDist(ct.position, hips.position, chest.position), SegDist(ct.position, chest.position, neck.position)) : 9f;
        int worst = 0; string worstAt = "";
        IEnumerator Shot(string pose)
        {
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"{body}_{pose}.png")); yield return null; yield return null;
        }
        void FirstPerson(string pose)
        {
            bool headOff = !pb.HeadShown && pb.AboveNeck.All(r => !r || !r.enabled) && pb.Head && pb.Head.lossyScale.x < 0.01f;
            float inside = Inside(), eyeY = Mathf.Abs(ct.position.y - (pb.Body.transform.position.y - pb.Body.soleLift + pb.EyeHeight));
            if (!headOff || inside < 0.14f) { worst++; worstAt += $" {pose}(head {(headOff ? "off" : "DRAWN")}, chest {inside:0.00} m)"; }
            if (!pose.StartsWith("sprint") && !pose.StartsWith("turning")) log.Append($"{pose}: chest {inside:0.00} m, eye height {eyeY:0.00} m off; ");
        }
        Need(pb.AboveNeck.Count >= 2, $"{pb.AboveNeck.Count} meshes found above the neck ({string.Join(",", pb.AboveNeck.Where(r => r).Select(r => r.name))}); eye height {pb.EyeHeight:0.00} m");
        Need(cam.nearClipPlane <= 0.06f, $"near plane {cam.nearClipPlane:0.000} m");
        motor.SetPitch(0f); yield return Wait(0.4f); FirstPerson("ahead"); yield return Shot("fp_ahead");
        motor.SetPitch(85f); yield return Wait(0.4f); FirstPerson("down"); yield return Shot("fp_down");
        motor.SetPitch(-85f); yield return Wait(0.4f); FirstPerson("up"); yield return Shot("fp_up");
        { var o = player.transform.position + Vector3.up * 1.2f; float bestD = -1f, bestYaw = 0f;
          for (int a = 0; a < 16; a++) { var dv = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; float dd = Physics.SphereCast(o, 0.4f, dv, out var hh, 40f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) ? hh.distance : 40f; if (dd > bestD) { bestD = dd; bestYaw = a * 22.5f; } }
          motor.Teleport(player.transform.position, bestYaw); log.Append($"ran the most open way ({bestD:0} m clear); "); }
        motor.SetPitch(70f); motor.AutoForward = true; motor.AutoSprint = true; float tr = Time.time;
        while (Time.time - tr < 1.6f) { yield return null; FirstPerson("sprint-down"); }
        yield return Shot("fp_sprint_down"); motor.AutoForward = motor.AutoSprint = false;
        motor.SetPitch(30f); float yaw = player.transform.eulerAngles.y; tr = Time.time;
        while (Time.time - tr < 1f) { yaw += 540f * Time.deltaTime; motor.Teleport(player.transform.position, yaw); motor.SetPitch(30f); yield return null; FirstPerson("turning"); }
        yield return Shot("fp_turning");
        var shadowOn = pb.Body.transform.parent.Find("Player shadow " + body);
        Need(shadowOn && shadowOn.GetComponentsInChildren<Renderer>().Any(r => r.enabled && r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly), "first person: the whole-body shadow copy is drawn into the shadows");
        float fov = cam.fieldOfView;
        foreach (float f in new[] { 60f, 90f }) { cam.fieldOfView = f; motor.SetPitch(80f); yield return Wait(0.3f); FirstPerson($"down-fov{f:0}"); yield return Shot($"fp_down_fov{f:0}"); }
        cam.fieldOfView = fov;
        // switching views again and again: the head is never drawn while the camera is inside it, frame by frame
        int bad = 0, frames = 0;
        for (int n = 0; n < 6; n++)
        {
            pb.SetView(n % 2 == 0); float ts = Time.time;
            while (Time.time - ts < 0.45f)
            {
                yield return null; frames++;
                float d = pb.Head ? Vector3.Distance(ct.position, pb.Head.position) : 9f;
                if (pb.HeadShown && d < 0.3f) bad++;
                if (n == 0 && Time.time - ts > 0.12f && Time.time - ts < 0.16f) yield return Shot("switch_mid");
            }
        }
        Need(bad == 0, $"6 view switches: the head drawn with the camera inside it in {bad} of {frames} frames");
        { var o = player.transform.position + Vector3.up * 1.2f; float bestD = -1f, bestYaw = 0f;
          for (int a = 0; a < 16; a++) { var dv = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; float dd = Physics.SphereCast(o, 0.4f, dv, out var hh, 40f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) ? hh.distance : 40f; if (dd > bestD) { bestD = dd; bestYaw = a * 22.5f; } }
          motor.Teleport(player.transform.position, bestYaw + 180f);  }
        pb.SetView(true); motor.SetPitch(10f); yield return Wait(0.6f);
        float back = Vector3.Distance(ct.position, motor.cameraHolder.position);
        Need(pb.HeadShown && back > 1.2f, $"third person: the camera {back:0.00} m from the eye, the head drawn (switch {pb.Blend:0.00}, wall cast {pb.LastCast})"); yield return Shot("tp");
        motor.AutoForward = true; yield return Wait(1.2f); yield return Shot("tp_walk"); motor.AutoSprint = true; yield return Wait(1.2f); yield return Shot("tp_sprint"); motor.AutoForward = motor.AutoSprint = false; yield return Wait(0.6f);
        // against a wall: the nearest wall behind, the player backed up to it, the camera kept out of it
        var at = player.transform.position + Vector3.up * 1.2f; RaycastHit wall = default; bool found = false;
        for (int a = 0; a < 16 && !found; a++) { var dir = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; if (Physics.Raycast(at, dir, out wall, 12f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.3f) found = true; }
        if (found)
        {
            var spot = wall.point + wall.normal * 0.45f; spot.y = player.transform.position.y;
            motor.Teleport(spot, Quaternion.LookRotation(wall.normal).eulerAngles.y); motor.SetPitch(10f); yield return Wait(0.8f);
            bool inWall = Physics.CheckSphere(ct.position, 0.1f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore);
            float dHead = pb.Head ? Vector3.Distance(ct.position, pb.Head.position) : 9f;
            Need(!inWall && !(pb.HeadShown && dHead < 0.3f), $"third person backed against a wall: camera {(inWall ? "IN the wall" : "clear")}, {dHead:0.00} m from the head, head {(pb.HeadShown ? "drawn" : "hidden")}");
            yield return Shot("tp_wall");
        }
        else log.Append("no wall within 12 m to back against; ");
        pb.SetView(false); yield return Wait(0.5f);
        Need(worst == 0, $"first person, every moment: nothing above the neck drawn and the camera at least 0.14 m from the chest and neck ({(worst == 0 ? "all" : worst + " bad:" + worstAt)})");
        Say($"{(ok ? "PASS" : "FAIL")} {id} what the camera sees of the player's body ({log})");
    }
}
