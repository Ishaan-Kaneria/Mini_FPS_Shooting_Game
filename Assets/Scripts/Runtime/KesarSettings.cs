using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>One line of the settings screen: what it is, how it is read and set, and whether it can be used here. The screen knows only this.</summary>
public sealed class KesarSetting
{
    public enum Kind { Toggle, Slider, Choice, Key, Action }

    public string id, category, group = "", label, help = "";
    public Kind kind;
    /// <summary>Every value is a number: 0/1, a slider's value, a choice's index, a key's KeyCode.</summary>
    public Func<float> get; public Action<float> set; public float def, min, max = 1f, step = 0.05f;
    public Func<string[]> options; public Func<float, string> show; public Action act;
    /// <summary>"" when it works here; else the plain reason it does not.</summary>
    public Func<string> unavailable = () => "";
    /// <summary>What it costs on a weak machine ("" = nothing worth saying).</summary>
    public string cost = "";
    /// <summary>Changed only when the player presses Apply (the window's size), and undone by itself if they cannot confirm it.</summary>
    public bool deferred;
    /// <summary>The look of every screen depends on it: they are built again.</summary>
    public bool restyle;

    public string Shown(float v) => kind switch
    {
        Kind.Toggle => KesarText.T(v > 0.5f ? "On" : "Off"),
        Kind.Choice => options()[Mathf.Clamp(Mathf.RoundToInt(v), 0, options().Length - 1)],
        Kind.Key => v <= 0f ? KesarText.T("not set") : InputPrompts.KeyText((KeyCode)Mathf.RoundToInt(v)),
        Kind.Action => "",
        _ => show != null ? show(v) : v.ToString("0.00"),
    };

    public float Clean(float v) => kind switch
    {
        Kind.Toggle => v > 0.5f ? 1f : 0f,
        Kind.Choice => Mathf.Clamp(Mathf.RoundToInt(v), 0, Mathf.Max(0, options().Length - 1)),
        Kind.Slider => Mathf.Clamp(min + Mathf.Round((v - min) / step) * step, min, max),
        _ => v,
    };
}

/// <summary>
/// Kesar's own settings: one file in the Kesar save folder (`kesar_ui.json`), never the arena game's preferences. The owner of the window, the frame
/// limit, the graphics overrides, the look, the keys, the HUD and the accessibility choices. The sound levels stay <see cref="KesarAudio"/>'s file, the
/// quality tier stays <see cref="GameSettings.QualityTier"/>, the day length stays <see cref="KesarClock"/>'s (TIME-001) and the weather
/// <see cref="KesarWeather"/>'s: here they are only shown and asked for. <see cref="All"/> is the catalogue the settings screen is made from.
/// </summary>
public static class KesarSettings
{
    [Serializable] public class KeyChoice { public string field; public int key; }

    [Serializable]
    public class Data
    {
        public int version = 1;
        // display
        public bool displayChosen; public int mode, width, height; public bool vsync; public int fps = 30; public float uiScale = 1f; public bool fpsCounter;
        // graphics: -1 = as the preset has it
        public float renderScale = -1f; public int textures = -1, anisotropic = -1, shadowMetres = -1;
        // sound beside the levels
        public bool muteUnfocused = true, uiSounds = true;
        // looking and keys
        public float look = 1f, arrowLook = 1f; public bool invertY, tapToWalkOn = true; public float fov = 68f; public List<KeyChoice> keys = new List<KeyChoice>();
        // HUD
        public bool hud = true, mission = true, missionOpen = true, clock = true, money = true, speed = true, dashHint = true, marker = true; public float hudScale = 1f, hudOpacity = 0.92f;
        public int crosshair = 1, crosshairColour; public float crosshairSize = 1f, promptSize = 1f, noticeSeconds = 1f;
        // play
        public bool clock12, tips = true; public List<string> tipsSeen = new List<string>(); public string language = "en";
        // accessibility
        public int textSize = 1; public bool contrast, plainFont = true, reducedMotion, scramble = true; public float captionBack = 0.85f;
    }

