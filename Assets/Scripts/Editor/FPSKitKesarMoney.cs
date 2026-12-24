#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Lane E2 (economy): the headless check of the regional economy (ECON-005..008), no scene, no play mode, seconds long.
    /// The pure core checks (FPSKitKesarMoneyChecks: rounding both ways, conservation, negatives and overdrafts, duplicate
    /// payments, offline rate bounds, inactive currencies, host authority), then the engine side: the data file and the
    /// ECON-005 rule parameter build a valid table, a JsonUtility round trip of the state restores rates, balances and the id
    /// index (save, quit, reload), the runtime service starts headless, and the new code never touches Wallet, KesarCredits or
    /// PlayerPrefs (isolated until M5). Report Build/Kesar/kesar-money.txt; exit 0 only when everything passes.
    /// Batch: FPSKitBatch.VerifyKesarMoney (line for lane A in Docs/direction/e2/PROGRESS.md).
    /// </summary>
    public static class FPSKitKesarMoney
    {
        public static int Verify()
        {
            var lines = new List<string> { $"Kesar money check (lane E2), {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC" };
            int fails = 0, passes = 0;
            void Say(string s) { lines.Add(s); }
            void Ok(bool c, string what) { if (c) { passes++; Say("PASS " + what); } else { fails++; Say("FAIL " + what); } }

            KesarCurrencyTable real = null;
            try
            {
                Say("-- game data (Resources/KesarCurrencies.json + ECON-005 active_currencies)");
                var active = KesarMoneyRuntime.ActiveIds();
                Ok(active.Count >= 1, $"ECON-005 active_currencies read from the approved rule parameters: [{string.Join(", ", active)}]");
                real = KesarMoneyRuntime.LoadTable();
                Ok(real != null, $"the currency data builds a valid table ({real.All.Count} currencies, {string.Join(", ", real.All.Select(c => c.id + (real.IsActive(c.id) ? " (active)" : "")))})");
            }
            catch (Exception e) { Ok(false, "the currency data and rule load: " + e.Message); }

            try
            {
                fails += FPSKitKesarMoneyChecks.RunAll(real, Say, out var corePasses);
                passes += corePasses;
            }
            catch (Exception e) { Ok(false, "the core checks ran to the end: " + e); }

            try { SaveRoundTrip(Ok); } catch (Exception e) { Ok(false, "save round trip: " + e); }
            try
            {
                Say("-- runtime adapter");
                var s = KesarMoneyRuntime.Service;
                Ok(s != null && s.Currencies.IsActive("kesar") && s.State.transactions.Count == 0, "the runtime service starts headless, empty (ECON-008: nothing is opened with money)");
                Ok(KesarMoneyRuntime.SyncClock() == 0, "with no world clock the rates do not move");
            }
            catch (Exception e) { Ok(false, "runtime adapter: " + e.Message); }
            try { Isolation(Ok); } catch (Exception e) { Ok(false, "isolation scan: " + e.Message); }

            lines.Add($"{passes} passed, {fails} failed");
            var dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Build", "Kesar");
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir, "kesar-money.txt"), lines);
            Debug.Log($"[KesarMoney] {passes} passed, {fails} failed (Build/Kesar/kesar-money.txt)");
            return fails == 0 ? 0 : 1;
        }

        /// <summary>ECON-007 "save, quit and reload, and the same rate is back"; the id index survives as data.</summary>
        static void SaveRoundTrip(Action<bool, string> ok)
        {
            var t = FPSKitKesarMoneyChecks.Fixture(50, 30, 50);
            var m = new KesarMoney(t, new KesarMoneyState { worldSeed = 230012 }, () => true, () => 12.5);
            m.OpenHolder("char:p", "p", KesarAccountKind.Personal); m.OpenHolder("shop:s", "s", KesarAccountKind.Business);
            m.Pay("pay:job.1", KesarMoney.EconomyOf("r.A"), "char:p", "r.A", 250000, "wage");
            m.AdvanceRates(12.5);
            m.Exchange("ex:1", m.Quote("char:p", "r.A", "A", "B", 100000), "t");
            m.Purchase("buy:1", "char:p", "shop:s", "r.A", new KesarPrice("A", 1234), "t");
            var json = JsonUtility.ToJson(m.State);
            var back = JsonUtility.FromJson<KesarMoneyState>(json);
            var m2 = new KesarMoney(FPSKitKesarMoneyChecks.Fixture(50, 30, 50), back, () => true, () => 12.5);
            bool same = t.All.All(c => m.Rates.Rate(c.id) == m2.Rates.Rate(c.id)) && m2.Rates.Interval == 12;
            ok(same, $"after a JsonUtility save and reload the same rates and interval are back (interval {m2.Rates.Interval})");
            ok(m2.Balance("char:p", "A") == m.Balance("char:p", "A") && m2.Balance("char:p", "B") == m.Balance("char:p", "B") && m2.Audit().Count == 0,
                "balances in both currencies survive the reload and the reloaded ledger audits clean");
            ok(m2.Pay("pay:job.1", KesarMoney.EconomyOf("r.A"), "char:p", "r.A", 250000, "wage").Repeated && m2.Find("ex:1")?.kind == KesarTxKind.Exchange,
                "after the reload a paid job is still refused a second payment, and the exchange keeps its kind");
            m.AdvanceRates(20); m2.AdvanceRates(20);
            ok(t.All.All(c => m.Rates.Rate(c.id) == m2.Rates.Rate(c.id)), "the reloaded world's rates continue exactly as the original's");
        }

        /// <summary>Isolated until M5: the new money code never names the demo credits, the main game's coins or PlayerPrefs.</summary>
        static void Isolation(Action<bool, string> ok)
        {
            var root = Path.Combine(Application.dataPath, "Scripts", "Runtime");
            var files = Directory.GetFiles(root, "KesarMoney*.cs").Concat(Directory.GetFiles(root, "KesarCurrency*.cs")).Concat(Directory.GetFiles(root, "KesarWalletV2*.cs")).ToList();
            var bad = new List<string>();
            var touch = new Regex(@"(?<![A-Za-z0-9_])(Wallet\.|KesarCredits\.|PlayerPrefs)");
            var floats = new Regex(@"\b(float|Mathf)\b");
            foreach (var f in files)
                foreach (var (line, n) in File.ReadAllLines(f).Select((l, i) => (l, i + 1)))
                {
                    var code = line.Contains("//") ? line.Substring(0, line.IndexOf("//", StringComparison.Ordinal)) : line;
                    if (touch.IsMatch(code)) bad.Add($"{Path.GetFileName(f)}:{n} touches {touch.Match(code).Value}");
                    if (floats.IsMatch(code)) bad.Add($"{Path.GetFileName(f)}:{n} uses {floats.Match(code).Value}");
                }
            ok(files.Count >= 6 && bad.Count == 0, $"the {files.Count} new money files never touch Wallet, KesarCredits or PlayerPrefs and use no float ({(bad.Count == 0 ? "clean" : string.Join("; ", bad))})");
        }
    }
}
#endif
