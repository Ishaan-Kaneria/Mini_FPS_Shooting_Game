using System;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    public static class FPSKitBuildingProbe
    {
        public static void Run()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/FPSKit_Generated/Scenes/DesertOutpost.unity");
                var at = new Vector3(24.90f, 7.75f, -42.16f);
                using var log = new StreamWriter("Build/DesertBuildingProbe.txt");
                foreach (var v in UnityEngine.Object.FindObjectsByType<NavMeshModifierVolume>(FindObjectsInactive.Include)
                    .OrderBy(v => (v.transform.TransformPoint(v.center) - at).sqrMagnitude).Take(12))
                    log.WriteLine($"V {v.name} {v.transform.TransformPoint(v.center).ToString("F4")} {v.size.ToString("F4")}");
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
                {
                    if (!r.bounds.Intersects(new Bounds(at, new Vector3(28, 30, 30)))) continue;
                    log.WriteLine($"R {r.transform.parent?.name}/{r.name} {r.bounds.min.ToString("F3")} {r.bounds.max.ToString("F3")} {string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "-"))}");
                    var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!mesh || !r.name.StartsWith("Block_")) continue;
                    var points = mesh.vertices;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var indices = mesh.GetTriangles(s);
                        var flags = new int[4];
                        for (int i = 0; i < indices.Length; i += 3)
                        {
                            var a = r.transform.TransformPoint(points[indices[i]]);
                            var b = r.transform.TransformPoint(points[indices[i+1]]);
                            var c = r.transform.TransformPoint(points[indices[i+2]]);
                            var p = (a+b+c)/3;
                            if (Mathf.Abs(p.x-at.x)>13 || Mathf.Abs(p.z-at.z)>14 || p.y>4 || p.y<-.8f) continue;
                            var n = Vector3.Cross(b-a,c-a).normalized;
                            if (Mathf.Abs(n.x)>.8f) flags[n.x>0?0:1]++;
                            if (Mathf.Abs(n.z)>.8f) flags[n.z>0?2:3]++;
                        }
                        if (flags.Sum()>0) log.WriteLine($" S {s} {r.sharedMaterials[s]?.name} {string.Join(",", flags)}");
                    }
                }
                foreach (var s in UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include))
                    log.WriteLine($"NAV {s.name} {s.collectObjects} {s.useGeometry} {s.layerMask.value}");
                Physics.SyncTransforms();
                for (int edge=0;edge<4;edge++)
                {
                    var n = edge==0?Vector3.right:edge==1?Vector3.left:edge==2?Vector3.forward:Vector3.back;
                    var start = new Vector3(at.x,1.2f,at.z)+n*14;
                    if (Physics.Raycast(start,-n,out var hit,6)) log.WriteLine($"EDGE {edge} {hit.collider.name} {hit.point.ToString("F4")}");
                }
                log.Flush();
                FPSKitBatch.Exit(0);
            }
            catch(Exception ex) { Debug.LogException(ex); FPSKitBatch.Exit(1); }
        }
    }
}
