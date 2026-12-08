using System;
using System.IO;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// The five identities of Docs/MULTIPLAYER.md, kept apart (M1.5). <b>PlayerId</b> is the person on this device, made
/// once and kept in the profile folder's player.json; <b>ConnectionId</b> is NGO's client id and lives only in memory;
/// <b>WorldId</b>, <b>CharacterId</b> and <b>EntityId</b> belong to a world save (<see cref="CoopWorld"/>). All are
/// prefixed GUIDs ("pl_", "wd_", "ch_", "en_", "rq_" for requests); none is ever an index, and no character is
/// "record #1". Holds no static state.
/// </summary>
public static class NetIds
{
    public static string New(string prefix) => prefix + Guid.NewGuid().ToString("N");

    /// <summary>True for an id this game made: the prefix, then 32 lower-case hex digits.</summary>
    public static bool IsValid(string id, string prefix)
    {
        if (id == null || id.Length != prefix.Length + 32 || !id.StartsWith(prefix, StringComparison.Ordinal)) return false;
        for (int i = prefix.Length; i < id.Length; i++)
        {
            char c = id[i];
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
        }
        return true;
    }

    /// <summary>The profile folder: persistentDataPath, or -fpskitnetdir &lt;folder&gt; (tests use separate folders).</summary>
    public static string ProfileRoot()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-fpskitnetdir");
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
    }

    [Serializable] class PlayerFile { public string playerId = ""; }

    /// <summary>This device's PlayerId, created on first use and never changed.</summary>
    public static string PlayerId(string root = null)
    {
        root ??= ProfileRoot();
        string path = Path.Combine(root, "player.json");
        try
        {
            if (File.Exists(path))
            {
                var f = JsonUtility.FromJson<PlayerFile>(File.ReadAllText(path));
                if (f != null && IsValid(f.playerId, "pl_")) return f.playerId;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[NetIds] {path} unreadable ({e.Message}); kept as .bad and a new PlayerId made");
            try { File.Copy(path, path + ".bad", true); } catch (Exception) { }
        }
        Directory.CreateDirectory(root);
        var made = new PlayerFile { playerId = New("pl_") };
        CoopWorld.WriteAtomic(path, JsonUtility.ToJson(made, true));
        return made.playerId;
    }
}

/// <summary>
/// A position in true world coordinates as sent on the wire: the 256 m tile and the offset inside it, so it is exact
/// anywhere in the basin and independent of any machine's floating origin (Docs/MULTIPLAYER.md "Coordinates").
/// </summary>
public struct WorldPos : INetworkSerializable, IEquatable<WorldPos>
{
    public const float Tile = 256f;
    public short tileX, tileZ;
    public Vector3 offset;

    public static WorldPos FromTrue(Vector3 p)
    {
        int tx = Mathf.FloorToInt(p.x / Tile), tz = Mathf.FloorToInt(p.z / Tile);
        return new WorldPos { tileX = (short)tx, tileZ = (short)tz, offset = new Vector3(p.x - tx * Tile, p.y, p.z - tz * Tile) };
    }

    /// <summary>From a local position on this machine (its own floating origin).</summary>
    public static WorldPos FromLocal(Vector3 local) => FromTrue(WorldStreamer.ToTrue(local));

    public Vector3 True => new Vector3(tileX * Tile + offset.x, offset.y, tileZ * Tile + offset.z);
    public Vector3 Local => WorldStreamer.ToLocal(True);

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref tileX);
        s.SerializeValue(ref tileZ);
        s.SerializeValue(ref offset);
    }

    public bool Equals(WorldPos o) => tileX == o.tileX && tileZ == o.tileZ && offset == o.offset;
    public override bool Equals(object o) => o is WorldPos w && Equals(w);
    public override int GetHashCode() => (tileX * 397) ^ tileZ ^ offset.GetHashCode();
    public override string ToString() => $"T({tileX},{tileZ})+({offset.x:0.00},{offset.y:0.00},{offset.z:0.00})";
}
