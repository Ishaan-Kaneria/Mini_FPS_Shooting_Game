using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The M1.25 resident-memory walk through a player build (Docs/ASSET_OPTIMIZATION.md "Measuring"). Does nothing unless
/// the player is started with <c>-fpskitresident &lt;folder&gt;</c> (optionally <c>-fpskitscene &lt;district scene&gt;</c>,
/// default DesertOutpost). It takes a <see cref="ResidentCensus"/> at five moments and writes one CSV each plus
/// summary.txt, then quits:
/// <list type="number">
/// <item>menu: the main menu, settled;</item>
/// <item>enter: the district entered as the open world, ground ready, 3 s later;</item>
/// <item>gameplay: after 40 s jogging the walk route (enemies and town life running, the player kept alive);</item>
/// <item>tile: the frame after a streamed tile arrives (the streamed patch only);</item>
/// <item>menu-return: back in the menu after unloading unused assets.</item>
/// </list>
/// The player's own save folder is not protected here: the script that starts it (Tools/opt-bench.sh) copies it first and
/// puts it back after. Holds no static state.
/// </summary>
public class ResidentProbe : MonoBehaviour
{
    string _dir, _scene;
    readonly StringBuilder _summary = new StringBuilder();
    bool _tileSeen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-fpskitresident");
        if (i < 0 || i + 1 >= args.Length) return;
        var go = new GameObject("ResidentProbe");
        DontDestroyOnLoad(go);
        var p = go.AddComponent<ResidentProbe>();
        p._dir = args[i + 1];
        int s = Array.IndexOf(args, "-fpskitscene");
        p._scene = s >= 0 && s + 1 < args.Length ? args[s + 1] : "DesertOutpost";
    }

    void Record(string label)
    {
        var snap = ResidentCensus.Take(label);
        snap.WriteCsv(Path.Combine(_dir, $"{label}.csv"));
        _summary.AppendLine($"{label,-12} {snap.Summary()}");
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(_dir);
        _summary.AppendLine($"resident census | scene {_scene} | {SystemInfo.graphicsDeviceType} | {SystemInfo.graphicsDeviceName} | " +
                            $"{(Debug.isDebugBuild ? "development build (Profiler sizes)" : "release build (sizes computed from dimensions and format)")} | power {WalkProbe.PowerSource()}");
        string menu = SceneManager.GetActiveScene().name;

        // 1. the menu
        yield return new WaitForSecondsRealtime(8f);
        yield return Resources.UnloadUnusedAssets();
        Record("menu");

        // 2. entering the district as the open world
        WorldSession.Enter(_scene, "Resident census");
        SceneManager.LoadScene(_scene);
        yield return new WaitForSecondsRealtime(1f);
        float until = Time.realtimeSinceStartup + 90f;
        while (Time.realtimeSinceStartup < until && (FindAnyObjectByType<LevelManager>() == null || (WorldStreamer.Instance != null && WorldStreamer.Instance.Holding)))
            yield return null;
        yield return new WaitForSecondsRealtime(3f);
        Record("enter");

        // 3. ordinary play: jog the walk route
        var player = GameObject.FindWithTag("Player");
        var health = player != null ? player.GetComponent<Health>() : null;
        var line = player != null ? WalkRoute.Line(player.transform.position, WalkRoute.Desert) : new System.Collections.Generic.List<Vector3>();
        if (WorldStreamer.Instance != null)
            WorldStreamer.Instance.TileChanged += (n, loaded) => { if (loaded && !_tileSeen) { _tileSeen = true; StartCoroutine(AfterTile(n)); } };
        MobileInput.Reset();
        MobileInput.Active = true;
        float start = Time.realtimeSinceStartup;
        int seg = 0;
        while (player != null && line.Count > 1 && Time.realtimeSinceStartup - start < 40f)
        {
            var pos = player.transform.position;
            while (seg < line.Count && Vector3.ProjectOnPlane(line[seg] - pos, Vector3.up).magnitude < 2.5f) seg++;
            if (seg >= line.Count) break;
            var local = player.transform.InverseTransformDirection(Vector3.ProjectOnPlane(line[seg] - pos, Vector3.up));
            MobileInput.Move = new Vector2(local.x, local.z).normalized;
            float yaw = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(line[seg] - pos, Vector3.up), Vector3.up);
            player.transform.Rotate(0f, Mathf.Clamp(yaw, -4f, 4f), 0f);
            if (health != null) health.Heal(1000f);
            yield return null;
        }
        MobileInput.Reset();
        Record("gameplay");
        if (WorldStreamer.Instance != null && !_tileSeen) _summary.AppendLine("tile         no tile arrived during the walk");

        // 5. back to the menu
        WorldSession.Leave();
        SceneManager.LoadScene(menu);
        yield return new WaitForSecondsRealtime(5f);
        yield return Resources.UnloadUnusedAssets();
        GC.Collect();
        yield return new WaitForSecondsRealtime(2f);
        Record("menu-return");

        File.WriteAllText(Path.Combine(_dir, "summary.txt"), _summary.ToString());
        Application.Quit(0);
    }

    IEnumerator AfterTile(string scene)
    {
        yield return null;
        Record("tile");
        _summary.AppendLine($"             (tile {scene}, {WorldStreamer.Instance?.LastLoadSeconds:0.00} s from asking to in place)");
    }
}
