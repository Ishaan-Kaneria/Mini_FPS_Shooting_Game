using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// PT-1b Build A, his second body review (2026-12-27): the first-person arms and the places a body must pass. Run with graphics.
/// - "arms MaleA": a recording (20 frames a second of game time, out/shots/video_MaleA) standing, walking, sprinting, jumping, stopping,
///   with what each phase did to the hands (how often a hand is in view, how near the eye), stills at 60, 75 and 90 degrees, and the
///   prepared action poses (KS-ARMS-*).
/// - "bodyplaces MaleA": through a doorway, up the stairs, into and out of the car (KS-BODYPLACES-*).
/// - "shadowcost": the frame time with the shadow-only copy and without, alternated, and the copy's own time (KS-SHADOWCOST).
/// </summary>
public sealed partial class KesarSaveStage
{
    IEnumerator BodyReady(string body, System.Action<KesarPlayer, KesarPlayerBody, PlayerMotor, Camera> got)
    {
        var player = FindAnyObjectByType<KesarPlayer>(); var pb = player ? player.GetComponent<KesarPlayerBody>() : null;
        float t0 = Time.time; while (pb && pb.Body == null && Time.time - t0 < 8f) yield return null;
        if (!pb || pb.Body == null) { got(null, null, null, null); yield break; }
        if (!string.IsNullOrEmpty(body) && pb.BodyName != body) { pb.Dress(body, (uint)(body.GetHashCode() & 0x7fffffff) | 1u); yield return Wait(1f); }
        var motor = player.GetComponent<PlayerMotor>(); got(player, pb, motor, motor.cameraHolder.GetComponentInChildren<Camera>());
    }

    void FaceOpen(KesarPlayer player, PlayerMotor motor, float extra = 0f)
    {
        var o = player.transform.position + Vector3.up * 1.2f; float bestD = -1f, bestYaw = 0f;
        for (int a = 0; a < 16; a++) { var dv = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; float dd = Physics.SphereCast(o, 0.4f, dv, out var hh, 60f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) ? hh.distance : 60f; if (dd > bestD) { bestD = dd; bestYaw = a * 22.5f; } }
        motor.Teleport(player.transform.position, bestYaw + extra);
    }

    static bool InView(Camera cam, Transform t, out float dist)
    {
        dist = t ? Vector3.Distance(cam.transform.position, t.position) : 9f; if (!t) return false;
        var v = cam.WorldToViewportPoint(t.position); return v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f;
    }

