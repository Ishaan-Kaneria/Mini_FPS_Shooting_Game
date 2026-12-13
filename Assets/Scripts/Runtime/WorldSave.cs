using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The open world's save: where the player is, and what has happened to the world. One versioned JSON file in
/// <see cref="Application.persistentDataPath"/> (IndexedDB on the web), beside the PlayerPrefs stores, which it does
/// not replace: coins stay in <see cref="Wallet"/>, gear in <see cref="Loadout"/>, the name in
/// <see cref="PlayerProfile"/>. Those are small facts read everywhere; this is one document read when a world
/// opens and written at safe points (an autosave, a death, leaving), never every frame.
///
/// Unlike the PlayerPrefs accessors this keeps the document it read, because parsing a file on every question
/// would cost a disk read a frame. The copy is cleared in a <c>SubsystemRegistration</c> hook (domain reload is
/// off), so a second press of Play reads the file again rather than inheriting the first session's world.
///
/// Docs/PHASE1_DESIGN.md section 4.
/// </summary>
public static class WorldSave
{
    /// <summary>Raised when the format changes; <see cref="Load"/> upgrades older files in <see cref="Upgrade"/>.</summary>
    public const int Version = 1;

    public const string FileName = "world.json";

    [Serializable]
    public class District
    {
        /// <summary>The district's scene name: the same key <see cref="ArenaCatalog.Entry.ProgressKey"/> uses.</summary>
        public string key = "";

        /// <summary>0-1: how much of it the Sovereign has lost. Drives patrols, prices, rebels (later phases).</summary>
        public float control;

        /// <summary>Kills made here: until jobs and towers exist, how hard the district pushes back.</summary>
        public int kills;
    }

    [Serializable]
    public class State
    {
        public int version = Version;

        /// <summary>The planet the player is on. One world map per planet.</summary>
        public string planet = "Earth";

        /// <summary>The district scene the player was last in, or empty on a new world.</summary>
        public string district = "";

        /// <summary>Where they stood and which way they faced, in that district. Valid when <see cref="hasPosition"/>.</summary>
        public bool hasPosition;
        public Vector3 position;
        public float yaw;

        public int deaths;
        public float playSeconds;

        /// <summary>Story and world facts, by name ("met_ruth", "tower_desert_1_silenced"). Order means nothing.</summary>
        public List<string> flags = new List<string>();

        public List<District> districts = new List<District>();
    }

    static State _current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _current = null;

    /// <summary>Where the file lives. Public so a test can say what it read.</summary>
    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>The world as last loaded or changed. Read from disk on first use; a fresh world when there is none.</summary>
    public static State Current => _current ??= Load();

    /// <summary>True when there is a saved world to continue.</summary>
    public static bool Exists => File.Exists(FilePath);

    /// <summary>
    /// Reads the file. A missing file is a new world; a file that will not parse is kept aside as
    /// <c>world.json.bad</c> (never silently overwritten: it is somebody's hours) and a new world starts.
    /// </summary>
    public static State Load()
    {
        string path = FilePath;
        if (!File.Exists(path)) return new State();

        try
        {
            return Parse(File.ReadAllText(path));
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[WorldSave] {path} could not be read ({e.Message}); kept as {FileName}.bad and a new world started.");
            try { File.Copy(path, path + ".bad", overwrite: true); } catch (Exception) { /* keeping it is best effort */ }
            return new State();
        }
    }

    /// <summary>Reads a v1 document's text without touching any file (Save v2's migration copies from it).</summary>
    public static State Parse(string json)
    {
        var state = JsonUtility.FromJson<State>(json);
        if (state == null) throw new InvalidDataException("empty document");
        return Upgrade(state);
    }

    /// <summary>Brings an older document up to <see cref="Version"/>. Nothing to do yet: version 1 is the first.</summary>
    static State Upgrade(State state)
    {
        state.flags ??= new List<string>();
        state.districts ??= new List<District>();
        state.version = Version;
        return state;
    }

    /// <summary>
    /// Writes <see cref="Current"/> to disk: to a temporary file first, then over the old one, so a crash or a
    /// closed tab mid-write leaves the previous save rather than half of a new one.
    /// </summary>
    public static void Save()
    {
        var state = Current;
        state.version = Version;
        string path = FilePath;
        string temp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(temp, JsonUtility.ToJson(state, prettyPrint: true));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[WorldSave] Could not write {path}: {e.Message}");
        }
    }

    /// <summary>Forgets the world: New World. Coins and gear are not here and are not touched.</summary>
    public static void Delete()
    {
        _current = new State();
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (Exception e) { Debug.LogWarning($"[WorldSave] Could not delete {FilePath}: {e.Message}"); }
    }

    /// <summary>The record for a district, made on first use.</summary>
    public static District DistrictFor(string key)
    {
        key ??= "";
        var list = Current.districts;
        foreach (var d in list) if (d != null && d.key == key) return d;
        var made = new District { key = key };
        list.Add(made);
        return made;
    }

    public static bool HasFlag(string flag) => !string.IsNullOrEmpty(flag) && Current.flags.Contains(flag);

    public static void SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag) || Current.flags.Contains(flag)) return;
        Current.flags.Add(flag);
    }
}
