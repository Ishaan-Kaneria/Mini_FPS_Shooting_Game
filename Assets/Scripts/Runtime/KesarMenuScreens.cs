using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The menu's pictures. A real picture of Kesar is used when there is one (Resources/KesarUI/Art, or a KesarArt folder beside the player for a
/// preview build); else Kesar's roofs drawn here, pixel by pixel, in the interface's own colours: small, original, and never a missing picture.
/// </summary>
public static class KesarArt
{
    static readonly Dictionary<string, Texture2D> _made = new Dictionary<string, Texture2D>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => _made.Clear();

    public static Texture2D Get(string name)
    {
        if (_made.TryGetValue(name, out var t) && t) return t; t = Resources.Load<Texture2D>("KesarUI/Art/" + name);
        if (!t && !Application.isEditor)
            try
            {
                var f = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", "KesarArt", name + ".jpg");
                if (File.Exists(f)) { t = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Kesar art " + name, wrapMode = TextureWrapMode.Clamp }; if (!t.LoadImage(File.ReadAllBytes(f), true)) { UnityEngine.Object.Destroy(t); t = null; } }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { t = null; }
        return _made[name] = t ? t : Roofs(name == "story" ? 7 : name == "freeroam" ? 23 : 41, name);
    }

    /// <summary>The world was entered: the menu's pictures are not kept in memory.</summary>
    public static void Forget() { foreach (var t in _made.Values) if (t && !string.IsNullOrEmpty(t.name) && t.name.StartsWith("Kesar art")) UnityEngine.Object.Destroy(t); _made.Clear(); }

    static Texture2D Roofs(int seed, string name)
    {
        const int W = 384, H = 216; var px = new Color32[W * H]; var r = new System.Random(seed); bool night = name == "story", day = name == "freeroam";
        Color top = night ? new Color(0.03f, 0.05f, 0.12f) : day ? new Color(0.16f, 0.24f, 0.42f) : new Color(0.04f, 0.07f, 0.15f), low = night ? new Color(0.36f, 0.24f, 0.50f) : day ? new Color(0.89f, 0.62f, 0.42f) : new Color(0.10f, 0.16f, 0.30f);
        int[] dither = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float k = Mathf.Clamp01((y - 50) / (float)(H - 50)); float q = Mathf.Floor(k * 12f + dither[(y & 3) * 4 + (x & 3)] / 16f) / 12f; px[y * W + x] = Color.Lerp(low, top, q); }
        void P(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }
        void Fill(int x, int y, int w, int h, Color32 c) { for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) P(i, j, c); }
        if (!day) for (int i = 0; i < 130; i++) { byte b = (byte)r.Next(110, 230); P(r.Next(W), r.Next(100, H), new Color32(b, b, (byte)Mathf.Min(255, b + 20), 255)); }
        int mx = day ? 250 : 290, my = day ? 120 : 165, mr = day ? 20 : 12; for (int j = -mr; j <= mr; j++) for (int i = -mr; i <= mr; i++) if (i * i + j * j <= mr * mr) P(mx + i, my + j, day ? new Color32(255, 226, 170, 255) : new Color32(243, 235, 216, 255));
        for (int layer = 0; layer < 4; layer++)
        {
            float t = layer / 3f; Color32 wall = Color.Lerp(Color.Lerp(low, top, 0.35f), new Color(0.043f, 0.07f, 0.157f), 0.35f + 0.65f * t), lip = Color.Lerp(wall, low, 0.35f - 0.1f * layer); int ground = 96 - layer * 26, x = -r.Next(14);
            while (x < W)
            {
                int w = r.Next(18, 40) + layer * 6, h = ground + r.Next(-6, 22); Fill(x, 0, w, h, wall); Fill(x, h - 1, w, 1, lip); int kind = r.Next(10);
                if (kind < 2) { int d = w / 3; for (int j = 0; j <= d; j++) { int half = (int)Mathf.Sqrt(d * d - j * j); Fill(x + w / 2 - half, h + j, half * 2, 1, wall); } Fill(x + w / 2, h + d, 1, 7, wall); }        // a dome
                else if (kind == 2) { for (int j = 0; j < 34; j++) { int half = Mathf.Max(0, (int)((1f - Mathf.Pow(j / 34f, 1.7f)) * w * 0.32f)); Fill(x + w / 2 - half, h + j, half * 2 + 1, 1, wall); } P(x + w / 2, h + 35, lip); Fill(x + w / 2 + 1, h + 37, 5, 3, new Color32(242, 140, 61, 255)); }   // a temple tower and its flag
                else if (kind == 3) { Fill(x + 4, h, 2, 6, wall); Fill(x + 12, h, 2, 6, wall); Fill(x + 2, h + 6, 14, 8, wall); }     // a water tank
                else if (kind < 6) for (int i = x; i < x + w; i += 5) Fill(i, h, 3, 3, wall);      // a parapet
                else if (kind == 6) { Fill(x + w / 2, h, 1, 13, wall); Fill(x + w / 2 - 3, h + 11, 7, 1, wall); Fill(x + w / 2 - 2, h + 8, 5, 1, wall); }  // an aerial
                for (int wy = h - 9; wy > 4; wy -= 11) for (int wx = x + 4; wx < x + w - 5; wx += 8) { int lit = r.Next(100); if (lit < (day ? 6 : 24)) Fill(wx, wy, 3, 4, lit < 3 ? new Color32(62, 230, 160, 255) : new Color32(242, 179, 61, 255)); else if (lit < 60) Fill(wx, wy, 3, 4, lip); }
                x += w + (r.Next(4) == 0 ? r.Next(3, 9) : 0);
            }
        }
        if (!day) for (int i = 0; i < 9; i++) { int kx = r.Next(20, W - 20), ky = r.Next(130, H - 20); for (int j = 0; j < 3; j++) { Fill(kx - j, ky + j - 2, j * 2 + 1, 1, new Color32(62, 230, 160, 200)); Fill(kx - j, ky - j + 2, j * 2 + 1, 1, new Color32(62, 230, 160, 200)); } }      // kites
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Kesar art " + name }; tex.SetPixels32(px); tex.Apply(false, true); return tex;
    }
}

