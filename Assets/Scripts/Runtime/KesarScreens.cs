using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>One screen of the Kesar interface. It builds itself into a full-screen box, and the <see cref="KesarScreens"/> owns when it is open.</summary>
public abstract class KesarScreen
{
    public RectTransform Root { get; internal set; }
    internal GameObject LastFocus;     // the control that had the focus when another screen opened over this one
    protected KesarScreens Ui => KesarScreens.Instance;
    /// <summary>The world clock stops too (only the Esc pause: TIME-005).</summary>
    public virtual bool StopsClock => false;
    /// <summary>Hides the HUD and covers everything (menus); false for a box over the picture.</summary>
    public virtual bool Covers => true;
    public abstract void Build(RectTransform r);
    public virtual void Tick() { }
    /// <summary>Esc or B. True if this screen dealt with it itself; else it closes.</summary>
    public virtual bool Back() => false;
    public virtual void Closed() { }
    protected GameObject first;
    public GameObject First => first;
    public void Close() => Ui.Close(this);
    /// <summary>Builds the screen again (a setting changed the look, or its facts changed).</summary>
    public void Rebuild() { if (!Root) return; first = null; LastFocus = null; KesarUI.Clear(Root); Build(Root); Ui.Focus(first); }
}

/// <summary>
/// The Kesar interface's one owner, alive from the start to the end of the program, across the menu and the world: the open screens in order, who
/// has the keys, the pointer, the Esc and dashboard keys, and the messages. Every screen goes through <see cref="Open"/> and <see cref="Close"/>;
/// what that means for the world is asked of <see cref="KesarPlayer"/> (<see cref="KesarPlayer.Pause"/>, <see cref="KesarPlayer.Hold"/>), which decides.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class KesarScreens : MonoBehaviour
{
    public static KesarScreens Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; _shown = true; }
    static bool _shown = true;
    /// <summary>The whole interface on or off (the review pictures).</summary>
    public static bool Shown { get => _shown; set { _shown = value; if (Instance) Instance.ApplyShown(); } }

    public readonly KesarScreenStack<KesarScreen> Stack = new KesarScreenStack<KesarScreen>();
    public readonly KesarNoticeQueue Notices = new KesarNoticeQueue();
    public KesarPlayer Player { get; private set; }
    public KesarHud Hud { get; private set; }
    /// <summary>In the world and playing or paused (not the menu, not loading).</summary>
    public bool InWorld => Player && !Busy;
    /// <summary>Loading or leaving: no key opens anything.</summary>
    public bool Busy
    {
        get => _busy;
        set
        {
            _busy = value; Notices.Held = value;
            // over the black arrival cover (KesarPeople, 30000), which is up exactly while the world loads and hid the loading screen (2026-12-27)
            if (_screenCanvas) _screenCanvas.sortingOrder = value ? 31000 : 60; if (_noticeCanvas) _noticeCanvas.enabled = _shown && !value;
        }
    }
    bool _busy;

    RectTransform _screens, _notices; Canvas _screenCanvas, _noticeCanvas; int _noticeSeen = -1, _changedFrame = -1; float _quietUntil; AudioSource _voice; bool _heldNow, _pausedNow;
    readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

    public static KesarScreens Create()
    {
        if (Instance) return Instance; KesarSettings.Load();
        var go = new GameObject("Kesar interface"); DontDestroyOnLoad(go); return go.AddComponent<KesarScreens>();
    }

    void Awake()
    {
        Instance = this;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); es.transform.SetParent(transform, false);
        _screens = Layer("Kesar screens", 60, out _screenCanvas); _notices = Layer("Kesar messages", 70, out _noticeCanvas);
        _voice = gameObject.AddComponent<AudioSource>(); _voice.playOnAwake = false; _voice.spatialBlend = 0f; _voice.ignoreListenerPause = true;
        Hud = gameObject.AddComponent<KesarHud>();
        KesarPlayer.Started += OnPlayer; KesarSettings.Changed += OnSetting; ApplyShown();
    }

    void OnDestroy() { KesarPlayer.Started -= OnPlayer; KesarSettings.Changed -= OnSetting; if (Instance == this) Instance = null; }

    RectTransform Layer(string n, int order, out Canvas c)
    {
        var r = KesarUI.Canvas(transform, n, order); c = r.GetComponent<Canvas>(); return r;
    }

    void ApplyShown() { if (_screenCanvas) _screenCanvas.enabled = _shown; if (_noticeCanvas) _noticeCanvas.enabled = _shown && !_busy; if (Hud) Hud.Refresh(); }

    void OnPlayer(KesarPlayer p)
    {
        Player = p; _heldNow = _pausedNow = false; p.Toasted += (s, sec) => Say(KesarNotice.Kind.Info, "", s, sec, "toast"); KesarSettings.ApplyTo(p); Hud.Attach(p); Sync();
    }

    void OnSetting(string id)
    {
        KesarSettings.ApplyTo(Player); var size = new Vector2(1920, 1080) / Mathf.Clamp(KesarUI.UiScale, 0.7f, 1.4f);
        foreach (var c in GetComponentsInChildren<CanvasScaler>(true)) if (c.transform.parent == transform) c.referenceResolution = size;
        if (Hud) Hud.Refresh();
    }

    // ---------------------------------------------------------------- screens

    public void Open(KesarScreen s)
    {
        if (Stack.Top != null) { var es = EventSystem.current; var now = es ? es.currentSelectedGameObject : null; Stack.Top.LastFocus = now && now.transform.IsChildOf(Stack.Top.Root) ? now : null; }
        s.Root = KesarUI.Rect(_screens, s.GetType().Name); KesarUI.At(s.Root, 0, 0, 1, 1); s.Root.gameObject.AddComponent<CanvasGroup>();
        Stack.Push(s); s.Build(s.Root); _changedFrame = Time.frameCount; Sync(); Focus(s.First);
    }

    public void Close(KesarScreen s)
    {
        var gone = Stack.Pop(s); if (gone.Count == 0) return; _changedFrame = Time.frameCount;
        foreach (var g in gone) { g.Closed(); if (g.Root) Destroy(g.Root.gameObject); g.Root = null; }
        Sync(); var t = Stack.Top; if (t != null) Focus(t.LastFocus ? t.LastFocus : t.First); else if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    public void CloseAll() { while (Stack.Count > 0) Close(Stack.All[0]); }
    /// <summary>Every open screen built again, bottom first, after the look changed.</summary>
    public void Restyle() { foreach (var s in new List<KesarScreen>(Stack.All)) s.Rebuild(); if (Hud) Hud.Rebuild(); _noticeSeen = -1; }
    public T Find<T>() where T : KesarScreen { foreach (var s in Stack.All) if (s is T t) return t; return null; }

    /// <summary>Gives the keys to a control, silently (moving to it by hand is what makes the sound).</summary>
    public void Focus(GameObject g)
    {
        _quietUntil = Time.unscaledTime + 0.12f; var es = EventSystem.current; if (!es) return; es.SetSelectedGameObject(null); if (g) es.SetSelectedGameObject(g);
    }

    /// <summary>What the open screens mean for the player, asked once per change.</summary>
    void Sync()
    {
        var top = Stack.Top;
        foreach (var s in Stack.All) { var g = s.Root.GetComponent<CanvasGroup>(); g.interactable = g.blocksRaycasts = s == top; bool under = false; for (int i = Stack.Count - 1; i >= 0 && Stack.All[i] != s; i--) under |= Stack.All[i].Covers; g.alpha = under ? 0f : 1f; }
        if (Player)
        {
            bool held = Stack.Count > 0, paused = Stack.Any(s => s.StopsClock);
            if (paused != _pausedNow) { _pausedNow = paused; Player.Pause(paused); _heldNow = paused; }
            if (held != _heldNow) { _heldNow = held; Player.Hold(held); }
        }
        else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Hud) Hud.Refresh();
    }

    /// <summary>The world was left: nothing of it is kept.</summary>
    public void ForgetWorld() { Player = null; _heldNow = _pausedNow = false; Hud.Detach(); Notices.Clear(); }

    void Update()
    {
        Notices.Step(Time.unscaledTime); if (Notices.Version != _noticeSeen) { _noticeSeen = Notices.Version; DrawNotices(); }
        var top = Stack.Top; top?.Tick();
        if (_changedFrame == Time.frameCount) return;    // one press, one thing
        bool back = GameInput.KeyPressed(KeyCode.Escape) || GameInput.PadPressed(GameAction.Pause);
        if (top != null)
        {
            if (back || GameInput.Scheme == InputScheme.Gamepad && GameInput.UICancel.WasPressedThisFrame()) { if (!top.Back() && top == Stack.Top) { Sfx(UISfx.Sound.Back); Close(top); } return; }
            var es = EventSystem.current; if (es && !es.currentSelectedGameObject && top.First && !GameInput.Typing && AnyMove()) Focus(top.First);
            return;
        }
        if (!InWorld || KesarSave.Placing) return;
        if (KesarJobs.Instance && KesarJobs.Instance.EndingShown) return;
        if (back) { Open(new KesarPauseScreen()); return; }
        if (GameInput.KeyPressed(KesarKeys.Get(KesarKeys.Dashboard))) { Sfx(UISfx.Sound.Open); Open(new KesarDash()); }
    }

    static bool AnyMove() => GameInput.KeyPressed(KeyCode.UpArrow) || GameInput.KeyPressed(KeyCode.DownArrow) || GameInput.KeyPressed(KeyCode.LeftArrow) || GameInput.KeyPressed(KeyCode.RightArrow) || GameInput.KeyPressed(KeyCode.Return) || GameInput.PadMove.sqrMagnitude > 0.25f;

    void OnApplicationFocus(bool on)
    {
        if (KesarSettings.D.muteUnfocused || on) AudioListener.pause = !on;
        // away from the window while driving or walking: the pause, as leaving the keyboard means it
        if (!on && InWorld && Stack.Count == 0 && !KesarSave.Placing && !KesarTestHooks.Asked  && !Application.isEditor) Open(new KesarPauseScreen());
    }

    // ---------------------------------------------------------------- questions

    /// <summary>A question over everything. The safe answer has the focus, and Esc means it.</summary>
    public void Ask(string title, string body, string yes, Action onYes, string no, Action onNo = null, bool danger = false, float seconds = 0f) => Open(new KesarQuestion { title = title, body = body, yes = yes, no = no, onYes = onYes, onNo = onNo, danger = danger, seconds = seconds });

    // ---------------------------------------------------------------- messages

    public static void Say(KesarNotice.Kind kind, string title, string text, float seconds = 3.5f, string key = null, int priority = 0)
    {
        if (!Instance) return; if (kind >= KesarNotice.Kind.Warning) priority = Mathf.Max(priority, kind == KesarNotice.Kind.Danger ? 20 : 10);
        Instance.Notices.Say(new KesarNotice { kind = kind, title = title, text = text, seconds = seconds * KesarSettings.D.noticeSeconds, key = key, priority = priority }, Time.unscaledTime);
    }

    void DrawNotices()
    {
        KesarUI.Clear(_notices); if (Notices.Items.Count == 0) return;
        var col = KesarUI.Rect(_notices, "Messages"); KesarUI.Pin(col, 0.5f, 1f, 0, -28, 900); UIKit.Column(col, 10f, null, TextAnchor.UpperCenter).childForceExpandWidth = false; KesarUI.Fit(col, false, true);
        foreach (var i in Notices.Items)
        {
            if (!i.showing) continue; var c = i.n.kind switch { KesarNotice.Kind.Warning => KesarUI.Amber, KesarNotice.Kind.Danger => KesarUI.Alarm, KesarNotice.Kind.Info => KesarUI.Line, _ => KesarUI.Mint };
            var fill = KesarUI.Panel; fill.a = 0.95f; var b = KesarUI.Box(col, "Message", fill, c); UIKit.Row(b, 18f, new RectOffset(20, 24, 12, 12)); KesarUI.Fit(b, true, true);
            KesarUI.Sprite(b.rectTransform, "Icon", KesarSprites.Get(i.n.kind switch { KesarNotice.Kind.Good => "check", KesarNotice.Kind.Money => "coins", KesarNotice.Kind.Job => "bag", KesarNotice.Kind.Vehicle => "car", KesarNotice.Kind.Save => "disk", KesarNotice.Kind.Warning => "warning", KesarNotice.Kind.Danger => "warning", _ => "info" }), 34);
            var words = KesarUI.Rect(b.rectTransform, "Words"); UIKit.Column(words, 2f);
            if (!string.IsNullOrEmpty(i.n.title)) KesarUI.Text(words, "Title", i.n.title, KesarUI.Role.Body, i.n.kind == KesarNotice.Kind.Info ? KesarUI.Ivory : c);
            if (!string.IsNullOrEmpty(i.n.text)) { var t = KesarUI.Text(words, "Text", i.n.text, KesarUI.Role.Body); if (t.preferredWidth > 740f) UIKit.Size(t, width: 740f); }
        }
    }

    // ---------------------------------------------------------------- sound

    float _lastSound;
    public static void Sfx(UISfx.Sound s)
    {
        var u = Instance; if (!u) return; if (!KesarSettings.D.uiSounds || Time.unscaledTime < u._quietUntil && s == UISfx.Sound.Hover || Time.unscaledTime - u._lastSound < 0.04f) return; u._lastSound = Time.unscaledTime;
        u.Cue(s switch { UISfx.Sound.Hover => "menu_move", UISfx.Sound.Back => "menu_back", _ => "menu_select" }, s == UISfx.Sound.Hover ? 0.5f : 0.8f);
    }

    /// <summary>A cue by name at the effects level, in the menu too (where the world's own sound is not there).</summary>
    public void Cue(string name, float gain = 1f)
    {
        if (!_clips.TryGetValue(name, out var c)) _clips[name] = c = Resources.Load<AudioClip>("KesarAudio/" + name); if (c) _voice.PlayOneShot(c, gain * KesarSettings.Levels.effects);
    }
}

