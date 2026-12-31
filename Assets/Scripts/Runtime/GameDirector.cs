using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The one place that owns run state: score, kills, the combo chain, pause and
/// game over. Everything else reads it or raises events at it.
///
/// It creates itself on demand, so a scene that was never touched by the scene
/// builder still gets a working pause menu and scoreboard the moment anything
/// asks for <see cref="Instance"/>. That is what keeps the HUD, the level manager
/// and the player from each having to own a slice of the same state.
/// </summary>
[DisallowMultipleComponent]
public class GameDirector : MonoBehaviour
{
    const string BestScoreKey = "FPSKit.BestScore";

    public static GameDirector Instance { get; private set; }

    static bool _quitting;

    /// <summary>
    /// Clears everything that outlives a play session. Domain reload is disabled in
    /// this project, so these statics survive into the next run: Instance still points
    /// at last run's destroyed director, and _quitting is left true by the
    /// OnApplicationQuit that fires when play mode exits -- which makes Ensure refuse
    /// to hand anybody a director for the rest of the session.
    ///
    /// Time.timeScale is engine state rather than a static, but it persists in exactly
    /// the same way: end a run on the game over screen and the next one starts frozen.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        Instance = null;
        _quitting = false;
        Time.timeScale = 1f;
    }

    [Header("Scoring")]
    [Tooltip("Added on top of the enemy's own value for a headshot kill.")]
    public int headshotBonus = 50;

    [Tooltip("Seconds you have to land the next kill before the chain resets. " +
             "Short enough that camping never builds a multiplier.")]
    public float comboWindow = 3.5f;

    [Tooltip("Every kill inside the window adds this to the multiplier.")]
    public float comboStep = 0.25f;

    public float maxComboMultiplier = 4f;

    /// <summary>The shipped coin rates, as constants so the dashboard can quote what a level
    /// pays without a director in the scene. The fields below start at these.</summary>
    public const int DefaultCoinsPerKill = 3;
    public const int DefaultCoinsPerStar = 60;

    [Header("Coins")]
    [Tooltip("Coins for one kill. The store's prices are set against this, so raising it " +
             "is the same thing as making everything cheaper.")]
    [Min(0)] public int coinsPerKill = DefaultCoinsPerKill;

    [Tooltip("Extra coins for a headshot, on top of the kill. This is what makes aiming " +
             "worth the time it costs against a crowd -- a headshot is already worth more " +
             "score, and the score is not what buys the next gun.")]
    [Min(0)] public int coinsPerHeadshot = 4;

    [Tooltip("Coins per point of score at the end of a level, as a divisor. At 120 a " +
             "twelve thousand point level pays a hundred coins on top of the kills.")]
    [Min(1)] public int scorePerCoin = 120;

    [Tooltip("Coins per star. The largest single payment in the game, because clearing a " +
             "level outright is what the store is meant to reward.")]
    [Min(0)] public int coinsPerStar = DefaultCoinsPerStar;

    [Header("Input")]
    [Tooltip("Pauses and unpauses. Also frees the cursor, because a paused game " +
             "with a captured mouse is a game you cannot click out of.")]
    public KeyCode pauseKey = KeyCode.Escape;

    [Tooltip("Second key for the same thing. Escape is the convention, but a browser " +
             "eats it to leave pointer lock, so a paused web player who presses Escape " +
             "gets their cursor back and no menu. P is the one that always arrives.")]
    public KeyCode altPauseKey = KeyCode.P;

    [Tooltip("No longer read during play: R is RELOAD, and pause toggles on the pause " +
             "keys. Kept so scenes that serialized it still load; the results screen's R " +
             "(replay) is its own.")]
    public KeyCode resumeKey = KeyCode.None;

    [Tooltip("No longer read during play. Leaving a run is the pause menu's Quit, behind a " +
             "confirmation: a single key that threw away a level mid-fight was one press " +
             "from the reload key. Kept so scenes that serialized it still load.")]
    public KeyCode quitKey = KeyCode.None;

    [Tooltip("Scene the dashboard lives in. Loaded when a run ends, however it ended.")]
    public string menuScene = "Menu";

    public int Score { get; private set; }
    public int Kills { get; private set; }
    public int Headshots { get; private set; }

    /// <summary>
    /// The longest chain this run reached, not the chain running now.
    ///
    /// Peak rather than current, because a player who chains eight and then lets it lapse
    /// did chain eight -- reading <see cref="Combo"/> at the end of a level would report
    /// whatever the last few seconds happened to be, which is usually zero.
    /// </summary>
    public int BestCombo { get; private set; }

    /// <summary>Kills the bomb got, so the explosives achievements have something to count.</summary>
    public int BombKills { get; private set; }

    /// <summary>Damage the player has taken this run. Zero is what a flawless clear means.</summary>
    public float DamageTaken { get; private set; }

    /// <summary>
    /// Coins earned so far this level, from kills alone -- the level-end bonuses land in
    /// <see cref="ReportLevelFinished"/>. Shown live on the HUD, because a currency the
    /// player only sees on a results screen is one they never connect to what they did.
    ///
    /// Not banked until the level is scored. Banking per kill would mean a player could
    /// farm a level to the last enemy, quit, and repeat -- and the whole point of the
    /// clock is that a level has an ending.
    /// </summary>
    public int CoinsEarned { get; private set; }

    /// <summary>Kills chained inside the combo window. 0 or 1 means no chain yet.</summary>
    public int Combo { get; private set; }

    public float ComboMultiplier { get; private set; } = 1f;

    public bool IsPaused { get; private set; }

    /// <summary>
    /// True once the level has been scored. Still called "game over" because that is
    /// what it is to everything reading it -- input off, clock stopped, a panel on
    /// screen -- whether the level was cleared or lost.
    /// </summary>
    public bool IsGameOver { get; private set; }

    /// <summary>The level just scored. Default-valued until one finishes.</summary>
    public LevelResult FinalResult { get; private set; }

    public int BestScore => PlayerPrefs.GetInt(BestScoreKey, 0);

    /// <summary>True when this level beat the stored best score. Drives the record line.</summary>
    public bool BeatBestScore { get; private set; }

    public event Action<GameDirector> ScoreChanged;
    public event Action<GameDirector> ComboChanged;
    public event Action<GameDirector, bool> PauseChanged;
    public event Action<GameDirector> GameEnded;

    /// <summary>Raised per kill with the points awarded, for floating score popups.</summary>
    public event Action<EnemyArchetype, int, Vector3> Killed;

    /// <summary>Raised whenever the coin tally moves, so the HUD can pop its counter.</summary>
    public event Action<GameDirector, int> CoinsChanged;

    /// <summary>One kill as the HUD's kill feed tells it: who, how, and whether it was the boss.</summary>
    public struct KillInfo
    {
        public EnemyArchetype archetype;
        public bool headshot;
        public bool byBomb;
        public bool boss;
        public int points;
        public Vector3 position;
    }

    /// <summary>
    /// Raised for every kill, after the score and coins have moved. A second event beside
    /// <see cref="Killed"/> rather than a change to it, because that one is subscribed to
    /// with three arguments across the kit and a new field there would break every caller.
    /// </summary>
    public event Action<KillInfo> KillRegistered;

    float _comboExpiry;

    // ======================================================================

    /// <summary>
    /// Returns the live director, creating one if the scene has none. Callers can
    /// use this without caring whether the scene was generated or hand-built.
    /// </summary>
    public static GameDirector Ensure()
    {
        if (Instance != null) return Instance;

        // Never resurrect one while the application is tearing down -- Unity logs an
        // error for objects created during shutdown.
        if (_quitting || !Application.isPlaying) return null;

        var existing = FindAnyObjectByType<GameDirector>();
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        var go = new GameObject("GameDirector");
        return go.AddComponent<GameDirector>();
    }

    void Awake()
    {
        // Done before the duplicate check, not after. These are cheap and idempotent,
        // and an early return that skipped them would leave a run frozen and deaf to
        // input with no obvious cause.
        _quitting = false;
        Time.timeScale = 1f;
        PlayerMotor.InputEnabled = true;

        if (Instance != null && Instance != this)
        {
            // Two directors in one scene: the first one owns the run. Only the extra
            // component goes -- the GameObject may well be carrying something else.
            Destroy(this);
            return;
        }

        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnApplicationQuit() => _quitting = true;

    /// <summary>
    /// Pauses when the app goes to the background or the window loses focus, so a phone
    /// call or a notification does not leave the player standing in a firefight. Never
    /// resumes on its own -- coming back to a game already running is how a player dies
    /// before their thumb is on the glass. Not in the editor, where focus moves to the
    /// Console and the Inspector constantly and a test would pause itself.
    /// </summary>
    void OnApplicationPause(bool paused)
    {
        if (paused) PauseForFocusLoss();
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused) PauseForFocusLoss();
    }

    void PauseForFocusLoss()
    {
        if (Application.isEditor || IsGameOver || IsPaused || _quitting) return;
        if (FindAnyObjectByType<LevelManager>() == null) return;
        SetPaused(true);
    }

    void Update()
    {
        // Read once at the top, never inside a condition.
        //
        // Asking for pause consumes a queued tap from the on-screen button, and the
        // checks below are short-circuiting: written inline, a frame where the resume
        // key was also down would skip the consume and leave the tap queued to fire
        // again on the very next frame, which reads as the game pausing itself.
        // An overlay over the pause menu (settings) owns Escape and B while it is up.
        if (OverlayPanel.AnyOpenThisFrame)
        {
            MobileInput.ConsumePause();
            return;
        }

        bool pause = PausePressed();
        // B/Circle is "back" on a pad, and back from a pause menu is the game.
        // Resume is the pause key again, or B on a pad. No key leaves the run: that is the
        // pause menu's Quit, which asks first.
        bool resume = IsPaused && GameInput.UsingGamepad && GameInput.UICancel.WasPressedThisFrame();

        // Only the quit key here. The results screen offers three different things --
        // replay, next level, dashboard -- and LevelResultsUI owns the keys for them,
        // so taking any key as "back to the menu" would steal two of the three.
        if (IsGameOver) return;

        if (IsPaused)
        {
            if (resume || pause) SetPaused(false);
            return;
        }

        if (pause) SetPaused(true);

        // From one, not two. A lone kill leaves Combo at 1, and if that never expired
        // the next kill -- minutes later -- would start the chain at 2 and hand out a
        // multiplier nothing earned.
        if (Combo > 0 && Time.time >= _comboExpiry) ResetCombo();
    }

    /// <summary>
    /// A key press that still arrives while the game is frozen.
    ///
    /// Pausing sets Time.timeScale to 0, which stops FixedUpdate but not Update or
    /// input -- so this is an ordinary key press. It exists as a named method purely so
    /// the three call sites above read as intent rather than as plumbing.
    /// </summary>
    static bool Pressed(KeyCode key) => GameInput.KeyPressed(key);

    /// <summary>
    /// Pause asked for by a key or by the on-screen button.
    ///
    /// The touch path matters more than it looks: a phone has no Escape key, so without
    /// it there is no way to pause, and therefore no way to leave a run or reach the
    /// dashboard at all. Consumed rather than polled, so one tap is one toggle.
    /// </summary>
    /// Start on a pad does the same, like every pad game.
    bool PausePressed() => Pressed(pauseKey) || Pressed(altPauseKey) || MobileInput.ConsumePause()
                           || GameInput.PadPressed(GameAction.Pause);

    // ======================================================================
    // Scoring
    // ======================================================================

    /// <summary>
    /// Banks a kill and returns the points awarded. The combo is the reason to keep
    /// pushing instead of retreating to a corner: it only survives if the next kill
    /// lands quickly, so the scoreboard rewards staying in the fight.
    /// </summary>
    public int RegisterKill(EnemyArchetype archetype, bool headshot, Vector3 position)
        => RegisterKill(archetype, headshot, position, false);

    /// <param name="byBomb">The blast killed this one, not the gun.</param>
    public int RegisterKill(EnemyArchetype archetype, bool headshot, Vector3 position, bool byBomb)
    {
        if (IsGameOver) return 0;

        int basePoints = archetype != null ? archetype.scoreValue : 100;
        if (headshot)
        {
            basePoints += headshotBonus;
            Headshots++;
        }

        Combo++;
        if (Combo > BestCombo) BestCombo = Combo;
        _comboExpiry = Time.time + comboWindow;
        ComboMultiplier = Mathf.Min(maxComboMultiplier, 1f + comboStep * (Combo - 1));

        int awarded = Mathf.RoundToInt(basePoints * ComboMultiplier);

        Kills++;
        if (byBomb) BombKills++;
        Score += awarded;

        // Coins are flat per kill and not multiplied by the combo. The combo is the
        // scoreboard's reward for pushing; making it the wallet's as well would mean a
        // good chain is worth several minutes of ordinary play, and the store's prices
        // would have to be written for the chain rather than for the game.
        int coins = coinsPerKill + (headshot ? coinsPerHeadshot : 0);
        AddCoins(coins);

        ScoreChanged?.Invoke(this);
        ComboChanged?.Invoke(this);
        Killed?.Invoke(archetype, awarded, position);
        KillRegistered?.Invoke(new KillInfo
        {
            archetype = archetype,
            headshot = headshot,
            byBomb = byBomb,
            boss = archetype != null && archetype.role == EnemyArchetype.Role.Boss,
            points = awarded,
            position = position,
        });

        return awarded;
    }

    /// <summary>
    /// The player was hit. Accumulated rather than read off Health at the end, because a
    /// player who was hurt and then picked up a medkit still took the damage -- a final
    /// health reading would call that flawless.
    /// </summary>
    public void RegisterPlayerDamage(float amount)
    {
        if (amount > 0f) DamageTaken += amount;
    }

    /// <summary>Flat points with no combo involvement -- level clear bonuses and the like.</summary>
    public void AddScore(int points)
    {
        if (points == 0 || IsGameOver) return;

        Score = Mathf.Max(0, Score + points);   // penalties (civilians) stop at nothing
        ScoreChanged?.Invoke(this);
    }

    bool _abandonRecorded;

    /// <summary>A level left mid-fight counts once: leaving does not set IsGameOver, so two quits in a frame banked its coins twice.</summary>
    void RecordAbandoned()
    {
        // The open world is not a level: leaving it is not an attempt, and its coins are banked by WorldDirector.
        if (WorldSession.Active) return;
        if (IsGameOver || GameSession.EditingHud || _abandonRecorded) return;
        _abandonRecorded = true;
        GameSession.RecordResult(AbandonedResult());
    }

    /// <summary>
    /// Adds to the level's coin tally. Nothing reaches the <see cref="Wallet"/> from
    /// here -- that happens once, when the level is scored, so a level abandoned halfway
    /// pays for what was actually killed and a level replayed pays again from zero.
    /// </summary>
    public void AddCoins(int amount)
    {
        if (amount <= 0 || IsGameOver) return;

        CoinsEarned += amount;
        CoinsChanged?.Invoke(this, CoinsEarned);
    }

    /// <summary>
    /// The open world's banking: hands over the coins carried and zeroes the count, so they are banked once.
    /// Only <see cref="WorldSession.BankCarried"/> calls it; a level never does (it banks in RecordResult).
    /// </summary>
    public int TakeCarriedCoins()
    {
        int carried = CoinsEarned;
        if (carried <= 0) return 0;
        CoinsEarned = 0;
        CoinsChanged?.Invoke(this, CoinsEarned);
        return carried;
    }

    /// <summary>
    /// Pays the level-end bonus: coins for the stars, and coins for the points.
    ///
    /// Called by <see cref="LevelManager"/> *before* it builds its result, which is the
    /// whole reason this is a separate method rather than a couple of lines inside
    /// <see cref="ReportLevelFinished"/>. LevelResult is a struct, so a method that took
    /// one and wrote the coins into it would be writing into a copy -- the wallet and
    /// the dashboard would be paid correctly while the results screen, which is handed
    /// the *manager's* copy, showed nothing at all. It did exactly that.
    /// </summary>
    public void AwardLevelCoins(int stars)
        => AddCoins(Mathf.Max(0, stars) * coinsPerStar + Score / Mathf.Max(1, scorePerCoin));

    /// <summary>Called when the player takes a hit. Dropping the chain is the cost of being hit.</summary>
    public void BreakCombo()
    {
        if (Combo <= 0) return;
        ResetCombo();
    }

    void ResetCombo()
    {
        Combo = 0;
        ComboMultiplier = 1f;
        _comboExpiry = 0f;
        ComboChanged?.Invoke(this);
    }

    // ======================================================================
    // Pause
    // ======================================================================
    public void SetPaused(bool paused)
    {
        if (IsGameOver || IsPaused == paused) return;

        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        PlayerMotor.InputEnabled = !paused;

        SetCursorFree(paused);
        PauseChanged?.Invoke(this, paused);
    }

    // ======================================================================
    // End of run
    // ======================================================================
    /// <summary>
    /// Ends the level, however it ended.
    ///
    /// Called once by <see cref="LevelManager"/> with the scored result. Everything the
    /// end of a level means to the rest of the game is here: the clock stops, the cursor
    /// comes back, the result is banked, and whatever is showing a results screen is
    /// told to show it.
    /// </summary>
    public void ReportLevelFinished(LevelResult result)
    {
        if (IsGameOver) return;

        IsGameOver = true;
        IsPaused = false;
        FinalResult = result;

        BeatBestScore = result.score > BestScore;
        if (BeatBestScore) PlayerPrefs.SetInt(BestScoreKey, result.score);
        PlayerPrefs.Save();

        PlayerMotor.InputEnabled = false;
        SetCursorFree(true);
        Time.timeScale = 0f;

        // Banked before the results screen is shown rather than on the way out of it,
        // so a player who closes the tab on the results still keeps the stars.
        GameSession.RecordResult(result);

        GameEnded?.Invoke(this);
    }

    /// <summary>
    /// Leaves the run and goes back to the dashboard.
    ///
    /// This is what the quit key does, and it is a plain scene load -- which is the
    /// point. Quitting used to mean Application.Quit, so on the web it did nothing at
    /// all and the pause menu hid the key rather than admit it: there was no screen to
    /// quit *to*. Now there is one, and the same key works in every build.
    /// </summary>
    public void ReturnToMenu()
    {
        // A level abandoned mid-fight still counts as an attempt. Reported here rather
        // than in ReportLevelFinished so the quit path is covered without
        // double-counting a scored one, which has already banked its result by now.
        RecordAbandoned();
        GameSession.EndHudEditing();

        // The world banks what was carried, saves where the player stood and stops hosting before the menu loads.
        if (WorldSession.Active) WorldDirector.LeaveWorld();

        Time.timeScale = 1f;
        IsPaused = false;
        PlayerMotor.InputEnabled = true;
        MobileInput.Reset();
        SetCursorFree(true);

        LoadSceneByNameOrIndex(menuScene);
    }

    /// <summary>
    /// What to record for a level the player walked out of.
    ///
    /// Built from the live manager where there is one, so the dashboard can say how far
    /// they had got rather than showing an empty line. No stars, by construction: an
    /// abandoned level is not a passed one, and LevelProgress keeps the best of what it
    /// is given, so recording a zero can never take an earned star away.
    /// </summary>
    LevelResult AbandonedResult()
    {
        var level = FindAnyObjectByType<LevelManager>();

        return new LevelResult
        {
            arena = level != null ? level.Arena : GameSession.SelectedArena,
            levelIndex = level != null ? level.LevelIndex : GameSession.SelectedLevel,
            levelName = level != null ? level.LevelName : "",
            ending = LevelResult.Ending.Abandoned,
            stars = 0,
            killed = level != null ? level.Killed : Kills,
            total = level != null ? level.TotalEnemies : 0,
            scoreFraction = level != null ? level.ScoreFraction : 0f,
            bossKilled = level != null && level.BossKilled,
            hadBoss = level != null && level.HasBoss,
            timeTaken = level != null ? level.TimeLimit - level.TimeRemaining : 0f,
            timeLimit = level != null ? level.TimeLimit : 0f,
            score = Score,
            headshots = Headshots,

            // What was earned by killing, with no star or score bonus on top: walking
            // out is not a way to be paid for finishing.
            coins = CoinsEarned
        };
    }

    /// <summary>
    /// Ends the application, for the dashboard's Exit button.
    ///
    /// On the web there is no process to end, so this hands over to the page: see
    /// WebDevice.Exit, which closes the tab where the browser allows it and otherwise
    /// replaces the canvas with a sign-off rather than leaving a frozen one.
    /// </summary>
    public static void ExitApplication()
    {
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
        WebDevice.Exit();
#else
        Application.Quit();
#endif
    }

    static void LoadSceneByNameOrIndex(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[GameDirector] No menu scene set, so there is nowhere to return to.");
            return;
        }

        // A scene that is not in Build Settings cannot be loaded, and the failure is a
        // silent black screen. Saying so is the difference between a five-second fix
        // and an afternoon.
        if (Application.CanStreamedLevelBeLoaded(sceneName))
        {
            SceneManager.LoadScene(sceneName);
            return;
        }

        Debug.LogError($"[GameDirector] Scene \"{sceneName}\" is not in Build Settings, so the " +
                       "dashboard cannot be loaded. Run FPSKit > Build Dashboard.");
    }

    /// <summary>
    /// Reloads the arena in place, at whatever level GameSession now names. This is
    /// what the results screen's Replay and Next Level do: same scene, different level,
    /// no trip through the dashboard.
    /// </summary>
    /// <summary>
    /// Starts the level again from the pause menu. The attempt being thrown away is recorded
    /// first, exactly as leaving is, so a restart cannot be used to make a bad run vanish.
    /// </summary>
    public void RestartRun()
    {
        // The world has nothing to restart: the pause menu's restart takes the player back to the district's way in,
        // banking what they carry with no loss (it is not a death).
        if (WorldSession.Active && WorldDirector.Instance != null)
        {
            SetPaused(false);
            WorldDirector.Instance.ReturnToStart();
            return;
        }
        RecordAbandoned();
        Restart();
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        PlayerMotor.InputEnabled = true;
        MobileInput.Reset();

        var scene = SceneManager.GetActiveScene();

        // buildIndex is -1 when the scene is not in Build Settings.
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    static void SetCursorFree(bool free)
    {
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }
}