/// <summary>The name, once, at the start: 2.4 s, any key ends it, still with reduced motion.</summary>
public sealed class KesarSplash : KesarScreen
{
    float _k; RectTransform _line; bool _cued;
    public override void Build(RectTransform r)
    {
        var b = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(b.rectTransform, 0, 0, 1, 1); b.raycastTarget = true; KesarUI.Grid(b.rectTransform, 48);
        var t = KesarUI.Heading(b.rectTransform, "KESAR", ""); t.fontSize = 150; t.alignment = TextAlignmentOptions.Center; KesarUI.Pin(t.rectTransform, 0.5f, 0.5f, 0, 24, 1400, 200);
        var l = KesarUI.Box(b.rectTransform, "Line", KesarUI.Mint, KesarUI.Mint); l.borderPixels = 0; _line = KesarUI.Pin(l.rectTransform, 0.5f, 0.5f, 0, -80, 0, 6);
        var s = KesarUI.Text(b.rectTransform, "Skip", KesarText.T("Press any key"), KesarUI.Role.Small); s.alignment = TextAlignmentOptions.Center; KesarUI.Pin(s.rectTransform, 0.5f, 0, 0, 60, 600, 40);
    }
    public override void Tick()
    {
        // counted in shown frames: the first frame of the program can take seconds, and the name was over before it was seen (2026-12-27)
        _k += Mathf.Min(Time.unscaledDeltaTime, 0.05f); float k = _k; if (!_cued && k > 0.1f) { _cued = true; Ui.Cue("job_new", 0.7f); }
        _line.sizeDelta = new Vector2(KesarSettings.D.reducedMotion ? 620f : 620f * Mathf.SmoothStep(0, 1, k / 0.9f), 6f);
        var kb = UnityEngine.InputSystem.Keyboard.current; var m = UnityEngine.InputSystem.Mouse.current;
        if (k > 2.4f || k > 0.25f && (kb != null && kb.anyKey.wasPressedThisFrame || m != null && m.leftButton.wasPressedThisFrame || GameInput.UISubmit.WasPressedThisFrame())) Close();
    }
    public override bool Back() { Close(); return true; }
}

/// <summary>The menu: two ways to play side by side, and the smaller things under them. Free Roam opens its own page: Continue, New Game, Load Game.</summary>
public sealed class KesarMenuScreen : KesarScreen
{
    enum Page { Main, FreeRoam, Saves } Page _page; KesarSaveInfo _save;