    IEnumerator Arms(string body)
    {
        string id = "KS-ARMS-" + body; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        KesarPlayer player = null; KesarPlayerBody pb = null; PlayerMotor motor = null; Camera cam = null;
        yield return BodyReady(body, (a, b, c, d) => { player = a; pb = b; motor = c; cam = d; });
        if (!pb) { Say($"FAIL {id} no player body"); yield break; }
        var arms = pb.Arms; if (!arms) { Say($"FAIL {id} no first-person arms"); yield break; }
        string dir = Path.Combine(_dir, "shots", "video_" + body); Directory.CreateDirectory(dir);
        float fovWas = cam.fieldOfView; pb.SetView(false); FaceOpen(player, motor); motor.SetPitch(0f); cam.fieldOfView = 75f; yield return Wait(1f);
        var was = Time.captureDeltaTime; int frame = 0;
        var phases = new List<string>(); int last = 0;
        try
        {
            Time.captureDeltaTime = 1f / 20f;
            // phase: name, seconds, what to do at its start
            IEnumerator Phase(string name, float seconds, System.Action start, System.Action<float> each = null)
            {
                start?.Invoke(); int n = Mathf.RoundToInt(seconds * 20f), seen = 0; float near = 9f, wMin = 1f; bool head = false;
                for (int i = 0; i < n; i++)
                {
                    each?.Invoke(i / 20f);
                    yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{frame++:0000}.png"));
                    bool r = InView(cam, arms.RightHand, out float dr), l = InView(cam, arms.LeftHand, out float dl);
                    if (r || l) seen++; near = Mathf.Min(near, Mathf.Min(dr, dl)); wMin = Mathf.Min(wMin, arms.Weight); head |= pb.HeadShown;
                    yield return null;
                }
                phases.Add($"{name}: a hand in view in {seen * 100 / Mathf.Max(1, n)}% of frames, nearest {near:0.00} m, head {(head ? "DRAWN" : "hidden")} (last frame: {arms.Last})");
                Need(near >= 0.2f && !head, $"{name}: hands never nearer the eye than 0.20 m ({near:0.00}) and the head never drawn");
                last = seen * 100 / Mathf.Max(1, n);
            }
            yield return Phase("standing", 1.5f, null); int standing = last;
            yield return Phase("walking", 2.5f, () => motor.AutoForward = true); int walking = last;
            yield return Phase("sprinting", 2.5f, () => motor.AutoSprint = true); int sprinting = last;
            yield return Phase("jumping", 1.5f, () => motor.QueueJump());
            yield return Phase("stopping", 2f, () => { motor.AutoForward = motor.AutoSprint = false; }); int stopped = last;
            Need(standing <= 30, $"standing: the hands mostly out of view ({standing}% of frames with one in view)");
            Need(walking > 0, $"walking: a hand reaches the view at times ({walking}%)");
            Need(sprinting >= walking && sprinting >= 40, $"sprinting: the arms clearly seen pumping ({sprinting}%)");
        }
        finally { Time.captureDeltaTime = was; motor.AutoForward = motor.AutoSprint = false; }
        foreach (var p in phases) log.Append(p).Append("; ");
        // stills at three fields of view, sprinting and standing
        foreach (float f in new[] { 60f, 75f, 90f })
        {
            cam.fieldOfView = f; FaceOpen(player, motor); motor.SetPitch(0f); motor.AutoForward = true; motor.AutoSprint = true; yield return Wait(1.1f);
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_arms_sprint_fov{f:0}.png")); yield return null;
            motor.AutoForward = motor.AutoSprint = false; yield return Wait(1.2f);
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_arms_stand_fov{f:0}.png")); yield return null;
        }
        cam.fieldOfView = 75f;
        // the prepared action poses: each held, pictured and measured
        var bad = new List<string>();
        foreach (var pose in arms.poses)
        {
            arms.Hold(pose.name, 0.9f); yield return Wait(0.5f);
            bool r = InView(cam, arms.RightHand, out float dr), l = InView(cam, arms.LeftHand, out float dl);
            if (Mathf.Min(dr, dl) < 0.2f || pb.HeadShown) bad.Add($"{pose.name} ({Mathf.Min(dr, dl):0.00} m)");
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_pose_{pose.name}.png")); yield return null;
            yield return Wait(0.5f);
        }
        Need(bad.Count == 0, $"{arms.poses.Length} prepared action poses held clear of the eye{(bad.Count > 0 ? ": " + string.Join(", ", bad) : "")}");
        cam.fieldOfView = fovWas;
        Say($"{(ok ? "PASS" : "FAIL")} {id} first-person arms ({log})");
    }

