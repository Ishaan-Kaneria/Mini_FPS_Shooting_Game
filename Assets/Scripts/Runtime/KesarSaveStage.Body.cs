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
        Need(pb.Body.faces.All(r => !r || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly), "first person: the head is drawn only into the shadows");
        Need(!InWall(), "first person: the camera is in no collider");
        // walking: the walk plays
        motor.AutoForward = true; yield return Wait(1.5f); float legs = pb.Body.animator ? pb.Body.animator.GetFloat(KesarCitizen.SpeedId) : -1f; float moved = new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude; motor.AutoForward = false;
        Need(legs > 0f && moved > 0.5f, $"walking at {moved:0.0} m/s plays the walk (Speed {legs:0.0})");
        yield return Wait(0.8f);
        pb.SetView(true); yield return Wait(0.8f);
        float back = Vector3.Distance(cam.position, motor.cameraHolder.position);
        Need(back > 0.6f && !InWall() && pb.Body.faces.All(r => !r || r.shadowCastingMode == ShadowCastingMode.On), $"third person: the camera {back:0.00} m from the eye, in no collider, the head drawn");
        pb.SetView(false); yield return Wait(0.8f);
        float fp = Vector3.Distance(cam.position, motor.cameraHolder.position); Need(fp < 0.3f, $"first person again: the camera {fp:0.00} m from the eye");
        File.WriteAllText(file, $"{pb.BodyName}:{pb.Seed}");
        Say($"{(ok ? "PASS" : "FAIL")} {id}-new the player's own body ({log})");
    }
}
