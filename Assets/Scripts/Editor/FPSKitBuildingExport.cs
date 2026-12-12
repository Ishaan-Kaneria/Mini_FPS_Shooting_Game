#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    /// <summary>Copies one existing apartment block out of the merged town meshes for Blender inspection.</summary>
    public static class FPSKitBuildingExport
    {
        public static void Export()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/FPSKit_Generated/Scenes/DesertOutpost.unity");
                var player = GameObject.FindGameObjectWithTag("Player");
                Vector3 near = player != null ? player.transform.position : Vector3.zero;
                var volume = Object.FindObjectsByType<NavMeshModifierVolume>(FindObjectsInactive.Include)
                    .Where(v => v.name == "NoEntry" && v.size.y > 14f && v.size.x > 15f && v.size.x < 30f
                        && v.size.z > 14f && v.size.z < 35f)
                    .OrderBy(v => (v.transform.position - near).sqrMagnitude).First();
                var center = volume.transform.TransformPoint(volume.center);
                var box = new Bounds(center, volume.size + new Vector3(4f, 0f, 4f));
                Vector3 origin = new Vector3(center.x, center.y - volume.size.y * 0.5f + 1f, center.z);
                string folder = "BuildingApproval/DesertMixedUse_v1";
                Directory.CreateDirectory(folder);
                int triangles = 0, objects = 0, vertices = 0;
                using (var writer = new StreamWriter(folder + "/current_building.obj"))
                {
                    writer.WriteLine("# Actual Unity town geometry. Axes converted to Blender Z-up. Origin recentered.");
                    foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
                    {
                        var mesh = filter.sharedMesh;
                        var renderer = filter.GetComponent<MeshRenderer>();
                        if (mesh == null || renderer == null || !renderer.bounds.Intersects(box)) continue;
                        Vector3[] points = mesh.vertices;
                        int[] indices = mesh.triangles;
                        var kept = new StringBuilder();
                        int count = 0;
                        for (int i = 0; i < indices.Length; i += 3)
                        {
                            Vector3 a = filter.transform.TransformPoint(points[indices[i]]);
                            Vector3 b = filter.transform.TransformPoint(points[indices[i + 1]]);
                            Vector3 c = filter.transform.TransformPoint(points[indices[i + 2]]);
                            if (!box.Contains((a + b + c) / 3f)) continue;
                            // Leave out the terrain and road planes beneath the building.
                            if (a.y < origin.y - 0.3f && b.y < origin.y - 0.3f && c.y < origin.y - 0.3f) continue;
                            foreach (var point in new[] { a - origin, b - origin, c - origin })
                                kept.AppendLine(FormattableString.Invariant($"v {point.x} {point.z} {point.y}"));
                            kept.AppendLine($"f {vertices + count * 3 + 1} {vertices + count * 3 + 3} {vertices + count * 3 + 2}");
                            count++;
                        }
                        if (count == 0) continue;
                        writer.WriteLine("o " + filter.name.Replace(' ', '_'));
                        writer.Write(kept.ToString());
                        vertices += count * 3;
                        triangles += count;
                        objects++;
                    }
                }
                File.WriteAllText(folder + "/current_building_source.txt",
                    FormattableString.Invariant($"Source scene: Assets/FPSKit_Generated/Scenes/DesertOutpost.unity\nUnity origin: {origin}\nNavigation exclusion size: {volume.size}\nExport bounds: {box}\nMesh groups: {objects}\nTriangles: {triangles}\n") +
                    "Includes triangle-centroid selection from the merged geometry around one apartment block. Boundary details can be clipped.\n");
                Debug.Log($"[BuildingExport] copied {objects} mesh groups and {triangles} triangles at {origin}");
                FPSKitBatch.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); FPSKitBatch.Exit(1); }
        }
    }
}
#endif