    public override void Build(RectTransform r)
    {
        _save ??= KesarSaveInfo.Read(); var back = KesarUI.Picture(r, "Kesar", KesarArt.Get("menu")); back.color = new Color(0.62f, 0.66f, 0.8f, 1f); KesarUI.Shade(r, false, 0.95f);
        var bar = KesarUI.Rect(r, "Top"); KesarUI.At(bar, 0, 1, 1, 1, 80, -150, 80, 36); var t = KesarUI.Heading(bar, "KESAR", _page == Page.Main ? "" : _page == Page.FreeRoam ? KesarText.T("Free Roam") : KesarText.T("Saved game")); t.fontSize = 64; KesarUI.At(t.rectTransform, 0, 0, 1, 1); t.alignment = TextAlignmentOptions.Left;
        var v = KesarUI.Text(bar, "Version", KesarText.T("Prototype {0}", Application.version), KesarUI.Role.Small); v.alignment = TextAlignmentOptions.Right; KesarUI.At(v.rectTransform, 0, 0, 1, 1);
        if (_page == Page.Main) Main(r); else if (_page == Page.FreeRoam) FreeRoam(r); else Saves(r);
        var hints = KesarUI.Hints(r, ("Arrows", KesarText.T("Move")), (KesarUI.Touch ? "" : InputPrompts.Confirm, KesarText.T("Choose")), (_page == Page.Main ? "" : InputPrompts.Back, KesarText.T("Back"))); KesarUI.At(hints, 0, 0, 1, 0, 80, 26, 80, -70);
    }

    void Go(Page p) { _page = p; Rebuild(); }
    public override bool Back() { if (_page == Page.Main) { Quit(); return true; } KesarScreens.Sfx(UISfx.Sound.Back); Go(_page == Page.Saves ? Page.FreeRoam : Page.Main); return true; }
    void Quit() => Ui.Ask(KesarText.T("Leave Kesar?"), KesarText.T("The game closes. Your saved game is kept."), KesarText.T("Exit"), () => KesarGameFlow.Instance.Quit(), KesarText.T("Stay"));

    Button Mode(RectTransform row, string name, string art, string title, string tag, string body, Action go)
    {
        var face = KesarUI.Box(row, name, KesarUI.Panel, KesarUI.Line); face.raycastTarget = true; UIKit.Size(face, flexWidth: 1, flexHeight: 1); var b = face.gameObject.AddComponent<Button>(); b.targetGraphic = face; b.transition = Selectable.Transition.None; b.interactable = go != null; face.gameObject.AddComponent<KesarSelect>();
        var clip = KesarUI.Rect(face.rectTransform, "Picture"); KesarUI.At(clip, 0, 0, 1, 1, 5, 5, 5, 5); var im = KesarUI.Picture(clip, "Art", KesarArt.Get(art)); if (go == null) im.color = new Color(0.85f, 0.88f, 1f, 1f); KesarUI.Shade(clip, false, 1f);
        var words = KesarUI.Rect(face.rectTransform, "Words"); KesarUI.At(words, 0, 0, 1, 0, 40, 34, 40, -260); UIKit.Column(words, 10f, null, TextAnchor.LowerLeft);
        var th = KesarUI.Text(words, "Title", title, KesarUI.Role.Title, go != null ? KesarUI.Ivory : KesarUI.Muted); th.fontSize = 54; KesarUI.Text(words, "Body", body, KesarUI.Role.Body, KesarUI.Ivory);
        var state = KesarUI.Rect(words, "State"); UIKit.Row(state, 12f); if (go == null) KesarUI.Sprite(state, "Lock", KesarSprites.Get("lock"), 30); KesarUI.Text(state, "Tag", tag, KesarUI.Role.Body, go != null ? KesarUI.Mint : KesarUI.Muted); KesarUI.Corners(face.rectTransform, go != null ? KesarUI.Mint : KesarUI.Quiet, 26, 5);
        if (go != null) b.onClick.AddListener(() => go()); return b;
    }

