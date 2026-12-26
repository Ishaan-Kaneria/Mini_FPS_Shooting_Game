using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// The careful way to keep a Save v2 world (FP1.5, Kesar). The same records and files as <see cref="Write"/>, and besides:
/// the save before is always kept whole (manifest.prev.json; two saves never share a file), every file is forced to the disk before
/// the manifest that names it takes over, a damaged file is copied aside before anything is written, and opening says plainly
/// which of six things it found. Nothing here touches Unity's main thread or the store's static folder, so a second thread can
/// write. The main game keeps using Write and Load as they were.
/// </summary>
public static partial class SaveV2
{
    public const string PreviousFile = "manifest.prev.json", DamagedFolder = "damaged";

    /// <summary>What opening a world found.</summary>
    public enum Found
    {
        /// <summary>There is no save.</summary>
        None,
        /// <summary>The newest save, whole.</summary>
        Whole,
        /// <summary>The newest save; a damaged part of it came from the save before, or is empty if that had none.</summary>
        Repaired,
        /// <summary>The newest save cannot be read at all: this is the one before.</summary>
        Previous,
        /// <summary>There is a save and nothing of it can be read.</summary>
        Unreadable,
        /// <summary>Written by a newer version of the game: never written over.</summary>
        Newer,
    }

    public sealed class Opened
    {
        public Found found; public World world;
        /// <summary>Parts that were damaged and came from the save before.</summary>
        public List<string> fromPrevious = new List<string>();
        /// <summary>Parts that were damaged in both and are empty now.</summary>
        public List<string> lost = new List<string>();
        /// <summary>Where the damaged files were copied, or null.</summary>
        public string keptIn;
    }

    /// <summary>A manifest that also knows its own hash, so a wrong one is never taken for a good one. Reads as a plain manifest too.</summary>
    [Serializable] sealed class SafeManifest : Manifest { public string self = ""; }

    /// <summary>One manifest file and what of it is readable.</summary>
    sealed class Reading
    {
        public bool exists; public string text; public SafeManifest man; public readonly Dictionary<string, string> good = new Dictionary<string, string>(StringComparer.Ordinal); public readonly List<string> bad = new List<string>();
        public bool Newer => man != null && (man.version > ManifestVersion || man.sections.Any(s => s.version > SectionVersion));
        public bool Whole => man != null && bad.Count == 0;
    }

    static readonly string[] Always = { "meta", "roster", "ledger", "story" };
    static readonly Regex Generation = new Regex(@"\.(\d{6,})\.json$", RegexOptions.CultureInvariant);

    static Reading Read(string dir, string file)
    {
        var r = new Reading(); string p = Path.Combine(dir, file); if (!File.Exists(p)) return r; r.exists = true;
        try
        {
            r.text = File.ReadAllText(p); var m = JsonUtility.FromJson<SafeManifest>(r.text); if (m == null || m.sections == null || string.IsNullOrEmpty(m.worldId)) return r;
            if (m.version > ManifestVersion) { r.man = m; }
            else { string self = m.self; m.self = ""; bool ok = self == Sha(JsonUtility.ToJson(m)); m.self = self; if (!ok || Always.Any(a => m.sections.All(s => s.section != a))) return r; r.man = m; }
        }
        catch (Exception) { return r; }
        foreach (var e in r.man.sections)
        {
            try { string json = File.ReadAllText(Path.Combine(dir, e.file)); if (Sha(json) != e.sha256) throw new InvalidDataException(); if (e.version <= SectionVersion) Apply(new World(), e.section, json); r.good[e.section] = json; }
            catch (Exception) { r.bad.Add(e.section); }
        }
        return r;
    }

