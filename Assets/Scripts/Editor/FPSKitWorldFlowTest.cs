#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Plays a district as the open world and proves the rules that replaced the level's (Docs/PHASE1_DESIGN.md
    /// section 2): the world runs with no clock and no level ending, the single-player host is up and is the
    /// authority, the population fills to its target and no further, kills pay into the carried cash and the
    /// district's record, a death respawns at the way in with a quarter of the carried cash lost and the rest
    /// banked, and leaving banks, saves and stops the host.
    ///
    /// <b>It borrows the player's real save and wallet</b> (the editor's persistentDataPath and PlayerPrefs are the
    /// ones he plays with), so both are copied before and put back after, pass or fail.
    ///
    /// Each assertion is one a deleted rule would fail: a death that ends the level leaves IsFinished set; a death
    /// with no penalty banks the whole amount; a population with no cap overfills.
    /// </summary>
    public static class FPSKitWorldFlowTest
    {
        const string ScenePath = "Assets/FPSKit_Generated/Scenes/IndustrialWarehouse.unity";
        const string District = "IndustrialWarehouse";
        const double HardTimeout = 240.0;

        enum Phase { Enter, Load, Check, Populate, Kill, Die, AwaitRespawn, Leave, Judge }

        static Phase _phase;
        static double _startedAt, _until;
        static readonly List<string> Errors = new List<string>();
        static readonly StringBuilder Notes = new StringBuilder();

        // Borrowed from the player, given back in Detach.
        static string _savedWorld;
        static bool _hadWorld;
        static int _coins, _earned;
        static bool _borrowed;

        static int _walletBefore, _carried, _killsBefore;
        static int _peakAlive;

        public static void VerifyWorldFlow()
        {
            try
            {
                if (!File.Exists(ScenePath)) throw new Exception($"{ScenePath} does not exist. Build it first.");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                Errors.Clear();
                Notes.Clear();
                _peakAlive = 0;

                Borrow();
                SaveMigration.Apply();
                FPSKitPlayMode.SuspendStartScene();

                _phase = Phase.Enter;
                _startedAt = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                Debug.Log("[FPSKitBatch] world flow test: no clock, host up, population capped, death respawns at a cost, leaving banks and saves");
            }
            catch (Exception e)
            {
                Detach();
                Debug.LogError($"[FPSKitBatch] FAILED: {e}");
                EditorApplication.Exit(1);
            }
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _startedAt > HardTimeout)
                    throw new Exception($"world flow test exceeded {HardTimeout}s in phase {_phase}");

                switch (_phase)
                {
                    case Phase.Enter:
                        if (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); return; }
                        // Entering play mode clears every static (domain reload is off), so the world is entered
                        // now and the district loaded again into it, as the menu does.
                        WorldSave.Delete();
                        WorldSession.Enter(District, "Test District");
                        EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
                        Wait(4.0, Phase.Check);
                        return;

                    case Phase.Check:
                    {
                        if (Waiting()) return;
                        var m = Manager();
                        Expect(m.IsWorld, "the district did not start as the open world");
                        Expect(WorldDirector.Instance != null, "no WorldDirector was added");
                        Expect(m.IsRunning && !m.IsFinished, "the world is not running");
                        Expect(m.TimeLimit <= 0f, $"the world has a clock ({m.TimeLimit:0}s)");
                        Expect(NetSession.Running, "the single-player host did not start");
                        Expect(NetSession.IsAuthority, "this machine is not the authority in single player");
                        // Offline stays on the device: bound and listening on the loopback only, approving nobody but itself.
                        var utp = Unity.Netcode.NetworkManager.Singleton?.NetworkConfig.NetworkTransport as Unity.Netcode.Transports.UTP.UnityTransport;
                        Expect(utp != null && utp.ConnectionData.Address == NetSession.Loopback && utp.ConnectionData.ServerListenAddress == NetSession.Loopback,
                               $"the single-player host is not loopback-only (address {utp?.ConnectionData.Address}, listening on {utp?.ConnectionData.ServerListenAddress})");
                        Expect(Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.NetworkConfig.ConnectionApproval,
                               "the single-player host approves connections without checking them");
                        var probeReq = new Unity.Netcode.NetworkManager.ConnectionApprovalRequest { ClientNetworkId = 7 };
                        var probeResp = new Unity.Netcode.NetworkManager.ConnectionApprovalResponse();
                        NetSession.ApproveOnlySelf(probeReq, probeResp);
                        Expect(!probeResp.Approved, "the single-player host would admit another connection");
                        Notes.Append($"\n  host up: {NetSession.Running}, players {NetSession.PlayerCount}, target {m.WorldTarget}");
                        Wait(14.0, Phase.Populate);
                        return;
                    }

                    case Phase.Populate:
                    {
                        var m = Manager();
                        _peakAlive = Mathf.Max(_peakAlive, m.AliveCount);
                        if (Waiting()) return;
                        Expect(_peakAlive > 0, "nothing spawned in 14 s");
                        Expect(_peakAlive <= m.WorldTarget, $"the population overfilled: {_peakAlive} alive, target {m.WorldTarget}");
                        Notes.Append($"\n  population peaked at {_peakAlive} of {m.WorldTarget}");
                        _killsBefore = WorldSave.DistrictFor(District).kills;
                        m.KillAllEnemies();
                        Wait(1.0, Phase.Kill);
                        return;
                    }

                    case Phase.Kill:
                    {
                        if (Waiting()) return;
                        var m = Manager();
                        var d = GameDirector.Instance;
                        int kills = WorldSave.DistrictFor(District).kills - _killsBefore;
                        Expect(m.Killed > 0, "killing everyone counted no kills");
                        Expect(kills == m.Killed, $"the district recorded {kills} kills, the HUD {m.Killed}");
                        Expect(d != null && d.CoinsEarned > 0, "kills put no cash in the player's pocket");
                        _carried = d != null ? d.CoinsEarned : 0;
                        _walletBefore = Wallet.Balance;
                        Notes.Append($"\n  {m.Killed} killed, carrying {_carried}");
                        _phase = Phase.Die;
                        return;
                    }

                    case Phase.Die:
                    {
                        var player = GameObject.FindGameObjectWithTag("Player");
                        var health = player != null ? player.GetComponentInParent<Health>() : null;
                        if (health == null) throw new Exception("no player Health to kill");
                        // Walk off the way in, so the respawn has somewhere to bring him back from.
                        var motor = player.GetComponentInParent<PlayerMotor>();
                        if (motor != null) motor.Teleport(motor.transform.position + motor.transform.forward * 2f, motor.transform.eulerAngles.y);
                        health.Kill();
                        Wait(1.0, Phase.AwaitRespawn);
                        return;
                    }

                    case Phase.AwaitRespawn:
                    {
                        var m = Manager();
                        if (Waiting()) return;
                        if (WorldDirector.Instance != null && WorldDirector.Instance.Respawning)
                        {
                            Expect(!m.IsFinished, "a death in the world ended it like a level");
                            return;
                        }
                        Expect(!m.IsFinished, "a death in the world ended it like a level");
                        var player = GameObject.FindGameObjectWithTag("Player");
                        var health = player.GetComponentInParent<Health>();
                        Expect(!health.IsDead, "the player was not brought back");
                        float off = Vector3.Distance(player.GetComponentInParent<PlayerMotor>().transform.position, WorldDirector.Instance.StartPoint);
                        Expect(off < 0.5f, $"the respawn is {off:0.0} m from the way in");
                        int lost = Mathf.FloorToInt(_carried * WorldSession.DeathCashShare);
                        int banked = Wallet.Balance - _walletBefore;
                        Expect(banked == _carried - lost, $"a death banked {banked} of {_carried} carried; expected {_carried - lost} ({lost} lost)");
                        Expect(WorldSession.LastDeathLoss == lost, $"the death says {WorldSession.LastDeathLoss} lost, not {lost}");
                        Expect(GameDirector.Instance.CoinsEarned == 0, "cash still carried after the death banked it");
                        Expect(WorldSave.Current.deaths == 1, $"deaths recorded: {WorldSave.Current.deaths}");
                        Notes.Append($"\n  death: {banked} banked, {lost} lost");
                        _phase = Phase.Leave;
                        return;
                    }

                    case Phase.Leave:
                    {
                        WorldDirector.LeaveWorld();
                        Wait(1.0, Phase.Judge);
                        return;
                    }

                    case Phase.Judge:
                    {
                        if (Waiting()) return;
                        Expect(!WorldSession.Active, "leaving did not end the world session");
                        Expect(!NetSession.Running, "leaving did not stop the host");
                        Expect(File.Exists(WorldSave.FilePath), "leaving wrote no save");
                        var read = WorldSave.Load();
                        Expect(read.district == District, $"the save names district \"{read.district}\"");
                        Expect(read.hasPosition, "the save has no position");
                        Expect(read.deaths == 1, $"the save has {read.deaths} deaths");
                        Expect(read.districts.Exists(x => x.key == District && x.kills > 0), "the save lost the district's kills");
                        // Save v2 mirror at the same safe point: migrated once, written, read back identical, matches v1
                        Expect(SaveV2Live.LastResult.Contains("read back identical"), $"Save v2 at leaving: {SaveV2Live.LastResult}");
                        var mk = SaveV2Migration.ReadMarker();
                        var v2w = mk != null ? SaveV2.Load(mk.worldId) : null;
                        Expect(v2w != null && v2w.story.deaths == read.deaths && v2w.characters.TryGetValue(SaveV2Migration.LocalCharacter, out var v2c)
                               && v2c.district == read.district && Math.Abs(v2c.x - read.position.x) < 1e-3 && Math.Abs(v2c.z - read.position.z) < 1e-3,
                               "Save v2 does not mirror the v1 save (deaths, district, position)");
                        Finish();
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Errors.Add(e.Message);
                Finish();
            }
        }

        static LevelManager Manager()
        {
            var m = UnityEngine.Object.FindAnyObjectByType<LevelManager>();
            if (m == null) throw new Exception("the district has no LevelManager");
            return m;
        }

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

        static void Borrow()
        {
            _hadWorld = File.Exists(WorldSave.FilePath);
            _savedWorld = _hadWorld ? File.ReadAllText(WorldSave.FilePath) : null;
            _coins = PlayerPrefs.GetInt("FPSKit.Coins", 0);
            _earned = PlayerPrefs.GetInt("FPSKit.CoinsEarned", 0);
            // Save v2 writes only into an isolated folder during the test, never next to his real save
            string v2 = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp", "WorldFlowSaveV2", SaveV2.Folder);
            if (Directory.Exists(Path.GetDirectoryName(v2))) Directory.Delete(Path.GetDirectoryName(v2), true);
            SaveV2.RootOverride = v2;
            _borrowed = true;
        }

        static void GiveBack()
        {
            if (!_borrowed) return;
            _borrowed = false;
            SaveV2.RootOverride = null;
            try
            {
                if (_hadWorld) File.WriteAllText(WorldSave.FilePath, _savedWorld);
                else if (File.Exists(WorldSave.FilePath)) File.Delete(WorldSave.FilePath);
            }
            catch (Exception e) { Debug.LogError($"[FPSKitBatch] could not restore {WorldSave.FilePath}: {e.Message}"); }
            PlayerPrefs.SetInt("FPSKit.Coins", _coins);
            PlayerPrefs.SetInt("FPSKit.CoinsEarned", _earned);
            PlayerPrefs.Save();
        }

        static void Detach()
        {
            EditorApplication.update -= Tick;
            if (EditorApplication.isPlaying)
            {
                NetSession.Stop();
                WorldSession.Leave();
            }
            GiveBack();
            FPSKitPlayMode.RestoreStartScene();
        }

        static void Finish()
        {
            Detach();
            if (Errors.Count > 0)
            {
                var problems = new StringBuilder();
                foreach (var e in Errors) problems.Append($"\n  - {e}");
                Debug.LogError($"[FPSKitBatch] verify world flow FAILED:{problems}\n{Notes}");
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[FPSKitBatch] verify world flow passed.{Notes}");
            EditorApplication.Exit(0);
        }
    }
}
#endif
