#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    public static partial class FPSKitSceneBuilder
    {
        private const string SchoolModelPath = "Assets/FPSKit_Generated/Town/School/DesertOutpostSchool.fbx";

        private static void BuildTownSchool(Transform root, int layer)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SchoolModelPath);
            if (source == null)
            {
                Debug.LogError($"[FPSKit] school model is missing or not imported: {SchoolModelPath}. Run Tools/blender/make_school.py first.");
                return;
            }

            var materials = new Dictionary<string, Material>
            {
                ["School_Plaster"] = TownMat("SchoolPlaster", "white_stucco", new Color(0.82f, 0.72f, 0.58f), 3f),
                ["School_Stone"] = TownMat("SchoolStone", "white_sandstone_bricks", new Color(0.91f, 0.82f, 0.68f), 3f),
                ["School_Concrete"] = TownMat("SchoolConcrete", "concrete", new Color(0.53f, 0.51f, 0.46f), 3f),
                ["School_Floor"] = TownMat("SchoolFloor", "floor_tiles_08", new Color(0.77f, 0.72f, 0.62f), 2f),
                ["School_Glass"] = TownFlat("SchoolGlass", new Color(0.34f, 0.55f, 0.59f, 0.38f), 0.68f, 0.08f, transparent: true),
                ["School_Frame"] = TownFlat("SchoolFrame", new Color(0.13f, 0.20f, 0.20f), 0.38f, 0.55f),
                ["School_Wood"] = TownFlat("SchoolWood", new Color(0.35f, 0.23f, 0.14f), 0.28f),
                ["School_Desk"] = TownFlat("SchoolDesk", new Color(0.59f, 0.43f, 0.27f), 0.25f),
                ["School_Board"] = TownFlat("SchoolBoard", new Color(0.10f, 0.23f, 0.20f), 0.2f),
                ["School_Whiteboard"] = TownFlat("SchoolWhiteboard", new Color(0.75f, 0.74f, 0.68f), 0.15f),
                ["School_Sign"] = TownFlat("SchoolSign", new Color(0.06f, 0.29f, 0.29f), 0.28f, 0.12f),
                ["School_Court"] = TownFlat("SchoolCourt", new Color(0.30f, 0.35f, 0.31f), 0.1f),
                ["School_Marking"] = TownFlat("SchoolMarking", new Color(0.79f, 0.73f, 0.60f), 0.1f),
            };

            var school = new GameObject("School").transform;
            school.SetParent(root, false);
            float ground = GroundHeightAt(SchoolCentre.x, SchoolCentre.y);
            school.position = new Vector3(SchoolCentre.x, ground, SchoolCentre.y);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, school);
            model.name = "DesertOutpostSchool";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            SetLayerRecursive(model, layer);

            int collisionMeshes = 0, glassMeshes = 0, siteMeshes = 0, renderers = 0;
            BuildSchoolNavLinks(school);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var assigned = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < assigned.Length; i++)
                {
                    var sourceMaterial = renderer.sharedMaterials[i];
                    string name = sourceMaterial != null ? sourceMaterial.name.Replace(" (Instance)", "").Trim() : "";
                    assigned[i] = materials.TryGetValue(name, out var material) ? material : sourceMaterial;
                    if (assigned[i] == sourceMaterial && !string.IsNullOrEmpty(name))
                        Debug.LogWarning($"[FPSKit] no Unity school material mapping for '{name}' on {renderer.name}");
                }
                renderer.sharedMaterials = assigned;
                renderer.receiveShadows = true;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderers++;
            }

            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                bool collision = filter.name.ToUpperInvariant().Contains("COLLISION");
                bool glass = filter.name.ToUpperInvariant().Contains("GLASS");
                bool site = filter.name.ToUpperInvariant().Contains("SITE");
                bool visualOnly = filter.name.ToUpperInvariant().Contains("DETAIL") ||
                                  filter.name.ToUpperInvariant().Contains("FURNITURE");
                if (visualOnly)
                {
                    var modifier = filter.GetComponent<Unity.AI.Navigation.NavMeshModifier>();
                    if (modifier == null) modifier = filter.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
                    modifier.ignoreFromBuild = true;
                    continue;
                }
                if (!collision && !glass && !site) continue;
                GameObjectUtility.SetStaticEditorFlags(filter.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(filter.gameObject) | StaticEditorFlags.NavigationStatic);
                var collider = filter.GetComponent<MeshCollider>();
                if (collider == null) collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                if (collision) collisionMeshes++;
                if (glass) glassMeshes++;
                if (site) siteMeshes++;
            }

            if (renderers == 0 || collisionMeshes == 0)
                Debug.LogError($"[FPSKit] school model is incomplete: {renderers} renderers, {collisionMeshes} collision meshes.");
            _townSolids.Add(SchoolBuildingRect);
            float roof = ground + 2f * 3.8f + 3.65f;
            NoEntryBox(SchoolBuildingRect, roof - 0.35f, roof + 30f, 0f);
            Debug.Log($"[FPSKit] school: {renderers} renderers, {collisionMeshes} structural, {glassMeshes} glass, and {siteMeshes} campus colliders.");
        }

        private static void BuildSchoolNavLinks(Transform school)
        {
            const float halfX = 34.8f, halfY = 22.8f, courtX = 10.2f, courtY = 6.6f;
            const float corridorY = courtY + 2.9f;
            var links = new GameObject("SchoolNavLinks").transform;
            links.SetParent(school, false);

            Vector3 Local(float x, float planY, float height) => new Vector3(x, height, -planY);
            void Link(string name, Vector3 start, Vector3 end, float width)
            {
                var go = new GameObject(name);
                go.transform.SetParent(links, false);
                var link = go.AddComponent<Unity.AI.Navigation.NavMeshLink>();
                link.startPoint = start;
                link.endPoint = end;
                link.width = width;
                link.bidirectional = true;
            }

            Link("Entry", Local(0f, halfY + 2.5f, 0.15f), Local(0f, halfY - 0.5f, 0.15f), 4.6f);
            for (int c = -26; c < 34; c += 9)
                foreach (float side in new[] { -1f, 1f })
                {
                    float doorY = side * (corridorY + 2.2f);
                    Link($"ClassroomDoor_{c}_{side}", Local(c - 0.7f, doorY, 0.15f),
                        Local(c + 0.7f, doorY, 0.15f), 4.2f);
                }

            for (int floor = 0; floor < 3; floor++)
            {
                float height = floor * 3.8f + 0.15f;
                foreach (float side in new[] { -1f, 1f })
                {
                    float wallY = side * corridorY;
                    for (int x = -30; x <= 24; x += 9)
                        Link($"CorridorDoor_{floor}_{side}_{x}", Local(x, wallY - side * 0.5f, height),
                            Local(x, wallY + side * 0.5f, height), 4.2f);

                    float courtyardY = side * courtY;
                    for (int x = -27; x <= 27; x += 9)
                        Link($"CourtyardDoor_{floor}_{side}_{x}", Local(x, courtyardY - side * 0.5f, height),
                            Local(x, courtyardY + side * 0.5f, height), 4.2f);
                }

                foreach (float side in new[] { -1f, 1f })
                    for (int y = -18; y <= 18; y += 9)
                    {
                        float wallX = side * courtX;
                        Link($"CourtyardSideDoor_{floor}_{side}_{y}", Local(wallX - side * 0.5f, y, height),
                            Local(wallX + side * 0.5f, y, height), 4.2f);
                    }
            }

            for (int floor = 0; floor < 2; floor++)
                foreach (float x in new[] { -18.5f, 18.5f })
                {
                    float yStart = x > 0f ? -4.65f : 4.65f;
                    float direction = (floor % 2 == 0) == (x > 0f) ? 1f : -1f;
                    Link($"Stairs_{floor}_{x}",
                        Local(x, yStart, floor * 3.8f + 0.15f),
                        Local(x, yStart + direction * 9.3f, (floor + 1) * 3.8f + 0.15f), 2.5f);
                }
        }
    }
}
#endif