    /// <summary>Every generation file of a world with its save number (not the copies in damaged/).</summary>
    static IEnumerable<(string file, long seq)> Generations(string dir)
    {
        string aside = Path.Combine(dir, DamagedFolder) + Path.DirectorySeparatorChar;
        foreach (var f in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories)) { if (f.StartsWith(aside, StringComparison.Ordinal)) continue; var m = Generation.Match(f); if (m.Success && long.TryParse(m.Groups[1].Value, out long s)) yield return (f, s); }
    }

    /// <summary>Opens a world and says what was there. Changes nothing but the damaged/ folder.</summary>
    public static Opened Open(string root, string worldId)
    {
        var o = new Opened(); string dir = Path.Combine(root, worldId); if (!Directory.Exists(dir)) return o;
        var now = Read(dir, ManifestFile); var prev = Read(dir, PreviousFile);
        if (!now.exists && !prev.exists)
        {
            // the very first save, stopped before it counted, leaves files of save 1 and no manifest: there was never a save
            if (Generations(dir).All(g => g.seq <= 1)) return o;
            o.found = Found.Unreadable; o.keptIn = KeepAll(dir); return o;
        }
        if (now.Newer || now.man == null && prev.Newer) { var r = now.Newer ? now : prev; o.found = Found.Newer; o.world = Make(worldId, r, null, o); o.world.readOnly = true; return o; }
        if (!now.Whole || prev.exists && !prev.Whole) o.keptIn = Keep(dir, now, prev);
        if (now.man != null) { o.world = Make(worldId, now, prev.man != null && !prev.Newer ? prev : null, o); o.found = now.Whole ? Found.Whole : Found.Repaired; }
        else if (prev.man != null) { o.world = Make(worldId, prev, null, o); o.found = Found.Previous; }
        else { o.found = Found.Unreadable; o.keptIn = KeepAll(dir); }
        return o;
    }

    static World Make(string worldId, Reading from, Reading spare, Opened o)
    {
        var w = new World { worldId = worldId, seq = from.man.seq };
        foreach (var kv in from.good) try { Apply(w, kv.Key, kv.Value); } catch (Exception) { }
        foreach (var s in from.bad)
        {
            w.badSections.Add(s);
            if (spare != null && spare.good.TryGetValue(s, out var json)) { Apply(w, s, json); o.fromPrevious.Add(s); } else o.lost.Add(s);
        }
        if (string.IsNullOrEmpty(w.meta.worldId)) w.meta.worldId = worldId;
        return w;
    }

    /// <summary>Copies a damaged save's files aside, once for the same damage.</summary>
    static string Keep(string dir, params Reading[] of)
    {
        var files = new List<string>();
        for (int i = 0; i < of.Length; i++)
        {
            var r = of[i]; if (!r.exists && i > 0 || r.Whole) continue; if (r.exists) files.Add(i == 0 ? ManifestFile : PreviousFile);
            if (r.man != null) foreach (var e in r.man.sections) if (r.bad.Contains(e.section)) files.Add(e.file);
        }
        return CopyAside(dir, files);
    }

    static string KeepAll(string dir) => CopyAside(dir, Generations(dir).Select(g => g.file.Substring(dir.Length + 1)).Concat(new[] { ManifestFile, PreviousFile }).ToList());

    static string CopyAside(string dir, List<string> files)
    {
        try
        {
            files = files.Distinct().Where(f => File.Exists(Path.Combine(dir, f))).OrderBy(f => f, StringComparer.Ordinal).ToList(); if (files.Count == 0) return null;
            string mark = Sha(string.Join("\n", files.Select(f => f + Sha(Convert.ToBase64String(File.ReadAllBytes(Path.Combine(dir, f))))))).Substring(0, 10), to = Path.Combine(dir, DamagedFolder, mark); if (Directory.Exists(to)) return to;
            string part = to + ".tmp"; if (Directory.Exists(part)) Directory.Delete(part, true);
            foreach (var f in files) { string t = Path.Combine(part, f); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(Path.Combine(dir, f), t, true); }
            Directory.Move(part, to); return to;
        }
        catch (IOException e) { Debug.LogWarning("[SaveV2] a damaged file could not be copied aside: " + e.Message); throw; }
    }

    /// <summary>Writes the world so that a stop at any moment, a power loss included, leaves the last good save or this one. Refused unless
    /// this process is the authority (IDENTITY-004). Returns the save's number.</summary>
    public static long WriteSafe(string root, World w, bool authority)
    {
        if (!authority) throw new InvalidOperationException("SaveV2: only the authority writes the world save (IDENTITY-004)");
        if (w.readOnly) throw new InvalidOperationException($"SaveV2: {w.worldId} was written by a newer version; opened read-only");
        if (string.IsNullOrEmpty(w.worldId)) throw new ArgumentException("SaveV2: world has no id");
        string dir = Path.Combine(root, w.worldId); Directory.CreateDirectory(dir);
        var now = Read(dir, ManifestFile); var prev = Read(dir, PreviousFile); if (now.Newer || prev.Newer) throw new InvalidOperationException("SaveV2: newer manifest on disk; refusing to downgrade");
        // damage that came while playing is kept too, before the manifest that shows it goes
        if (now.exists && !now.Whole || prev.exists && !prev.Whole) Keep(dir, now, prev);
        long seq = Math.Max(Math.Max(now.man?.seq ?? 0, prev.man?.seq ?? 0), Generations(dir).Select(g => g.seq).DefaultIfEmpty(0).Max()) + 1; w.meta.worldId = w.worldId; w.meta.saves = seq;
        var man = new SafeManifest { version = WrittenVersion(w), worldId = w.worldId, seq = seq, writtenUtc = DateTime.UtcNow.ToString("o") }; var dirs = new HashSet<string>(StringComparer.Ordinal) { dir };
        foreach (var (name, json) in Canonical(w))
        {
            // Every section is written again on purpose (M0 review, 2026-12-23): reusing an unchanged file would leave the save and the save before
            // sharing ONE copy, so damage to it would lose the section with nothing to repair it from (K-03). Measured cost: 0.378 ms main thread.
            string sha = Sha(json);
            string file = $"{name}.{seq:D6}.json", full = Path.Combine(dir, file); Directory.CreateDirectory(Path.GetDirectoryName(full)); dirs.Add(Path.GetDirectoryName(full));
            Step("section:" + name); ToDisk(full, json, "half:" + name);
            man.sections.Add(new Entry { section = name, file = file, sha256 = sha, version = SectionVersion, bytes = Encoding.UTF8.GetByteCount(json) });
        }
        Step("folders"); foreach (var d in dirs) FolderToDisk(d); FolderToDisk(root);
        man.self = Sha(JsonUtility.ToJson(man)); string text = JsonUtility.ToJson(man, true), mp = Path.Combine(dir, ManifestFile), pp = Path.Combine(dir, PreviousFile);
        Step("manifest-write"); ToDisk(mp + ".tmp", text, "manifest-half");
        // the save before: the newest one if it is good, else the one that is there already stays; the very first save is its own
        bool first = !now.exists && !prev.exists;
        if (now.Whole) { Step("previous-write"); ToDisk(pp + ".tmp", now.text, "previous-half"); Step("previous-swap"); Swap(pp + ".tmp", pp); FolderToDisk(dir); }
        Step("manifest-swap"); Swap(mp + ".tmp", mp);
        Step("manifest-sync"); FolderToDisk(dir); w.seq = seq;
        // the very first save has nothing older to keep: its own copy comes after it counts, so a stop before then is "no save yet", never "damaged"
        if (first) { Step("previous-write"); ToDisk(pp + ".tmp", text, "previous-half"); Step("previous-swap"); Swap(pp + ".tmp", pp); FolderToDisk(dir); }
        Step("cleanup");
        var keep = new HashSet<string>(man.sections.Select(e => Path.Combine(dir, e.file)), StringComparer.Ordinal); var p2 = now.Whole ? now.man : prev.man; if (p2 != null) foreach (var e in p2.sections) keep.Add(Path.Combine(dir, e.file));
        int gone = 0; foreach (var g in Generations(dir).ToList()) if (!keep.Contains(g.file)) { File.Delete(g.file); if (gone++ == 0) Step("cleanup-half"); }
        foreach (var t in new[] { mp + ".tmp", pp + ".tmp" }) if (File.Exists(t)) File.Delete(t);
        Step("done"); return seq;
    }

    /// <summary>Sets a world aside under backups/ in one step and returns where it went (null: there was none).</summary>
    public static string SetAside(string root, string worldId, string backups)
    {
        string dir = Path.Combine(root, worldId); if (!Directory.Exists(dir)) return null; Directory.CreateDirectory(backups);
        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), to = Path.Combine(backups, stamp); for (int i = 2; Directory.Exists(to); i++) to = Path.Combine(backups, stamp + "_" + i);
        Step("aside"); Directory.Move(dir, to); FolderToDisk(root); FolderToDisk(backups); Step("aside-done"); return to;
    }

    // ---------------------------------------------------------------- the disk

    /// <summary>Writes a file and waits until it is on the disk, not only in the system's memory.</summary>
    static void ToDisk(string path, string text, string half)
    {
        var b = Encoding.UTF8.GetBytes(text); using var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        f.Write(b, 0, b.Length / 2); if (BeforeStep != null) { f.Flush(); Step(half); }
        f.Write(b, b.Length / 2, b.Length - b.Length / 2); f.Flush(true);
    }

