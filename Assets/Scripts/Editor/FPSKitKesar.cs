#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using B = FPSKit.EditorTools.FPSKitFp1Buildings;
using P = FPSKit.EditorTools.WorldGenPlacements;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;
using VC = FPSKit.EditorTools.FPSKitDPilot.VC;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The Kesar scene (his plan of 2026-12-15): the main scene Kesar.unity and nine streamed tiles Kesar_T_xx_yy.unity, made whole
    /// from the frozen map (WORLD-001 to WORLD-007). Never edit what this writes: a change to one building goes into
    /// WorldPlan/kesar_changes.json by its placement id (the inspector on a building does that), a change to a type goes into the
    /// type, and one command (<see cref="Rebuild"/>) makes everything again with the same placements and ids.
    /// Everything stands in true world coordinates; the streamer brings the player near zero on Play.
    /// </summary>
    public static partial class FPSKitKesar
    {
        /// <summary>The 22 finished buildings (approved 2026-12-16) instead of the first, plain ones. The scene before them: Tools/kesar-restore.sh.</summary>
        public const bool New = true;
        /// <summary>A trial copy: the same builder writing to folders, scenes, saves and reports of its own, so a big change can be checked before it
        /// touches his scene. Every entry point sets it.</summary>
        public static bool Trial;
        static string Name => Trial ? "KesarTrial" : "Kesar";
        public static string Folder => "Assets/FPSKit_Generated/" + Name;
        public static string MainScene => $"{Folder}/{Name}.unity";
        public static string TileFolder => Folder + "/Tiles";
        public static string DesignFolder => Folder + "/Designs";
        public static string MeshFolder => Folder + "/Meshes";
        public static string MaterialFolder => Folder + "/Materials";
        public const string ChangesFile = "WorldPlan/kesar_changes.json";
        const float AreaM = 768f, RingM = 320f;
        /// <summary>Where the M1 car is parked: Station Road (RD-000042, z 1098, 20 m wide), 5 m north of its centre line = the eastbound left lane.</summary>
        const float KesarCarX = -4560f, KesarCarZ = 1103f;
        const double ShiftStep = 16;
        static string Root => WorldGenMap.ProjectRoot;
        internal static string ReportDir => Path.Combine(Root, "Build", Name);
        public static string TileScene(string tile) => $"{Name}_{tile}";
        public static string TilePath(string tile) => $"{TileFolder}/{TileScene(tile)}.unity";

        // ================================================================== his changes, by placement id

        [Serializable] public class Change { public string id = "", design = "", tint = "", closed = "", sign = "", note = "", date = ""; }
        [Serializable] public class Changes { public string _about = ""; public List<Change> changes = new List<Change>(); }
        const string ChangesAbout = "Ishaan's own changes to single placements in Kesar, by permanent placement id. The scene builder applies them on every rebuild; the scenes themselves are never edited by hand. design: another approved type with the same plot and doors; tint: #RRGGBB over the building; closed: yes or no (street doors); sign: text on an empty plot's board. Empty = as the map has it.";
        internal static Changes LoadChanges() { var p = Path.Combine(Root, ChangesFile); return File.Exists(p) ? JsonUtility.FromJson<Changes>(File.ReadAllText(p)) : new Changes(); }
        internal static void SaveChanges(Changes c) { c._about = ChangesAbout; c.changes = c.changes.OrderBy(x => x.id, StringComparer.Ordinal).ToList(); File.WriteAllText(Path.Combine(Root, ChangesFile), JsonUtility.ToJson(c, true) + "\n"); }

        /// <summary>Whether another type can stand on this placement's plot: same width and depth (1 cm) and doors in the same places (10 cm).</summary>
        internal static string Misfit(P.Contracts cs, string from, string to)
        {
            if (!cs.ByDesign.TryGetValue(to, out var b) || !b.hasModel) return $"there is no approved design '{to}' with a model";
            var a = cs.ByDesign[from]; if (Math.Abs(a.width - b.width) > 0.01 || Math.Abs(a.depth - b.depth) > 0.01) return $"{to} needs a plot of {b.width:F2} x {b.depth:F2} m, this one is {a.width:F2} x {a.depth:F2} m";
            if (a.entrances.Count != b.entrances.Count || a.entrances.Where((e, i) => Math.Abs(e - b.entrances[i]) > 0.1).Any()) return $"the doors of {to} are in other places";
            return null;
        }

        /// <summary>Shows a colour on an open copy straight away; the rebuild puts it there for good.</summary>
        internal static void ShowTint(KesarBuilding b, Color c) { Undo.RecordObjects(new UnityEngine.Object[] { b, b.Renderer }, "Kesar colour"); b.tint = c; var ms = b.Renderer.sharedMaterials; ms[0] = c == Color.white ? b.design.nearMaterials[0] : TintOf(b.design.nearMaterials[0], c); b.Renderer.sharedMaterials = ms; EditorSceneManager.MarkSceneDirty(b.gameObject.scene); }
        static Material TintOf(Material from, Color c) => Mat("BuildingSurface_" + ColorUtility.ToHtmlStringRGB(c), from.shader.name, m => { m.CopyPropertiesFromMaterial(from); m.SetColor("_Tint", c); m.enableInstancing = true; });

        sealed class Placed { public P.Placement p; public string tile, design, sign; public Color tint = Color.white; public bool closed; public B.KesarMade made; public uint paint; public string[] without = Array.Empty<string>(); }

        // ================================================================== the one command

        static readonly List<string> _log = new List<string>(), _problems = new List<string>();
        static void Say(string s) { _log.Add(s); Debug.Log("[Kesar] " + s); }
        static void Problem(string s) { _problems.Add(s); Debug.LogError("[Kesar] NOT RIGHT: " + s); }

        /// <summary>Rebuilds everything. World stages (terrain, streets, placements, trees) and the optimised buildings are only made again
        /// when their inputs changed or <paramref name="fresh"/> asks for it. Returns 0 when all of it is right.</summary>
        public static int Rebuild(bool fresh = false)
        {
            _log.Clear(); _problems.Clear(); var t0 = DateTime.UtcNow; string hash = "";
            try
            {
                Directory.CreateDirectory(ReportDir); foreach (var d in new[] { Folder, TileFolder, DesignFolder, MeshFolder, MaterialFolder }) Directory.CreateDirectory(Path.Combine(Root, d)); AssetDatabase.Refresh();
                WorldStages(fresh); if (_problems.Count == 0) hash = Build(fresh);
            }
            catch (Exception e) { Problem(e.ToString()); }
            finally { WorldGenStreets.Use(null, null, null); NavMesh.RemoveAllNavMeshData(); }
            File.WriteAllLines(Path.Combine(ReportDir, "kesar-build.txt"), _log.Concat(_problems.Select(s => "NOT RIGHT: " + s)));
            Debug.Log($"[Kesar] {(_problems.Count == 0 ? "PASS" : "FAIL")} rebuild: {(DateTime.UtcNow - t0).TotalMinutes:F1} min, placements {hash}, {_problems.Count} problems"); return _problems.Count == 0 ? 0 : 1;
        }

        static string InputStamp()
        {
            var files = Directory.GetFiles(Path.Combine(Root, "WorldPlan"), "*.json", SearchOption.AllDirectories).Where(f => !f.EndsWith("kesar_changes.json") && !f.EndsWith("roads.json")).Concat(Directory.GetFiles(Path.Combine(Root, "Assets/Scripts/Editor"), "FPSKitWorldGen*.cs")).OrderBy(f => f, StringComparer.Ordinal);
            var sb = new StringBuilder(); foreach (var f in files) sb.Append(Path.GetFileName(f)).Append(WorldGen.Sha(File.ReadAllBytes(f))); return WorldGen.Sha(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        static void WorldStages(bool fresh)
        {
            string stampFile = Path.Combine(Root, "Build/Kesar/world-stages.stamp"), stamp = InputStamp(); bool have = File.Exists(stampFile) && File.ReadAllText(stampFile) == stamp && File.Exists(Path.Combine(Root, FPSKitWorldGenG4.OutRoot, "G4_Tree.asset")) && File.Exists(Path.Combine(Root, "Build/WorldGen/g4/g4-trees.json"));
            if (have && !fresh) { Say("terrain, streets, placements and trees: inputs unchanged, kept"); return; }
            foreach (var (name, run) in new (string, Func<int>)[] { ("terrain (G2)", FPSKitWorldGenG2.Verify), ("streets (G3a)", FPSKitWorldGenG3a.Verify), ("placements (G3b)", FPSKitWorldGenG3b.Verify), ("trees, collision and navigation (G4)", FPSKitWorldGenG4.Verify) })
            { var t = DateTime.UtcNow; WorldGenStreets.Use(null, null, null); WorldGenStreets.ClearCaches(); FPSKitWorldGenG4.LeastSources = _ => 100; int r = run(); Say($"{name}: {(r == 0 ? "made and checked" : "FAILED its checks")} in {(DateTime.UtcNow - t).TotalMinutes:F1} min"); if (r != 0) { Problem(name + " failed its own checks"); return; } }
            File.WriteAllText(stampFile, stamp);
        }

        [Serializable] class TreeDoc { public string hash; public List<FPSKitWorldGenG4.Tree> trees = new List<FPSKitWorldGenG4.Tree>(); }

        static string Build(bool fresh)
        {
            var map = WorldGenMap.Load(); var src = WorldGenTerrain.Source.LoadDefault(); var cells = WorldGen.NeighbourhoodArea(map, 0); var cs = P.LoadContracts(); var n = WorldGenStreets.For(new WorldGen.Context(map, cells, src));
            double ax = map.neighbourhood.x, az = map.neighbourhood.z; var tileOfCell = cells.ToDictionary(c => c.Name, c => c.Tile); var tiles = cells.Select(c => c.Tile).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();

            // ---- placements: straight from the frozen map, then his changes on top
            var all = new List<Placed>();
            foreach (var s in map.slots.Where(s => s.poly != null && s.poly.Length >= 6).OrderBy(s => s.id, StringComparer.Ordinal))
                if (tileOfCell.TryGetValue(WorldGrid.CellName(WorldGrid.Index(s.cx, WorldGrid.CellM), WorldGrid.Index(s.cz, WorldGrid.CellM)), out var tile)) { var p = P.Plan(n, cs, s); all.Add(new Placed { p = p, tile = tile, design = p.placeholder || p.modelPending ? "" : p.design, sign = p.sign }); }
            var byId = all.ToDictionary(x => x.p.id); int applied = 0;
            foreach (var ch in LoadChanges().changes)
            {
                if (!byId.TryGetValue(ch.id, out var x)) { Problem($"change for {ch.id}: no such placement in Kesar; left out"); continue; }
                if (!string.IsNullOrEmpty(ch.design) && ch.design != x.design) { string bad = x.design == "" ? "an empty plot cannot take a building yet" : Misfit(cs, x.design, ch.design); if (bad != null) { Problem($"change for {ch.id}: {bad}; left out"); continue; } x.design = ch.design; }
                if (!string.IsNullOrEmpty(ch.tint)) { if (ColorUtility.TryParseHtmlString(ch.tint, out var col)) x.tint = col; else Problem($"change for {ch.id}: '{ch.tint}' is not a colour"); }
                if (!string.IsNullOrEmpty(ch.closed)) x.closed = ch.closed == "yes"; if (!string.IsNullOrEmpty(ch.sign)) x.sign = ch.sign; applied++;
            }
            Say($"{all.Count} placements: {all.Count(x => x.design != "")} buildings, {all.Count(x => x.design == "")} empty plots; {applied} of his changes applied");

            // ---- roof parts: the frozen map keeps its list; the parts named in the settings stay on every roof (the stair head room: without it the way up is closed)
            if (New) { var keep = WorldSettings.KesarNew.roof_always ?? Array.Empty<string>(); foreach (var x in all) x.without = x.p.roofRemoved.Where(r => !keep.Contains(r)).ToArray(); Say($"roof parts: {string.Join(", ", keep)} stands on all {all.Count(x => x.design != "")} buildings ({all.Count(x => x.design != "" && x.p.roofRemoved.Any(keep.Contains))} had lost it); {all.Count(x => x.design != "" && x.without.Length > 0)} without a water tank"); }

            // ---- types (the family home's design is shared with ordinary homes, which stay shut until he decides)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); if (New) B.NewSurfaces(MaterialFolder, fresh); else B.KesarSurfaces(cs, fresh); var made = new Dictionary<string, B.KesarMade>();
            bool Opens(Placed x) => x.design.StartsWith("design.D.") || x.p.id == "SLT-000003";
            if (New) foreach (var x in all.Where(x => x.design != "")) { string key = B.NewKey(x.design, x.without); if (!made.TryGetValue(key, out var m)) { made[key] = m = B.MakeNewDesign(cs, x.design, x.without, DesignFolder); if (!m.ok) Problem($"type {key}: {string.Join("; ", m.missed)}"); } x.made = m; }
            else foreach (var x in all.Where(x => x.design != "")) { bool open = Opens(x) && B.Finished(x.design); string key = B.KesarKey(x.design, x.p.roofRemoved, open); if (!made.TryGetValue(key, out var m)) { made[key] = m = B.MakeKesarDesign(cs, x.design, x.p.roofRemoved, DesignFolder, open); if (!m.ok) Problem($"type {key}: near {m.near}, far {m.far} triangles; openings without a wall {m.missed.Count}"); } x.made = m; }
            Say($"{made.Count} types and roof versions; near {made.Values.Min(m => m.near)}-{made.Values.Max(m => m.near)}, far {made.Values.Min(m => m.far)}-{made.Values.Max(m => m.far)} triangles; with a full version {made.Values.Count(m => m.design.full)}");

            if (New)
            {
                B.NewDone(); File.WriteAllLines(Path.Combine(ReportDir, "kesar-types.txt"), made.Values.Where(m => m.line != "").Select(m => m.line).OrderBy(l => l, StringComparer.Ordinal).DefaultIfEmpty("all types kept from the last build"));
                // colours from the permanent id; a building there is only one of, and the family home, keep their approved ones
                var one = all.Where(x => x.design != "").GroupBy(x => x.design).Where(g => g.Count() == 1).Select(g => g.Key).ToHashSet(); foreach (var x in all.Where(x => x.design != "" && !one.Contains(x.design) && x.p.id != "SLT-000003")) x.paint = KesarPaint.Choose(x.p.id);
                var painted = all.Where(x => x.paint != 0).ToList(); int close = 0, same = 0; for (int i = 0; i < painted.Count; i++) for (int j = i + 1; j < painted.Count; j++) { double dx = painted[i].p.x - painted[j].p.x, dz = painted[i].p.z - painted[j].p.z; if (dx * dx + dz * dz > 256) continue; close++; if ((painted[i].paint >> 1 & 31) == (painted[j].paint >> 1 & 31)) same++; }
                Say($"colours from the placement ids: {painted.Count} copies, {painted.Select(x => x.paint).Distinct().Count()} different sets; of {close} pairs of buildings within 16 m, {same} share a wall colour");
            }

            // ---- materials
            var ground = Mat("Ground", "FPSKit/KesarGround", m => { m.SetTexture("_Detail", DetailTexture()); m.SetFloat("_Strength", 0.55f); m.SetFloat("_Smoothness", 0.06f); });
            var street = Mat("Streets", "FPSKit/KesarGround", m => { m.SetTexture("_Detail", DetailTexture()); m.SetFloat("_Strength", 0.4f); m.SetFloat("_Smoothness", 0.14f); });
            var water = Mat("Water", "FPSKit/KesarGround", m => { m.SetTexture("_Detail", DetailTexture()); m.SetFloat("_Strength", 0.12f); m.SetFloat("_Smoothness", 0.86f); });
            var signMat = Mat("PlotSigns", "Universal Render Pipeline/Simple Lit", m => { var letters = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Kesar/SignGlyphs.png"); if (!letters) throw new Exception("the plot signs' lettering picture did not load: Assets/UI/Kesar/SignGlyphs.png"); m.SetTexture("_BaseMap", letters); m.SetColor("_BaseColor", new Color(0.12f, 0.1f, 0.08f)); m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; });
            var trees = JsonUtility.FromJson<TreeDoc>(File.ReadAllText(Path.Combine(Root, "Build/WorldGen/g4/g4-trees.json"))); var treeMesh = Copy($"{FPSKitWorldGenG4.OutRoot}/G4_Tree.asset", "Tree");
            var treeMats = new[] { Mat("TreeTrunk", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.36f, 0.29f, 0.22f)); m.SetFloat("_Smoothness", 0.1f); m.enableInstancing = true; }), Mat("TreeCanopy", "Universal Render Pipeline/Lit", m => { m.SetColor("_BaseColor", new Color(0.36f, 0.42f, 0.22f)); m.SetFloat("_Smoothness", 0.05f); m.enableInstancing = true; }) };
            _rr = JsonUtility.FromJson<RoadRules>(File.ReadAllText(Path.Combine(Root, RoadsFile))); _junction.Clear(); var roads = RoadMaterial(); var land = Mat("Land", "FPSKit/KesarGround", m => { m.CopyPropertiesFromMaterial(ground); m.SetFloat("_Back", 1); });   // drawn a depth step back: the streets lie 4 cm above it and must win at any distance
            var corners = tiles.ToDictionary(t => t, t => { var c0 = cells.First(c => c.Tile == t); var (a, b) = WorldGrid.TileOfCell(c0.I, c0.J); return new Vector3((float)(WorldGrid.OriginM + a * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + b * (double)WorldGrid.TileM)); }); var skins = Roads(n, tiles, corners, trees.trees); _groundLayer.Clear();
            AssetDatabase.SaveAssets();

            // ---- the tiles, all open at once so that navigation joins across their edges
            var scenes = new Dictionary<string, Scene>(); var roots = new Dictionary<string, Transform>(); var manifest = new List<string>();
            var work = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); bool first = true;
            foreach (var tile in tiles)
            {
                var scene = first ? work : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive); first = false; if (!EditorSceneManager.SaveScene(scene, TilePath(tile))) Problem("could not save " + TilePath(tile)); scenes[tile] = scene; SceneManager.SetActiveScene(scene);   // saved at once: Unity opens no second scene beside an unsaved one
                var cell = cells.First(c => c.Tile == tile); var (ti, tj) = WorldGrid.TileOfCell(cell.I, cell.J); var at = new Vector3((float)(WorldGrid.OriginM + ti * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + tj * (double)WorldGrid.TileM));
                var root = new GameObject(TileScene(tile)).transform; root.position = at; roots[tile] = root; var kt = root.gameObject.AddComponent<KesarTile>(); kt.tile = tile;
                Transform G(string name) { var g = new GameObject(name).transform; g.SetParent(root, false); return g; }
                Transform gGround = G("ground"), gStreets = G("streets"), gBuildings = G("buildings"), gPlants = G("plants"), gSolid = G("collision"), gPlots = G("placeholders");
                MeshRenderer Draw(Transform g, string name, Mesh m, Material mat, bool shadow) { if (!m || m.vertexCount == 0) return null; var o = new GameObject(name); o.transform.SetParent(g, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return r; }
                void Solid(string name, Mesh m) { if (!m || m.vertexCount == 0) return; var o = new GameObject(name); o.transform.SetParent(gSolid, false); o.AddComponent<MeshCollider>().sharedMesh = m; }
                Mesh gm = Copy($"{FPSKitWorldGenG2.OutRoot}/B/{tile}_ground.asset", tile + "_ground"), wm = Copy($"{FPSKitWorldGenG2.OutRoot}/B/{tile}_water.asset", tile + "_water"), sm = Copy($"{FPSKitWorldGenG3a.OutRoot}/tiles/{tile}_streets.asset", tile + "_streets"), pm = Copy($"{FPSKitWorldGenG3b.OutRoot}/tiles/{tile}_plinths.asset", tile + "_plinths"), tm = Copy($"{FPSKitWorldGenG4.OutRoot}/{tile}_trunks.asset", tile + "_trunks", true);
                EvenLight(n, gm, at); _groundLayer.Add((tile, at, gm, land, skins[tile], roads)); Draw(gGround, "river water", wm, water, false); Draw(gBuildings, "plinths, steps and plot fences", pm, ground, true);
                Solid("ground", gm); Solid("streets", sm); Solid("plinths", pm); Solid("vegetation_trunks", tm);
                var mine = trees.trees.Where(t => t.tile == tile).ToList();
                if (mine.Count > 0) { var vf = gPlants.gameObject.AddComponent<VegetationField>(); vf.mesh = treeMesh; vf.materials = treeMats; vf.ids = mine.Select(t => t.id).ToArray(); vf.matrices = mine.Select(t => Matrix4x4.TRS(new Vector3(t.x, t.y, t.z), Quaternion.Euler(0, t.yaw, 0), Vector3.one * t.scale)).ToArray(); vf.builtAt = gPlants.position; vf.drawDistanceM = 260f; foreach (var t in mine) manifest.Add($"{t.id}|tree|{tile}|{t.x:F3} {t.y:F3} {t.z:F3}|{t.yaw:F2}"); }
                var bs = new List<KesarBuilding>(); var ps = new List<KesarTile.Plot>(); var sv = new SignMesh(at);
                foreach (var x in all.Where(x => x.tile == tile))
                {
                    var p = x.p; var here = new Vector3((float)p.x, (float)p.baseY, (float)p.z);
                    if (x.design == "")
                    {
                        var mid = new Vector3(0, 0, 0); for (int i = 0; i + 1 < p.poly.Length; i += 2) mid += new Vector3((float)p.poly[i], 0, (float)p.poly[i + 1]); mid /= p.poly.Length / 2; mid.y = (float)p.groundMax;
                        var o = new GameObject($"{p.id} {p.kind} (empty plot)"); o.transform.SetParent(gPlots, false); o.transform.position = mid; ps.Add(new KesarTile.Plot { id = p.id, key = p.key, kind = p.kind, at = mid - at }); sv.Add(p, x.sign); manifest.Add($"{p.id}|{p.kind}|{tile}|{mid.x:F3} {mid.y:F3} {mid.z:F3}|{x.sign}"); continue;
                    }
                    var b = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(x.made.prefab), scene); b.name = $"{p.id} {x.made.key}"; b.transform.SetParent(gBuildings, true); b.transform.SetPositionAndRotation(here, Quaternion.Euler(0, (float)p.yawDeg, 0));
                    var kb = b.GetComponent<KesarBuilding>(); kb.id = p.id; kb.key = p.key; kb.closed = x.closed; kb.tint = x.tint; if (x.tint != Color.white) { var r = b.GetComponent<MeshRenderer>(); var ms = r.sharedMaterials; ms[0] = New ? TintOf(ms[0], x.tint) : Tinted(x.tint); r.sharedMaterials = ms; }
                    kb.paint = x.paint;
                    bs.Add(kb); manifest.Add($"{p.id}|{x.made.key}|{tile}|{here.x:F3} {here.y:F3} {here.z:F3}|{p.yawDeg:F3}|#{ColorUtility.ToHtmlStringRGB(x.tint)}|{(x.closed ? "closed" : "open")}{(New ? $"|colours {x.paint >> 1 & 31} {x.paint >> 6 & 31} {x.paint >> 11 & 15}" : "")}");
                }
                kt.buildings = bs.ToArray(); kt.plots = ps.ToArray(); var signs = sv.ToMesh(tile + "_plot_signs"); if (signs) kt.signs = new Renderer[] { Draw(gPlots, "plot signs", Keep(signs, $"{MeshFolder}/{tile}_plot_signs.asset"), signMat, false) };
            }
            Physics.SyncTransforms(); if (VerifyRoads(n, tiles, corners) != 0) Problem("the streets are not right: see kesar-roads.txt");

            // ---- navigation, baked where it stands, with G4's own entrance, edge and route checks on it
            string navDir = Folder + "/Navigation"; AssetDatabase.DeleteAsset(navDir); Directory.CreateDirectory(Path.Combine(Root, navDir)); AssetDatabase.Refresh(); var homeless = byId.Values.Where(x => x.design != "").Select(x => x.p).ToList();
            FPSKitWorldGenG4.LeastSources = t => all.Count(x => x.tile == t && x.design != "") + 2;   // every building, the ground and the streets
            var (ok, lines, failed) = BakeNavigation(() => FPSKitWorldGenG4.NavigationFor(t => roots.TryGetValue(t, out var r) ? r : null, tiles, n, homeless, ax, az, navDir, "navigation", "collision/ground")); foreach (var l in lines) Say("navigation: " + l); foreach (var f in failed) Problem("navigation: " + f);
            foreach (var t in tiles) roots[t].Find("navigation").SetSiblingIndex(6);
            SettleNavigation(tiles, roots); WalkGraph(n, all.Where(x => x.design != "").SelectMany(x => x.p.entrances.Select(e => (e.x, e.walkY, e.z))), ax, az);

            // ---- what the main scene needs from the open tiles
            var places = Places(byId, cs); var edges = Edges(n, src, ax, az); LookPlaces(src, ax, az, places, edges.spots); Standing(all, roots); if (New) TypeViews(all);
            foreach (var t in tiles) { EditorSceneManager.MarkSceneDirty(scenes[t]); if (!EditorSceneManager.SaveScene(scenes[t], TilePath(t))) Problem("could not save " + TilePath(t)); }
            NavMesh.RemoveAllNavMeshData();
            Main(map, src, tiles, cells, places, edges, ground, street, water, ax, az); AssetDatabase.SaveAssets();

            manifest.Sort(StringComparer.Ordinal); File.WriteAllLines(Path.Combine(ReportDir, "kesar-placements.txt"), manifest); string hash = WorldGen.Sha(Encoding.UTF8.GetBytes(string.Join("\n", manifest))).Substring(0, 16); File.WriteAllText(Path.Combine(ReportDir, "kesar-placements.hash"), hash);
            var deps = AssetDatabase.GetDependencies(tiles.Select(TilePath).Append(MainScene).ToArray(), true).Where(d => d.StartsWith("Assets/")).OrderBy(d => d, StringComparer.Ordinal).ToList(); File.WriteAllLines(Path.Combine(ReportDir, "kesar-needs.txt"), deps); Say($"the scenes need {deps.Count} project files"); return hash;
        }

        // ================================================================== small parts

        static Mesh Keep(Mesh m, string path) { if (AssetDatabase.Contains(m)) return m; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (!old) { AssetDatabase.CreateAsset(m, path); return m; } string n = old.name; EditorUtility.CopySerialized(m, old); old.name = n; EditorUtility.SetDirty(old); if (!AssetDatabase.Contains(m)) UnityEngine.Object.DestroyImmediate(m); return old; }
        static Mesh Copy(string from, string name, bool optional = false) { var m = AssetDatabase.LoadAssetAtPath<Mesh>(from); if (!m) { if (!optional) throw new Exception(from + " is missing: rebuild the world stages"); return null; } var c = UnityEngine.Object.Instantiate(m); c.name = name; return Keep(c, $"{MeshFolder}/{name}.asset"); }
        static Material Mat(string name, string shader, Action<Material> set) { string p = $"{MaterialFolder}/{name}.mat"; var sh = Shader.Find(shader); if (!sh) throw new Exception("no shader " + shader); var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) AssetDatabase.CreateAsset(m = new Material(sh), p); m.shader = sh; set(m); EditorUtility.SetDirty(m); return m; }
        static Material Tinted(Color c) => TintOf(B.Surface, c);

        /// <summary>A small grey picture that tiles: dust, grit and worn patches for the ground shader.</summary>
        static Texture2D DetailTexture()
        {
            string p = MaterialFolder + "/GroundDetail.png"; var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (t) return t; const int N = 256; var px = new Color32[N * N]; var rnd = new System.Random(2300); float sum = 0; var f = new float[N * N];
            foreach (var (cells, amp) in new[] { (4, 0.30f), (9, 0.26f), (23, 0.20f), (61, 0.16f), (128, 0.16f) })
            {
                var g = new float[cells * cells]; for (int i = 0; i < g.Length; i++) g[i] = (float)rnd.NextDouble();
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = x * cells / (float)N, v = y * cells / (float)N; int i = (int)u, j = (int)v; float s = u - i, r = v - j; s = s * s * (3 - 2 * s); r = r * r * (3 - 2 * r); float A(int a, int b) => g[(b % cells) * cells + a % cells]; f[y * N + x] += amp * Mathf.Lerp(Mathf.Lerp(A(i, j), A(i + 1, j), s), Mathf.Lerp(A(i, j + 1), A(i + 1, j + 1), s), r); }
            }
            foreach (var v in f) sum += v; sum /= f.Length; for (int i = 0; i < f.Length; i++) { byte b = (byte)Mathf.Clamp(128 + (f[i] - sum) * 420, 0, 255); px[i] = new Color32(b, b, b, 255); }
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false); tex.SetPixels32(px); File.WriteAllBytes(Path.Combine(Root, p), tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex); AssetDatabase.ImportAsset(p); var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4; ti.mipmapEnabled = true; ti.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        /// <summary>Every plot sign of a tile as one mesh, two lines fitted between the posts of the board (1.5 m wide, WORLD-004).</summary>
        sealed class SignMesh
        {
            [Serializable] class Glyph { public int c; public float x, y, w, h, ox, oy, adv; }
            [Serializable] class Sheet { public float size, width, height; public List<Glyph> glyphs = new List<Glyph>(); }
            static Sheet _s; readonly Vector3 _at; readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> t = new List<int>();
            public SignMesh(Vector3 at) { _at = at; _s = JsonUtility.FromJson<Sheet>(File.ReadAllText(Path.Combine(Root, "Assets/UI/Kesar/SignGlyphs.json"))); }
            public void Add(P.Placement p, string text)
            {
                var parts = text.Split(new[] { " - " }, 2, StringSplitOptions.None); var right = new Vector3((float)p.axX, 0, (float)p.axZ); var face = new Vector3(-(float)p.ayX, 0, -(float)p.ayZ); if (Vector3.Dot(Vector3.Cross(Vector3.up, right), face) < 0) right = -right;   // read from the street: the letters' front is the street side
                var c = new Vector3((float)p.signX, (float)p.signY + 1.55f, (float)p.signZ) + face * 0.04f; Line(parts[0], c + Vector3.up * (parts.Length > 1 ? 0.12f : 0), right, face, 0.24f, 1.06f); if (parts.Length > 1) Line(parts[1], c - Vector3.up * 0.17f, right, face, 0.16f, 1.0f);
            }
            void Line(string s, Vector3 mid, Vector3 right, Vector3 face, float em, float max)
            {
                var gs = s.Select(ch => _s.glyphs.FirstOrDefault(g => g.c == ch) ?? _s.glyphs.First(g => g.c == '?')).ToList(); float w = gs.Sum(g => g.adv), k = Mathf.Min(em / _s.size, max / w), x = -w / 2;
                foreach (var g in gs)
                {
                    if (g.w > 2) { Vector3 o = mid - _at + right * ((x + g.ox) * k) + Vector3.up * ((g.oy - _s.size * 0.35f) * k); int b = v.Count; v.Add(o); v.Add(o + Vector3.up * (g.h * k)); v.Add(o + Vector3.up * (g.h * k) + right * (g.w * k)); v.Add(o + right * (g.w * k)); for (int i = 0; i < 4; i++) n.Add(face); float u0 = g.x / _s.width, u1 = (g.x + g.w) / _s.width, y0 = g.y / _s.height, y1 = (g.y + g.h) / _s.height; uv.Add(new Vector2(u0, y0)); uv.Add(new Vector2(u0, y1)); uv.Add(new Vector2(u1, y1)); uv.Add(new Vector2(u1, y0)); t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 }); }
                    x += g.adv;
                }
            }
            public Mesh ToMesh(string name) { if (v.Count == 0) return null; var m = new Mesh { name = name, indexFormat = v.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m; }
        }

        static bool Top(double x, double z, out RaycastHit hit) { hit = default; float best = float.MinValue; foreach (var h in Physics.RaycastAll(new Vector3((float)x, 900, (float)z), Vector3.down, 1800)) if ((h.collider.name == "ground" || h.collider.name == "streets" || h.collider.name == "plinths") && h.point.y > best) { best = h.point.y; hit = h; } return best > float.MinValue; }

        /// <summary>Where the review keys take you; the first is the start (the family home's gate, looking at it).</summary>
        static List<KesarWorld.Place> Places(Dictionary<string, Placed> byId, P.Contracts cs)
        {
            var l = new List<KesarWorld.Place>();
            void Add(string name, string id, float back, float aside, bool along, bool sign = false)
            {
                var p = byId[id].p; var e = p.entrances.Count > 0 ? p.entrances[0] : new P.Entrance { x = p.x, z = p.z }; var away = new Vector3((float)p.ayX, 0, (float)p.ayZ); var side = new Vector3((float)p.axX, 0, (float)p.axZ); if (sign) e = new P.Entrance { x = p.signX, z = p.signZ };   // in front of its sign
                for (float b = back; b > 0.8f; b -= 0.5f)
                {
                    var q = new Vector3((float)e.x, 0, (float)e.z) - away * b + side * aside; if (!Top(q.x, q.z, out var h)) continue; q.y = h.point.y; if (Physics.CheckCapsule(q + Vector3.up * 0.45f, q + Vector3.up * 1.5f, 0.34f)) continue;
                    var look = along ? side : sign ? new Vector3((float)p.signX, 0, (float)p.signZ) * 2 + new Vector3((float)p.x, 0, (float)p.z) - new Vector3(q.x, 0, q.z) * 3 : new Vector3((float)p.x, 0, (float)p.z) + away * 3f - new Vector3(q.x, 0, q.z); l.Add(new KesarWorld.Place { name = name, at = q, yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg }); return;
                }
                Problem("no free place to stand for " + name);
            }
            Add("Family home", "SLT-000003", 4f, 0f, false); Add("Bazaar", "SLT-000002", 4.5f, 0f, true); Add("Old stepwell plot", "SLT-000004", 4.5f, 0f, false, true); Add("Police station", "SLT-000001", 9f, 0f, false);
            // in a named room of the plan, on its floor, looking down its longer way
            KesarWorld.Place? In(string id, string model, string room)
            {
                var p = byId[id].p; var r = B.RoomRect(model, room); if (r == null) { Problem($"no room {room} in {model}"); return null; } var turn = Quaternion.Euler(0, (float)p.yawDeg, 0); var o = new Vector3((float)p.x, (float)p.baseY, (float)p.z);
                for (float d = 0.2f; d < 0.9f; d += 0.1f) foreach (float u in new[] { 0.5f, 0.35f, 0.65f, 0.2f, 0.8f })
                    {
                        var q = o + turn * new Vector3(-Mathf.Lerp(r[0], r[2], u), 1.6f, -Mathf.Lerp(r[1], r[3], d)); if (!Physics.Raycast(q, Vector3.down, out var h, 2f)) continue; q.y = h.point.y; if (Physics.CheckCapsule(q + Vector3.up * 0.45f, q + Vector3.up * 1.5f, 0.32f)) continue;
                        var look = turn * new Vector3(-(Mathf.Lerp(r[0], r[2], 0.5f) - Mathf.Lerp(r[0], r[2], u)), 0, -(r[3] + 1.5f - Mathf.Lerp(r[1], r[3], d))); return new KesarWorld.Place { name = id, at = q, yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg };
                    }
                Problem($"no free place in {room} of {id}"); return null;
            }
            InsideKirana = In("SLT-000002", cs.ByDesign[byId["SLT-000002"].design].model, "shop"); StairsKirana = In("SLT-000002", cs.ByDesign[byId["SLT-000002"].design].model, "hall"); InsideHome = In("SLT-000003", cs.ByDesign[byId["SLT-000003"].design].model, "h2_parsal"); return l;
        }

        [Serializable] class Views { public List<KesarTour.Spot> spots = new List<KesarTour.Spot>(); }
        /// <summary>One eye-height view of every design for the comparison (the same in both scenes), and the same view through a longer lens from where
        /// the version changes on Medium: before the change, after it, and for some half way through. The building stands alone in them.</summary>
        static void TypeViews(List<Placed> all)
        {
            var one = new Views(); var far = new Views(); var k = WorldSettings.KesarNew;
            foreach (var g in all.Where(x => x.design != "").GroupBy(x => x.design).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var x = g.FirstOrDefault(q => q.p.id == "SLT-000003") ?? g.OrderBy(q => q.p.roofRemoved.Length).ThenBy(q => q.p.id, StringComparer.Ordinal).First(); var p = x.p; var d = x.made.design; string name = g.Key.Replace("design.", "").Replace('.', '_');
                var turn = Quaternion.Euler(0, (float)p.yawDeg, 0); var at = new Vector3((float)p.x, (float)p.baseY, (float)p.z); float w = d.plotMax.x - d.plotMin.x, back = Mathf.Clamp(Mathf.Max(w * 0.75f, d.height * 0.9f), 9f, 20f); var mid = new Vector3((d.plotMin.x + d.plotMax.x) / 2, 0, d.plotMax.y);
                var e = p.entrances[0]; var stand = new Vector3((float)e.x, 0, (float)e.z) - new Vector3((float)p.ayX, 0, (float)p.ayZ) * 1.6f; if (!Top(stand.x, stand.z, out var h)) continue; stand.y = h.point.y;
                var dir = turn * new Vector3(0.5f, 0, 1f).normalized; var aim = at + turn * (mid + Vector3.back * 3f); float eye = at.y + 1.6f, look = at.y + d.height * 0.42f;
                KesarTour.Spot From(string n, float m, float fov, int version, float fade = 0) { var q = aim + dir * m; q.y = eye; return new KesarTour.Spot { name = n, at = stand, yaw = Quaternion.LookRotation(-dir).eulerAngles.y, pitch = -Mathf.Atan2(look - eye, m) * Mathf.Rad2Deg, fromEye = true, eye = q, fov = fov, only = p.id, version = version, fade = fade }; }
                float Lens(float m) => 2 * Mathf.Atan(Mathf.Tan(34f * Mathf.Deg2Rad) * (back + 3f) / m) * Mathf.Rad2Deg; one.spots.Add(From(name, back + 3f, 68f, d.full ? 0 : 2)); float m = k.street_within_m[1] + 3; far.spots.Add(From(name + "_switch_after", m, Lens(m), 2));
                if (name.StartsWith("B_t") || name == "D_chai-a") { far.spots.Add(From(name + "_switch_before", m, Lens(m), 1)); far.spots.Add(From(name + "_switch_half", m, Lens(m), 2, 0.5f)); float m2 = k.near_within_m[1] + 3; far.spots.Add(From(name + "_far_before", m2, Lens(m2), 2)); far.spots.Add(From(name + "_far_after", m2, Lens(m2), 3)); }
            }
            File.WriteAllText(Path.Combine(ReportDir, "type-views.json"), JsonUtility.ToJson(one, true)); File.WriteAllText(Path.Combine(ReportDir, "type-views-far.json"), JsonUtility.ToJson(far, true)); Say($"{one.spots.Count} designs and {far.spots.Count} distance views listed for the pictures");
        }

        /// <summary>No building floats or is buried: at every entrance the step from the walking surface to the building's own floor level is small.</summary>
        static void Standing(List<Placed> all, Dictionary<string, Transform> roots)
        {
            int n = 0; double worst = 0; string at = ""; foreach (var x in all.Where(x => x.design != "")) foreach (var e in x.p.entrances) { n++; if (!Top(e.x - x.p.ayX * 0.5, e.z - x.p.ayZ * 0.5, out var h)) { Problem($"no ground outside {e.id}"); continue; } double d = x.p.baseY - h.point.y; if (Math.Abs(d) > Math.Abs(worst)) { worst = d; at = e.id; } if (d < -0.08) Problem($"{e.id}: the building's floor is {-d:F2} m under the street"); }
            Say($"{n} entrances: largest step from the street up to a building's level {worst:F2} m ({at}); steps and plinths cover it");
            foreach (var r in roots.Values) foreach (var mr in r.GetComponentsInChildren<MeshRenderer>(true)) if (mr.sharedMaterials.Length == 0 || mr.sharedMaterials.Any(m => !m || !m.shader || m.shader.name == "Hidden/InternalErrorShader")) Problem($"{mr.name} has a missing material");
        }
    }
}
#endif
