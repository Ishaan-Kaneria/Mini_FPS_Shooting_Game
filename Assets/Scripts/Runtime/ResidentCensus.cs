using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Profiling;

/// <summary>
/// What is actually resident in memory right now (M1.25, Docs/ASSET_OPTIMIZATION.md "Measuring"), as opposed to the
/// audit's dependency estimate: every loaded texture, mesh and audio clip, with its size. Sizes come from the Profiler
/// where the player reports them (development builds); otherwise they are computed from the object's own dimensions and
/// format (textures: every mip level, every face or slice; meshes: vertex and index buffers), and a readable asset counts
/// twice (its CPU copy). Release players therefore report exact GPU-side texture sizes, not estimates.
/// Holds no static state.
/// </summary>
public static class ResidentCensus
{
    public struct Item
    {
        public string kind, name, format, source;
        public int width, height, depth, mips;
        public bool readable;
        public long bytes;
    }

    public sealed class Snapshot
    {
        public string label = "";
        public readonly List<Item> items = new List<Item>();
        public long rss, unityAllocated, gfxReported, textureMemoryReported;
        public int materials, shaders, gameObjects;

        public long Bytes(string kind) => items.Where(i => i.kind == kind).Sum(i => i.bytes);
        public int Count(string kind) => items.Count(i => i.kind == kind);

        public string Summary() =>
            $"textures {Count("texture")} = {Mb(Bytes("texture"))} MB, render targets {Count("rendertexture")} = {Mb(Bytes("rendertexture"))} MB, " +
            $"meshes {Count("mesh")} = {Mb(Bytes("mesh"))} MB, audio {Count("audio")} = {Mb(Bytes("audio"))} MB, materials {materials}, shaders {shaders}, " +
            $"game objects {gameObjects} | Unity allocated {Mb(unityAllocated)} MB, graphics driver {Mb(gfxReported)} MB, process {Mb(rss)} MB";