    void Main(RectTransform r)
    {
        var row = KesarUI.Rect(r, "Modes"); KesarUI.At(row, 0, 0, 1, 1, 80, 200, 80, 165); var h = UIKit.Row(row, 36f); h.childForceExpandHeight = true;
        Mode(row, "Main Story", "story", KesarText.T("MAIN STORY"), KesarText.T("Coming Soon"), KesarText.T("The story of Kesar is being written."), null);
        first = Mode(row, "Free Roam", "freeroam", KesarText.T("FREE ROAM"), _save.CanContinue ? KesarText.T("Continue or start a new game") : KesarText.T("Start your first day"), KesarText.T("Live a working day in the old city. Walk it, drive it, deliver to its houses."), () => { KesarScreens.Sfx(UISfx.Sound.Open); Go(Page.FreeRoam); }).gameObject;
        var low = KesarUI.Rect(r, "More"); KesarUI.At(low, 0, 0, 1, 0, 80, 106, 80, -172); var lr = UIKit.Row(low, 14f); lr.childForceExpandHeight = true;
        void More(string icon, string word, string tag, Action a) { var b = KesarUI.NavRow(low, word, icon, KesarText.T(word), "", a, false, 60); var f = b.GetComponent<FlatRect>(); var p = KesarUI.Panel; p.a = 0.9f; f.color = p; UIKit.Size(f, flexWidth: word.Length + tag.Length + 6); if (tag != "") f.transform.Find("Caption").GetComponent<TextMeshProUGUI>().text += $"  <color={KesarUI.Hex(KesarUI.Muted)}><size=80%>{tag}</size></color>"; }
        More("gear", "Settings", "", () => Ui.Open(new KesarSettingsScreen())); More("book", "How to Play", "", () => Ui.Open(new KesarGuideScreen())); More("trophy", "Achievements", "", () => Ui.Open(new KesarAchievementsScreen())); More("people", "Multiplayer", KesarText.T("Coming Soon"), null); More("info", "About", "", () => Ui.Open(new KesarAboutScreen())); More("exit", "Exit", "", Quit);
    }

    static void Facts(RectTransform c, KesarSaveInfo s)
    {
        KesarUI.Pair(c, KesarText.T("Place"), s.place == "" ? KesarText.T("Home, Desai ni Pol") : s.place); KesarUI.Pair(c, KesarText.T("Day and time"), KesarText.DayAndTime(s.GameDay)); KesarUI.Pair(c, KesarText.T("Money"), KesarText.Money(s.Balance));
        KesarUI.Pair(c, KesarText.T("Current job"), s.mission == "" ? KesarText.T("None") : KesarText.T(s.mission)); KesarUI.Pair(c, KesarText.T("Time played"), KesarText.Played(s.Played)); if (s.written != null) KesarUI.Pair(c, KesarText.T("Last played"), s.written.Value.ToString("d MMM yyyy, HH:mm"));
    }

    void FreeRoam(RectTransform r)
    {
        var left = KesarUI.Card(r, "Choices", null, null, 10); KesarUI.At(left, 0, 0, 0.42f, 1, 80, 110, 0, 175);
        var cont = _save.CanContinue ? KesarUI.NavRow(left, "Continue", "play", KesarText.T("Continue"), "", () => KesarGameFlow.Instance.Continue(), false, 84) : null;
        var fresh = KesarUI.NavRow(left, "New Game", "house", KesarText.T("New Game"), "", NewGame, false, 84); var load = KesarUI.NavRow(left, "Load Game", "folder", KesarText.T("Load Game"), _save.Exists ? "" : KesarText.T("Nothing saved yet"), _save.Exists ? () => Go(Page.Saves) : (Action)null, false, 84); KesarUI.NavRow(left, "Back", "exit", KesarText.T("Back"), "", () => Go(Page.Main), false, 84);
        first = (cont ? cont : fresh).gameObject;
        var right = KesarUI.Card(r, "Save", _save.CanContinue ? "disk" : "house", _save.CanContinue ? KesarText.T("Your saved game") : KesarText.T("Your first day"), 14); KesarUI.At(right, 0.42f, 0, 1, 1, 30, 110, 80, 175);
        if (_save.CanContinue) { Facts(right, _save); KesarUI.Rule(right); KesarUI.Text(right, "State", _save.State, KesarUI.Role.Body, _save.found == SaveV2.Found.Whole ? KesarUI.Mint : KesarUI.Amber); }
        else
        {
            if (_save.Exists || _save.error != "") KesarUI.Text(right, "State", _save.error != "" ? _save.error : _save.State, KesarUI.Role.Body, KesarUI.Amber);
            KesarUI.Text(right, "Words", KesarText.T("You wake at home in Desai ni Pol at 08:00 on day 1. Patel-bhai at the kirana in Manek Bazaar needs a delivery helper."), KesarUI.Role.Body); KesarUI.Text(right, "Saving", KesarText.T("The game saves by itself every minute, when you pause and when you leave."), KesarUI.Role.Small);
        }
    }