    public static Data D { get; private set; } = new Data();
    /// <summary>Raised after any setting takes effect, with its id ("*" for all).</summary>
    public static event Action<string> Changed;
    static bool _loaded; static KesarAudio.Levels _levels; static List<KesarSetting> _all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { D = new Data(); Changed = null; _loaded = false; _levels = null; _all = null; _sizes = null; _builtShadow.Clear(); }

    static string File_ => Path.Combine(KesarWorld.SaveFolder, "kesar_ui.json");
    static string OldLook => Path.Combine(KesarWorld.SaveFolder, "kesar_settings.json");
    static string SoundFile => Path.Combine(KesarWorld.SaveFolder, "kesar_sound.json");

    public static void Load()
    {
        if (_loaded) return; _loaded = true;
        try
        {
            if (File.Exists(File_)) D = JsonUtility.FromJson<Data>(File.ReadAllText(File_)) ?? new Data();
            // the look speed kept by the builds before this one
            else if (File.Exists(OldLook)) D.look = Mathf.Clamp(JsonUtility.FromJson<KesarPlayer.Kept>(File.ReadAllText(OldLook)).look, 0.2f, 4f);
        }
        catch (Exception e) { Debug.LogWarning("[KesarSettings] not read, the defaults are used: " + e.Message); D = new Data(); }
        D.keys ??= new List<KeyChoice>(); D.tipsSeen ??= new List<string>();
        ApplyStyle();
    }

    /// <summary>Writes the file whole, then swaps it in. False (and a line in the log) if the disk refuses.</summary>
    public static bool Save()
    {
        try
        {
            string tmp = File_ + ".tmp"; File.WriteAllText(tmp, JsonUtility.ToJson(D, true));
            if (File.Exists(File_)) File.Replace(tmp, File_, null); else File.Move(tmp, File_);
            if (KesarAudio.Instance) KesarAudio.Instance.Keep(); else if (_levels != null) File.WriteAllText(SoundFile, JsonUtility.ToJson(_levels));
            PlayerPrefs.Save(); return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("[KesarSettings] not kept: " + e.Message); return false; }
    }

    // ------------------------------------------------------------------ sound levels: KesarAudio's own, or its file while the menu is up

    public static KesarAudio.Levels Levels
    {
        get
        {
            if (KesarAudio.Instance) return KesarAudio.Instance.L;
            if (_levels == null) try { _levels = File.Exists(SoundFile) ? JsonUtility.FromJson<KesarAudio.Levels>(File.ReadAllText(SoundFile)) : null; } catch (Exception) { }
            return _levels ??= new KesarAudio.Levels();
        }
    }
    static void SetLevels() { if (KesarAudio.Instance) KesarAudio.Instance.Set(KesarAudio.Instance.L); else AudioListener.volume = Mathf.Clamp01(Levels.master); }
    /// <summary>The world was left: its levels are on the disk, read again when next asked.</summary>
    public static void ForgetLevels() => _levels = null;

    // ------------------------------------------------------------------ taking effect

    public static void ApplyStyle()
    {
        KesarUI.TextScale = D.textSize switch { 0 => 0.9f, 2 => 1.15f, 3 => 1.3f, _ => 1f };
        KesarUI.HighContrast = D.contrast; KesarUI.PlainFont = D.plainFont; KesarUI.UiScale = D.uiScale; KesarUI.Scramble = D.scramble && !D.reducedMotion;
        KesarText.Clock12 = D.clock12; if (KesarText.Language != D.language) KesarText.Use(D.language);
    }

    /// <summary>The frame pacing: a cap by default (his laptop's heat), VSync if chosen. A quality change resets it, so it is applied again after one.</summary>
    public static void ApplyFrame() { QualitySettings.vSyncCount = D.vsync ? 1 : 0; Application.targetFrameRate = D.vsync || D.fps <= 0 ? -1 : D.fps; }

