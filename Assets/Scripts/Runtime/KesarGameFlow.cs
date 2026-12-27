using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>What the save on the disk holds, for a menu to show. Read with the save's own code; nothing here changes it.</summary>
public sealed class KesarSaveInfo
{
    public SaveV2.Found found = SaveV2.Found.None; public SaveV2.World world; public string error = "";
    public DateTime? written; public int backups;
    public SaveV2.Character me; public string place = "", mission = "";

    /// <summary>There is one and it can be continued.</summary>
    public bool CanContinue => world != null && found != SaveV2.Found.None && found != SaveV2.Found.Unreadable;
    public bool Exists => found != SaveV2.Found.None;

    public string State => found switch
    {
        SaveV2.Found.Whole => KesarText.T("Good"),
        SaveV2.Found.Repaired => KesarText.T("Recovered: one damaged part was taken from the save before"),
        SaveV2.Found.Previous => KesarText.T("Recovered from the save before; the last one was damaged"),
        SaveV2.Found.Unreadable => KesarText.T("Damaged and cannot be read; its files are kept"),
        SaveV2.Found.Newer => KesarText.T("From a newer version: you can play, but nothing is saved"),
        _ => KesarText.T("No saved game"),
    };

    public static KesarSaveInfo Read()
    {
        var i = new KesarSaveInfo();
        try
        {
            if (Directory.Exists(KesarSave.Backups)) i.backups = Directory.GetDirectories(KesarSave.Backups).Length;
            var o = SaveV2.Open(KesarSave.Root, KesarSave.WorldId); i.found = o.found; i.world = o.world; if (o.world == null) return i;
            var m = Path.Combine(KesarSave.Root, KesarSave.WorldId, "manifest.json"); if (File.Exists(m)) i.written = File.GetLastWriteTime(m);
            i.me = o.world.characters.TryGetValue(SaveV2Migration.LocalPlayer, out var c) ? c : o.world.characters.Values.FirstOrDefault();
            if (i.me != null && i.me.hasPosition) i.place = PlaceName(new Vector2((float)i.me.x, (float)i.me.z));
            var j = o.world.jobs; if (j != null) i.mission = KesarJobs.Title(j);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { i.error = KesarText.T("The save folder could not be read."); Debug.LogWarning("[Kesar] save not read for the menu: " + e.Message); }
        return i;
    }

    /// <summary>The road a true point is on, or the nearest named one within 40 m; else just Kesar.</summary>
    public static string PlaceName(Vector2 at)
    {
        var on = KesarRoads.At(at, Vector2.zero); if (on != null) return on.name; float best = 40f; string name = KesarText.T("Kesar");
        foreach (var r in KesarRoads.All)
            for (int k = 0; r.pts != null && k + 3 < r.pts.Length; k += 2)
            {
                var a = new Vector2(r.pts[k], r.pts[k + 1]); var d = new Vector2(r.pts[k + 2], r.pts[k + 3]) - a; float t = d.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector2.Dot(at - a, d) / d.sqrMagnitude) : 0f; float m = (at - a - d * t).magnitude;
                if (m < best) { best = m; name = KesarText.T("Near {0}", r.name); }
            }
        return name;
    }

    public double GameDay => world == null || !world.meta.clockSet ? 8.0 / 24.0 : world.meta.gameDay;
    public long Balance { get { var a = world?.jobs?.money?.accounts.FirstOrDefault(x => x.id == KesarCredits.Account); return a?.balance ?? 0; } }
    public double Played => world?.jobs?.playedSeconds ?? 0;
}