    void NewGame()
    {
        string where = KesarText.T("Free Roam. You start at home in Desai ni Pol, day 1, 08:00.");
        void Go() { if (!KesarGameFlow.Instance.NewGame()) Ui.Ask(KesarText.T("Nothing was changed"), KesarText.T("Your old game could not be moved to the backups, so no new game was started."), null, null, KesarText.T("Back")); }
        if (!_save.Exists) { Ui.Ask(KesarText.T("Start a new game?"), where, KesarText.T("Start"), Go, KesarText.T("Not now")); return; }
        Ui.Ask(KesarText.T("Start again from day 1?"), where + "\n\n" + (_save.CanContinue ? KesarText.T("Kesar keeps one game at a time. The game you have now ({0}, {1}) is moved to the backups folder first. It is not deleted, but this menu cannot open it again.", KesarText.DayAndTime(_save.GameDay), KesarText.Money(_save.Balance)) : KesarText.T("The files of the damaged save are moved to the backups folder first.")), KesarText.T("Start a new game"), Go, KesarText.T("Keep my game"), null, true);
    }

    void Saves(RectTransform r)
    {
        var c = KesarUI.Card(r, "Save", "disk", KesarText.T("Kesar, Free Roam"), 14); KesarUI.At(c, 0.18f, 0, 0.82f, 1, 0, 110, 0, 175);
        if (_save.world != null) Facts(c, _save); KesarUI.Rule(c); KesarUI.Pair(c, KesarText.T("State of the save"), "", null); KesarUI.Text(c, "State", _save.error != "" ? _save.error : _save.State, KesarUI.Role.Body, _save.found == SaveV2.Found.Whole ? KesarUI.Mint : KesarUI.Amber);
        KesarUI.Text(c, "Backups", _save.backups == 0 ? KesarText.T("No older games are kept.") : KesarText.T("{0} older games are kept in the backups folder. Opening one from here is not built yet.", _save.backups), KesarUI.Role.Small); KesarUI.Gap(c);
        if (_save.CanContinue) first = KesarUI.Button(c, "Load", KesarText.T("Load this game"), () => KesarGameFlow.Instance.Continue(), true).gameObject; var b = KesarUI.Button(c, "Back", KesarText.T("Back"), () => Go(Page.FreeRoam)); if (!first) first = b.gameObject;
    }
}

/// <summary>While the world comes: the steps as they are really done, and a line of advice. No invented percentage.</summary>
public sealed class KesarLoadingScreen : KesarScreen
{
    public bool leaving; TextMeshProUGUI[] _steps; KesarBar _bar; KesarGameFlow.Step _was = (KesarGameFlow.Step)(-1); int _tiles = -1;
    static readonly string[] Tips = { "Tap forward twice to keep walking. Tap backward to stop.", "The pin shows where the job is. Its number is the way on foot, not through walls.", "The game saves by itself every minute, and when you pause.", "The arrow keys look around too, for playing on a touchpad.", "Most doors in the old city open. Some are locked." };

    public override void Build(RectTransform r)
    {
        var b = KesarUI.Box(r, "Ink", KesarUI.Ink, KesarUI.Ink); KesarUI.At(b.rectTransform, 0, 0, 1, 1); b.raycastTarget = true; KesarUI.Grid(b.rectTransform, 48); var c = KesarUI.Rect(b.rectTransform, "Middle"); KesarUI.At(c, 0.5f, 0.5f, 0.5f, 0.5f, -430, -230, -430, -230); UIKit.Column(c, 18f);
        KesarUI.Heading(c, leaving ? KesarText.T("LEAVING") : KesarText.T("ENTERING"), "KESAR"); if (leaving) { KesarUI.Text(c, "Saved", KesarText.T("Your game is saved. Closing the city."), KesarUI.Role.Body); return; }
        _bar = KesarUI.Bar(c, "Progress", KesarUI.Mint, 22); _bar.Set(0); _steps = new[] { "Opening the city", "Loading the streets around you", "Putting you where you left off" }.Select(s => KesarUI.Text(c, "Step", KesarText.T(s), KesarUI.Role.Body, KesarUI.Muted)).ToArray(); KesarUI.Rule(c);
        KesarUI.Text(c, "Tip", KesarText.T(Tips[(int)(Time.realtimeSinceStartup * 7f) % Tips.Length]), KesarUI.Role.Body);
    }

