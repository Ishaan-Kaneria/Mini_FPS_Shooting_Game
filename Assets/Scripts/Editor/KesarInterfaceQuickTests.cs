#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>The interface's rules that need no engine: the message queue, the order of screens, the keys, the guide, the words.</summary>
    [QuickTestGroup("interface")]
    public static class KesarInterfaceQuickTests
    {
        static KesarNotice N(string t, int p = 0, float s = 3f, string key = null) => new KesarNotice { text = t, priority = p, seconds = s, key = key };

        public static void Tests(QuickTestKit.Case all)
        {
            int n = 0; void report(string what, bool ok, string detail) => all($"UI-{++n:00}", what, ok, detail);
            var q = new KesarNoticeQueue(); for (int i = 0; i < 5; i++) q.Say(N("n" + i), 0f); report("NOTICE at most three at once", q.Items.Count(i => i.showing) == KesarNoticeQueue.Shown && q.Items.Count == 5, "");
            q.Step(3.1f); report("NOTICE waiting ones follow in order", q.Items.Where(i => i.showing).Select(i => i.n.text).SequenceEqual(new[] { "n3", "n4" }), string.Join(",", q.Items.Select(i => i.n.text)));
            q.Clear(); q.Say(N("same"), 0f); q.Say(N("same"), 2f); report("NOTICE the same line is not doubled, and stays longer", q.Items.Count == 1 && q.Items[0].count == 2 && Math.Abs(q.Items[0].until - 5f) < 1e-4, "");
            q.Clear(); for (int i = 0; i < 4; i++) q.Say(N("low" + i), 0f); q.Say(N("urgent", 20), 0f); q.Step(3.1f); report("NOTICE an urgent one goes before older ones", q.Items.First(i => i.n.text == "urgent").showing, "");
            q.Clear(); for (int i = 0; i < 40; i++) q.Say(N("many" + i), 0f); q.Say(N("danger", 20), 0f); report("NOTICE the queue stays short and keeps what matters", q.Items.Count <= KesarNoticeQueue.Kept && q.Items.Any(i => i.n.text == "danger"), q.Items.Count.ToString());
            q.Clear(); int v = q.Version; q.Step(9f); report("NOTICE nothing is redrawn when nothing changed", q.Version == v, "");
            q.Clear(); q.Held = true; q.Say(N("early"), 0f); q.Step(60f); bool hid = !q.Items[0].showing; q.Held = false; q.Step(60f); report("NOTICE said while loading, shown after it for its whole time", hid && q.Items[0].showing && q.Items[0].until > 60f, "");

            var s = new KesarScreenStack<string>(); s.Push("pause"); s.Push("settings"); s.Push("question"); report("SCREENS the last opened is in front", s.Top == "question", ""); var gone = s.Pop("settings"); report("SCREENS closing one closes what is over it, and only that", gone.SequenceEqual(new[] { "question", "settings" }) && s.Top == "pause", string.Join(",", gone)); s.Push("pause"); report("SCREENS a screen is open once", s.Count == 1, ""); report("SCREENS closing one that is not open does nothing", s.Pop("map").Count == 0 && s.Count == 1, "");

            foreach (var d in KesarKeys.All) { if (d.field.StartsWith("ui.")) continue; var f = typeof(ControlSettings).GetField(d.field); report("KEYS " + d.field + " is a real binding", f != null && f.FieldType == typeof(KeyCode), ""); }
            var clash = KesarKeys.All.Where(d => KesarKeys.Clash(d.field, d.def) != null).Select(d => d.field).ToArray(); report("KEYS the defaults do not clash", clash.Length == 0, string.Join(",", clash)); report("KEYS no default is one the menus keep", KesarKeys.All.All(d => !KesarKeys.Reserved(d.def)), "");
            report("KEYS a taken key is refused", KesarKeys.Clash("interact", KeyCode.W)?.field == "altForward", ""); report("KEYS walking and driving may share a key", KesarKeys.Clash("carView", KeyCode.LeftShift) == null, "");
            var unknown = KesarGuide.KeysNamed().Where(k => KesarKeys.Find(k) == null).ToArray(); report("GUIDE every key it names can be bound", unknown.Length == 0, string.Join(",", unknown)); report("GUIDE has its 23 chapters, each once", KesarGuide.All.Length == 23 && KesarGuide.All.Select(c => c.id).Distinct().Count() == 23, KesarGuide.All.Length.ToString());

            report("TEXT times", KesarText.Clock(8.0) == "08:00" && KesarText.Clock(23.999) == "23:59" && KesarText.Clock(24.0) == "00:00", KesarText.Clock(8.0)); KesarText.Clock12 = true; report("TEXT 12-hour times", KesarText.Clock(0) == "12:00 am" && KesarText.Clock(13.5) == "1:30 pm", KesarText.Clock(13.5)); KesarText.Clock12 = false;
            report("TEXT distances", KesarText.Metres(388f) == "388 m" && KesarText.Metres(1240f) == "1.2 km", KesarText.Metres(1240f)); report("TEXT a missing translation is the English", KesarText.T("Resume") == "Resume", "");

            var j = new SaveV2.Jobs(); report("ACHIEVEMENTS none in a new game", KesarAchievements.From(j, 5).All(a => !a.Done), ""); j.done.Add("a"); report("ACHIEVEMENTS follow the save", KesarAchievements.From(j, 5).Count(a => a.Done) == 1, "");
        }
    }
}
#endif
