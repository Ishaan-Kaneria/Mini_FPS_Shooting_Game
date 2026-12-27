using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>
/// The interface's own check, in the real game: <c>-kesarUiTest &lt;folder&gt;</c>. It plays through the menu, a new game, the pause, the settings, the
/// dashboard, the car and back to the menu with real key presses (Input System events), writes PASS and FAIL lines to results.txt, and with a graphics
/// device keeps a picture of every screen. It does nothing without its flag, and refuses to run on the ordinary save folder.
/// </summary>
public sealed class KesarScreensTest : MonoBehaviour
{
    /// <summary>-kesarUiNoLoadingShot: no picture while the world comes in (to tell a crash of the picture from a crash of the game).</summary>
    static bool LoadingShot => Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarUiNoLoadingShot") < 0;
    public static bool Asked => Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarUiTest") >= 0;
    string _dir; int _pass, _fail, _shot; readonly List<string> _log = new List<string>(); static KesarScreens U => KesarScreens.Instance; static bool Pictures => !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

    public static void Attach(GameObject on) { if (Asked && !on.GetComponent<KesarScreensTest>()) on.AddComponent<KesarScreensTest>(); }

    void Start()
    {
        var a = Environment.GetCommandLineArgs(); _dir = a[Array.IndexOf(a, "-kesarUiTest") + 1]; Directory.CreateDirectory(_dir);
        if (Array.IndexOf(a, "-kesarSave") < 0) { Say("FAIL UI-SAFE this test needs a save folder of its own (-kesarSave)"); Application.Quit(1); return; }
        Application.runInBackground = true; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>(); Application.logMessageReceived += Heard; StartCoroutine(Guarded());
    }

    void Heard(string m, string stack, LogType t) { if (t == LogType.Exception || t == LogType.Assert) Check("UI-NO-EXCEPTION", false, m + " " + stack.Split('\n').FirstOrDefault()); }
    void Say(string s) { _log.Add(s); File.WriteAllLines(Path.Combine(_dir, "results.txt"), _log); Debug.Log("[KesarUiTest] " + s); }
    void Check(string id, bool ok, string what) { if (ok) _pass++; else _fail++; Say($"{(ok ? "PASS" : "FAIL")} {id} {what}"); }

    IEnumerator Guarded()
    {
        // nested parts are stepped here too, so an exception in any of them ends the run at once and is reported, not left hanging
        var runs = new Stack<IEnumerator>(); runs.Push(Run());
        while (runs.Count > 0)
        {
            object now; try { if (!runs.Peek().MoveNext()) { runs.Pop(); continue; } now = runs.Peek().Current; } catch (Exception e) { Check("UI-RUN", false, e.ToString().Replace("\n", " | ")); break; }
            if (now is IEnumerator inner && !(now is CustomYieldInstruction)) { runs.Push(inner); continue; } yield return now;
        }
        Say($"END {_pass} passed, {_fail} failed"); yield return Wait(0.5f); Application.Quit(_fail > 0 ? 1 : 0);
    }

    /// <summary>The parts asked for with -kesarUiParts "menu play dash car cost sizes return"; all of them without it. Each stands alone after a new game.</summary>
    static bool Part(string p) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kesarUiParts"); return i < 0 || i + 1 >= a.Length || a[i + 1].Split(' ', ',').Contains(p); }

