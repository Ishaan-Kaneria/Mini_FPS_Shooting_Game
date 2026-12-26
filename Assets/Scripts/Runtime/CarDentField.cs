using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>
/// A car's dents as a field in its own frame (ITEM-006 damage persistence, Ishaan 2026-12-27: "test the 32-impact compression limit
/// for visible inaccuracies"). Merging the blows of a long session into 32 put vertices up to 20 cm from where the crashes left them
/// (VehicleSaveQuickTests, measured 2026-12-27), so the save keeps the result instead of the blows: a lattice of points, <see cref="Cell"/>
/// apart, round the car's body, dented by every blow exactly as the body is (the same <see cref="CarDents.Push"/>). A body is rebuilt
/// from it by interpolating between the points. However many blows, the saved size depends only on how much of the car is dented, and
/// the field belongs to the car's frame, not a mesh, so a replacement model of the same shape can take it. Pure: the quick tests use it.
/// </summary>
public sealed class CarDentField
{
    public const float Cell = 0.1f;
    /// <summary>Displacements under this (metres) are not saved.</summary>
    public const float Least = 0.0005f;
    const float Unit = 0.0005f;           // saved in half millimetres

    public Vector3 origin; public int nx, ny, nz; public float cell = Cell;
    readonly Dictionary<int, int> _slot = new Dictionary<int, int>();
    Vector3[] _orig, _cur; int[] _index;

    public int Points => _index?.Length ?? 0;
    int Key(int x, int y, int z) => (z * ny + y) * nx + x;
    Vector3 At(int key) { int x = key % nx, y = key / nx % ny, z = key / (nx * ny); return origin + new Vector3(x, y, z) * cell; }