    public override void Tick()
    {
        var f = KesarGameFlow.Instance; if (leaving || !f || _steps == null) return; int at = f.At switch { KesarGameFlow.Step.Streets => 1, KesarGameFlow.Step.Placing => 2, KesarGameFlow.Step.Ready => 3, _ => 0 };
        if (f.At != _was)
        {
            _was = f.At; if (f.At == KesarGameFlow.Step.Failed) { KesarUI.Clear(Root); var c = KesarUI.Card(Root, "Failed", "warning", KesarText.T("Kesar did not load")); KesarUI.At(c, 0.25f, 0.3f, 0.75f, 0.7f); KesarUI.Text(c, "Why", KesarText.T("The city did not open in two minutes. Your saved game was not changed. Close the game and start it again."), KesarUI.Role.Body); KesarUI.Gap(c); first = KesarUI.Button(c, "Close", KesarText.T("Close the game"), () => Application.Quit(), true).gameObject; Ui.Focus(first); _steps = null; return; }
            for (int i = 0; i < _steps.Length; i++) _steps[i].color = i < at ? KesarUI.Mint : i == at ? KesarUI.Ivory : KesarUI.Muted;
        }
        _bar.Set((at + (at == 0 ? f.SceneProgress : 0f)) / 3f);
        if (at == 1 && WorldStreamer.Instance) { int n = WorldStreamer.Instance.LoadedTiles.Count(); if (n != _tiles) { _tiles = n; _steps[1].text = n == 0 ? KesarText.T("Loading the streets around you") : KesarText.T("Loading the streets around you: {0} parts ready", n); } }
    }
    public override bool Back() => true;
}

/// <summary>Esc: the clock stops (TIME-005), the game is saved, and this short list.</summary>
public sealed class KesarPauseScreen : KesarScreen
{
    TextMeshProUGUI _state; string _said;
    public override bool StopsClock => true;

    public override void Build(RectTransform r)
    {
        var dim = KesarUI.Ink; dim.a = 0.8f; var b = KesarUI.Box(r, "Dim", dim, dim); KesarUI.At(b.rectTransform, 0, 0, 1, 1); b.raycastTarget = true;
        var left = KesarUI.Card(r, "Menu", null, null, 4); KesarUI.At(left, 0, 0, 0, 1, 80, 80, -620, 80); var t = KesarUI.Heading(left, "KESAR", KesarText.T("PAUSED"), KesarUI.Role.Title); t.fontSize = 42; KesarUI.Gap(left, 6);
        first = Row("Resume", "play", Close); Row("Dashboard", "list", () => Ui.Open(new KesarDash())); Row("Map", "map", () => Ui.Open(new KesarDash("map"))); Row("Jobs", "bag", () => Ui.Open(new KesarDash("jobs"))); Row("Inventory", "box", () => Ui.Open(new KesarDash("inventory")));
        Row("How to Play", "book", () => Ui.Open(new KesarGuideScreen())); Row("Settings", "gear", () => Ui.Open(new KesarSettingsScreen())); Row("Start again from home", "house", Home); Row("Return to main menu", "screen", Menu); Row("Quit to desktop", "exit", Quit);
        GameObject Row(string w, string icon, Action a) => KesarUI.NavRow(left, w, icon, KesarText.T(w), "", a, false, 62).gameObject;

        var c = KesarUI.Card(r, "Now", "clock", KesarText.T("Right now"), 12); KesarUI.Pin(c, 1, 1, -80, -80, 760); KesarUI.Fit(c, false, true); var at = WorldStreamer.ToTrue(Ui.Player.transform.position); KesarUI.Pair(c, KesarText.T("Place"), KesarSaveInfo.PlaceName(new Vector2(at.x, at.z)));
        if (KesarClock.Instance) KesarUI.Pair(c, KesarText.T("Day and time"), KesarText.DayAndTime(KesarClock.Instance.GameDay)); KesarUI.Pair(c, KesarText.T("Money"), KesarText.Money(KesarCredits.Balance)); string title = "", line = ""; if (KesarJobs.Instance) KesarJobs.Instance.Objective(out title, out line); KesarUI.Pair(c, KesarText.T("Current job"), title == "" ? KesarText.T("None") : KesarText.T(title)); if (line != "") KesarUI.Text(c, "Line", KesarText.T(line), KesarUI.Role.Small);
        KesarUI.Rule(c); _state = KesarUI.Text(c, "Saving", " ", KesarUI.Role.Body); _said = null;
        var hints = KesarUI.Hints(r, ("Arrows", KesarText.T("Move")), (InputPrompts.Confirm, KesarText.T("Choose")), (InputPrompts.Back, KesarText.T("Resume"))); KesarUI.At(hints, 0, 0, 1, 0, 80, 20, 80, -64);
    }

