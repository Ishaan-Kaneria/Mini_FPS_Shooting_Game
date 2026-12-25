#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace FPSKit.EditorTools
{
    /// <summary>A Level 1 test group (Ishaan 2026-12-25): pure logic over the real production classes, runnable without Unity by
    /// Tools/quick-tests.sh and inside Unity by FPSKitBatch.VerifyQuickTests. It may use only managed engine types (Vector3, Mathf,
    /// Quaternion) and the game's own pure code: no Debug.Log, scene, physics, assets or Time. It reports through the log it is given.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class QuickTestGroupAttribute : Attribute { public readonly string Name; public QuickTestGroupAttribute(string name) { Name = name; } }

    /// <summary>Finds the groups, runs the ones a filter names (a group, a test id such as KCR-03, or "" for all) and counts.</summary>
    public static class QuickTestKit
    {
        /// <summary>One group's tests: Case(id, what, ok, detail) for each.</summary>
        public delegate void Case(string id, string what, bool ok, string detail);

        public static int Run(string filter, Action<string> log)
        {
            int pass = 0, fail = 0; var total = Stopwatch.StartNew();
            var groups = typeof(QuickTestKit).Assembly.GetTypes()
                .Select(t => (t, a: t.GetCustomAttribute<QuickTestGroupAttribute>())).Where(x => x.a != null).OrderBy(x => x.a.Name, StringComparer.Ordinal);
            foreach (var (t, a) in groups)
            {
                bool whole = filter == "" || filter == "all" || string.Equals(filter, a.Name, StringComparison.OrdinalIgnoreCase);
                var m = t.GetMethod("Tests", BindingFlags.Public | BindingFlags.Static); if (m == null) { log($"FAIL group {a.Name}: no public static Tests(Case)"); fail++; continue; }
                var sw = Stopwatch.StartNew(); int gp = 0, gf = 0;
                Case c = (id, what, ok, detail) =>
                {
                    if (!whole && !string.Equals(filter, id, StringComparison.OrdinalIgnoreCase)) return;
                    log($"{(ok ? "PASS" : "FAIL")} {id} {what}: {detail}"); if (ok) gp++; else gf++;
                };
                try { m.Invoke(null, new object[] { c }); }
                catch (Exception e) { log($"FAIL group {a.Name} threw: {(e.InnerException ?? e).GetType().Name}: {(e.InnerException ?? e).Message}"); gf++; }
                if (gp + gf > 0) log($"group {a.Name}: {gp} passed, {gf} failed, {sw.Elapsed.TotalMilliseconds:0.0} ms");
                pass += gp; fail += gf;
            }
            log($"quick tests ({(filter == "" ? "all" : filter)}): {pass} passed, {fail} failed, {total.Elapsed.TotalMilliseconds:0.0} ms");
            return pass + fail == 0 ? 1 : fail;   // a filter that matched nothing is a failure, never a silent pass
        }
    }
}
#endif
