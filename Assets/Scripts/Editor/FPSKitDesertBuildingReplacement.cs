using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FPSKit.EditorTools
{
    public static class FPSKitDesertBuildingReplacement
    {
        private const string ScenePath = "Assets/FPSKit_Generated/Scenes/DesertOutpost.unity";
        private const string Source = "Assets/Art/DesertMixedUse/Source";
        private const string Output = "Assets/Art/DesertMixedUse/Unity";
        private const string RootName = "DesertMixedUse_Replacement";
        private static readonly Vector3 Target = new Vector3(24.9f, 7.754f, -42.162f);

        [Serializable] private class MaterialSpec
        {
            public string name, albedo, normal;
            public float normalStrength, roughness, metallic;
            public float[] color;
            public bool glass, emissive;
        }
        [Serializable] private class ColliderSpec { public string name; public float[] center, size; }
        [Serializable] private class BuildingSpec { public MaterialSpec[] materials; public ColliderSpec[] colliders; }

        private static Vector3 Vec(float[] xyz) => new Vector3(xyz[0], xyz[1], xyz[2]);

        public static void Validate() => Run(false);
        public static void Replace() => Run(true);

        internal static void CaptureFinishes()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var root = scene.GetRootGameObjects().Single(obj => obj.name == RootName).transform;
            var go = new GameObject("Material Review Camera");
            var camera = go.AddComponent<Camera>();
            camera.fieldOfView = 68f;
            camera.nearClipPlane = 0.05f;
            var target = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Directory.CreateDirectory("Build/DesertMaterialReview");
                void Capture(string name, Vector3 position, Vector3 look)
                {
                    camera.transform.position = root.TransformPoint(position);
                    camera.transform.LookAt(root.TransformPoint(look));
                    var request = new RenderPipeline.StandardRequest { destination = target };
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    RenderTexture.active = target;
                    var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes($"Build/DesertMaterialReview/{name}.png", pixels.EncodeToPNG());
                    Object.DestroyImmediate(pixels);
                }
                Capture("shop",new Vector3(-9.25f,1.65f,1.2f),new Vector3(-8.9f,1.8f,6.5f));
                Capture("corridor",new Vector3(0,1.65f,1.2f),new Vector3(0,1.55f,9));
                Capture("apartment",new Vector3(-2.8f,5.8f,4.6f),new Vector3(-8,5.8f,2.2f));
                Debug.Log("[DesertBuilding] Captured Unity material review views.");
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(go);
            }
        }

        private static void Run(bool save)
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath);
                if (scene.GetRootGameObjects().Any(o => o.name == RootName))
                    throw new InvalidOperationException("The replacement is already present.");
                var original = Object.FindObjectsByType<NavMeshModifierVolume>(FindObjectsInactive.Include)
                    .Single(v => v.name == "NoEntry" && (v.transform.TransformPoint(v.center) - Target).sqrMagnitude < .01f
                        && Mathf.Abs(v.size.x - 22) < .05f && Mathf.Abs(v.size.z - 23.5241f) < .05f);
                var center = original.transform.TransformPoint(original.center);
                var footprint = new Rect(center.x - (original.size.x + 1) / 2, center.z - (original.size.z + 1) / 2,
                    original.size.x + 1, original.size.z + 1);
                var root = new GameObject(RootName);
                root.layer = LayerMask.NameToLayer("Environment");
                // The original shops face west. The new model's local depth points east.
                root.transform.SetPositionAndRotation(new Vector3(footprint.xMin, -.486f, center.z), Quaternion.Euler(0, 90, 0));
                root.transform.localScale = new Vector3(footprint.height / 24, 1, footprint.width / 18);
                var spec = JsonUtility.FromJson<BuildingSpec>(File.ReadAllText(Source + "/Building.json"));
                var newMeshes = new List<Mesh>();
                var tileMeshes = new List<(MeshFilter filter, Mesh mesh)>();
                var materials = CreateMaterials(spec);
                BuildBuilding(root.transform, spec, materials, newMeshes);
                int removedTriangles = RemoveOriginal(original, footprint, tileMeshes);
                if (removedTriangles < 1000) throw new InvalidOperationException($"Expected apartment mesh, removed {removedTriangles} triangles.");

                Physics.SyncTransforms();
                ValidateGeometry(root.transform);
                var nav = BuildNavigation(root);
                ValidateNavigation(root.transform, nav);
                Debug.Log($"[DesertBuilding] Validation passed. Removed {removedTriangles} original triangles and staged {newMeshes.Count} material batches.");
                if (save)
                {
                    SaveAssets(newMeshes, tileMeshes, materials, nav);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Couldn't save Desert Arena.");
                    Debug.Log("[DesertBuilding] Saved replacement in DesertOutpost.unity.");
                }
                FPSKitBatch.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); FPSKitBatch.Exit(1); }
        }

        private static Texture2D ReadTexture(string file, bool normal, bool mirror = false)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string path = Source + "/" + file;
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) throw new IOException("Missing texture " + path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var wrap = mirror ? TextureWrapMode.Mirror : TextureWrapMode.Repeat;
            if (importer.textureType != type || importer.wrapMode != wrap || importer.maxTextureSize != 1024)
            {
                importer.textureType = type;
                importer.wrapMode = wrap;
                if (mirror) importer.wrapModeV = TextureWrapMode.Clamp;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material[] CreateMaterials(BuildingSpec spec)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP Lit unavailable.");
            return spec.materials.Select(info =>
            {
                var mat = new Material(shader) { name = info.name };
                mat.SetColor("_BaseColor", new Color(info.color[0], info.color[1], info.color[2], info.glass ? .23f : 1).gamma);
                mat.SetTexture("_BaseMap", ReadTexture(info.albedo, false, info.name.Contains("Wallpaper")));
                var normal = ReadTexture(info.normal, true);
                if (normal)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", info.normalStrength);
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Metallic", info.metallic);
                mat.SetFloat("_Smoothness", Mathf.Clamp01(1 - info.roughness));
                if (info.glass)
                {
                    mat.SetFloat("_Surface", 1);
                    mat.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                if (info.emissive)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(.8f,.72f,.55f));
                }
                return mat;
            }).ToArray();
        }

        private static void BuildBuilding(Transform root, BuildingSpec spec, Material[] materials, List<Mesh> meshes)
        {
            using var reader = new BinaryReader(File.OpenRead(Source + "/Building.bytes"));
            if (reader.ReadInt32() != materials.Length) throw new InvalidDataException("Material count mismatch.");
            for (int m = 0; m < materials.Length; m++)
            {
                int count = reader.ReadInt32();
                if (count <= 0 || count % 3 != 0) throw new InvalidDataException("Invalid triangle batch.");
                var positions = new Vector3[count];
                var normals = new Vector3[count];
                var uv = new Vector2[count];
                var indices = new int[count];
                for (int i = 0; i < count; i++)
                {
                    positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    normals[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    indices[i] = i;
                }
                var mesh = new Mesh { name = materials[m].name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = positions;
                mesh.normals = normals;
                mesh.uv = uv;
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateTangents();
                var obj = Child(root, mesh.name);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                obj.AddComponent<MeshRenderer>().sharedMaterial = materials[m];
                meshes.Add(mesh);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Unexpected geometry bytes.");
            var collisions = Child(root, "Collision").transform;
            foreach (var specCollider in spec.colliders)
            {
                var obj = Child(collisions, specCollider.name);
                var collider = obj.AddComponent<BoxCollider>();
                collider.center = Vec(specCollider.center);
                collider.size = Vec(specCollider.size);
            }
        }

        private static GameObject Child(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.layer = parent.gameObject.layer;
            return obj;
        }

        private static bool DescendsFrom(Transform obj, string name)
        {
            for (; obj; obj = obj.parent) if (obj.name == name) return true;
            return false;
        }

        private static int RemoveOriginal(NavMeshModifierVolume original, Rect footprint, List<(MeshFilter, Mesh)> changes)
        {
            int removed = 0;
            // The southern boundary is a shared party wall. Preserve its plane and
            // use the replacement's separate side wall for its own sealed envelope.
            bool Belongs(Vector3 center, Vector3 a, Vector3 b, Vector3 c)
            {
                return center.x > footprint.xMin - 1.45f && center.x < footprint.xMax + .25f
                    && center.z > footprint.yMin + .025f && center.z < footprint.yMax + .025f
                    && Mathf.Min(a.z,b.z,c.z) >= footprint.yMin - .06f
                    && Mathf.Max(a.z,b.z,c.z) <= footprint.yMax + .16f;
            }
            var search = new Bounds(new Vector3(Target.x, 10, Target.z), new Vector3(27,28,27));
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.bounds.Intersects(search)) continue;
                if (!filter.name.StartsWith("Block_") && !filter.name.StartsWith("Detail_")
                    && !filter.name.StartsWith("Glass_") && !filter.name.StartsWith("ShopInside_")
                    && !filter.name.StartsWith("ShopWindow_")) continue;
                var src = filter.sharedMesh;
                var points = src.vertices.Select(filter.transform.TransformPoint).ToArray();
                var mesh = Object.Instantiate(src);
                mesh.name = filter.name + "_DesertReplacementCut";
                int count = 0;
                for (int sub = 0; sub < src.subMeshCount; sub++)
                {
                    var indices = src.GetTriangles(sub);
                    var keep = new List<int>(indices.Length);
                    for (int j=0;j<indices.Length;j+=3)
                    {
                        var a=points[indices[j]]; var b=points[indices[j+1]]; var c=points[indices[j+2]];
                        if (Belongs((a+b+c)/3,a,b,c)) count++;
                        else { keep.Add(indices[j]); keep.Add(indices[j+1]); keep.Add(indices[j+2]); }
                    }
                    mesh.SetTriangles(keep,sub,false);
                }
                if (count == 0) { Object.DestroyImmediate(mesh); continue; }
                removed += count;
                mesh.RecalculateBounds();
                filter.sharedMesh = mesh;
                if (filter.TryGetComponent<MeshCollider>(out var collider) && collider.sharedMesh == src) collider.sharedMesh = mesh;
                changes.Add((filter,mesh));
                Debug.Log($"[DesertBuilding] Removed {count} triangles from {filter.name}.");
            }
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                if (!renderer || !renderer.bounds.Intersects(search) || !DescendsFrom(renderer.transform,"BuildingProps")) continue;
                var b = renderer.bounds;
                if (!Belongs(b.center,b.min,b.max,b.center)) continue;
                var prop=renderer.transform;
                while (prop.parent && prop.parent.name!="BuildingProps") prop=prop.parent;
                Object.DestroyImmediate(prop.gameObject);
            }
            // Breakable glass has individual blockers and pane metadata alongside its merged render mesh.
            foreach (var glass in Object.FindObjectsByType<GlassField>(FindObjectsInactive.Include))
            {
                if (glass.blocks)
                    foreach (var blocker in glass.blocks.Cast<Transform>().ToArray())
                        if (blocker.TryGetComponent<BoxCollider>(out var box) &&
                            Belongs(box.bounds.center, box.bounds.min, box.bounds.max, box.bounds.center))
                            Object.DestroyImmediate(blocker.gameObject);
                if (glass.panes != null)
                    glass.panes = glass.panes.Where(pane => !Belongs(pane.corner + (pane.u + pane.v) / 2,
                        pane.corner, pane.corner + pane.u, pane.corner + pane.u + pane.v)).ToArray();
            }
            Object.DestroyImmediate(original.gameObject);
            return removed;
        }

        private static void AssertClear(Transform root, Vector3 local, string label, float radius = .28f, float height = 1.7f, float footOffset = .055f)
        {
            var floor = root.TransformPoint(local);
            var lower = floor + Vector3.up*(radius+footOffset);
            var upper = floor + Vector3.up*(height-radius);
            var overlaps = Physics.OverlapCapsule(lower,upper,radius,~0,QueryTriggerInteraction.Ignore);
            if (overlaps.Length>0)
                throw new InvalidOperationException($"{label} is obstructed at {local}: {string.Join(", ",overlaps.Select(o=>o.name))}");
        }

        private static void ValidateGeometry(Transform root)
        {
            for (int floor=0;floor<4;floor++)
            {
                float y = floor==0 ? 0 : 4.2f+(floor-1)*3.2f;
                // Upper corridors end at a solid street facade; begin inside it.
                for (int i=floor==0 ? 0 : 3;i<=48;i++) AssertClear(root,new Vector3(0,y,i*.21f),$"Floor {floor} corridor");
            }
            foreach (float x in new[]{-10.875f,-5.35f,2.35f,7.6f})
                for (int i=0;i<=18;i++) AssertClear(root,new Vector3(x,0,i*.13f),"Shop entrance");
            for (int flight=0;flight<4;flight++)
            {
                float y=flight==0?0:4.2f+(flight-1)*3.2f;
                float rise=flight==0?4.2f:3.2f;
                int steps=flight==0?12:10;
                for (int step=0;step<steps;step++)
                {
                    float d=3.36f/steps*(step+.5f);
                    AssertClear(root,new Vector3(-1.25f,y+rise*(step+1)/(2*steps),11.1f+d),"Stair up",height:1.7f,footOffset:.22f);
                    AssertClear(root,new Vector3(1.25f,y+rise/2+rise*(step+1)/(2*steps),14.46f-d),"Stair return",height:1.7f,footOffset:.22f);
                }
                for (int i=0;i<=10;i++)
                    AssertClear(root,new Vector3(-1.25f+i*.25f,y+rise/2,15.45f),"Half landing");
            }
            for (int i=0;i<45;i++) AssertClear(root,new Vector3(0,13.8f,10.8f-i*.15f),"Roof exit");
            Debug.Log("[DesertBuilding] Corridor, shop, stair and rooftop capsule checks passed.");
        }

        private static NavMeshSurface BuildNavigation(GameObject root)
        {
            var nav = root.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.overrideVoxelSize = true;
            nav.voxelSize = .05f;
            nav.minRegionArea = .5f;
            nav.BuildNavMesh();
            if (!nav.navMeshData) throw new InvalidOperationException("Building NavMesh failed to bake.");
            return nav;
        }

        private static void ValidateNavigation(Transform root, NavMeshSurface surface)
        {
            var filter = new NavMeshQueryFilter { agentTypeID=surface.agentTypeID, areaMask=NavMesh.AllAreas };
            Vector3 Sample(Vector3 local)
            {
                var point=root.TransformPoint(local);
                if (!NavMesh.SamplePosition(point+Vector3.up*.12f,out var hit,.65f,filter) ||
                    Mathf.Abs(hit.position.y-point.y)>.38f)
                    throw new InvalidOperationException($"No navigation at {local}.");
                return hit.position;
            }
            void RequirePath(Vector3 a, Vector3 b)
            {
                var path=new NavMeshPath();
                if (!NavMesh.CalculatePath(Sample(a),Sample(b),filter,path) || path.status!=NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException($"NavMesh path incomplete from {a} to {b}.");
            }
            var lobby = new Vector3(0,0,3);
            RequirePath(lobby,new Vector3(-9.2375f,0,4));
            RequirePath(lobby,new Vector3(0,13.8f,6));
            Debug.Log("[DesertBuilding] NavMesh paths to shop and terrace passed.");
        }

        private static void SaveAssets(List<Mesh> building, List<(MeshFilter filter, Mesh mesh)> cuts,
            Material[] materials, NavMeshSurface nav)
        {
            if (!AssetDatabase.IsValidFolder(Output))
                AssetDatabase.CreateFolder("Assets/Art/DesertMixedUse", "Unity");
            foreach (var mesh in building.Concat(cuts.Select(c=>c.mesh)))
                AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Output+"/"+mesh.name+".asset"));
            foreach (var material in materials)
                AssetDatabase.CreateAsset(material,AssetDatabase.GenerateUniqueAssetPath(Output+"/"+material.name+".mat"));
            AssetDatabase.CreateAsset(nav.navMeshData,AssetDatabase.GenerateUniqueAssetPath(Output+"/BuildingNavigation.asset"));
            AssetDatabase.SaveAssets();
        }
    }
}
