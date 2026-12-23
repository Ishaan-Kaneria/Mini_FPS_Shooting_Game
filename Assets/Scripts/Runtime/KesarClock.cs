using System;
using UnityEngine;

/// <summary>
/// Kesar's world clock (M0), the one time every later schedule, light and price reads.
/// TIME-001: one game day lasts the host's chosen length (the rule's default and presets come from the rule's parameters).
/// TIME-003: it runs on real time and never skips or runs backwards. TIME-005 (prototype): a new game starts at 08:00 on day 1, and in single
/// player the Esc pause stops it, as closing the game does (TIME-004); in co-op a client's pause stops nothing.
/// TIME-004: the demo's exception to TIME-002: while the game is closed it stands still, and it resumes from the saved date and time.
/// The save keeps the real time of the save (lastSeenUtc) so a later catch-up (TIME-002) needs no new format.
/// Only the authority advances it; in co-op the host's world decides (TIME-003).
/// </summary>
[DefaultExecutionOrder(-700)]
public sealed class KesarClock : MonoBehaviour
{
    [Tooltip("A new world starts at this hour (TIME-005: 08:00 on day 1).")] [Range(0f, 23.99f)] public float startHour = 8f;

    public static KesarClock Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    /// <summary>The world clock in game days since the world began (day 0 at midnight).</summary>
    public double GameDay { get; private set; }
    /// <summary>The host's day length in real minutes (TIME-001).</summary>
    public double DayMinutes { get; private set; }
    /// <summary>Real seconds this session has run the clock (tests).</summary>
    public double RanSeconds { get; private set; }
    /// <summary>What the clock did at the start: "new", "resumed", "old save" (tests and the log).</summary>
    public string Start { get; private set; } = "new";
    public bool Running { get; set; } = true;
    /// <summary>The player's Esc pause is open (set by KesarPlayer).</summary>
    public bool Paused { get; set; }
    /// <summary>TIME-005: the pause stops the clock only with one player in the world.</summary>
    public bool StoppedByPause => Paused && NetSession.PlayerCount <= 1;
    /// <summary>The game day the clock took from the save (tests).</summary>
    public double ResumedAt { get; private set; } = -1;

    double _lastReal = -1;

    // TIME-001: the default and the presets live in the rule's parameters, never here
    public static double DefaultMinutes => GameClock.RealMinutesPerGameDay;
    public static double[] Presets
    {
        get { try { var p = RuleParams.Numbers("TIME-001", "presets_minutes"); if (p != null && p.Length > 0) return p; } catch (Exception) { } return new[] { DefaultMinutes }; }
    }

    void Awake() { Instance = this; DayMinutes = DefaultMinutes; GameDay = startHour / 24.0; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    /// <summary>From the save (TIME-004): the saved date and time exactly, whatever real time passed while closed.</summary>
    public void Resume(SaveV2.Meta m)
    {
        if (m == null) return;
        if (m.dayMinutes > 0) DayMinutes = m.dayMinutes;
        if (m.clockSet) { GameDay = Math.Max(0, m.gameDay); Start = "resumed"; }
        else { GameDay = startHour / 24.0; Start = m.saves > 0 ? "old save" : "new"; }
        ResumedAt = GameDay;
        Debug.Log($"[KesarClock] {Start}: day {DayNumber}, {Clock}; a day is {DayMinutes:0} real minutes; last seen {(string.IsNullOrEmpty(m.lastSeenUtc) ? "never" : m.lastSeenUtc)} (closed time does not count, TIME-004)");
    }

    /// <summary>The host changes the day length (TIME-001): the date and time stay, only the rate changes.</summary>
    public void SetDayMinutes(double minutes) { if (minutes > 0 && NetSession.IsAuthority) DayMinutes = minutes; }

    void Update()
    {
        // real time, not game frames; a backwards step adds nothing (TIME-003); the single-player pause stops it (TIME-005)
        double now = Time.realtimeSinceStartupAsDouble;
        if (_lastReal < 0) { _lastReal = now; return; }
        double dt = now - _lastReal; _lastReal = now;
        if (!Running || StoppedByPause || dt <= 0 || !NetSession.IsAuthority) return;
        dt = Math.Min(dt, 5.0);   // a stalled frame (a loading hitch) is not a jump forward of hours on the short presets
        RanSeconds += dt; GameDay += dt / 60.0 / DayMinutes;
    }

    /// <summary>Review and tour only (development builds and the editor): jumps to an hour of the same day, so the five looks and the
    /// day clip are taken from this one clock. Refused in a release build.</summary>
    public bool SetHourForReview(double hour)
    {
        if (!(Application.isEditor || Debug.isDebugBuild)) return false;
        GameDay = Math.Floor(GameDay) + ((hour % 24 + 24) % 24) / 24.0; return true;
    }

    public int DayNumber => (int)Math.Floor(GameDay) + 1;
    public double HourOfDay => (GameDay - Math.Floor(GameDay)) * 24.0;
    public string Clock { get { int m = (int)Math.Floor(HourOfDay * 60.0); return $"{m / 60:00}:{m % 60:00}"; } }
    public string Line => $"Day {DayNumber}, {Clock}";
}
