using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// <summary>
/// Inspection v5 (his brief 2026-12-10): memory and draw-call numbers measured in the built player
/// (<c>-insMetrics &lt;file.json&gt;</c>; add <c>-insNoStream</c> for every interior loaded at once, the v4 arrangement).
/// The player stands at every entry's street spawn and every finished-room spot in turn, waits for streaming and
/// culling to settle, and records the Profiler's memory and render counters plus the process's resident set
/// (/proc/self/status, the number the OS sees). Writes JSON with each stop and the mean and peak, then quits.
/// Inactive without -insMetrics. Holds no static state.
/// </summary>
public class InspectionMetrics : MonoBehaviour
{
    public InspectionWalk walk;
    public InspectionStreamer streamer;
    string _out;

    static readonly string[] Memory = { "Total Used Memory", "Total Reserved Memory", "Gfx Used Memory", "Texture Memory", "Mesh Memory", "GC Used Memory" };
    static readonly string[] Render = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count" };
    readonly Dictionary<string, ProfilerRecorder> _rec = new Dictionary<string, ProfilerRecorder>();

    void Start()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-insMetrics");
        if (i < 0 || i + 1 >= a.Length || !walk) { enabled = false; return; }
        _out = a[i + 1];
        foreach (var n in Memory) _rec[n] = ProfilerRecorder.StartNew(ProfilerCategory.Memory, n);
        foreach (var n in Render) _rec[n] = ProfilerRecorder.StartNew(ProfilerCategory.Render, n);
        StartCoroutine(Run());
    }

    void OnDestroy() { foreach (var r in _rec.Values) r.Dispose(); }

    static long Rss()
    {
        try
        {
            foreach (var line in File.ReadAllLines("/proc/self/status"))
                if (line.StartsWith("VmRSS:")) return long.Parse(line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)[1]) * 1024;
        }
        catch (Exception) { }
        return -1;
    }

    IEnumerator Run()
    {
        for (int k = 0; k < 60; k++) yield return null;
        var stops = new List<(string id, Vector3 p, float yaw)>();
        foreach (var e in walk.entries)
        {
            stops.Add(($"{e.id} street", e.spawn, e.yaw));
            foreach (var r in e.rooms.Take(2)) stops.Add(($"{e.id} {r.room}", r.pos, r.yaw));
        }
        var rows = new List<Dictionary<string, double>>();
        var names = new List<string>();
        foreach (var s in stops)
        {
            walk.GoTo(s.p, s.yaw, 0f);
            for (int k = 0; k < 45; k++) yield return null;      // streaming (0.4 s checks), culling, lamps
            float ft = 0f, worst = 0f;                               // v5d: frame time over the next 60 frames, standing still
            for (int k = 0; k < 60; k++) { yield return null; ft += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            var row = new Dictionary<string, double>();
            row["Frame ms x100"] = ft / 60f * 1e5;
            row["Worst frame ms x100"] = worst * 1e5;
            foreach (var kv in _rec) row[kv.Key] = kv.Value.Valid ? kv.Value.LastValue : -1;
            row["Process RSS"] = Rss();
            row["Interiors loaded"] = streamer ? streamer.LoadedCount : -1;
            rows.Add(row); names.Add(s.id);
        }
        var sb = new StringBuilder();
        sb.Append("{\n \"streaming\": ").Append(streamer && streamer.streaming ? "true" : "false");
        sb.Append(",\n \"stops\": ").Append(rows.Count);
        var keys = rows.Count > 0 ? rows[0].Keys.ToList() : new List<string>();
        foreach (var (label, f) in new (string, Func<IEnumerable<double>, double>)[] { ("mean", v => v.Average()), ("peak", v => v.Max()) })
        {
            sb.Append($",\n \"{label}\": {{");
            sb.Append(string.Join(", ", keys.Select(k => $"\"{k}\": {f(rows.Select(r => r[k])):0}")));
            sb.Append("}");
        }
        sb.Append(",\n \"per_stop\": [\n");
        sb.Append(string.Join(",\n", rows.Select((r, n) => $"  {{\"stop\": \"{names[n]}\", " + string.Join(", ", r.Select(kv => $"\"{kv.Key}\": {kv.Value:0}")) + "}")));
        sb.Append("\n ]\n}\n");
        File.WriteAllText(_out, sb.ToString());
        Debug.Log($"[InspectionMetrics] {rows.Count} stops -> {_out}");
        Application.Quit();
    }
}
