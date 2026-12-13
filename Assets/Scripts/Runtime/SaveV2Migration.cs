using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

/// <summary>
/// Save v1 -> v2 by copy, never by conversion (SAVE_V2_PROPOSAL.md section 7, approved 2026-12-13). Reads world.json v1
/// and the PlayerPrefs coin balance, writes a new world folder, loads it back and compares, then writes the marker
/// worlds/migrated-from-v1.json with the source hashes. world.json and PlayerPrefs are only read. Runs once: with the
/// marker present it does nothing. SaveMigration.Version is never raised (it would erase PlayerPrefs).
/// </summary>
public static class SaveV2Migration
{
    public const string MarkerFile = "migrated-from-v1.json";
    public const string LocalPlayer = "local", LocalCharacter = "C-local";

    [Serializable] public class Marker { public string worldId, v1Sha256, migratedUtc; public int walletBalance, lifetimeEarned; public long v1Bytes; }

    /// <summary>What v1 holds, read without changing it (tests pass their own).</summary>
    public struct V1Source { public string worldJsonPath; public int walletBalance, lifetimeEarned; public string playerName; }

    public static V1Source FromLive() => new V1Source
    {
        worldJsonPath = WorldSave.FilePath, walletBalance = Wallet.Balance, lifetimeEarned = Wallet.LifetimeEarned, playerName = PlayerProfile.Name,
    };

    public static string MarkerPath => Path.Combine(SaveV2.Root, MarkerFile);

    public static Marker ReadMarker() => File.Exists(MarkerPath) ? JsonUtility.FromJson<Marker>(File.ReadAllText(MarkerPath)) : null;

    static string ShaHex(byte[] b) { using var h = SHA256.Create(); return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }

    /// <summary>Copies v1 into a new v2 world once. Returns (world id, whether this call migrated).</summary>
    public static (string worldId, bool migrated) Migrate(V1Source src)
    {
        var mk = ReadMarker();
        if (mk != null && Directory.Exists(SaveV2.WorldDir(mk.worldId))) return (mk.worldId, false);

        byte[] v1 = File.Exists(src.worldJsonPath) ? File.ReadAllBytes(src.worldJsonPath) : Array.Empty<byte>();
        var state = v1.Length > 0 ? WorldSave.Parse(System.Text.Encoding.UTF8.GetString(v1)) : new WorldSave.State();
        string v1Sha = ShaHex(v1);
        string worldId = "W-" + ShaHex(System.Text.Encoding.UTF8.GetBytes(v1Sha + "|" + src.walletBalance + "|" + src.lifetimeEarned)).Substring(0, 12);

        var w = new SaveV2.World { worldId = worldId };
        w.meta.createdUtc = DateTime.UtcNow.ToString("o");
        w.meta.migratedFrom = "v1 world.json sha256 " + v1Sha;
        w.meta.gameDay = GameClock.GameDaysFromSeconds(state.playSeconds);   // TIME-001
        w.story.planet = state.planet; w.story.deaths = state.deaths; w.story.playSeconds = state.playSeconds;
        w.story.flags = state.flags.ToList();
        w.story.districts = state.districts.Where(d => d != null).Select(d => new SaveV2.DistrictState { key = d.key, control = d.control, kills = d.kills }).ToList();
        var c = new SaveV2.Character
        {
            id = LocalCharacter, name = src.playerName ?? "", district = state.district, hasPosition = state.hasPosition,
            x = state.position.x, y = state.position.y, z = state.position.z, yaw = state.yaw, moneyAccount = "ACC-" + LocalCharacter,
        };
        w.characters[c.id] = c;
        w.roster.players.Add(new SaveV2.RosterEntry { playerId = LocalPlayer, characterId = c.id });
        // the ledger mirrors the Wallet (Wallet stays the menu's reader until the ledger is verified: proposal 7.3)
        w.ledger.AccountFor(c.moneyAccount, c.id);
        w.ledger.Apply(new SaveV2.Transaction { id = "TX-v1-opening", to = c.moneyAccount, amount = src.walletBalance, reason = "v1 wallet balance", gameDay = w.meta.gameDay });

        SaveV2.Write(w, authority: true);
        var back = SaveV2.Load(worldId);
        if (back == null || back.badSections.Count > 0 || SaveV2.Fingerprint(back) != SaveV2.Fingerprint(w))
            throw new InvalidDataException($"SaveV2Migration: {worldId} did not read back identical; no marker written, v1 untouched");

        var marker = new Marker { worldId = worldId, v1Sha256 = v1Sha, v1Bytes = v1.Length, walletBalance = src.walletBalance, lifetimeEarned = src.lifetimeEarned, migratedUtc = DateTime.UtcNow.ToString("o") };
        string tmp = MarkerPath + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(marker, true));
        if (File.Exists(MarkerPath)) File.Replace(tmp, MarkerPath, null); else File.Move(tmp, MarkerPath);
        return (worldId, true);
    }
}