    /// <summary>The window as chosen, or the approved 1600 x 900 window on a first start. Command-line sizes win until the player chooses.</summary>
    public static void ApplyWindow()
    {
        if (Application.isEditor || Application.isMobilePlatform || Application.isBatchMode) return;
        if (D.displayChosen) { Screen.SetResolution(D.width, D.height, D.mode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed); return; }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-screen-width") < 0) Screen.SetResolution(WorldSettings.Kesar.pc_width, WorldSettings.Kesar.pc_height, FullScreenMode.Windowed);
    }

    static readonly Dictionary<RenderPipelineAsset, float> _builtShadow = new Dictionary<RenderPipelineAsset, float>();

    public static void ApplyGraphics()
    {
        if (Application.isEditor) return;    // a pipeline asset edited in play stays edited on disk
        if (D.renderScale > 0f) { if (!Mathf.Approximately(GameSettings.RenderScale, D.renderScale)) GameSettings.RenderScale = D.renderScale; }
        else if (GameSettings.RenderScale > 0f) { GameSettings.RenderScale = QualityTiers.TierRenderScale; GameSettings.ForgetRenderScale(); }
        QualitySettings.globalTextureMipmapLimit = Mathf.Max(0, D.textures);
        if (D.anisotropic >= 0) QualitySettings.anisotropicFiltering = (AnisotropicFiltering)D.anisotropic;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            if (!_builtShadow.ContainsKey(urp)) _builtShadow[urp] = Mathf.Max(urp.shadowDistance, 60f);
            urp.shadowDistance = D.shadowMetres > 0 ? D.shadowMetres : _builtShadow[urp];
        }
    }

    /// <summary>The player's own things: look, lens and keys, on this player's copy (never the arena game's Controls asset).</summary>
    public static void ApplyTo(KesarPlayer p)
    {
        if (!p) return; var m = p.Motor; p.LookSpeed = D.look; m.invertY = D.invertY; m.keyboardYawSpeed = 110f * D.arrowLook; m.keyboardPitchSpeed = 70f * D.arrowLook; p.TapToWalkOn = D.tapToWalkOn;
        if (p.eye && DrivableCar.Driving == null) p.eye.fieldOfView = D.fov;
        KesarKeys.Apply(m.controls);
    }

    static void Raise(string id) => Changed?.Invoke(id);

    /// <summary>Sets one setting and lets it take effect now (kept only by <see cref="Save"/>).</summary>
    public static void Put(KesarSetting s, float v) { if (s.set == null || s.unavailable() != "") return; s.set(s.Clean(v)); ApplyStyle(); Raise(s.id); }

    // ------------------------------------------------------------------ the catalogue

    public static readonly string[] Categories = { "Display", "Graphics", "Sound", "Keyboard & mouse", "Camera", "Gameplay", "HUD", "Accessibility", "Language" };

    public static KesarSetting Find(string id) => ((List<KesarSetting>)All).Find(s => s.id == id);

    public static IReadOnlyList<KesarSetting> All => _all ??= Make();

    static string InWorld() => KesarClock.Instance ? "" : KesarText.T("Set while playing: it belongs to the saved world.");
    static string Host() => InWorld() != "" ? InWorld() : NetSession.IsAuthority ? "" : KesarText.T("The host decides this.");

    static List<Vector2Int> _sizes;
    static List<Vector2Int> Sizes()
    {
        if (_sizes != null) return _sizes;
        var l = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) };
        var top = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight); foreach (var r in Screen.resolutions) { var v = new Vector2Int(r.width, r.height); if (v.x >= 1280 && v.y >= 720 && !l.Contains(v)) l.Add(v); }
        if (top.x > 0) l.RemoveAll(v => v.x > top.x || v.y > top.y); if (l.Count == 0) l.Add(new Vector2Int(1280, 720));
        l.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y)); return _sizes = l;
    }
    static int SizeNow() { int w = D.displayChosen ? D.width : Screen.width, h = D.displayChosen ? D.height : Screen.height; int best = 0; var l = Sizes(); for (int i = 1; i < l.Count; i++) if (Mathf.Abs(l[i].x - w) + Mathf.Abs(l[i].y - h) < Mathf.Abs(l[best].x - w) + Mathf.Abs(l[best].y - h)) best = i; return best; }
    static void Choose(int? mode, int? size)
    {
        if (!D.displayChosen) { D.mode = Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : 1; var s = Sizes()[SizeNow()]; D.width = s.x; D.height = s.y; D.displayChosen = true; }
        if (mode != null) D.mode = mode.Value; if (size != null) { var s = Sizes()[size.Value]; D.width = s.x; D.height = s.y; }
    }

    static readonly int[] Fps = { 30, 45, 60, 90, 120, 0 };
    static readonly int[] Shadows = { -1, 30, 60, 90, 120 };

    static List<KesarSetting> Make()
    {
        var l = new List<KesarSetting>(); string T(string s) => KesarText.T(s); string Pct(float v) => Mathf.RoundToInt(v * 100) + "%";
        KesarSetting Add(string cat, string id, string label, string help, KesarSetting s) { s.category = cat; s.id = id; s.label = label; s.help = help; l.Add(s); return s; }
        KesarSetting Tog(Func<bool> g, Action<bool> s, bool def) => new KesarSetting { kind = KesarSetting.Kind.Toggle, get = () => g() ? 1f : 0f, set = v => s(v > 0.5f), def = def ? 1f : 0f };
        KesarSetting Sli(Func<float> g, Action<float> s, float def, float min, float max, float step, Func<float, string> show) => new KesarSetting { kind = KesarSetting.Kind.Slider, get = g, set = s, def = def, min = min, max = max, step = step, show = show };
        KesarSetting Cho(Func<int> g, Action<int> s, int def, Func<string[]> o) => new KesarSetting { kind = KesarSetting.Kind.Choice, get = () => g(), set = v => s(Mathf.RoundToInt(v)), def = def, options = o };

        // ---- display
        var mode = Add("Display", "mode", "Window", "A window, or the whole screen without a border. Changed when you press Apply.", Cho(() => D.displayChosen ? D.mode : Screen.fullScreenMode == FullScreenMode.Windowed ? 0 : 1, v => { Choose(v, null); ApplyWindow(); }, 0, () => new[] { T("Window"), T("Full screen") })); mode.deferred = true;
        var size = Add("Display", "size", "Picture size", "1600 x 900 is the size Kesar is tuned for on a laptop. Changed when you press Apply; it goes back by itself if you cannot confirm it.", Cho(SizeNow, v => { Choose(null, v); ApplyWindow(); }, Mathf.Max(0, Sizes().IndexOf(new Vector2Int(1600, 900))), () => Sizes().ConvertAll(s => $"{s.x} x {s.y}").ToArray())); size.deferred = true; size.cost = "high";
        Add("Display", "vsync", "VSync", "Paces the game to the screen, so the picture never tears. The frame limit is then the screen's own.", Tog(() => D.vsync, v => { D.vsync = v; ApplyFrame(); }, false));
        var fps = Add("Display", "fps", "Frame limit", "30 keeps the laptop coolest. A higher limit is smoother and hotter.", Cho(() => Mathf.Max(0, Array.IndexOf(Fps, D.fps)), v => { D.fps = Fps[v]; ApplyFrame(); }, 0, () => Array.ConvertAll(Fps, f => f == 0 ? T("No limit") : f.ToString()))); fps.cost = "high"; fps.unavailable = () => D.vsync ? T("VSync is on: it sets the pace.") : "";
        Add("Display", "uiScale", "Interface size", "The size of every menu and of the HUD.", Sli(() => D.uiScale, v => D.uiScale = v, 1f, 0.8f, 1.3f, 0.05f, Pct));
        Add("Display", "fpsCounter", "Show frame rate", "A small counter at the top of the screen.", Tog(() => D.fpsCounter, v => D.fpsCounter = v, false));

        // ---- graphics
        var q = Add("Graphics", "quality", "Preset", "Medium is made for integrated graphics. It changes how things are drawn, never how the game is played.", Cho(() => (int)QualityTiers.Current, v => { KesarGameFlow.WithoutBatching(() => { GameSettings.QualityTier = v; ApplyGraphics(); }); ApplyFrame(); }, 1, () => new[] { T("Low"), T("Medium"), T("High") })); q.cost = "high";
        var rs = Add("Graphics", "renderScale", "Render resolution", "How sharply the world is drawn. Menus always stay sharp.", Cho(() => D.renderScale <= 0f ? 0 : Mathf.RoundToInt((D.renderScale - 0.6f) / 0.1f) + 1, v => { D.renderScale = v == 0 ? -1f : 0.5f + v * 0.1f; ApplyGraphics(); }, 0, () => new[] { T("From preset"), "60%", "70%", "80%", "90%", "100%" })); rs.cost = "high";
        var tx = Add("Graphics", "textures", "Textures", "Smaller textures use less memory.", Cho(() => D.textures + 1, v => { D.textures = v - 1; ApplyGraphics(); }, 0, () => new[] { T("From preset"), T("Full"), T("Half"), T("Quarter") })); tx.cost = "medium";
        var sh = Add("Graphics", "shadows", "Shadow distance", "How far from you things cast shadows.", Cho(() => Mathf.Max(0, Array.IndexOf(Shadows, D.shadowMetres)), v => { D.shadowMetres = Shadows[v]; ApplyGraphics(); }, 0, () => Array.ConvertAll(Shadows, m => m < 0 ? T("From preset") : m + " m"))); sh.cost = "medium";
        var an = Add("Graphics", "anisotropic", "Sharp ground textures", "Keeps roads and floors sharp at a low angle.", Cho(() => D.anisotropic + 1, v => { D.anisotropic = v - 1; if (v > 0) ApplyGraphics(); }, 0, () => new[] { T("From preset"), T("Off"), T("Where needed"), T("Everywhere") })); an.cost = "low";

        // ---- sound
        Add("Sound", "master", "Everything", "The level of all sound.", Sli(() => Levels.master, v => { Levels.master = v; SetLevels(); }, 1f, 0f, 1f, 0.05f, v => v <= 0f ? T("Muted") : Pct(v)));
        Add("Sound", "effects", "Effects", "Footsteps, doors, cars, and the interface.", Sli(() => Levels.effects, v => { Levels.effects = v; SetLevels(); }, 0.9f, 0f, 1f, 0.05f, v => v <= 0f ? T("Muted") : Pct(v)));
        Add("Sound", "ambience", "City", "The sound of the bazaar, the street, the river and rooms.", Sli(() => Levels.ambience, v => { Levels.ambience = v; SetLevels(); }, 0.75f, 0f, 1f, 0.05f, v => v <= 0f ? T("Muted") : Pct(v)));
        Add("Sound", "music", "Music level", "", Sli(() => Levels.music, v => { Levels.music = v; SetLevels(); }, 0.35f, 0f, 1f, 0.05f, v => v <= 0f ? T("Muted") : Pct(v)));
        Add("Sound", "musicOn", "Music", "", Tog(() => Levels.musicOn, v => { Levels.musicOn = v; SetLevels(); }, true));
        Add("Sound", "uiSounds", "Interface sounds", "The small sounds of moving through menus.", Tog(() => D.uiSounds, v => D.uiSounds = v, true));
        Add("Sound", "muteUnfocused", "Silent in the background", "No sound while another window is in front.", Tog(() => D.muteUnfocused, v => D.muteUnfocused = v, true));
        Add("Sound", "test", "Test sound", "Plays a coin sound at the effects level.", new KesarSetting { kind = KesarSetting.Kind.Action, act = () => { if (KesarScreens.Instance) KesarScreens.Instance.Cue("pay_coins"); } });

        // ---- keyboard and mouse
        Add("Keyboard & mouse", "look", "Look speed", "Mouse and touchpad.", Sli(() => D.look, v => D.look = v, 1f, 0.2f, 4f, 0.1f, v => v.ToString("0.0")));
        Add("Keyboard & mouse", "arrowLook", "Arrow key look speed", "Looking with the arrow keys, for playing on a touchpad.", Sli(() => D.arrowLook, v => D.arrowLook = v, 1f, 0.3f, 2.5f, 0.1f, v => v.ToString("0.0")));
        Add("Keyboard & mouse", "invertY", "Invert up and down", "", Tog(() => D.invertY, v => D.invertY = v, false));
        Add("Keyboard & mouse", "tapToWalkOn", "Tap forward twice to keep walking", "Tap backward to stop. Made for a touchpad, where a held key stops the pointer.", Tog(() => D.tapToWalkOn, v => D.tapToWalkOn = v, true));
        foreach (var k in KesarKeys.All)
        {
            var key = k; var s = Add("Keyboard & mouse", "key." + k.field, k.label, "", new KesarSetting { kind = KesarSetting.Kind.Key, get = () => (int)KesarKeys.Get(key.field), set = v => KesarKeys.Set(key.field, (KeyCode)Mathf.RoundToInt(v)), def = (int)k.def }); s.group = k.group;
        }

        // ---- camera
        Add("Camera", "fov", "Field of view", "How wide you see on foot.", Sli(() => D.fov, v => D.fov = v, 68f, 55f, 90f, 1f, v => $"{v:0} deg"));

        // ---- gameplay
        var day = Add("Gameplay", "day", "Length of a day", "Real minutes for one day in Kesar. The date and time stay as they are.", Cho(() => KesarClock.Instance ? Mathf.Max(0, Array.FindIndex(KesarClock.Presets, x => Math.Abs(x - KesarClock.Instance.DayMinutes) < 0.01)) : Mathf.Max(0, Array.IndexOf(KesarClock.Presets, KesarClock.DefaultMinutes)), v => { if (KesarClock.Instance) KesarClock.Instance.SetDayMinutes(KesarClock.Presets[v]); }, Mathf.Max(0, Array.IndexOf(KesarClock.Presets, KesarClock.DefaultMinutes)), () => Array.ConvertAll(KesarClock.Presets, m => KesarText.T("{0} min", m)))); day.unavailable = Host;
        var we = Add("Gameplay", "weather", "Weather (experimental)", "By the hour, or one kind of weather held.", new KesarSetting { kind = KesarSetting.Kind.Action, act = () => KesarWeather.Cycle(), show = _ => KesarWeather.DisplayName(KesarWeather.Selected) }); we.unavailable = Host;
        Add("Gameplay", "clock12", "Clock", "", Cho(() => D.clock12 ? 1 : 0, v => D.clock12 = v == 1, 0, () => new[] { T("24 hours"), T("12 hours") }));
        Add("Gameplay", "tips", "Tips while playing", "A short tip the first time something can be done.", Tog(() => D.tips, v => D.tips = v, true));
        Add("Gameplay", "tipsAgain", "Show all tips again", "", new KesarSetting { kind = KesarSetting.Kind.Action, act = () => D.tipsSeen.Clear(), show = _ => D.tipsSeen.Count == 0 ? T("None seen yet") : KesarText.T("{0} seen", D.tipsSeen.Count) });

        // ---- HUD
        Add("HUD", "hud", "Show the HUD", "Off, only prompts and messages stay.", Tog(() => D.hud, v => D.hud = v, true));
        Add("HUD", "hudScale", "HUD size", "", Sli(() => D.hudScale, v => D.hudScale = v, 1f, 0.7f, 1.4f, 0.05f, Pct));
        Add("HUD", "hudOpacity", "Panel opacity", "", Sli(() => D.hudOpacity, v => D.hudOpacity = v, 0.92f, 0.4f, 1f, 0.05f, Pct));
        Add("HUD", "mission", "Job card", "The tracked job at the top left.", Tog(() => D.mission, v => D.mission = v, true));
        Add("HUD", "marker", "Destination marker", "The marker and distance over the place to go.", Tog(() => D.marker, v => D.marker = v, true));
        Add("HUD", "clock", "Day and time", "", Tog(() => D.clock, v => D.clock = v, true));
        Add("HUD", "money", "Money", "", Tog(() => D.money, v => D.money = v, true));
        Add("HUD", "speed", "Speedometer", "While driving.", Tog(() => D.speed, v => D.speed = v, true));
        Add("HUD", "dashHint", "Dashboard key hint", "", Tog(() => D.dashHint, v => D.dashHint = v, true));
        Add("HUD", "crosshair", "Centre mark", "", Cho(() => D.crosshair, v => D.crosshair = v, 1, () => new[] { T("None"), T("Dot"), T("Cross") }));
        Add("HUD", "crosshairColour", "Centre mark colour", "", Cho(() => D.crosshairColour, v => D.crosshairColour = v, 0, () => new[] { T("Ivory"), T("Mint"), T("Black") }));
        Add("HUD", "crosshairSize", "Centre mark size", "", Sli(() => D.crosshairSize, v => D.crosshairSize = v, 1f, 0.5f, 3f, 0.25f, Pct));
        Add("HUD", "promptSize", "Prompt size", "The panel that says what you can do.", Sli(() => D.promptSize, v => D.promptSize = v, 1f, 0.8f, 1.6f, 0.1f, Pct));

        // ---- accessibility
        var ts = Add("Accessibility", "textSize", "Text size", "Longer text in every screen.", Cho(() => D.textSize, v => D.textSize = v, 1, () => new[] { T("Small"), T("Normal"), T("Large"), T("Largest") })); ts.restyle = true;
        var pf = Add("Accessibility", "plainFont", "Plain text font", "Smooth letters for small text; headings stay in the pixel font. Off: pixel letters everywhere.", Tog(() => D.plainFont, v => D.plainFont = v, true)); pf.restyle = true;
        var hc = Add("Accessibility", "contrast", "High contrast", "Brighter text and borders on darker panels.", Tog(() => D.contrast, v => D.contrast = v, false)); hc.restyle = true;
        Add("Accessibility", "reducedMotion", "Reduced motion", "No sliding, fading or flicker in the interface.", Tog(() => D.reducedMotion, v => D.reducedMotion = v, false));
        Add("Accessibility", "scramble", "Heading flicker", "The short scramble when a heading opens.", Tog(() => D.scramble, v => D.scramble = v, true));
        Add("Accessibility", "captionBack", "Caption background", "The panel behind spoken lines.", Sli(() => D.captionBack, v => D.captionBack = v, 0.85f, 0f, 1f, 0.05f, Pct));
        Add("Accessibility", "noticeSeconds", "Message time", "How long messages and captions stay.", Sli(() => D.noticeSeconds, v => D.noticeSeconds = v, 1f, 0.5f, 3f, 0.25f, v => v.ToString("0.0#") + "x"));

        // ---- language
        var la = Add("Language", "language", "Language", "More languages appear here when their translations are ready.", Cho(() => { var a = KesarText.Languages; for (int i = 0; i < a.Count; i++) if (a[i].code == D.language) return i; return 0; }, v => D.language = KesarText.Languages[v].code, 0, () => { var a = KesarText.Languages; var n = new string[a.Count]; for (int i = 0; i < n.Length; i++) n[i] = a[i].name; return n; })); la.restyle = true;
        return l;
    }
}

