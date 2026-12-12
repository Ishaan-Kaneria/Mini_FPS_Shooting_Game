using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// The Kesar inspection walkthrough's repeatable checks, captured in the built player with graphics
/// (<c>-insShots &lt;folder&gt; [-insShotsOnly id,id] [-insChecks file.json]</c>). Each check from Tools/inspection_checks.json (baked into
/// <see cref="InspectionWalk.checks"/> by the generator, the same list the directory's Checks section offers) is a pose:
/// one screenshot <c>&lt;id&gt;.jpg</c>. A check with clip steps is also recorded frame by frame
/// (<c>&lt;id&gt;/f0000.jpg</c>...) at a fixed 30 frames per second of game time, the feet moved through the character
/// controller (walls stop them) and E / G pressed on a virtual keyboard, so the clip shows what the keys really do.
/// The same poses in an older build give matched before/after pairs. Writes shots.txt and quits. Inactive without
/// -insShots. Holds no static state.
/// </summary>
public class InspectionShots : MonoBehaviour
{
    public InspectionWalk walk;
    string _out;
    Keyboard _kb;
    readonly HashSet<Key> _held = new HashSet<Key>();
    readonly List<string> _log = new List<string>();

    void Start()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-insShots");
        if (i < 0 || i + 1 >= a.Length || walk == null) { enabled = false; return; }
        _out = a[i + 1];
        Directory.CreateDirectory(_out);
        int j = Array.IndexOf(a, "-insShotsOnly");
        var only = j >= 0 && j + 1 < a.Length ? new HashSet<string>(a[j + 1].Split(',')) : null;
        int k = Array.IndexOf(a, "-insChecks");                         // newer poses for an older build (matched before/after)
        if (k >= 0 && k + 1 < a.Length) walk.checks = InspectionWalk.ChecksFromJson(File.ReadAllText(a[k + 1]), walk.buildings);
        _kb = InputSystem.AddDevice<Keyboard>("InspectionShotsKeyboard");
        StartCoroutine(Run(only));
    }

    void LateUpdate()
    {
        if (_kb == null) return;
        _kb.MakeCurrent();
        InputSystem.QueueStateEvent(_kb, new KeyboardState(new List<Key>(_held).ToArray()));
    }

    IEnumerator Frames(int n) { for (int k = 0; k < n; k++) yield return null; }

    IEnumerator Save(string file)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(file, tex.EncodeToJPG(88));
        Destroy(tex);
    }

    IEnumerator Run(HashSet<string> only)
    {
        yield return Frames(30);
        float t0 = Time.realtimeSinceStartup;
        foreach (var c in walk.checks)
        {
            if (only != null && !only.Contains(c.id)) continue;
            if (c.shut)
            {
                var bld = walk.buildings.Find(x => x.key == c.building);
                if (bld != null && bld.root) foreach (var d in bld.root.GetComponentsInChildren<InspectionDoor>()) if (!d.locked) d.CloseNow();
            }
            walk.GoTo(c.feet, c.yaw, -c.pitch);
            yield return Frames(20);                                       // culling, lamps, streaming of the pose
            yield return Save(Path.Combine(_out, c.id + ".jpg"));
            string where = walk.WhereText;
            if (c.clip.Count > 0)
            {
                string dir = Path.Combine(_out, c.id);
                Directory.CreateDirectory(dir);
                Time.captureDeltaTime = 1f / 30f;
                int f = 0;
                float yaw = c.yaw, pitch = -c.pitch;
                foreach (var s in c.clip)
                {
                    if (s.use) _held.Add(Key.E);
                    if (s.drop) _held.Add(Key.G);
                    for (int k = 0; k < s.frames; k++)
                    {
                        if (k == 2) { _held.Remove(Key.E); _held.Remove(Key.G); }
                        if (s.move != Vector3.zero) walk.cc.Move(s.move + Vector3.down * 0.05f);
                        if (s.turn != 0f || s.tilt != 0f) { yaw += s.turn; pitch -= s.tilt; walk.controller.SetLook(yaw, pitch); }
                        yield return null;
                        yield return Save(Path.Combine(dir, $"f{f++:0000}.jpg"));
                    }
                    _held.Remove(Key.E); _held.Remove(Key.G);
                }
                Time.captureDeltaTime = 0f;
                _log.Add($"CLIP  {c.id}: {f} frames  |  {c.title}  |  starts at {where}");
            }
            else _log.Add($"SHOT  {c.id}  |  {c.title}  |  {where}");
        }
        _log.Add($"NOTE  shots took {Time.realtimeSinceStartup - t0:0} s");
        File.WriteAllLines(Path.Combine(_out, "shots.txt"), _log);
        Application.Quit(0);
    }
}