    public override void Tick()
    {
        var s = KesarSave.Instance; string now = !s ? KesarText.T("Not saving in this run") : s.Writing ? KesarText.T("Saving") : KesarText.T(s.Status); if (now == _said) return; _said = now; _state.text = now;
        _state.color = !s || s.Writing ? KesarUI.Muted : now.StartsWith("Could not") || now.Contains("newer") ? KesarUI.Alarm : now == "Saved" ? KesarUI.Mint : KesarUI.Muted;
    }

    void Home() => Ui.Ask(KesarText.T("Start again from home?"), KesarText.T("Day 1 starts again at 08:00, with your first job and no money earned. The game you have now is moved whole to the backups folder first; it cannot be opened again from here."), KesarText.T("Start again"), () => { Close(); if (KesarSave.Instance && KesarSave.Instance.StartFromHome()) KesarScreens.Say(KesarNotice.Kind.Save, "", KesarText.T("You are at home again. Your old game is in the backups folder."), 8f); }, KesarText.T("Keep playing"), null, true);
    void Menu() => Ui.Ask(KesarText.T("Return to the main menu?"), KesarText.T("The game is saved first."), KesarText.T("Save and leave"), () => KesarGameFlow.Instance.ToMenu(() => Ui.Ask(KesarText.T("The game could not be saved"), KesarText.T("If you leave now, what you did since the last save is lost."), KesarText.T("Leave without saving"), () => KesarGameFlow.Instance.ToMenu(null, true), KesarText.T("Stay"), null, true)), KesarText.T("Stay"));
    void Quit() => Ui.Ask(KesarText.T("Quit to the desktop?"), KesarText.T("The game is saved first."), KesarText.T("Save and quit"), () => KesarGameFlow.Instance.Quit(), KesarText.T("Stay"));
}

/// <summary>The end of the first day's work, once: what was done, from the job system's own record.</summary>
public sealed class KesarEndingScreen : KesarScreen
{
    public override bool Covers => false;
    public override void Build(RectTransform r)
    {
        var dim = KesarUI.Ink; dim.a = 0.7f; var b0 = KesarUI.Box(r, "Dim", dim, dim); KesarUI.At(b0.rectTransform, 0, 0, 1, 1); b0.raycastTarget = true; var j = KesarJobs.Instance; var e = j.D.ending; var c = KesarUI.Card(r, "Ending", null, null, 14); KesarUI.Pin(c, 0.5f, 0.5f, 0, 0, 860); KesarUI.Fit(c, false, true); KesarUI.Corners(c, KesarUI.Mint);
        var w = (e?.screen_title ?? "Day done").Split(' '); KesarUI.Heading(c, w[0], string.Join(" ", w.Skip(1))); KesarUI.Text(c, "Body", KesarText.T(e?.screen_body ?? ""), KesarUI.Role.Body);
        KesarUI.Pair(c, KesarText.T("Deliveries"), j.State.done.Count.ToString()); KesarUI.Pair(c, KesarText.T("Earned"), KesarText.Money(j.Earned)); KesarUI.Pair(c, KesarText.T("Money"), KesarText.Money(KesarCredits.Balance)); KesarUI.Pair(c, KesarText.T("Time played"), KesarText.Played(j.State.playedSeconds));
        first = KesarUI.Button(c, "Walk", KesarText.T("Keep walking"), Close, true).gameObject; KesarUI.Button(c, "Menu", KesarText.T("Return to main menu"), () => { Close(); KesarGameFlow.Instance.ToMenu(null); });
    }
    public override void Closed() { if (KesarJobs.Instance) KesarJobs.Instance.CloseEnding(); }
}