/// <summary>
/// The keys a player can change in Kesar. The walking and driving keys are fields of the player's own copy of <see cref="ControlSettings"/>
/// (Kesar's action profile, set by <see cref="KesarPlayer"/>); the interface keys belong to the interface. Only changed keys are kept. A key may
/// serve two actions only when they are never wanted together (walking and driving).
/// </summary>
public static class KesarKeys
{
    [Flags] public enum When { Walking = 1, Driving = 2, Both = 3 }
    public sealed class Def { public string field, label, group; public KeyCode def; public When when; }

    public const string Dashboard = "ui.dashboard", Mission = "ui.mission";

    static Def K(string field, string label, string group, KeyCode def, When when) => new Def { field = field, label = label, group = group, def = def, when = when };

    public static readonly Def[] All =
    {
        K("altForward", "Forward, accelerate", "Moving", KeyCode.W, When.Both), K("altBack", "Backward, brake and reverse", "Moving", KeyCode.S, When.Both),
        K("altLeft", "Left", "Moving", KeyCode.A, When.Both), K("altRight", "Right", "Moving", KeyCode.D, When.Both),
        K("sprintKey", "Run", "Moving", KeyCode.LeftShift, When.Walking), K("jump", "Jump, handbrake", "Moving", KeyCode.Space, When.Both), K("altCrouch", "Crouch", "Moving", KeyCode.C, When.Walking),
        K("lookUp", "Look up", "Looking", KeyCode.UpArrow, When.Both), K("lookDown", "Look down", "Looking", KeyCode.DownArrow, When.Both), K("lookLeft", "Look left", "Looking", KeyCode.LeftArrow, When.Both), K("lookRight", "Look right", "Looking", KeyCode.RightArrow, When.Both),
        K("interact", "Use, get in and out", "Hands", KeyCode.E, When.Both),
        K("horn", "Horn", "Driving", KeyCode.H, When.Driving), K("carView", "Change view", "Driving", KeyCode.C, When.Driving),
        K(Dashboard, "Dashboard", "Interface", KeyCode.Tab, When.Both), K(Mission, "Fold the job card", "Interface", KeyCode.J, When.Both),
    };

