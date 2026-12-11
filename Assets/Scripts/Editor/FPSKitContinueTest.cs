#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// CONTINUE through a full quit and relaunch, in two Unity processes (Tools/continue-test.sh runs them):
    ///
    ///   <b>Session A</b> (<see cref="SessionA"/>): a new world in the Warehouse with a known wallet. Two deaths with the
    ///   same carried cash, one just before an autosave and one just after, each with position, carried cash and
    ///   wallet recorded. Then the player walks to a spot, picks up cash he does not bank, and the game quits
    ///   (leaving play mode runs the same OnApplicationQuit a closed game does). The process exits.
    ///
    ///   <b>Session B</b> (<see cref="SessionB"/>): a new process. The menu loads, the Warehouse card must read
    ///   CONTINUE, its button path (<see cref="MainMenuController.EnterWorld"/>) is taken, and the player must stand
    ///   where he quit, carrying nothing, with the unbanked cash in the wallet.
    ///
    /// <b>His real save and wallet</b> are copied to Library/FPSKitTestBackup before session A touches anything and put
    /// back at the end of session B, pass or fail (<see cref="Restore"/> does it alone if B never ran). A backup left
    /// from a crashed run is never overwritten: session A refuses to start until it has been restored.
    /// Results: Build/ContinueTest/report.txt.
    /// </summary>
    public static class FPSKitContinueTest
    {
        const string ScenePath = "Assets/FPSKit_Generated/Scenes/IndustrialWarehouse.unity";
        const string MenuPath = "Assets/FPSKit_Generated/Scenes/Menu.unity";
        const string District = "IndustrialWarehouse";
        const string BackupDir = "Library/FPSKitTestBackup";
        const string ExpectFile = BackupDir + "/continue_expect.json";
        const string ReportDir = "Build/ContinueTest";
        const int StartWallet = 1000;
        const int Carried = 200;      // the same starting cash for both deaths
        const int QuitCarried = 80;   // picked up and never banked before the quit
        const double HardTimeout = 240.0;

        [Serializable]
        class Expectations
        {
            public Vector3 quitPosition;
            public int walletAtQuitStart;
            public int expectedWallet;
            public int deaths;
            public string report = "";
        }

        enum Phase { Enter, Load, Settle, BeforeAutosave, AwaitDeath1, AutosaveArm, AwaitAutosave, AfterAutosave, AwaitDeath2, Walk, Quit, AwaitQuit,
                     B_Enter, B_Menu, B_Continue, B_Judge }

        static Phase _phase;
        static double _startedAt, _until;
        static readonly List<string> Errors = new List<string>();
        static readonly StringBuilder Report = new StringBuilder();
        static int _walletMark;
        static Expectations _expect;

        // ================================================================== backup

        static string WorldBackup => BackupDir + "/world.json";
        static string WorldMissing => BackupDir + "/world.missing";
        static string PrefsBackup => BackupDir + "/wallet.txt";

        static void BackUp()
        {
            if (File.Exists(PrefsBackup))
                throw new Exception($"a backup from an earlier run is still in {BackupDir}: run FPSKitBatch.RestoreContinueBackup first (it holds the real save)");
            Directory.CreateDirectory(BackupDir);
            if (File.Exists(WorldSave.FilePath)) File.Copy(WorldSave.FilePath, WorldBackup, overwrite: true);
            else File.WriteAllText(WorldMissing, "no world save existed");
            File.WriteAllText(PrefsBackup, $"{PlayerPrefs.GetInt("FPSKit.Coins", 0)}\n{PlayerPrefs.GetInt("FPSKit.CoinsEarned", 0)}");
        }

        /// <summary>Puts his real save and wallet back. Safe to run with no backup present.</summary>
        public static void Restore()
        {
            if (!File.Exists(PrefsBackup)) { Debug.Log("[FPSKitBatch] continue backup: nothing to restore"); return; }
            if (File.Exists(WorldBackup)) File.Copy(WorldBackup, WorldSave.FilePath, overwrite: true);
            else if (File.Exists(WorldMissing) && File.Exists(WorldSave.FilePath)) File.Delete(WorldSave.FilePath);
            var lines = File.ReadAllLines(PrefsBackup);
            PlayerPrefs.SetInt("FPSKit.Coins", int.Parse(lines[0]));
            PlayerPrefs.SetInt("FPSKit.CoinsEarned", int.Parse(lines[1]));
            PlayerPrefs.Save();
            foreach (var f in new[] { WorldBackup, WorldMissing, PrefsBackup, ExpectFile }) if (File.Exists(f)) File.Delete(f);
            Debug.Log($"[FPSKitBatch] continue backup restored: wallet {lines[0]}, world save {(File.Exists(WorldSave.FilePath) ? "put back" : "none, as before")}");
        }

        // ================================================================== session A

        public static void SessionA()
        {
            try
            {
                Errors.Clear();
                Report.Clear();
                BackUp();
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                SaveMigration.Apply();
                FPSKitPlayMode.SuspendStartScene();
                _expect = new Expectations();
                Begin(Phase.Enter);
                Debug.Log("[FPSKitBatch] continue test, session A: two deaths around an autosave, then quit");
            }
            catch (Exception e) { Fail(e); }
        }

        // ================================================================== session B

        public static void SessionB()
        {
            try
            {
                Errors.Clear();
                Report.Clear();
                if (!File.Exists(ExpectFile)) throw new Exception("session A left no expectations: run SessionA first");
                _expect = JsonUtility.FromJson<Expectations>(File.ReadAllText(ExpectFile));
                Report.Append(_expect.report);
                EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
                SaveMigration.Apply();
                FPSKitPlayMode.SuspendStartScene();
                Begin(Phase.B_Enter);
                Debug.Log("[FPSKitBatch] continue test, session B: relaunch, CONTINUE from the menu");
            }
            catch (Exception e) { Restore(); Fail(e); }
        }

        static void Begin(Phase phase)
        {
            _phase = phase;
            _startedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        // ================================================================== the run

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _startedAt > HardTimeout)
                    throw new Exception($"continue test exceeded {HardTimeout}s in phase {_phase}");

                switch (_phase)
                {
                    case Phase.Enter:
                        if (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); return; }
                        WorldSave.Delete();
                        SetWallet(StartWallet);
                        WorldSession.Enter(District, "Warehouse");
                        EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                        Wait(4.0, Phase.Settle);
                        return;

                    case Phase.Settle:
                    {
                        if (Waiting()) return;
                        // No fight in this test: the district goes quiet, so only the test moves money.
                        var lm = Manager();
                        lm.worldRespawnQuiet = 100000f;
                        lm.ClearForRespawn();
                        _phase = Phase.BeforeAutosave;
                        return;
                    }

                    case Phase.BeforeAutosave:
                    {
                        // Death 1: carrying 200, no autosave since it was picked up.
                        WalkOff(12f);
                        Director().AddCoins(Carried);
                        _walletMark = Wallet.Balance;
                        Report.Append($"\nDEATH JUST BEFORE AN AUTOSAVE (start cash {Carried} carried, wallet {_walletMark})");
                        Health().Kill();
                        Wait(WorldDirector.Instance.respawnDelay + 1.0, Phase.AwaitDeath1);
                        return;
                    }

                    case Phase.AwaitDeath1:
                    {
                        if (Waiting() || WorldDirector.Instance.Respawning) return;
                        int lost = Mathf.FloorToInt(Carried * WorldSession.DeathCashShare);
                        Describe(out var pos, out var carried, out var wallet);
                        Expect(Near(pos, WorldDirector.Instance.StartPoint, 0.5f), $"death 1 respawned {new Vector2(pos.x - WorldDirector.Instance.StartPoint.x, pos.z - WorldDirector.Instance.StartPoint.z).magnitude:0.0} m from the way in");
                        Expect(carried == 0, $"death 1 left {carried} carried");
                        Expect(wallet == _walletMark + Carried - lost, $"death 1: wallet {wallet}, expected {_walletMark + Carried - lost}");
                        Report.Append($"\n  after: position {Fmt(pos)} (the way in), carried {carried}, wallet {wallet} ({Carried - lost} banked, {lost} lost)");
                        _phase = Phase.AutosaveArm;
                        return;
                    }

                    case Phase.AutosaveArm:
                    {
                        // Death 2: the same 200 carried, then the real autosave timer fires, then the death.
                        WalkOff(12f);
                        Director().AddCoins(Carried);
                        _walletMark = Wallet.Balance;
                        Report.Append($"\nDEATH JUST AFTER AN AUTOSAVE (start cash {Carried} carried, wallet {_walletMark})");
                        var field = typeof(WorldDirector).GetField("_nextAutosave", BindingFlags.NonPublic | BindingFlags.Instance);
                        field.SetValue(WorldDirector.Instance, 0f);
                        Wait(0.5, Phase.AwaitAutosave);
                        return;
                    }

                    case Phase.AwaitAutosave:
                    {
                        if (Waiting()) return;
                        Describe(out var pos, out var carried, out var wallet);
                        Expect(carried == 0 && wallet == _walletMark + Carried, $"the autosave did not bank: carried {carried}, wallet {wallet}");
                        Report.Append($"\n  autosave: carried {carried}, wallet {wallet}; saved position {Fmt(WorldSave.Load().position)}");
                        _walletMark = wallet;
                        Health().Kill();
                        Wait(WorldDirector.Instance.respawnDelay + 1.0, Phase.AwaitDeath2);
                        return;
                    }

                    case Phase.AwaitDeath2:
                    {
                        if (Waiting() || WorldDirector.Instance.Respawning) return;
                        Describe(out var pos, out var carried, out var wallet);
                        Expect(Near(pos, WorldDirector.Instance.StartPoint, 0.5f), "death 2 did not respawn at the way in");
                        Expect(carried == 0, $"death 2 left {carried} carried");
                        Expect(wallet == _walletMark, $"death 2 cost {_walletMark - wallet} after the autosave had banked it all");
                        Expect(WorldSession.LastDeathLoss == 0, $"death 2 says {WorldSession.LastDeathLoss} lost");
                        Report.Append($"\n  after: position {Fmt(pos)} (the way in), carried {carried}, wallet {wallet} (0 lost: the autosave had banked it)");
                        _phase = Phase.Walk;
                        return;
                    }

                    case Phase.Walk:
                    {
                        WalkOff(18f);
                        Director().AddCoins(QuitCarried);
                        Describe(out var pos, out var carried, out var wallet);
                        _expect.quitPosition = pos;
                        _expect.walletAtQuitStart = wallet;
                        _expect.expectedWallet = wallet + QuitCarried;
                        _expect.deaths = WorldSave.Current.deaths;
                        Report.Append($"\nQUIT with {carried} carried, unbanked, at {Fmt(pos)}, wallet {wallet}, deaths {_expect.deaths}");
                        Wait(0.5, Phase.Quit);
                        return;
                    }

                    case Phase.Quit:
                        if (Waiting()) return;
                        EditorApplication.ExitPlaymode();   // OnApplicationQuit, then every object destroyed: a closed game
                        _phase = Phase.AwaitQuit;
                        return;

                    case Phase.AwaitQuit:
                    {
                        if (EditorApplication.isPlaying) return;
                        var saved = WorldSave.Load();
                        Report.Append($"\n  on disk after the quit: district {saved.district}, position {Fmt(saved.position)}, deaths {saved.deaths}; wallet {Wallet.Balance}");
                        _expect.report = Report.ToString();
                        File.WriteAllText(ExpectFile, JsonUtility.ToJson(_expect, true));
                        EditorApplication.update -= Tick;
                        FPSKitPlayMode.RestoreStartScene();
                        if (Errors.Count > 0) { Restore(); Finish("session A"); return; }
                        Debug.Log($"[FPSKitBatch] continue test session A done; the process now exits (a full quit).{Report}");
                        EditorApplication.Exit(0);
                        return;
                    }

                    // ---------------------------------------------------------- B
                    case Phase.B_Enter:
                        if (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); return; }
                        EditorSceneManager.LoadSceneInPlayMode(MenuPath, new LoadSceneParameters(LoadSceneMode.Single));
                        Wait(4.0, Phase.B_Menu);
                        return;

                    case Phase.B_Menu:
                    {
                        if (Waiting()) return;
                        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
                        if (menu == null) throw new Exception("the menu has no MainMenuController");
                        ArenaCatalog.Entry entry = null;
                        if (menu.catalog != null) foreach (var a in menu.catalog.arenas) if (a != null && a.sceneName == District) entry = a;
                        if (entry == null) throw new Exception($"the menu's catalog has no {District}");
                        menu.Select(entry);
                        var card = UnityEngine.Object.FindAnyObjectByType<MissionCard>(FindObjectsInactive.Include);
                        string label = card != null && card.playButton != null && card.playButton.label != null ? card.playButton.label.text : "(no card)";
                        Expect(label == "CONTINUE", $"the {District} card reads \"{label}\", not CONTINUE");
                        Report.Append($"\nRELAUNCH: the menu card reads \"{label}\"; wallet before entering {Wallet.Balance}");
                        menu.EnterWorld(entry);
                        Wait(6.0, Phase.B_Judge);
                        return;
                    }

                    case Phase.B_Judge:
                    {
                        if (Waiting()) return;
                        Describe(out var pos, out var carried, out var wallet);
                        float off = Vector3.Distance(pos, _expect.quitPosition);
                        Expect(WorldSession.Active && Manager().IsWorld, "CONTINUE did not enter the world");
                        Expect(off < 0.6f, $"CONTINUE put the player {off:0.00} m from where he quit");
                        Expect(carried == 0, $"carrying {carried} after the relaunch");
                        Expect(wallet == _expect.expectedWallet, $"wallet {wallet} after the relaunch, expected {_expect.expectedWallet} (the {QuitCarried} carried at the quit banked)");
                        Expect(WorldSave.Current.deaths == _expect.deaths, $"deaths {WorldSave.Current.deaths}, expected {_expect.deaths}");
                        Report.Append($"\n  after CONTINUE: position {Fmt(pos)} ({off:0.00} m from the quit spot), carried {carried}, wallet {wallet}, deaths {WorldSave.Current.deaths}");
                        WorldDirector.LeaveWorld();
                        EditorApplication.update -= Tick;
                        EditorApplication.ExitPlaymode();
                        EditorApplication.delayCall += () =>
                        {
                            Restore();
                            FPSKitPlayMode.RestoreStartScene();
                            Finish("session B");
                        };
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Errors.Add(e.Message);
                EditorApplication.update -= Tick;
                if (EditorApplication.isPlaying) { NetSession.Stop(); WorldSession.Leave(); }
                Restore();
                FPSKitPlayMode.RestoreStartScene();
                Finish(_phase.ToString().StartsWith("B_") ? "session B" : "session A");
            }
        }

        // ================================================================== helpers

        static void WalkOff(float metres)
        {
            var motor = Motor();
            var from = motor.transform.position;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f;
                var want = from + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * metres;
                if (NavMesh.SamplePosition(want, out var hit, 2f, NavMesh.AllAreas))
                {
                    motor.Teleport(hit.position + Vector3.up * 0.05f, motor.transform.eulerAngles.y);
                    return;
                }
            }
            throw new Exception($"no walkable ground {metres} m from the way in");
        }

        static void Describe(out Vector3 pos, out int carried, out int wallet)
        {
            pos = WorldStreamer.ToTrue(Motor().transform.position);
            carried = Director().CoinsEarned;
            wallet = Wallet.Balance;
        }

        static void SetWallet(int coins)
        {
            PlayerPrefs.SetInt("FPSKit.Coins", coins);
            PlayerPrefs.Save();
        }

        /// <summary>On the ground plane: the way in is recorded where the scene stands the player, about a metre above the floor he drops to.</summary>
        static bool Near(Vector3 a, Vector3 b, float d) => new Vector2(a.x - b.x, a.z - b.z).magnitude <= d;
        static string Fmt(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

        static LevelManager Manager() => UnityEngine.Object.FindAnyObjectByType<LevelManager>() ?? throw new Exception("no LevelManager");
        static GameDirector Director() => GameDirector.Instance != null ? GameDirector.Instance : throw new Exception("no GameDirector");
        static PlayerMotor Motor() => UnityEngine.Object.FindAnyObjectByType<PlayerMotor>() ?? throw new Exception("no PlayerMotor");
        static Health Health() => (Motor().GetComponentInParent<Health>() ?? Motor().GetComponentInChildren<Health>()) ?? throw new Exception("no player Health");

        static void Expect(bool ok, string problem)
        {
            if (!ok && !Errors.Contains(problem)) Errors.Add(problem);
        }

        static void Wait(double seconds, Phase next)
        {
            _until = EditorApplication.timeSinceStartup + seconds;
            _phase = next;
        }

        static bool Waiting() => EditorApplication.timeSinceStartup < _until;

        static void Fail(Exception e)
        {
            EditorApplication.update -= Tick;
            FPSKitPlayMode.RestoreStartScene();
            Debug.LogError($"[FPSKitBatch] FAILED: {e}");
            EditorApplication.Exit(1);
        }

        static void Finish(string which)
        {
            Directory.CreateDirectory(ReportDir);
            var problems = new StringBuilder();
            foreach (var e in Errors) problems.Append($"\n  - {e}");
            string verdict = Errors.Count > 0 ? $"verify continue FAILED in {which}:{problems}" : "verify continue passed";
            File.WriteAllText(ReportDir + "/report.txt", verdict + "\n" + Report);
            if (Errors.Count > 0) { Debug.LogError($"[FPSKitBatch] {verdict}\n{Report}"); EditorApplication.Exit(1); return; }
            Debug.Log($"[FPSKitBatch] {verdict}.{Report}");
            EditorApplication.Exit(0);
        }
    }
}
#endif