    /// <summary>A field round these points (the body's vertices in the car's frame): every lattice point of every cell a vertex is in.</summary>
    public static CarDentField Around(IEnumerable<Vector3> carFrame, float cell = Cell)
    {
        var f = new CarDentField { cell = cell }; Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity; var pts = new List<Vector3>();
        foreach (var p in carFrame) { if (!float.IsFinite(p.x + p.y + p.z)) continue; pts.Add(p); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
        if (pts.Count == 0) { f.nx = f.ny = f.nz = 1; f._orig = f._cur = new Vector3[0]; f._index = new int[0]; return f; }
        f.origin = new Vector3(Mathf.Floor(lo.x / cell) - 1, Mathf.Floor(lo.y / cell) - 1, Mathf.Floor(lo.z / cell) - 1) * cell;
        f.nx = Mathf.CeilToInt((hi.x - f.origin.x) / cell) + 3; f.ny = Mathf.CeilToInt((hi.y - f.origin.y) / cell) + 3; f.nz = Mathf.CeilToInt((hi.z - f.origin.z) / cell) + 3;
        var keys = new SortedSet<int>();
        foreach (var p in pts)
        {
            var g = (p - f.origin) / cell; int x = Mathf.FloorToInt(g.x), y = Mathf.FloorToInt(g.y), z = Mathf.FloorToInt(g.z);
            for (int k = 0; k < 8; k++) keys.Add(f.Key(x + (k & 1), y + (k >> 1 & 1), z + (k >> 2)));
        }
        f._index = new int[keys.Count]; f._orig = new Vector3[keys.Count]; int i = 0;
        foreach (var key in keys) { f._index[i] = key; f._slot[key] = i; f._orig[i] = f.At(key); i++; }
        f._cur = (Vector3[])f._orig.Clone();
        return f;
    }

    /// <summary>A blow, exactly as the body takes it (car frame to world through <paramref name="carToWorld"/>).</summary>
    public void Push(Matrix4x4 carToWorld, Matrix4x4 worldToCar, Vector3 point, Vector3 into, float radius, float depth, float maxTotal, float near = 0f)
    {
        if (_cur == null || _cur.Length == 0) return;
        CarDents.Push(_cur, _orig, carToWorld, worldToCar, point, into, radius, depth, maxTotal, near);
    }

    /// <summary>The dent at a point of the car's frame (car-frame metres), between the lattice points round it.</summary>
    public Vector3 Sample(Vector3 p)
    {
        var g = (p - origin) / cell; int x = Mathf.FloorToInt(g.x), y = Mathf.FloorToInt(g.y), z = Mathf.FloorToInt(g.z); float fx = g.x - x, fy = g.y - y, fz = g.z - z;
        Vector3 sum = Vector3.zero;
        for (int k = 0; k < 8; k++)
        {
            int dx = k & 1, dy = k >> 1 & 1, dz = k >> 2; float w = (dx == 1 ? fx : 1 - fx) * (dy == 1 ? fy : 1 - fy) * (dz == 1 ? fz : 1 - fz);
            if (w <= 0f) continue; int xx = x + dx, yy = y + dy, zz = z + dz; if (xx < 0 || yy < 0 || zz < 0 || xx >= nx || yy >= ny || zz >= nz) continue;
            if (_slot.TryGetValue(Key(xx, yy, zz), out int s)) sum += (_cur[s] - _orig[s]) * w;
        }
        return sum;
    }

    public bool Dented { get { if (_cur == null) return false; for (int i = 0; i < _cur.Length; i++) if ((_cur[i] - _orig[i]).sqrMagnitude > Least * Least) return true; return false; } }

    /// <summary>Takes another field's dents (a loaded save) at this field's points: point for point when the lattice is the same (the
    /// same model: exact, so loading again never changes anything), else between its points (another shape of car).</summary>
    public void TakeFrom(CarDentField saved)
    {
        if (_cur == null || saved == null) return;
        bool same = saved.nx == nx && saved.ny == ny && saved.nz == nz && Mathf.Approximately(saved.cell, cell) && (saved.origin - origin).sqrMagnitude < 1e-8f;
        for (int i = 0; i < _cur.Length; i++)
            _cur[i] = same ? (saved._slot.TryGetValue(_index[i], out int s) ? _orig[i] + (saved._cur[s] - saved._orig[s]) : _orig[i]) : _orig[i] + saved.Sample(_orig[i]);
    }

    public void Clear() { if (_cur != null) Array.Copy(_orig, _cur, _orig.Length); }

    /// <summary>The moved points only: index steps and displacements in half millimetres, deflated, as base64.</summary>
    public string Encode()
    {
        if (_cur == null) return "";
        using var raw = new MemoryStream(); using (var w = new BinaryWriter(raw, System.Text.Encoding.UTF8, true))
        {
            int last = 0, n = 0;
            for (int i = 0; i < _cur.Length; i++)
            {
                var d = _cur[i] - _orig[i]; short qx = Q(d.x), qy = Q(d.y), qz = Q(d.z); if (qx == 0 && qy == 0 && qz == 0) continue;
                Var(w, _index[i] - last); last = _index[i]; n++;
                w.Write(qx); w.Write(qy); w.Write(qz);
            }
            if (n == 0) return "";
        }
        using var packed = new MemoryStream(); using (var z = new DeflateStream(packed, System.IO.Compression.CompressionLevel.Optimal, true)) { raw.Position = 0; raw.CopyTo(z); }
        return Convert.ToBase64String(packed.ToArray());
    }

    /// <summary>A field as saved (only its moved points), to <see cref="TakeFrom"/> into a car's own field. Throws on damaged data.</summary>
    public static CarDentField Decode(string data, Vector3 origin, int nx, int ny, int nz, float cell)
    {
        var f = new CarDentField { origin = origin, nx = Math.Max(1, nx), ny = Math.Max(1, ny), nz = Math.Max(1, nz), cell = cell > 0f ? cell : Cell };
        var idx = new List<int>(); var orig = new List<Vector3>(); var cur = new List<Vector3>();
        if (!string.IsNullOrEmpty(data))
        {
            using var packed = new MemoryStream(Convert.FromBase64String(data)); using var z = new DeflateStream(packed, CompressionMode.Decompress); using var raw = new MemoryStream(); z.CopyTo(raw); raw.Position = 0;
            using var r = new BinaryReader(raw); int key = 0; long total = (long)f.nx * f.ny * f.nz;
            while (raw.Position < raw.Length)
            {
                key += Var(r); if (key < 0 || key >= total) throw new InvalidDataException("dent point outside its lattice");
                var d = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * Unit; var o = f.At(key);
                f._slot[key] = idx.Count; idx.Add(key); orig.Add(o); cur.Add(o + d);
            }
        }
        f._index = idx.ToArray(); f._orig = orig.ToArray(); f._cur = cur.ToArray();
        return f;
    }

    static short Q(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v / Unit), short.MinValue, short.MaxValue);
    static void Var(BinaryWriter w, int v) { uint u = (uint)v; while (u >= 0x80) { w.Write((byte)(u | 0x80)); u >>= 7; } w.Write((byte)u); }
    static int Var(BinaryReader r) { int v = 0, s = 0; byte b; do { b = r.ReadByte(); v |= (b & 0x7f) << s; s += 7; if (s > 35) throw new InvalidDataException("bad step"); } while ((b & 0x80) != 0); return v; }
}
