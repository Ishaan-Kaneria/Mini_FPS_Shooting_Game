using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Kesar interface's words. The English sentence is the key (the gettext way): <c>KesarText.T("Resume")</c> gives the player's language when
/// Resources/KesarUI/Lang/&lt;code&gt;.json has it and the English otherwise, so a missing line is readable and never an id. A language is
/// offered only when its file is in the build (<see cref="Languages"/>). Numbers, distances and times are written here too, in one format.
/// </summary>
public static class KesarText
{
    [Serializable] class Line { public string en, text; }
    [Serializable] class Doc { public string code, name; public Line[] lines; }

    static Dictionary<string, string> _lines; static List<(string code, string name)> _all;
    public static string Language { get; private set; } = "en";
    /// <summary>12-hour clock (KesarSettings sets it).</summary>
    public static bool Clock12;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _lines = null; _all = null; Language = "en"; Clock12 = false; }

    /// <summary>English, and every language with a real file in the build.</summary>
    public static IReadOnlyList<(string code, string name)> Languages
    {
        get
        {
            if (_all != null) return _all;
            _all = new List<(string, string)> { ("en", "English") };
            foreach (var t in Resources.LoadAll<TextAsset>("KesarUI/Lang")) { var d = JsonUtility.FromJson<Doc>(t.text); if (d?.lines != null && d.lines.Length > 0) _all.Add((d.code, d.name)); }
            return _all;
        }
    }

    public static void Use(string code)
    {
        Language = "en"; _lines = null; if (string.IsNullOrEmpty(code) || code == "en") return;
        foreach (var t in Resources.LoadAll<TextAsset>("KesarUI/Lang"))
        {
            var d = JsonUtility.FromJson<Doc>(t.text); if (d?.code != code || d.lines == null) continue;
            _lines = new Dictionary<string, string>(StringComparer.Ordinal); foreach (var l in d.lines) if (!string.IsNullOrEmpty(l.text)) _lines[l.en] = l.text;
            Language = code; return;
        }
    }

    public static string T(string english) => _lines != null && _lines.TryGetValue(english, out var t) ? t : english;
    public static string T(string english, params object[] with) => string.Format(T(english), with);

    /// <summary>A time of day from the hour (0..24).</summary>
    public static string Clock(double hour)
    {
        int m = (int)Math.Floor(((hour % 24) + 24) % 24 * 60.0); int h = m / 60; m %= 60;
        return Clock12 ? $"{(h % 12 == 0 ? 12 : h % 12)}:{m:00} {(h < 12 ? "am" : "pm")}" : $"{h:00}:{m:00}";
    }

    public static string DayAndTime(double gameDay) => T("Day {0}, {1}", (int)Math.Floor(gameDay) + 1, Clock((gameDay - Math.Floor(gameDay)) * 24.0));
    public static string Metres(float m) => m < 0f ? "" : m < 1000f ? $"{Mathf.RoundToInt(m)} m" : $"{m / 1000f:0.0} km";
    public static string Played(double seconds) { var t = TimeSpan.FromSeconds(Math.Max(0, seconds)); return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} min" : $"{t.Minutes} min"; }

    /// <summary>The temporary demo money (ECON-004). One place, so the regional currencies of ECON-005..008 replace it here and in the wallet only.</summary>
    public static string Money(long amount) => T("{0} credits", amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture));
}