    public static Def Find(string field) => Array.Find(All, d => d.field == field);

    public static KeyCode Get(string field) { var k = KesarSettings.D.keys.Find(x => x.field == field); return k != null ? (KeyCode)k.key : Find(field)?.def ?? KeyCode.None; }

    public static void Set(string field, KeyCode key)
    {
        var d = Find(field); if (d == null) return; KesarSettings.D.keys.RemoveAll(x => x.field == field);
        if (key != d.def) KesarSettings.D.keys.Add(new KesarSettings.KeyChoice { field = field, key = (int)key });
    }

    /// <summary>The other action that already has this key and can be wanted at the same time, or null.</summary>
    public static Def Clash(string field, KeyCode key)
    {
        if (key == KeyCode.None) return null; var me = Find(field);
        foreach (var d in All) if (d != me && Get(d.field) == key && (d.when & me.when) != 0) return d;
        return null;
    }

    /// <summary>Keys the interface keeps for itself: Escape always closes, so nothing can lock a player out.</summary>
    public static bool Reserved(KeyCode k) => k == KeyCode.Escape || k == KeyCode.Return || k == KeyCode.KeypadEnter;

    public static void Apply(ControlSettings c)
    {
        if (!c) return;
        foreach (var d in All) { if (d.field.StartsWith("ui.")) continue; var f = typeof(ControlSettings).GetField(d.field); if (f != null) f.SetValue(c, Get(d.field)); }
        c.Revision++; GameInput.Bind(c);
    }

    public static string Label(string field) => InputPrompts.KeyText(Get(field));
}