/// <summary>A question with a safe answer, and a countdown to it when asked for (a picture size nobody can see).</summary>
public sealed class KesarQuestion : KesarScreen
{
    public string title, body, yes, no; public Action onYes, onNo; public bool danger; public float seconds;
    float _until; TextMeshProUGUI _left; int _said = -1; bool _done;
    public override bool Covers => false;

    public override void Build(RectTransform r)
    {
        var dim = KesarUI.Ink; dim.a = 0.72f; var back = KesarUI.Box(r, "Dim", dim, dim); KesarUI.At(back.rectTransform, 0, 0, 1, 1); back.raycastTarget = true;
        var b = KesarUI.Box(r, "Question", KesarUI.Panel, danger ? KesarUI.Alarm : KesarUI.Line); KesarUI.Pin(b.rectTransform, 0.5f, 0.5f, 0, 0, 820); UIKit.Column(b, 20f, new RectOffset(44, 44, 38, 38)); KesarUI.Fit(b, false, true); KesarUI.Corners(b.rectTransform, danger ? KesarUI.Alarm : KesarUI.Mint);
        KesarUI.Text(b.rectTransform, "Title", title, KesarUI.Role.Head, danger ? KesarUI.Alarm : KesarUI.Ivory); KesarUI.Text(b.rectTransform, "Body", body, KesarUI.Role.Body);
        if (seconds > 0f) { if (_until <= 0f) _until = Time.unscaledTime + seconds; _left = KesarUI.Text(b.rectTransform, "Left", " ", KesarUI.Role.Body, KesarUI.Amber); _said = -1; }
        if (yes != null) KesarUI.Button(b.rectTransform, "Yes", yes, () => Answer(true));
        first = KesarUI.Button(b.rectTransform, "No", no, () => Answer(false), true).gameObject;
    }

    void Answer(bool y) { if (_done) return; _done = true; Close(); (y ? onYes : onNo)?.Invoke(); }
    public override bool Back() { KesarScreens.Sfx(UISfx.Sound.Back); Answer(false); return true; }
    public override void Tick()
    {
        if (_until <= 0f || _done) return; int s = Mathf.CeilToInt(_until - Time.unscaledTime); if (s <= 0) { Answer(false); return; }
        if (s != _said) { _said = s; _left.text = KesarText.T("Goes back by itself in {0} s", s); }
    }
}