        public void WriteCsv(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var sb = new StringBuilder("kind,name,format,width,height,depth,mips,readable,bytes,size_from\n");
            foreach (var i in items.OrderBy(i => i.kind).ThenByDescending(i => i.bytes))
                sb.AppendLine($"{i.kind},\"{i.name.Replace("\"", "'")}\",{i.format},{i.width},{i.height},{i.depth},{i.mips},{i.readable},{i.bytes},{i.source}");
            File.WriteAllText(path, sb.ToString());
        }
    }

    static float Mb(long b) => Mathf.Round(b / 1048576f * 10f) / 10f;

    public static Snapshot Take(string label = "")
    {
        var s = new Snapshot { label = label };
        foreach (var t in Resources.FindObjectsOfTypeAll<Texture>())
        {
            if (t == null) continue;
            bool rt = t is RenderTexture;
            long computed = TextureBytes(t, out int depth, out int mips, out bool readable);
            long reported = Profiler.GetRuntimeMemorySizeLong(t);
            s.items.Add(new Item
            {
                kind = rt ? "rendertexture" : "texture", name = t.name, format = t.graphicsFormat.ToString(), width = t.width, height = t.height,
                depth = depth, mips = mips, readable = readable, bytes = reported > 0 ? reported : computed, source = reported > 0 ? "profiler" : "computed",
            });
        }
        foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>())
        {
            if (m == null) continue;
            long computed = MeshBytes(m);
            long reported = Profiler.GetRuntimeMemorySizeLong(m);
            s.items.Add(new Item
            {
                kind = "mesh", name = m.name, format = m.indexFormat.ToString(), width = m.vertexCount, height = (int)Math.Min(int.MaxValue, TotalIndices(m) / 3),
                mips = m.lodCount, readable = m.isReadable, bytes = reported > 0 ? reported : computed, source = reported > 0 ? "profiler" : "computed",
            });
        }
        foreach (var a in Resources.FindObjectsOfTypeAll<AudioClip>())
        {
            if (a == null) continue;
            long reported = Profiler.GetRuntimeMemorySizeLong(a);
            long pcm = a.loadState == AudioDataLoadState.Loaded ? (long)a.samples * a.channels * 2 : 0;
            s.items.Add(new Item { kind = "audio", name = a.name, format = a.loadType.ToString(), width = a.frequency, height = a.channels, bytes = reported > 0 ? reported : pcm, source = reported > 0 ? "profiler" : "pcm" });
        }
        s.materials = Resources.FindObjectsOfTypeAll<Material>().Length;
        s.shaders = Resources.FindObjectsOfTypeAll<Shader>().Length;
        s.gameObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        s.unityAllocated = Profiler.GetTotalAllocatedMemoryLong();
        s.gfxReported = Profiler.GetAllocatedMemoryForGraphicsDriver();
        s.textureMemoryReported = (long)Texture.currentTextureMemory;
        s.rss = Rss();
        return s;
    }

    static long TextureBytes(Texture t, out int depth, out int mips, out bool readable)
    {
        depth = 1;
        mips = Mathf.Max(1, t.mipmapCount);
        readable = t.isReadable;
        var fmt = t.graphicsFormat;
        int faces = 1;
        switch (t)
        {
            case Cubemap _: faces = 6; break;
            case Texture2DArray a: faces = a.depth; depth = a.depth; break;
            case Texture3D d: depth = d.depth; break;
            case CubemapArray ca: faces = 6 * ca.cubemapCount; depth = ca.cubemapCount; break;
            case RenderTexture r:
                mips = r.useMipMap ? mips : 1;
                faces = r.dimension == UnityEngine.Rendering.TextureDimension.Cube ? 6 : Mathf.Max(1, r.volumeDepth);
                long bytes = 0;
                if (r.graphicsFormat != GraphicsFormat.None) bytes += Chain(r.width, r.height, r.graphicsFormat, mips) * faces;
                if (r.depthStencilFormat != GraphicsFormat.None) bytes += Chain(r.width, r.height, r.depthStencilFormat, 1) * faces;
                return bytes * Mathf.Max(1, r.antiAliasing);
        }
        if (fmt == GraphicsFormat.None) return 0;
        long total = 0;
        if (t is Texture3D)
        {
            int w = t.width, h = t.height, dd = depth;
            for (int m = 0; m < mips; m++) { total += (long)GraphicsFormatUtility.ComputeMipmapSize(w, h, fmt) * dd; w = Math.Max(1, w / 2); h = Math.Max(1, h / 2); dd = Math.Max(1, dd / 2); }
        }
        else total = Chain(t.width, t.height, fmt, mips) * faces;
        return readable ? total * 2 : total;
    }

    static long Chain(int w, int h, GraphicsFormat fmt, int mips)
    {
        long total = 0;
        for (int m = 0; m < mips; m++)
        {
            total += (long)GraphicsFormatUtility.ComputeMipmapSize(w, h, fmt);
            w = Math.Max(1, w / 2); h = Math.Max(1, h / 2);
        }
        return total;
    }

    static long TotalIndices(Mesh m)
    {
        long n = 0;
        for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i);
        return n;
    }

    static long MeshBytes(Mesh m)
    {
        long v = 0;
        for (int i = 0; i < m.vertexBufferCount; i++) v += (long)m.GetVertexBufferStride(i) * m.vertexCount;
        // The index buffer holds every LOD level's indices (Mesh LOD); GetIndexCount reports the full mesh's.
        long idx = TotalIndices(m) * (m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2);
        long b = v + idx;
        return m.isReadable ? b * 2 : b;
    }

    static long Rss()
    {
        try
        {
            foreach (var line in File.ReadLines("/proc/self/status"))
                if (line.StartsWith("VmRSS:")) return long.Parse(new string(line.Substring(6).Where(char.IsDigit).ToArray())) * 1024L;
        }
        catch (Exception) { /* not Linux */ }
        return 0;
    }
}