    IEnumerator BodyPlaces(string body)
    {
        string id = "KS-BODYPLACES-" + body; var log = new System.Text.StringBuilder(); bool ok = true;
        void Need(bool c, string what) { if (!c) ok = false; log.Append(c ? "" : "NOT ").Append(what).Append("; "); }
        KesarPlayer player = null; KesarPlayerBody pb = null; PlayerMotor motor = null; Camera cam = null;
        yield return BodyReady(body, (a, b, c, d) => { player = a; pb = b; motor = c; cam = d; });
        if (!pb) { Say($"FAIL {id} no player body"); yield break; }
        var ct = cam.transform; int layer = ~(1 << player.gameObject.layer);
        var an = pb.Body.animator; var chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest); var neck = an.GetBoneTransform(HumanBodyBones.Neck);
        float ChestGap() { var ab = neck.position - chest.position; float u = Mathf.Clamp01(Vector3.Dot(ct.position - chest.position, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude)); return (chest.position + ab * u - ct.position).magnitude; }
        float lastRose = 0f;
        IEnumerator Walk(string place, float seconds, float pitch)
        {
            pb.SetView(false); motor.SetPitch(pitch); motor.AutoForward = true; float t0 = Time.time, gap = 9f; int inWall = 0, head = 0, n = 0; var from = player.transform.position; int shot = 0;
            while (Time.time - t0 < seconds)
            {
                yield return null; n++; gap = Mathf.Min(gap, ChestGap());
                if (Physics.CheckSphere(ct.position, 0.04f, layer, QueryTriggerInteraction.Ignore)) inWall++; if (pb.HeadShown) head++;
                if (Time.time - t0 > shot * seconds / 3f) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_{place}_{shot++}.png")); }
            }
            motor.AutoForward = false; yield return Wait(0.4f);
            float moved = Vector3.Distance(from, player.transform.position), rose = player.transform.position.y - from.y; lastRose = rose;
            Need(gap >= 0.14f && inWall == 0 && head == 0, $"{place}: walked {moved:0.0} m (rose {rose:+0.0;-0.0} m), the camera at least {gap:0.00} m from the chest, inside a wall in {inWall} of {n} frames, the head drawn in {head}");
        }
        yield return Go("doorway"); yield return Walk("doorway", 2.5f, 10f);
        yield return Go("stairs"); yield return Walk("stairs", 4f, 20f);
        yield return Go("stairs"); yield return Walk("stairs_looking_down", 3f, 60f);
        // up the stairs (Ishaan 2026-12-27: the missing upstairs walk): from the "stairs" spot turned round, the flight climbs towards "upstairs"
        var st = Find("stairs");
        { var e = _s.Place(st.at, st.yaw + 180f, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f); }
        yield return Walk("upstairs", 4f, 15f); Need(lastRose >= 0.6f, $"upstairs: climbed {lastRose:+0.0;-0.0} m (at least +0.6 m)");
        { var e = _s.Place(st.at, st.yaw + 180f, false); while (e.MoveNext()) yield return e.Current; yield return Wait(1f); }
        yield return Walk("upstairs_looking_down", 3f, 60f);
        // the car: hidden while seated, whole again after (the head out of the eye's view, the shadow back, the camera clear of the chest)
        var v = KesarVehicle.ClaimStarter(); var car = v ? v.GetComponent<DrivableCar>() : null;
        if (car)
        {
            var side = car.transform.position - car.transform.right * 2.2f; side.y = car.transform.position.y + 0.3f; motor.Teleport(side, car.transform.eulerAngles.y + 90f); yield return Wait(0.8f);
            car.Enter(); float t0 = Time.time; while (!car.Seated && Time.time - t0 < 8f) yield return null;
            yield return Wait(0.5f); bool hiddenIn = car.Seated && !pb.Body.gameObject.activeInHierarchy;
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_car_seated.png"));
            car.Leave(); t0 = Time.time; while (DrivableCar.Driving != null && Time.time - t0 < 8f) yield return null; yield return Wait(1f);
            motor.SetPitch(70f); yield return Wait(0.5f);
            bool back = DrivableCar.Driving == null && pb.Body.gameObject.activeInHierarchy && !pb.HeadShown && pb.AboveNeck.All(r => !r || !r.enabled);
            float gap = ChestGap();
            yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shots", $"{body}_car_after.png"));
            Need(hiddenIn && back && gap >= 0.14f, $"car: body {(hiddenIn ? "hidden" : "SHOWN or not seated")} while seated; after getting out the body {(back ? "whole, head out of the eye's view" : "WRONG")}, camera {gap:0.00} m from the chest");
            motor.SetPitch(0f);
        }
        else Need(false, "no car to get into");
        Say($"{(ok ? "PASS" : "FAIL")} {id} doorway, stairs and car ({log})");
    }

    IEnumerator ShadowCost()
    {
        const string id = "KS-SHADOWCOST";
        KesarPlayer player = null; KesarPlayerBody pb = null; PlayerMotor motor = null; Camera cam = null;
        yield return BodyReady("", (a, b, c, d) => { player = a; pb = b; motor = c; cam = d; });
        if (!pb) { Say($"FAIL {id} no player body"); yield break; }
        pb.SetView(false); FaceOpen(player, motor); motor.SetPitch(10f); yield return Wait(1.5f);
        int vsWas = QualitySettings.vSyncCount, fpsWas = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;   // uncapped, or both read the cap
        double on = 0, off = 0; int onN = 0, offN = 0; pb.CopyTicks = 0; pb.CopyFrames = 0;
        for (int round = 0; round < 6; round++)
        {
            bool copy = round % 2 == 0; pb.ShadowCopyOff = !copy; yield return Wait(0.5f);
            float t0 = Time.realtimeSinceStartup; int n = 0; while (Time.realtimeSinceStartup - t0 < 2f) { yield return null; n++; }
            double ms = (Time.realtimeSinceStartup - t0) * 1000.0 / n; if (copy) { on += ms; onN++; } else { off += ms; offN++; }
        }
        pb.ShadowCopyOff = false; QualitySettings.vSyncCount = vsWas; Application.targetFrameRate = fpsWas; yield return null; yield return null;
        double copyMs = pb.CopyFrames > 0 ? pb.CopyTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency / pb.CopyFrames : 0;
        int tris = 0; var sh = pb.transform.Find("Player shadow " + pb.BodyName); if (sh) foreach (var r in sh.GetComponentsInChildren<SkinnedMeshRenderer>()) if (r.enabled && r.sharedMesh) for (int sm = 0; sm < r.sharedMesh.subMeshCount; sm++) tris += (int)r.sharedMesh.GetIndexCount(sm) / 3;
        Say($"INFO {id} the shadow-only body copy: frame {on / onN:0.00} ms with it, {off / offN:0.00} ms without ({on / onN - off / offN:+0.00;-0.00} ms, three 2 s rounds each, alternated, this laptop with graphics); its pose copy {copyMs:0.000} ms a frame over {pb.CopyBones} bones; it draws {tris} triangles into the shadow maps only");
    }
}