/// <summary>
/// Save v2 in the running game: at every safe point where v1 is saved (autosave, leaving, death, return to start), the
/// authority migrates once, then mirrors the world into v2 and reads it back. v1 stays the game's reader and is written
/// exactly as before, so nothing can be lost while v2 is verified. Off with Tools/save-v2-rollback.sh (the flag file
/// savev2.off next to worlds/); errors are logged and never stop the game.
/// </summary>
public static class SaveV2Live
{
    public const string OffFlag = "savev2.off";
    public static string OffPath => Path.Combine(Path.GetDirectoryName(SaveV2.Root), OffFlag);
    public static bool Enabled => !File.Exists(OffPath);
    /// <summary>The last safe point's result, for checks and the log.</summary>
    public static string LastResult = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearStatics() { LastResult = ""; }

    public static void AtSafePoint(bool authority) => AtSafePoint(authority, SaveV2Migration.FromLive(), WorldSave.Current);

    public static void AtSafePoint(bool authority, SaveV2Migration.V1Source src, WorldSave.State v1)
    {
        if (!authority) { LastResult = "not the authority: nothing written"; return; }
        if (!Enabled) { LastResult = "off (savev2.off)"; return; }
        try
        {
            var (id, _) = SaveV2Migration.Migrate(src);
            var w = SaveV2.Load(id);
            if (w == null) { LastResult = "no world " + id; return; }
            if (w.readOnly) { LastResult = id + " is read-only (newer version)"; return; }
            w.story.planet = v1.planet; w.story.deaths = v1.deaths; w.story.playSeconds = v1.playSeconds;
            w.story.flags = v1.flags.ToList();
            w.story.districts = v1.districts.Where(d => d != null).Select(d => new SaveV2.DistrictState { key = d.key, control = d.control, kills = d.kills }).ToList();
            w.meta.gameDay = GameClock.GameDaysFromSeconds(v1.playSeconds);   // TIME-001
            if (!w.characters.TryGetValue(SaveV2Migration.LocalCharacter, out var c)) w.characters[SaveV2Migration.LocalCharacter] = c = new SaveV2.Character { id = SaveV2Migration.LocalCharacter, moneyAccount = "ACC-" + SaveV2Migration.LocalCharacter };
            c.name = src.playerName ?? c.name; c.district = v1.district; c.hasPosition = v1.hasPosition;
            c.x = v1.position.x; c.y = v1.position.y; c.z = v1.position.z; c.yaw = v1.yaw;
            // ledger mirror of the Wallet: one adjustment per safe point when they differ, id by save sequence (applies once)
            var acc = w.ledger.AccountFor(c.moneyAccount, c.id);
            long diff = src.walletBalance - acc.balance;
            if (diff != 0) w.ledger.Apply(new SaveV2.Transaction { id = $"TX-wallet-{w.seq + 1}", from = diff < 0 ? c.moneyAccount : "", to = diff > 0 ? c.moneyAccount : "", amount = Math.Abs(diff), reason = "wallet mirror", gameDay = w.meta.gameDay });
            int pruned = DroppedItems.Prune(w);   // ITEM-004
            long seq = SaveV2.Write(w, authority);
            var back = SaveV2.Load(id);
            bool ok = back != null && back.badSections.Count == 0 && SaveV2.Fingerprint(back) == SaveV2.Fingerprint(w);
            LastResult = $"{id} seq {seq}: {(ok ? "written and read back identical" : "READ-BACK MISMATCH")}; {pruned} dropped items expired";
            if (!ok) Debug.LogWarning("[SaveV2] " + LastResult);
        }
        catch (Exception e)
        {
            LastResult = "error: " + e.Message;
            Debug.LogWarning("[SaveV2] safe point skipped (v1 saved as usual): " + e.Message);
        }
    }
}