#if (UNITY_STANDALONE_LINUX || UNITY_ANDROID || UNITY_EDITOR_LINUX) && !UNITY_EDITOR_WIN && !UNITY_EDITOR_OSX
    [DllImport("libc", EntryPoint = "open", SetLastError = true)] static extern int COpen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
    [DllImport("libc", EntryPoint = "fsync", SetLastError = true)] static extern int CSync(int fd);
    [DllImport("libc", EntryPoint = "close")] static extern int CClose(int fd);
    [DllImport("libc", EntryPoint = "rename", SetLastError = true)] static extern int CRename([MarshalAs(UnmanagedType.LPUTF8Str)] string from, [MarshalAs(UnmanagedType.LPUTF8Str)] string to);

    /// <summary>One file takes another's place in one step: whoever looks sees the old one or the new one.</summary>
    static void Swap(string from, string to) { if (CRename(from, to) != 0) throw new IOException($"rename to {Path.GetFileName(to)} failed ({Marshal.GetLastWin32Error()})"); }

    /// <summary>A new name in a folder is on the disk only when the folder is.</summary>
    static void FolderToDisk(string dir) { int fd = COpen(dir, 0); if (fd < 0) return; CSync(fd); CClose(fd); }
#else
    static void Swap(string from, string to) { if (File.Exists(to)) File.Replace(from, to, null); else File.Move(from, to); }
    static void FolderToDisk(string dir) { }
#endif
}