/// <summary>
/// From starting the program to standing in Kesar and back: the opening, the menu, loading the world, leaving it. The menu needs none of the nine
/// tiles: a program that opens straight on the Kesar scene (every build so far) has that scene put to sleep before it starts, and entering wakes it; a
/// build that opens on a scene of its own named <see cref="MenuScene"/> loads Kesar only when asked. Unattended runs go straight in, as before.
/// </summary>
public sealed class KesarGameFlow : MonoBehaviour
{
    public const string MenuScene = "KesarMenu", WorldScene = "Kesar";
    public static KesarGameFlow Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; _drawer.Clear(); }

    public enum Step { None, Opening, Streets, Placing, Ready, Failed }
    public Step At { get; private set; }
    /// <summary>The scene file's own progress (0..1), known only in the first step.</summary>
    public float SceneProgress { get; private set; }
    public float LoadSeconds { get; private set; }

    GameObject[] _asleep; Camera _menuEye;

    static bool Has(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;
    /// <summary>A tour, a save test or -kesarNoMenu: no menu, straight into the street.</summary>
    static bool Straight => Has("-kesarTour") || KesarTestHooks.Asked || Has("-kesarNoMenu") || Application.isBatchMode && !KesarScreensTest.Asked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Early() { KesarPlayer.Started += p => Create(); }     // however the world was started (a test, the editor), its interface is there

    static KesarGameFlow Create() { var u = KesarScreens.Create(); return Instance ? Instance : Instance = u.gameObject.AddComponent<KesarGameFlow>(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        bool menu = SceneManager.GetActiveScene().name == MenuScene; var world = FindAnyObjectByType<KesarWorld>(); if (!menu && !world) return;    // another scene of the project
        var f = Create();
        if (!menu && Straight)
        {
            // A direct launch still streams the same city. Keep input and the test
            // harness independent of the menu, but protect renderer registration.
            Batching(false);
            f.At = Step.Streets;
            f._whenQuiet = f.StartCoroutine(f.BatchingWhenQuiet(true));
            return;
        }
        if (world)
        {
            Batching(false);
            // before its Start: nothing in it has run yet but Awake
            f._asleep = world.gameObject.scene.GetRootGameObjects().Where(g => g.activeSelf).ToArray(); foreach (var g in f._asleep) g.SetActive(false);
        }
        KesarSettings.ApplyWindow(); KesarSettings.ApplyFrame(); f.Menu(true); KesarScreensTest.Attach(f.gameObject);
    }

    void EnsureMenuEye()
    {
        if (!_menuEye)
        {
            var go = new GameObject("Menu eye"); go.transform.SetParent(transform, false); _menuEye = go.AddComponent<Camera>(); _menuEye.cullingMask = 0; _menuEye.clearFlags = CameraClearFlags.SolidColor; _menuEye.allowHDR = false; _menuEye.depth = 100; go.AddComponent<AudioListener>();
            var d = _menuEye.GetUniversalAdditionalCameraData(); d.renderPostProcessing = false; d.renderShadows = false;
        }
    }

    void Menu(bool opening)
    {
        EnsureMenuEye();
        _menuEye.backgroundColor = KesarUI.Ink; _menuEye.gameObject.SetActive(true); _menuEye.GetComponent<AudioListener>().enabled = true; At = Step.None; AudioListener.volume = Mathf.Clamp01(KesarSettings.Levels.master);
        KesarScreens.Instance.Open(new KesarMenuScreen()); if (opening && !Has("-kesarNoSplash")) KesarScreens.Instance.Open(new KesarSplash());
    }

    // ---------------------------------------------------------------- the engine's batching, off while the world comes or goes

    static readonly Dictionary<UniversalRenderPipelineAsset, GPUResidentDrawerMode> _drawer = new Dictionary<UniversalRenderPipelineAsset, GPUResidentDrawerMode>();

    /// <summary>
    /// The GPU Resident Drawer follows every object that changes. With it on, a whole city switched on or off in one frame crashes the engine on its own
    /// threads (ObjectDispatcher, ParallelFilterChangedInstances; Unity 6000.6.0f1, seen in 8 of 9 entries on 2026-12-27). So it is off in the menu, while
    /// loading and while leaving, for every quality tier. Made again while a piece of the city is still on its way in, it lists that piece's objects before
    /// they exist and crashes the same way (2 of 32 new games), so it is made again only when nothing is on its way (<see cref="BatchingWhenQuiet"/>).
    /// Never in the editor: an asset changed in play stays changed on the disk.
    /// </summary>
    internal static void Batching(bool on)
    {
        if (Application.isEditor) return;
        for (int i = 0; i < QualitySettings.names.Length; i++) Set(QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset); Set(GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset);
        void Set(UniversalRenderPipelineAsset a)
        {
            if (!a) return; if (!_drawer.ContainsKey(a)) { if (on) return; _drawer[a] = a.gpuResidentDrawerMode; }
            var want = on ? _drawer[a] : GPUResidentDrawerMode.Disabled; if (a.gpuResidentDrawerMode != want) a.gpuResidentDrawerMode = want;
        }
    }

    Coroutine _whenQuiet; const int QuietFrames = 10;

    /// <summary>The batching on again once no piece of the city has been on its way for a few frames (the next one is asked for a frame after the last).</summary>
    IEnumerator BatchingWhenQuiet(bool direct = false)
    {
        // Wait for Start and initial placement as well as gaps between tile requests.
        int quiet = 0;
        while (quiet < QuietFrames)
        {
            yield return null;
            bool placing = KesarSave.Placing || (WorldStreamer.Instance && WorldStreamer.Instance.Holding);
            quiet = Arriving || placing || (direct && !KesarScreens.Instance.Player) ? 0 : quiet + 1;
        }
        if (!Has("-kesarNoDrawer")) Batching(true);
        if (direct) At = Step.Ready;
        _whenQuiet = null;
    }

    /// <summary>A change that makes the renderer again (the graphics preset), made safely while the city may be coming in.</summary>
    public static void WithoutBatching(Action change)
    {
        var f = Instance; if (!f || f.At != Step.Ready || Application.isEditor) { change(); return; }
        Batching(false); change(); if (f._whenQuiet != null) f.StopCoroutine(f._whenQuiet); f._whenQuiet = f.StartCoroutine(f.BatchingWhenQuiet());
    }

    // ---------------------------------------------------------------- in

    /// <summary>Into the saved world, or a new one when there is none.</summary>
    public void Continue() { if (At == Step.None || At == Step.Failed) StartCoroutine(Enter()); }

    /// <summary>A new day 1. A save that is there is moved whole to the backups first; if it cannot be, nothing changes and the menu says so.</summary>
    public bool NewGame()
    {
        if (KesarSaveInfo.Read().Exists)
            try { SaveV2.SetAside(KesarSave.Root, KesarSave.WorldId, KesarSave.Backups); }
            catch (Exception e) { Debug.LogError("[Kesar] the old save could not be set aside: " + e); return false; }
        Continue(); return true;
    }

    IEnumerator Enter()
    {
        Batching(false); var ui = KesarScreens.Instance; ui.Busy = true; ui.CloseAll(); ui.Open(new KesarLoadingScreen()); float from = Time.realtimeSinceStartup; At = Step.Opening; SceneProgress = 0f; yield return null; yield return null;
        if (_asleep != null) { var scene = _asleep.Length > 0 && _asleep[0] ? _asleep[0].scene : default; if (scene.IsValid()) SceneManager.SetActiveScene(scene); _menuEye.GetComponent<AudioListener>().enabled = false; foreach (var g in _asleep) if (g) g.SetActive(true); _asleep = null; SceneProgress = 1f; }
        else
        {
            var op = SceneManager.LoadSceneAsync(WorldScene, LoadSceneMode.Single); if (op == null) { Fail(); yield break; }
            _menuEye.GetComponent<AudioListener>().enabled = false;
            while (!op.isDone) { SceneProgress = op.progress; yield return null; }
        }
        At = Step.Streets; float until = Time.realtimeSinceStartup + 120f;
        while (!ui.Player || KesarSave.Placing || WorldStreamer.Instance && WorldStreamer.Instance.Holding)
        {
            if (ui.Player && KesarSave.Placing) At = Step.Placing;
            if (Time.realtimeSinceStartup > until) { Fail(); yield break; }
            yield return null;
        }
        // the rest of the streets, behind the loading screen; if they take long, the street is shown and the batching follows by itself
        _whenQuiet = StartCoroutine(BatchingWhenQuiet()); for (float most = Time.realtimeSinceStartup + 20f; _whenQuiet != null && Time.realtimeSinceStartup < most;) yield return null;
        Debug.Log($"[Kesar] batching {(_whenQuiet == null ? "on" : "waits")}, {(WorldStreamer.Instance ? WorldStreamer.Instance.LoadedTiles.Count() : 0)} pieces, {Time.realtimeSinceStartup - from:0.0} s");
        // the menu's own camera has kept the loading screen drawn over everything until here: with no camera of its own that screen was black (2026-12-27)
        _menuEye.gameObject.SetActive(false);
        // the ground under the player is there; the people system's black cover fades for half a second from here, so the first thing seen is the street
        for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) yield return null;
        At = Step.Ready; LoadSeconds = Time.realtimeSinceStartup - from; Debug.Log($"[Kesar] in the world after {LoadSeconds:0.0} s"); ui.Busy = false; ui.CloseAll(); ui.Hud.Welcome(); KesarArt.Forget();
    }

    /// <summary>A piece of the city is on its way in or out.</summary>
    public static bool Arriving { get { for (int i = 0; i < SceneManager.sceneCount; i++) if (!SceneManager.GetSceneAt(i).isLoaded) return true; return false; } }

    void Fail() { At = Step.Failed; Debug.LogError("[Kesar] the world did not load"); }

    // ---------------------------------------------------------------- out

    /// <summary>Saves, leaves the world and opens the menu. If the save fails, <paramref name="refused"/> is told and nothing is left, unless
    /// the player then chose to leave without saving (<paramref name="anyway"/>).</summary>
    public void ToMenu(Action refused, bool anyway = false) { if (!KesarScreens.Instance.Busy) StartCoroutine(Leave(refused, anyway)); }

    IEnumerator Leave(Action refused, bool anyway)
    {
        var ui = KesarScreens.Instance; ui.Busy = true; KesarSettings.Save();
        if (KesarSave.Instance && !KesarSave.Instance.SaveNow() && !anyway) { ui.Busy = false; refused?.Invoke(); yield break; }
        ui.CloseAll(); ui.Open(new KesarLoadingScreen { leaving = true }); if (_whenQuiet != null) { StopCoroutine(_whenQuiet); _whenQuiet = null; } Batching(false); yield return null; if (ui.Player) ui.Player.Hold(true); ui.ForgetWorld(); KesarSettings.ForgetLevels();
        EnsureMenuEye(); // Direct starts have never opened the menu.
        var menu = SceneManager.CreateScene(MenuScene + " " + Time.frameCount); SceneManager.SetActiveScene(menu); _menuEye.gameObject.SetActive(true); _menuEye.GetComponent<AudioListener>().enabled = true;
        // the world, and any tile that was still on its way in
        for (int round = 0; round < 600; round++)
        {
            var other = default(Scene); bool waiting = false; for (int i = 0; i < SceneManager.sceneCount; i++) { var s = SceneManager.GetSceneAt(i); if (s == menu) continue; if (s.isLoaded) other = s; else waiting = true; }
            if (other.IsValid()) { var op = SceneManager.UnloadSceneAsync(other); if (op != null) { yield return op; continue; } }
            if (!waiting && !other.IsValid()) break; yield return null;
        }
        Time.timeScale = 1f; yield return Resources.UnloadUnusedAssets(); ui.Busy = false; ui.CloseAll(); Menu(false);
    }

    public void Quit()
    {
        KesarSettings.Save(); if (KesarScreens.Instance.Player) { KesarScreens.Instance.Player.Quit(); return; }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