    static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
    static IEnumerator Press(Key k) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k)); yield return null; yield return null; InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return null; yield return null; yield return null; }
    IEnumerator Shot(string name)
    {
        Fits(name); if (!Pictures || name.StartsWith("loading") && !LoadingShot) yield break; yield return Wait(0.55f); yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(_dir, $"{++_shot:00}-{name}.png"), t.EncodeToPNG()); Destroy(t);
    }

    /// <summary>No words outside the screen or wider than their own box, on the screen in front.</summary>
    void Fits(string name)
    {
        Canvas.ForceUpdateCanvases(); var bad = new List<string>(); var c = new Vector3[4]; IEnumerable<TMP_Text> all = U.Stack.Top != null ? U.Stack.Top.Root.GetComponentsInChildren<TMP_Text>() : U.Hud.Canvas ? U.Hud.Canvas.GetComponentsInChildren<TMP_Text>() : new TMP_Text[0];
        foreach (var t in all)
        {
            if (!t.enabled || string.IsNullOrWhiteSpace(t.text)) continue; t.rectTransform.GetWorldCorners(c); bool scrolls = t.GetComponentInParent<ScrollRect>(); string s = t.text.Length > 34 ? t.text.Substring(0, 34) : t.text;
            if (!scrolls && (c[0].x < -2 || c[2].x > Screen.width + 2 || c[0].y < -2 || c[2].y > Screen.height + 2)) bad.Add($"off the screen '{s}'"); else if (t.textWrappingMode == TextWrappingModes.NoWrap && t.overflowMode != TextOverflowModes.Overflow && t.preferredWidth > t.rectTransform.rect.width + 2f) bad.Add($"cut '{s}'"); else if (t.preferredHeight > t.rectTransform.rect.height + 4f && t.textWrappingMode != TextWrappingModes.NoWrap) bad.Add($"taller than its box '{s}'");
            var card = t.transform.parent as RectTransform; if (!scrolls && card && card.GetComponent<FlatRect>() && card.GetComponent<VerticalLayoutGroup>()) { var k = new Vector3[4]; card.GetWorldCorners(k); if (c[0].y < k[0].y - 3) bad.Add($"below its panel '{s}'"); }
        }
        Check("UI-FITS-" + name, bad.Count == 0, bad.Count == 0 ? $"{Screen.width}x{Screen.height}" : string.Join("; ", bad.Take(6)));
    }

    static Button Named(string n) => U.Stack.Top?.Root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == n);
    bool Click(string n) { var b = Named(n); if (!b || !b.IsInteractable()) { Check("UI-CLICK", false, "no button " + n); return false; } U.Focus(b.gameObject); ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler); return true; }
    static string Top => U.Stack.Top?.GetType().Name ?? "none";
    static GameObject Focused => EventSystem.current.currentSelectedGameObject;
    IEnumerator Until(Func<bool> f, float s) { float t = Time.realtimeSinceStartup + s; while (!f() && Time.realtimeSinceStartup < t) yield return null; }

    /// <summary>The drawer's mode in the tier in use; null on the tier built without it.</summary>
    static string GraphicsMode() => (int)QualityTiers.Current == 0 ? null : (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.gpuResidentDrawerMode.ToString();

    IEnumerator Run()
    {
        // ---- the start
        yield return null; Check("UI-SPLASH", Top == nameof(KesarSplash), "opens on " + Top); yield return Shot("splash"); yield return Press(Key.Space); yield return Until(() => Top == nameof(KesarMenuScreen), 4); Check("UI-MENU", Top == nameof(KesarMenuScreen), Top);
        Check("UI-MENU-LIGHT", !KesarSave.Instance && (!WorldStreamer.Instance || !WorldStreamer.Instance.LoadedTiles.Any()), "no tile and no save system running behind the menu");
        var story = Named("Main Story"); var roam = Named("Free Roam"); Check("UI-TWO-MODES", story && roam && !story.interactable && roam.interactable, "Main Story is locked, Free Roam is open"); Check("UI-MULTIPLAYER", Named("Multiplayer") && !Named("Multiplayer").interactable, "Multiplayer is there and locked"); Check("UI-FOCUS-FIRST", Focused == roam.gameObject, "Free Roam has the keys first"); yield return Shot("main-menu");
        if (Part("menu")) yield return MenuPart(roam);

        // ---- a new game
        Click("Free Roam"); yield return null; Click("New Game"); yield return null; yield return Shot("new-game-question"); Check("UI-NEW-ASKS", Top == nameof(KesarQuestion) && Focused && Focused.name == "No", "New Game asks, and the safe answer has the keys"); Click("Yes"); yield return Wait(0.6f); yield return Shot("loading");
        // every frame until the street: nothing drawn over the loading screen (the black arrival cover hid it), no message shown yet
        var over = new HashSet<string>(); float giveUp = Time.realtimeSinceStartup + 150f;
        while (!(U.InWorld && U.Stack.Count == 0) && Time.realtimeSinceStartup < giveUp)
        {
            if (U.Busy) { int mine = U.Stack.Top != null ? U.Stack.Top.Root.GetComponentInParent<Canvas>().rootCanvas.sortingOrder : int.MinValue; foreach (var cv in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) if (cv.isRootCanvas && cv.enabled && cv.renderMode == RenderMode.ScreenSpaceOverlay && cv.sortingOrder > mine) over.Add(cv.name); }
            yield return null;
        }
        Check("UI-LOADING-ON-TOP", over.Count == 0, over.Count == 0 ? "the loading screen is in front until the street" : "over it: " + string.Join(", ", over)); Check("UI-BATCHING", !(GraphicsMode() is { } gm) || gm == "InstancedDrawing", "the engine's batching is back on in the world: " + GraphicsMode()); Check("UI-ENTER", U.InWorld && U.Stack.Count == 0, $"in the world after {KesarGameFlow.Instance.LoadSeconds:0.0} s"); if (!U.InWorld) yield break;
        var p = U.Player; var ck = KesarClock.Instance; Check("TIME-005 UI-NEW-0800", ck.DayNumber == 1 && ck.HourOfDay >= 8 && ck.HourOfDay < 8.3, ck.Line); yield return Until(() => KesarJobs.Instance.Current != null, 5); yield return Wait(1); string title, line; KesarJobs.Instance.Objective(out title, out line); Check("UI-HUD", U.Hud.Visible && U.Hud.Canvas.GetComponentsInChildren<TMP_Text>().Any(t => t.text == title), "the HUD shows the job: " + title);
        Check("UI-HUD-HONEST", !U.Hud.Canvas.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.Contains("Health") || t.text.Contains("Stamina") || t.text.Contains("Wanted") || t.text.Contains("Free time")), "no health, stamina, wanted or free time on the HUD"); Check("UI-CURSOR-PLAY", PlayerMotor.InputEnabled && !p.Held, "the player has the keys"); yield return Shot("hud-walking"); if (Pictures) { yield return Until(() => U.Notices.Items.Count == 0, 14); yield return Shot("hud-clean"); }

        if (Part("play")) yield return PlayPart();
        if (Part("dash")) yield return DashPart();
        if (Part("car")) yield return CarPart();
        if (Part("cost")) yield return Cost();

        if (Part("sizes")) yield return SizesPart();
        if (Part("return")) yield return ReturnPart();
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarUiParts") >= 0) { if (Part("churn")) yield return Stress(false); if (Part("quiet")) yield return Stress(true); if (Part("enters")) yield return Enters(false); if (Part("news")) yield return Enters(true); }
    }

    IEnumerator MenuPart(Button roam)
    {
        yield return Press(Key.DownArrow); Check("UI-KEYS-MOVE", Focused && Focused != roam.gameObject, "the down key moved to " + (Focused ? Focused.name : "nothing")); U.Focus(roam.gameObject); yield return Press(Key.Enter); yield return Shot("free-roam-new"); Check("UI-NO-CONTINUE", !Named("Continue") && !Named("Load Game").interactable && Named("New Game"), "without a save: no Continue, no Load, New Game");
        yield return Press(Key.Escape); Check("UI-ESC-MENU", Named("Free Roam"), "Esc went back one page"); Click("Achievements"); yield return null; yield return Shot("achievements"); yield return Press(Key.Escape); Click("About"); yield return null; yield return Shot("about"); yield return Press(Key.Escape); Check("UI-ESC-ABOUT", Top == nameof(KesarMenuScreen), Top); yield return Press(Key.Escape); Check("UI-ESC-ASKS", Top == nameof(KesarQuestion), "Esc on the menu asks before leaving"); yield return Press(Key.Escape); Check("UI-ASK-SAFE", Top == nameof(KesarMenuScreen), "Esc means stay");
    }

    IEnumerator PlayPart()
    {
        var p = U.Player; var ck = KesarClock.Instance; 
        // ---- the pause
        yield return Press(Key.Escape); Check("UI-PAUSE", Top == nameof(KesarPauseScreen), Top); double g0 = ck.GameDay; yield return Wait(0.7f); Check("TIME-005 UI-PAUSE-CLOCK", Math.Abs(ck.GameDay - g0) < 1e-9, "the pause stops the clock"); Check("UI-PAUSE-INPUT", !PlayerMotor.InputEnabled && Cursor.lockState != CursorLockMode.Locked && !U.Hud.Visible, "keys and pointer belong to the menu"); yield return Shot("pause");
        Click("Settings"); yield return null; Click("Keep"); yield return null; var set = (KesarSettingsScreen)U.Stack.Top;
        foreach (var c in KesarSettings.Categories) { Click(c); yield return null; yield return null; yield return Shot("settings-" + c.ToLowerInvariant().Replace(" & ", "-")); }
        Click("Keyboard & mouse"); yield return null; var row = U.Stack.Top.Root.GetComponentsInChildren<KesarValueRow>().First(r => r.setting.id == "look"); U.Focus(row.gameObject); yield return null; float was = KesarSettings.D.look, speed = p.LookSpeed; yield return Press(Key.RightArrow); Check("UI-SET-LIVE", KesarSettings.D.look > was && p.LookSpeed > speed, $"the right key raised the look speed {was:0.0} to {KesarSettings.D.look:0.0} and the player has it"); Check("UI-SET-DIRTY", set.Dirty, "the change is not kept yet");
        yield return Press(Key.Escape); Check("UI-SET-ASK", Top == nameof(KesarQuestion), "leaving with a change asks"); yield return Shot("settings-question"); Click("Yes"); yield return null; Check("UI-SET-UNDO", Mathf.Approximately(KesarSettings.D.look, was) && Top == nameof(KesarPauseScreen), $"undone to {KesarSettings.D.look:0.0}, back at {Top}"); Check("UI-FOCUS-BACK", Focused && Focused.name == "Settings", "the keys are back on Settings");
        // a key
        Check("UI-KEY-CLASH", KesarKeys.Clash("interact", KeyCode.W) != null && KesarKeys.Clash("interact", KeyCode.F) == null && KesarKeys.Clash("horn", KeyCode.LeftShift) == null && KesarKeys.Reserved(KeyCode.Escape), "W is refused, F is free, walking and driving may share, Esc is kept");
        Click("Settings"); yield return null; Click("Keyboard & mouse"); yield return null; row = U.Stack.Top.Root.GetComponentsInChildren<KesarValueRow>().First(r => r.setting.id == "key.interact"); U.Focus(row.gameObject); yield return null; yield return Press(Key.Enter); yield return null; yield return Press(Key.F); Check("UI-KEY-SET", KesarKeys.Get("interact") == KeyCode.F && p.Motor.controls.interact == KeyCode.F, "Use is on F, also for the player"); Check("UI-KEY-HINT", KesarUI.KeyOf(GameAction.Interact).Contains("F") && KesarGuide.Words(KesarGuide.All.First(c => c.id == "using-things")).Contains("[F]"), "the prompt and the guide say F"); Click("Keep"); yield return null;
        string file = Path.Combine(KesarWorld.SaveFolder, "kesar_ui.json"); Check("UI-SET-FILE", File.Exists(file) && File.ReadAllText(file).Contains("interact"), "kept in Kesar's own file"); KesarSettings.Put(KesarSettings.Find("key.interact"), (int)KeyCode.E); Click("Keep"); yield return null;
        // a picture size that nobody confirms
        if (Pictures && !Application.isBatchMode) { int w = Screen.width; var sz = KesarSettings.Find("size"); Click("Display"); yield return null; row = U.Stack.Top.Root.GetComponentsInChildren<KesarValueRow>().First(r => r.setting.id == "size"); U.Focus(row.gameObject); yield return Press(Key.LeftArrow); Click("Keep"); yield return Wait(1.5f); int mid = Screen.width; yield return Shot("display-question"); yield return Until(() => Top != nameof(KesarQuestion), 20); yield return Wait(1f); Check("UI-SIZE-BACK", mid != w && Screen.width == w, $"{w} to {mid} and, not confirmed, back to {Screen.width}"); }
        while (Top == nameof(KesarSettingsScreen)) { yield return Press(Key.Escape); if (Top == nameof(KesarQuestion)) Click("Yes"); yield return null; }
        Click("How to Play"); yield return null; yield return Shot("how-to-play"); yield return Press(Key.DownArrow); yield return Press(Key.Escape); Check("UI-ESC-ONE", Top == nameof(KesarPauseScreen), "Esc closed only the guide"); yield return Press(Key.Escape); yield return null; Check("UI-RESUME", U.Stack.Count == 0 && PlayerMotor.InputEnabled && !ck.Paused && Time.timeScale == 1f && U.Hud.Visible, "Esc again resumes: keys, clock, motion, HUD");
        Check("UI-SAVED", KesarSave.Instance.Saves > 0, $"{KesarSave.Instance.Saves} saves, {KesarSave.Instance.Status}");
    }

    IEnumerator DashPart()
    {
        var ck = KesarClock.Instance;
        // ---- the dashboard
        yield return Press(Key.Tab); Check("UI-DASH", Top == nameof(KesarDash), Top); double g0 = ck.GameDay; yield return Wait(0.6f); Check("TIME-005 UI-DASH-CLOCK", Math.Abs(ck.GameDay - g0) < 1e-9 && ck.Paused, "the dashboard stops the clock in single player (Ishaan 2026-12-27)"); var dash = U.Find<KesarDash>();
        foreach (var s in KesarDash.Sections) { dash.Show(s.id); yield return null; yield return null; yield return Shot("dash-" + s.id); } Check("UI-DASH-ALL", KesarDash.Sections.Count == 23, KesarDash.Sections.Count + " pages"); dash.Show("overview"); yield return Press(Key.Tab); Check("UI-DASH-CLOSE", U.Stack.Count == 0 && PlayerMotor.InputEnabled, "Tab closes it and gives the keys back"); double g1 = ck.GameDay; yield return Wait(0.6f); Check("TIME-005 UI-DASH-RESUME", !ck.Paused && ck.GameDay > g1, "the clock runs again once the dashboard is closed");
    }

    IEnumerator CarPart()
    {
        // ---- the car
        var car = KesarVehicle.Starter ? KesarVehicle.Starter.Car : null; if (car)
        {
            var true0 = WorldStreamer.ToTrue(car.transform.position - car.transform.right * -1.9f); KesarSave.Instance.StartCoroutine(KesarSave.Instance.Place(true0, car.transform.eulerAngles.y - 90f, false)); yield return null; yield return Until(() => !KesarSave.Placing && !WorldStreamer.Instance.Holding, 60); yield return Wait(1.5f); yield return Shot("hud-prompt-car"); Say($"NOTE {Vector3.Distance(U.Player.transform.position, car.transform.position):0.0} m from the car, offered {(DrivableCar.Offered ? DrivableCar.Offered.name : "none")}, HUD {(U.Hud.Canvas ? "there" : "missing")}, prompt '{U.Hud.PromptShown}'"); if (DrivableCar.Offered == car) yield return Press(Key.E); else car.Enter(); yield return Until(() => car.Seated, 6); yield return Wait(0.6f); Check("UI-HUD-CAR", car.Seated && U.Hud.SpeedShown, "the speedometer shows in the car"); yield return Shot("hud-driving");
            yield return Press(Key.Escape); Check("UI-PAUSE-CAR", Top == nameof(KesarPauseScreen), Top); yield return Press(Key.Escape); Check("UI-RESUME-CAR", car.Seated && !PlayerMotor.InputEnabled && U.Stack.Count == 0, "after the pause the seat still has the controls, not the legs"); car.Leave(); yield return Until(() => DrivableCar.Driving == null, 6); yield return null; Check("UI-HUD-WALK", DrivableCar.Driving == null && PlayerMotor.InputEnabled, "out of the car, walking"); yield return Wait(0.3f); Check("UI-HUD-WALK2", !U.Hud.SpeedShown, "the speedometer is gone");
        }
        else Check("UI-HUD-CAR", false, "no starter car");
    }

    IEnumerator SizesPart()
    {
        // ---- other sizes and looks
        if (Pictures && !Application.isBatchMode) foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080) }) { if (w > Display.main.systemWidth || h > Display.main.systemHeight) { Say($"NOT TESTED {w}x{h}: larger than this screen"); continue; } Screen.SetResolution(w, h, FullScreenMode.Windowed); yield return Wait(1.2f); yield return Shot($"{w}x{h}-hud"); yield return Press(Key.Escape); yield return Shot($"{w}x{h}-pause"); yield return Press(Key.Escape); yield return Press(Key.Tab); yield return Shot($"{w}x{h}-dashboard"); yield return Press(Key.Tab); }
        if (Pictures && !Application.isBatchMode) { Screen.SetResolution(1600, 900, FullScreenMode.Windowed); yield return Wait(1f); }
        foreach (var (id, v) in new[] { ("textSize", 3f), ("contrast", 1f), ("plainFont", 0f) }) KesarSettings.Put(KesarSettings.Find(id), v); U.Restyle(); yield return Press(Key.Tab); yield return Shot("largest-text-high-contrast"); yield return Press(Key.Tab); yield return Press(Key.Escape); yield return Shot("largest-text-pause"); yield return Press(Key.Escape); foreach (var id in new[] { "textSize", "contrast", "plainFont" }) { var s = KesarSettings.Find(id); KesarSettings.Put(s, s.def); } U.Restyle();
    }

    IEnumerator ReturnPart()
    {
        var p = U.Player; var ck = KesarClock.Instance; 
        // ---- out to the menu and in again
        var at0 = WorldStreamer.ToTrue(p.transform.position); double day = ck.GameDay; yield return Press(Key.Escape); Click("Return to main menu"); yield return null; Click("Yes"); yield return Until(() => Top == nameof(KesarMenuScreen) && !U.Busy, 60); Check("UI-TO-MENU", Top == nameof(KesarMenuScreen) && !KesarSave.Instance && !WorldStreamer.Instance && Time.timeScale == 1f, $"{Top}; {UnityEngine.SceneManagement.SceneManager.sceneCount} scene left");
        yield return Shot("main-menu-after"); Click("Free Roam"); yield return null; yield return Shot("free-roam-continue"); Check("UI-CONTINUE", Named("Continue") && Focused == Named("Continue").gameObject, "Continue is there and first"); Click("Load Game"); yield return null; yield return Shot("load-game"); Click("Load"); yield return Wait(0.5f); yield return Shot("loading-again"); yield return Until(() => U.InWorld && U.Stack.Count == 0, 150); Check("UI-REENTER", U.InWorld, $"in again after {KesarGameFlow.Instance.LoadSeconds:0.0} s"); if (!U.InWorld) yield break; yield return Wait(1);
        var at1 = WorldStreamer.ToTrue(U.Player.transform.position); Check("UI-SAME-PLACE", Vector3.Distance(at0, at1) < 3f, $"{Vector3.Distance(at0, at1):0.00} m from where the game was left"); Check("TIME-004 UI-SAME-TIME", KesarClock.Instance.GameDay >= day - 1e-6 && KesarClock.Instance.GameDay - day < 0.02, $"{(KesarClock.Instance.GameDay - day) * 1440:0.0} game minutes later"); yield return Press(Key.Escape); Check("UI-PAUSE-AGAIN", Top == nameof(KesarPauseScreen), "the pause works in the second visit"); yield return Press(Key.Escape);
        // a second new game keeps the first
        yield return Press(Key.Escape); Click("Return to main menu"); yield return null; Click("Yes"); yield return Until(() => Top == nameof(KesarMenuScreen) && !U.Busy, 60); int kept = KesarSaveInfo.Read().backups; Click("Free Roam"); yield return null; Click("New Game"); yield return null; yield return Shot("new-game-over-old"); Click("No"); yield return null; Check("UI-NEW-REFUSED", KesarSaveInfo.Read().CanContinue && KesarSaveInfo.Read().backups == kept, "saying no changes nothing"); Click("New Game"); yield return null; Click("Yes"); yield return null; yield return Until(() => U.InWorld && U.Stack.Count == 0, 150); Check("UI-NEW-KEEPS-OLD", KesarSaveInfo.Read().backups == kept + 1 && KesarClock.Instance && KesarClock.Instance.HourOfDay < 8.3, $"the old game is in the backups ({kept + 1}), the new one starts at {KesarClock.Instance?.Line}");
    }

    /// <summary>Only when named ("enters", or "news" for a new game each time): out to the menu and in again 15 times, as a player does it.</summary>
    IEnumerator Enters(bool fresh)
    {
        int n = 0; float slow = 0f;
        for (int i = 0; i < 15; i++)
        {
            Debug.Log($"[KesarUiTest] round {i}, enters"); KesarGameFlow.Instance.ToMenu(null); yield return Until(() => Top == nameof(KesarMenuScreen) && !U.Busy, 60); yield return Wait(0.3f);
            if (fresh) KesarGameFlow.Instance.NewGame(); else KesarGameFlow.Instance.Continue(); yield return Until(() => U.InWorld && U.Stack.Count == 0, 120); if (!U.InWorld) break; n++; slow = Mathf.Max(slow, KesarGameFlow.Instance.LoadSeconds); yield return Wait(0.7f);
        }
        Check("UI-ENTERS", n == 15, $"in and out {n} times; the slowest {slow:0.0} s");
    }

    /// <summary>Stress, only when named ("churn" or "quiet"): the engine's batching made again 40 times, while a piece of the city is on its way in (as a change of the graphics preset does it), or
    /// with nothing on its way. A crash ends the program: the last round is in the log. Needs a graphics device, no window (-batchmode without -nographics).</summary>
    IEnumerator Stress(bool quiet)
    {
        var st = WorldStreamer.Instance; string tile = st.LoadedTiles.First(); yield return Until(() => !KesarGameFlow.Arriving, 60); st.enabled = false; int made = 0;
        for (int i = 0; i < 40; i++)
        {
            KesarGameFlow.Batching(false); yield return null; yield return null;
            var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(tile, UnityEngine.SceneManagement.LoadSceneMode.Additive); var twin = UnityEngine.SceneManagement.SceneManager.GetSceneAt(UnityEngine.SceneManagement.SceneManager.sceneCount - 1);
            if (quiet) { while (!op.isDone || KesarGameFlow.Arriving) yield return null; for (int k = 0; k < 10; k++) yield return null; } else for (int k = 0; k < i % 8; k++) yield return null;
            Debug.Log($"[KesarUiTest] round {i}, piece {op.progress:0.00}, {(quiet ? "quiet" : "churn")}"); if (quiet) KesarGameFlow.Batching(true); else KesarGameFlow.WithoutBatching(() => { }); made++;
            while (!op.isDone) yield return null; for (int k = 0; k < 4; k++) yield return null;
            yield return Until(() => GraphicsMode() == null || GraphicsMode() == "InstancedDrawing", 20); if (GraphicsMode() is { } now && now != "InstancedDrawing") { Check("UI-STRESS", false, "the batching did not come back"); yield break; }
            // the city puts a doubled piece away by itself; else it is put away here
            if (twin.IsValid() && twin.isLoaded) yield return UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(twin); yield return Until(() => !KesarGameFlow.Arriving, 20);
        }
        st.enabled = true; Check("UI-STRESS", made == 40, $"batching made again {made} times, {(quiet ? "nothing on its way in" : "a piece on its way in")}");
    }

    /// <summary>The interface's own time: the same street with it on and off, four turns each, and what it allocates.</summary>
    IEnumerator Cost()
    {
        for (int i = 0; i < 5; i++) yield return null; float[] ms = new float[2]; int[] n = new int[2]; var ft = new FrameTiming[1]; long[] made = new long[2]; using var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
        for (int turn = 0; turn < 8; turn++) { int on = turn & 1; KesarScreens.Shown = on == 1; U.Hud.enabled = on == 1; for (int i = 0; i < 10; i++) yield return null; float until = Time.realtimeSinceStartup + 2.5f; while (Time.realtimeSinceStartup < until) { yield return null; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].cpuMainThreadFrameTime > 0) { ms[on] += (float)ft[0].cpuMainThreadFrameTime; n[on]++; } if (gc.Valid) made[on] += gc.LastValue; } }
        KesarScreens.Shown = true; U.Hud.enabled = true; Say($"MEASURED HUD: main thread {(n[1] > 0 ? ms[1] / n[1] : -1):0.00} ms with it, {(n[0] > 0 ? ms[0] / n[0] : -1):0.00} ms without ({n[1]}/{n[0]} frames); garbage per frame {made[1] / Mathf.Max(1, n[1])} B with, {made[0] / Mathf.Max(1, n[0])} B without; {(Pictures ? "with graphics" : "headless: no drawing in it")}");
        float t0 = Time.realtimeSinceStartup; U.Open(new KesarDash("overview")); Canvas.ForceUpdateCanvases(); Say($"MEASURED dashboard opens in {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms"); U.CloseAll(); yield return null; t0 = Time.realtimeSinceStartup; U.Open(new KesarSettingsScreen()); Canvas.ForceUpdateCanvases(); Say($"MEASURED settings open in {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms"); U.CloseAll(); yield return null;
    }
}
