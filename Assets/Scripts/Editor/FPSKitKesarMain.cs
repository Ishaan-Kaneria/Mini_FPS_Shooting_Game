#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using B = FPSKit.EditorTools.FPSKitFp1Buildings;
using VC = FPSKit.EditorTools.FPSKitDPilot.VC;

namespace FPSKit.EditorTools
{
    /// <summary>Kesar's main scene: the player, the light and haze, the edge of the area, the land beyond it, the landmarks on the horizon and
    /// the managers; the menu items; and the Linux build. See FPSKitKesar.cs.</summary>
    public static partial class FPSKitKesar
    {
        static readonly List<(string tile, Vector3 at, Mesh land, Material landMat, Mesh roads, Material roadMat)> _groundLayer = new List<(string, Vector3, Mesh, Material, Mesh, Material)>();

        sealed class Rim { public Mesh river; public List<Mesh> fences = new List<Mesh>(); public Color soil; public List<KesarTour.Spot> spots = new List<KesarTour.Spot>(); public Vector2 carAt; public float carYaw; public string carWhere = ""; }
        [Serializable] class HomeParking { public float[] near = new float[0]; public string road = "", side = ""; }

        /// <summary>
        /// ITEM-005 (approved 2026-12-24): the starter car's home bay, from the rule's own data (home_parking: near, road, side). The bay is on the
        /// kerb side of the carriageway closest to <c>near</c>, facing the way traffic on that side goes (left-hand), its front 3 m short of the
        /// last zebra stripe on that side of the junction, so the lane mouth, both crossings and the doors across the road stay clear.
        /// PT-1a's temporary implementation: placed here at every start, not saved (ITEM-006 persistence is proposed separately).
        /// </summary>
        static bool HomeBay(WorldGenStreets.Network n, Rim rim)
        {
            var row = JsonUtility.FromJson<RuleParams.Doc>(File.ReadAllText(RuleParams.ProjectPath)).rules.FirstOrDefault(r => r.id == "ITEM-005");
            var prm = row?.parameters?.FirstOrDefault(q => q.name == "home_parking"); if (prm == null) { Problem("ITEM-005 home_parking is missing from RuleParameters.json"); return false; }
            var hp = JsonUtility.FromJson<HomeParking>(prm.value); if (hp.near.Length != 2 || hp.side != "south kerb") { Problem($"ITEM-005 home_parking not understood (near {hp.near.Length} numbers, side '{hp.side}'): only a south kerb is placed"); return false; }
            double nx = hp.near[0], nz = hp.near[1]; const float halfW = 0.95f, halfL = 2.35f;
            // the carriageway beside near, on its west (the westbound side of a south kerb under left-hand traffic is the way out of the junction)
            var lane = n.Pieces.Where(q => q.kind == "road" && q.sub == "carriageway").Select(q => (q, x0: q.poly.Min(v => v.x), x1: q.poly.Max(v => v.x), z0: q.poly.Min(v => v.z), z1: q.poly.Max(v => v.z)))
                .Where(t => t.z0 <= nz && t.z1 >= nz && t.x1 <= nx + 1 && nx - t.x1 < 20).OrderBy(t => nx - t.x1).FirstOrDefault();
            if (lane.q == null) { Problem($"ITEM-005: no carriageway west of {nx},{nz}"); return false; }
            double stripes = n.Pieces.Where(q => q.sub == "zebra" && q.poly.Any(v => Math.Abs(v.x - nx) < 15 && Math.Abs(v.z - nz) < 6)).SelectMany(q => q.poly).Select(v => v.x).DefaultIfEmpty(lane.x1).Min();
            double x = Math.Min(lane.x1, stripes) - 3 - halfL, z = lane.z0 + halfW + 0.15;
            rim.carAt = new Vector2((float)x, (float)z); rim.carYaw = 270f; rim.carWhere = $"{lane.q.id} south kerb, front {Math.Min(lane.x1, stripes) - x - halfL:0.0} m short of the zebra at x {stripes:0.0}";
            return true;
        }

        // ================================================================== the edge of the area (measured on the open tiles)

        static Rim Edges(WorldGenStreets.Network n, WorldGenTerrain.Source src, double ax, double az)
        {
            var rim = new Rim(); int N = (int)AreaM; if (!HomeBay(n, rim)) { rim.carAt = new Vector2(KesarCarX, KesarCarZ); rim.carYaw = 90f; rim.carWhere = "Station Road (no home bay)"; }

            // ---- the river: a wall you cannot see where the water gets deeper than 35 cm; steps and shallows stay open, bridges too
            var near = new bool[N / 8, N / 8]; for (int i = 0; i < N / 8; i++) for (int j = 0; j < N / 8; j++) near[i, j] = !double.IsNaN(src.WaterLevelAt(ax + i * 8 + 4, az + j * 8 + 4, 8));
            var level = new float[N, N]; var top = new float[N, N]; var deep = new bool[N, N]; int wet = 0;
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++)
                {
                    if (!near[i / 8, j / 8]) continue; double x = ax + i + 0.5, z = az + j + 0.5; double l = src.WaterLevelAt(x, z, 0); top[i, j] = Top(x, z, out var h) ? h.point.y : 0; level[i, j] = double.IsNaN(l) ? float.NegativeInfinity : (float)l;
                    deep[i, j] = !double.IsNaN(l) && top[i, j] < l - 0.35; if (deep[i, j]) wet++;
                }
            var v = new List<Vector3>(); var t = new List<int>();
            void Wall(int i, int j, int di, int dj)
            {
                int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= N || b >= N || deep[a, b]) return; float other = near[a / 8, b / 8] ? top[a, b] : level[i, j], hi = Mathf.Max(level[i, j], other) + 2.6f, lo = top[i, j] - 1f;
                Vector3 p = new Vector3(i + (di > 0 ? 1 : 0), 0, j + (dj > 0 ? 1 : 0)), q = p + (di != 0 ? Vector3.forward : Vector3.right); int s = v.Count; v.Add(p + Vector3.up * lo); v.Add(p + Vector3.up * hi); v.Add(q + Vector3.up * hi); v.Add(q + Vector3.up * lo); t.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3, s + 2, s + 1, s, s + 3, s + 2, s });
            }
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) if (deep[i, j]) { Wall(i, j, 1, 0); Wall(i, j, -1, 0); Wall(i, j, 0, 1); Wall(i, j, 0, -1); }
            rim.river = new Mesh { name = "river edge", indexFormat = v.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; rim.river.SetVertices(v); rim.river.SetTriangles(t, 0); rim.river.RecalculateBounds(); if (v.Count > 0) rim.river = Keep(rim.river, MeshFolder + "/river_edge.asset");

            // ---- round the area: road blocks where a street leaves it, a wire fence on open ground
            Color concrete = new Color(0.62f, 0.60f, 0.56f), band = new Color(0.78f, 0.58f, 0.16f), post = new Color(0.42f, 0.40f, 0.36f), wire = new Color(0.36f, 0.35f, 0.33f); int blocks = 0, posts = 0;
            for (int side = 0; side < 4; side++)
                for (int part = 0; part < 3; part++)
                {
                    var vc = new VC(); bool alongX = side < 2; float fix = side % 2 == 0 ? 0.8f : AreaM - 0.8f; Vector3 At(float s, float y) => alongX ? new Vector3(s, y, fix) : new Vector3(fix, y, s);
                    for (float s = part * 256f; s < (part + 1) * 256f; s += 4f)
                    {
                        var m = At(s + 2, 0); if (!Top(ax + m.x, az + m.z, out var h)) continue; if (!Top(ax + At(s + 0.1f, 0).x, az + At(s + 0.1f, 0).z, out var h0) || !Top(ax + At(s + 3.9f, 0).x, az + At(s + 3.9f, 0).z, out var h1)) continue;
                        double l = src.WaterLevelAt(ax + m.x, az + m.z, 1); if (!double.IsNaN(l) && h.point.y < l + 0.1) continue; var box = new Vector3(alongX ? 1.9f : 0.3f, 0.5f, alongX ? 0.3f : 1.9f);
                        if (Physics.CheckBox(new Vector3((float)ax + m.x, h.point.y + 1.1f, (float)az + m.z), box)) continue;   // a building, wall or plot fence already closes it
                        if (h.collider.name == "streets" || h0.collider.name == "streets" || h1.collider.name == "streets")
                        {
                            float lo = Mathf.Min(h.point.y, h0.point.y, h1.point.y) - 0.1f; blocks++; Bounds Bx(float w, float y0, float y1) { var b = new Bounds(); b.SetMinMax(At(s + 0.08f, 0) + new Vector3(alongX ? 0 : -w, lo + y0, alongX ? -w : 0), At(s + 3.92f, 0) + new Vector3(alongX ? 0 : w, lo + y1, alongX ? w : 0)); return b; }
                            vc.Box(Bx(0.32f, 0, 0.35f), concrete); vc.Box(Bx(0.18f, 0.35f, 0.75f), band); vc.Box(Bx(0.17f, 0.75f, 1.05f), concrete);
                        }
                        else
                        {
                            posts++; var p = At(s, h0.point.y); vc.Box(new Bounds(p + Vector3.up * 0.6f, new Vector3(0.1f, 1.5f, 0.1f)), post); var off = alongX ? new Vector3(0, 0, 0.015f) : new Vector3(0.015f, 0, 0);
                            foreach (float y in new[] { 0.45f, 0.85f, 1.25f }) { Vector3 a = At(s, h0.point.y + y), b = At(s + 4, h1.point.y + y), u = Vector3.up * 0.03f; vc.Quad(a + off, a + u + off, b + u + off, b + off, wire); vc.Quad(b - off, b + u - off, a + u - off, a - off, wire); }
                        }
                    }
                    if (vc.v.Count > 0) rim.fences.Add(Keep(vc.ToMesh($"edge {"SNWE"[side]}{part + 1}"), $"{MeshFolder}/edge_{"SNWE"[side]}{part + 1}.asset"));   // kept at once: opening the main scene throws unsaved meshes away
                }
            Say($"edge: {wet} m2 of deep water closed off, {blocks} road blocks, {posts} fence lengths");

            // ---- the soil's own colour, for the land beyond
            var g = AssetDatabase.FindAssets("_ground t:Mesh", new[] { MeshFolder }).Select(x => AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(x))).SelectMany(m => m.colors.Where((_, i) => i % 37 == 0)).ToList(); var c = Color.black; foreach (var x in g) c += x / g.Count; c.a = 1; rim.soil = c;

            // ---- views for the pictures: the longest straight street, and a street crossing a tile edge
            var seg = n.Pieces.Where(p => p.kind == "road" && p.sub == "carriageway").GroupBy(p => p.id).Select(k => { var pts = k.SelectMany(p => p.poly).ToList(); double best = 0; var a = pts[0]; var b = a; foreach (var p in pts) foreach (var q in pts) { double d = (p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z); if (d > best) { best = d; a = p; b = q; } } return (a, b, len: Math.Sqrt(best)); }).Where(s => In(s.a) && In(s.b)).OrderByDescending(s => s.len).ToList();
            bool In(WorldGenStreets.V2 p) => p.x > ax + 3 && p.x < ax + AreaM - 3 && p.z > az + 3 && p.z < az + AreaM - 3;
            void Spot(string name, double x, double z, double tx, double tz, float pitch = 0) { if (Top(x, z, out var h)) rim.spots.Add(new KesarTour.Spot { name = name, at = h.point, yaw = Mathf.Atan2((float)(tx - x), (float)(tz - z)) * Mathf.Rad2Deg, pitch = pitch }); else Problem("no ground for the view " + name); }
            if (seg.Count > 0) { var s = seg[0]; Spot("long_street", s.a.x + (s.b.x - s.a.x) * 0.06, s.a.z + (s.b.z - s.a.z) * 0.06, s.b.x, s.b.z); }
            foreach (var s in seg)
            {
                double f = double.NaN; foreach (int k in new[] { 1, 2 }) { double ex = ax + k * 256, ez = az + k * 256; if ((s.a.x - ex) * (s.b.x - ex) < 0) f = (ex - s.a.x) / (s.b.x - s.a.x); else if ((s.a.z - ez) * (s.b.z - ez) < 0) f = (ez - s.a.z) / (s.b.z - s.a.z); if (!double.IsNaN(f)) break; }
                if (double.IsNaN(f) || f < 0.2 || f > 0.8) continue; double back = f - 10 / s.len; Spot("tile_edge", s.a.x + (s.b.x - s.a.x) * back, s.a.z + (s.b.z - s.a.z) * back, s.b.x, s.b.z, 8); break;
            }
            return rim;
        }

        // ================================================================== the land beyond the area

        static (Mesh land, Mesh water)[] Beyond(WorldGenTerrain.Source src, double ax, double az, Color soil)
        {
            const float C = 16f; int lo = -(int)(RingM / C), hi = (int)((AreaM + RingM) / C), inner = (int)(AreaM / C); var res = new List<(Mesh, Mesh)>(); var H = new Dictionary<(float, float), float>();
            float Y(float x, float z) { if (!H.TryGetValue((x, z), out var y)) H[(x, z)] = y = (float)src.HeightAt(ax + x, az + z); return y; }
            foreach (var (i0, i1, j0, j1) in new[] { (lo, hi, lo, 0), (lo, hi, inner, hi), (lo, 0, 0, inner), (inner, hi, 0, inner) })
            {
                var v = new List<Vector3>(); var nn = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var w = new VC();
                int V(float x, float z) { v.Add(new Vector3(x, Y(x, z), z)); nn.Add(new Vector3(Y(x - 8, z) - Y(x + 8, z), 16, Y(x, z - 8) - Y(x, z + 8)).normalized); float k = 0.93f + 0.14f * Mathf.PerlinNoise(x * 0.021f + 50, z * 0.021f + 50); c.Add(new Color(soil.r * k, soil.g * k, soil.b * k, 1)); return v.Count - 1; }
                for (int i = i0; i < i1; i++) for (int j = j0; j < j1; j++)
                    {
                        float x = i * C, z = j * C; var ring = new List<int>(); bool touchE = i == -1 && j >= 0 && j < inner, touchW = i == inner && j >= 0 && j < inner, touchN = j == -1 && i >= 0 && i < inner, touchS = j == inner && i >= 0 && i < inner;
                        ring.Add(V(x, z)); if (touchW) ring.Add(V(x, z + C / 2)); ring.Add(V(x, z + C)); if (touchN) ring.Add(V(x + C / 2, z + C)); ring.Add(V(x + C, z + C)); if (touchE) ring.Add(V(x + C, z + C / 2)); ring.Add(V(x + C, z)); if (touchS) ring.Add(V(x + C / 2, z));
                        int mid = V(x + C / 2, z + C / 2); for (int k = 0; k < ring.Count; k++) { t.Add(mid); t.Add(ring[k]); t.Add(ring[(k + 1) % ring.Count]); }
                        double l = src.WaterLevelAt(ax + x + 8, az + z + 8, 14); if (!double.IsNaN(l)) { float y = (float)l; w.Quad(new Vector3(x, y, z), new Vector3(x, y, z + C), new Vector3(x + C, y, z + C), new Vector3(x + C, y, z), new Color(0.30f, 0.36f, 0.33f)); }
                    }
                var m = new Mesh { name = "land", indexFormat = v.Count < 65000 ? IndexFormat.UInt16 : IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(nn); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); res.Add((m, w.v.Count > 0 ? w.ToMesh("water") : null));
            }
            return res.ToArray();
        }

        // ================================================================== the main scene

        static void Main(WorldGenMap.Map map, WorldGenTerrain.Source src, List<string> tiles, List<WorldGen.Cell> cells, List<KesarWorld.Place> places, Rim rim, Material ground, Material street, Material water, double ax, double az)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var corner = new Vector3((float)ax, 0, (float)az); string dir = MeshFolder;
            Transform Group(string name, Vector3 at) { var g = new GameObject(name).transform; g.position = at; return g; }
            MeshRenderer Draw(Transform g, string name, Mesh m, Material mat, bool shadow = false) { m = Keep(m, $"{dir}/{name.Replace(' ', '_')}.asset"); var o = new GameObject(name); o.transform.SetParent(g, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return r; }

            // ---- managers
            var mg = new GameObject("Kesar managers"); var st = mg.AddComponent<WorldStreamer>(); var home = places[0];
            st.tiles = tiles.Select(t => { var cell = cells.First(c => c.Tile == t); var (ti, tj) = WorldGrid.TileOfCell(cell.I, cell.J); return new WorldStreamer.Tile { scene = TileScene(t), path = TilePath(t), min = new Vector2((float)(WorldGrid.OriginM + ti * (double)WorldGrid.TileM), (float)(WorldGrid.OriginM + tj * (double)WorldGrid.TileM)), size = WorldGrid.TileM }; }).ToArray();
            st.loadRadius = 274f; st.unloadRadius = 306f; st.originStep = (float)ShiftStep; st.startOrigin = new Vector3((float)(Math.Round(home.at.x / ShiftStep) * ShiftStep), 0, (float)(Math.Round(home.at.z / ShiftStep) * ShiftStep));
            var kb = mg.AddComponent<KesarBuildings>(); kb.surface = New ? B.NewSurface : B.Surface; var walkers = mg.AddComponent<KesarPeople>(); walkers.graphFile = AssetDatabase.LoadAssetAtPath<TextAsset>(WalkGraphPath) ?? throw new Exception("no walkers' routes at " + WalkGraphPath); var kw = mg.AddComponent<KesarWorld>(); kw.places = places.ToArray(); kw.saveName = Name; kw.areaMin = new Vector2((float)ax, (float)az); kw.areaMax = kw.areaMin + Vector2.one * AreaM;

            // ---- light: a fixed dusty afternoon
            var sun = new GameObject("Sun (afternoon)").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(37f, 68f, 0); sun.color = new Color(1f, 0.89f, 0.72f); sun.intensity = 1.55f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.92f; sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.5f; kw.sun = sun;
            RenderSettings.sun = sun; RenderSettings.fog = false; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = kw.sky; RenderSettings.ambientEquatorColor = kw.horizon; RenderSettings.ambientGroundColor = kw.ground;
            RenderSettings.skybox = Mat("AfternoonSky", "FPSKit/DustySky", m => { m.shader = Shader.Find("FPSKit/DustySky"); m.SetColor("_Horizon", AtmosphericVisibility.DefaultPresets()[1].haze); m.SetColor("_Zenith", new Color(0.56f, 0.70f, 0.86f)); m.SetFloat("_Curve", 0.85f); });
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = SkyReflection(); RenderSettings.reflectionIntensity = 0.7f;
            Lightmapping.lightingSettings = null;

            // ---- the player, as everywhere else in the game but without weapons
            var pl = new GameObject("Player") { tag = "Player" }; int layer = LayerMask.NameToLayer("Player"); if (layer >= 0) pl.layer = layer; pl.transform.SetPositionAndRotation(home.at + Vector3.up * 0.05f, Quaternion.Euler(0, home.yaw, 0));
            var cc = pl.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f; var au = pl.AddComponent<AudioSource>(); au.playOnAwake = false;
            var holder = new GameObject("CameraHolder").transform; holder.SetParent(pl.transform, false); holder.localPosition = new Vector3(0, 1.65f, 0); var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(holder, false); cam.gameObject.AddComponent<AudioListener>(); cam.fieldOfView = 68f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1300f; cam.clearFlags = CameraClearFlags.Skybox;
            var cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.requiresDepthTexture = true;
            var pm = pl.AddComponent<PlayerMotor>(); pm.walkOnly = true; pm.cameraHolder = holder; pm.footstepSource = au; pm.footstepClips = Enumerable.Range(1, 4).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/footstep_0{i}.wav")).Where(c => c).ToArray(); pm.landClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/land.wav"); pm.controls = AssetDatabase.LoadAssetAtPath<ControlSettings>("Assets/FPSKit_Generated/Controls.asset");
            var kp = pl.AddComponent<KesarPlayer>(); kp.eye = cam;

            // ---- one car to drive (M1, PT-1a): his starter car (ITEM-005), the town's Saloon at the home bay on Vav Road (HomeBay), one copy,
            // a temporary id until ITEM-006's save record exists. It is parked (kinematic) until someone gets in, so it never falls through a tile that is not loaded yet.
            var carAt = new Vector3(rim.carAt.x, (float)src.HeightAt(rim.carAt.x, rim.carAt.y) + 0.4f, rim.carAt.y);
            var cars = new GameObject("Cars").transform; var kind = FPSKitCars.Kinds.First(k => k.name == "Saloon");
            var drv = FPSKitCars.MakeDrivable(cars, kind, FPSKitCars.Paint("Sand"), carAt, rim.carYaw); if (!drv) Problem("the Kesar car could not be made (no Saloon model)"); else { CarLook.MakeRightHandDrive(drv); drv.name = "Starter car (ITEM-005, temporary id VEH-STARTER-TEMP)"; } if (drv) Say($"car: {drv.name} at {carAt.ToString("F1")}, facing {rim.carYaw:0}, {rim.carWhere}");

            // ---- haze, and the horizon
            var hz = new GameObject("Haze"); var atm = hz.AddComponent<AtmosphericVisibility>(); atm.presets = AtmosphericVisibility.DefaultPresets(); atm.preset = 1; atm.radiusFromTier = true; atm.hazeMaterial = Mat("Haze", "Hidden/FPSKit/RadialAtmosphere", _ => { }); atm.groundHeights = GroundHeights(src, ax, az, out var rect); atm.groundRect = rect;
            SkyAndDust(mg, kw, sun, atm);   // lane B (M1/M2): sun, moon, sky and dust from KesarClock, weather presets (experimental, WORLD-009 proposed)
            var lg = Group("Landmarks on the horizon", Vector3.zero); var kl = lg.gameObject.AddComponent<KesarLandmarks>(); var sil = new List<Renderer>(); var marks = new List<KesarLandmarks.Landmark>();
            foreach (var lm in src.D.landmarks)
            {
                var vc = new VC(); bool tower = lm.height > 100; float h = (float)lm.height;
                if (tower) { float y = 0, w = 62; foreach (float part in new[] { 0.34f, 0.26f, 0.2f, 0.12f }) { vc.Box(new Bounds(new Vector3(0, y + h * part / 2, 0), new Vector3(w, h * part, w)), Color.white); y += h * part; w *= 0.72f; } vc.Box(new Bounds(new Vector3(0, y + h * 0.04f, 0), new Vector3(6, h * 0.08f, 6)), Color.white); }
                else { vc.Box(new Bounds(new Vector3(0, h * 0.28f, 0), new Vector3(150, h * 0.56f, 100)), Color.white); foreach (var q in new[] { new Vector2(-75, -50), new Vector2(75, -50), new Vector2(-75, 50), new Vector2(75, 50), new Vector2(0, -50) }) vc.Box(new Bounds(new Vector3(q.x, h * 0.38f, q.y), new Vector3(22, h * 0.76f, 22)), Color.white); vc.Box(new Bounds(new Vector3(18, h * 0.5f, 8), new Vector3(44, h, 36)), Color.white); }
                var r = Draw(lg, "outline " + lm.name, vc.ToMesh(lm.name), Mat("Outline_" + lm.key.Replace('.', '_'), "Universal Render Pipeline/Unlit", m => { m.SetColor("_BaseColor", tower ? new Color(0.42f, 0.46f, 0.52f) : new Color(0.52f, 0.43f, 0.34f)); m.renderQueue = 3000; })); sil.Add(r); marks.Add(new KesarLandmarks.Landmark { shape = r.transform, at = new Vector3((float)lm.x, (float)Math.Max(lm.ground, src.Base(lm.x, lm.z)), (float)lm.z) });
            }
            kl.landmarks = marks.ToArray(); atm.tallLandmarks = sil.ToArray(); double cx = ax + AreaM / 2, cz = az + AreaM / 2, eyeY = src.HeightAt(cx, cz) + 1.6; var mt = Draw(lg, "mountains", Mountains(src, cx, cz, eyeY, kl.shellM), Mat("Outline_mountains", "Universal Render Pipeline/Unlit", m => { m.SetColor("_BaseColor", new Color(0.45f, 0.42f, 0.40f)); m.renderQueue = 2990; })); kl.mountains = mt.transform; kl.mountainsEyeY = (float)eyeY; sil.Add(mt); atm.silhouettes = sil.ToArray();

            // ---- the land and the streets of every tile, here and not in the tiles: what you stand on is never loaded, so it can never be missing
            var gl = new GameObject("Land and streets").AddComponent<KesarGroundLayer>(); var gr = new List<Renderer>();
            foreach (var (tile, at, landMesh, landMat, roadMesh, roadMat) in _groundLayer) { var tg = Group(tile, at); tg.SetParent(gl.transform, true); gr.Add(Draw(tg, "land", landMesh, landMat)); gr.Add(Draw(tg, "streets", roadMesh, roadMat)); }
            gl.parts = gr.ToArray();

            // ---- beyond the area, and its edge
            var bl = Group("Land beyond the area", corner); int k = 0; foreach (var (land, w) in Beyond(src, ax, az, rim.soil)) { Draw(bl, "land beyond " + ++k, land, ground); if (w) Draw(bl, "water beyond " + k, w, water); }
            var eg = Group("Edge of the area", corner); foreach (var m in rim.fences) Draw(eg, m.name, m, street, false);
            for (int s = 0; s < 4; s++) { var w = new GameObject("edge wall " + "SNWE"[s]).AddComponent<BoxCollider>(); w.transform.SetParent(eg, false); bool ax2 = s < 2; float fix = s % 2 == 0 ? -0.35f : AreaM + 0.35f; /* 0.3 m inside the edge: plots touch it, and 1.3 m closed the stair of SLT-000385 (2026-12-17) */ w.center = ax2 ? new Vector3(AreaM / 2, 300, fix) : new Vector3(fix, 300, AreaM / 2); w.size = ax2 ? new Vector3(AreaM, 1400, 1.3f) : new Vector3(1.3f, 1400, AreaM); }
            if (rim.river.vertexCount > 0) { var rw = new GameObject("river edge (deep water)"); rw.transform.SetParent(eg, false); rw.AddComponent<MeshCollider>().sharedMesh = Keep(rim.river, dir + "/river_edge.asset"); }

            // ---- the picture's tone
            var vol = new GameObject("Picture tone").AddComponent<Volume>(); vol.isGlobal = true; string vp = Folder + "/PictureTone.asset"; AssetDatabase.DeleteAsset(vp); var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, vp);
            var tone = prof.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.Neutral; var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.value = 0.12f; ca.contrast.value = 0f; ca.saturation.value = 0f;   /* was +6 / +4: they worked against the haze (lane B, experimental, 2026-12-23) */ foreach (var q in prof.components) if (!AssetDatabase.Contains(q)) AssetDatabase.AddObjectToAsset(q, prof); EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets(); vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(vp);

            // ---- review tools, and the unattended tour
            var rt = new GameObject("Review tools"); var tools = rt.AddComponent<KesarReviewTools>(); tools.world = kw; tools.player = kp; tools.haze = atm; var tour = rt.AddComponent<KesarTour>(); tour.world = kw; tour.player = kp; tour.tools = tools;
            var spots = places.Select(p => new KesarTour.Spot { name = p.name.ToLowerInvariant().Replace(' ', '_'), at = p.at, yaw = p.yaw }).ToList(); spots.AddRange(rim.spots);
            var baz = places[1]; var into = InsideKirana; if (into.HasValue) spots.Add(new KesarTour.Spot { name = "shop_interior", at = into.Value.at, yaw = into.Value.yaw, pitch = 4, openDoors = 8 }); if (StairsKirana.HasValue) spots.Add(new KesarTour.Spot { name = "shop_stairs", at = StairsKirana.Value.at, yaw = StairsKirana.Value.yaw, pitch = -12, openDoors = 6 }); var inHome = InsideHome; if (inHome.HasValue) spots.Add(new KesarTour.Spot { name = "home_interior", at = inHome.Value.at, yaw = inHome.Value.yaw, openDoors = 9 }); tour.spots = spots.ToArray();
            EditorSceneManager.SaveScene(scene, MainScene); Say($"main scene: start at {home.at.ToString("F1")}, {spots.Count} picture spots");
        }

        static KesarWorld.Place? InsideKirana, StairsKirana, InsideHome;

        static Texture2D GroundHeights(WorldGenTerrain.Source src, double ax, double az, out Vector4 rect)
        {
            const int N = 256; const double S = 4; double x0 = ax + AreaM / 2 - N * S / 2, z0 = az + AreaM / 2 - N * S / 2; rect = new Vector4((float)x0, (float)z0, (float)(N * S), (float)(N * S)); var h = new ushort[N * N];
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) h[j * N + i] = Mathf.FloatToHalf((float)src.HeightAt(x0 + (i + 0.5) * S, z0 + (j + 0.5) * S));
            string p = MaterialFolder + "/GroundHeights.asset"; var t = new Texture2D(N, N, TextureFormat.RHalf, false, true) { name = "GroundHeights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t.SetPixelData(h, 0); t.Apply(false); var old = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (old) { EditorUtility.CopySerialized(t, old); UnityEngine.Object.DestroyImmediate(t); EditorUtility.SetDirty(old); return old; } AssetDatabase.CreateAsset(t, p); return t;
        }

        static Cubemap SkyReflection()
        {
            const int N = 32; string p = MaterialFolder + "/SkyReflection.asset"; var c = new Cubemap(N, TextureFormat.RGBA32, true) { name = "SkyReflection" };
            foreach (CubemapFace f in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    { float v = 1 - 2 * (y + 0.5f) / N, up = f == CubemapFace.PositiveY ? 1 : f == CubemapFace.NegativeY ? -1 : v / Mathf.Sqrt(1 + v * v + Mathf.Pow(2 * (x + 0.5f) / N - 1, 2)); var col = up > 0 ? Color.Lerp(new Color(0.80f, 0.72f, 0.60f), new Color(0.50f, 0.56f, 0.62f), Mathf.Pow(up, 0.6f)) : Color.Lerp(new Color(0.62f, 0.54f, 0.44f), new Color(0.36f, 0.31f, 0.25f), -up); c.SetPixel(f, x, y, col); }
            c.Apply(true); var old = AssetDatabase.LoadAssetAtPath<Cubemap>(p); if (old) { EditorUtility.CopySerialized(c, old); UnityEngine.Object.DestroyImmediate(c); EditorUtility.SetDirty(old); return old; } AssetDatabase.CreateAsset(c, p); return c;
        }

        static Mesh Mountains(WorldGenTerrain.Source src, double cx, double cz, double eyeY, float shell)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= 180; i++)
            {
                float a = i * 2f * Mathf.Deg2Rad; double best = -0.02; for (double r = 1500; r <= 25000; r += 250) { double h; try { h = src.FarHeight(cx + Math.Sin(a) * r, cz + Math.Cos(a) * r); } catch { continue; } if (!double.IsNaN(h)) best = Math.Max(best, (h - eyeY) / r); }
                var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (shell * 1.1f); v.Add(d + Vector3.down * (0.03f * shell)); v.Add(d + Vector3.up * ((float)best * shell * 1.1f)); if (i > 0) { int b = v.Count - 4; t.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 }); }
            }
            var m = new Mesh { name = "mountains" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.bounds = new Bounds(Vector3.zero, Vector3.one * shell * 2.4f); return m;
        }

        // ================================================================== opening it, and the build

        static bool Ready(bool say = true)
        {
            if (File.Exists(Path.Combine(Root, MainScene))) return true;
            if (say) EditorUtility.DisplayDialog("Kesar", "The Kesar scene is not in this project folder yet. Fetch it with Tools/kesar-fetch.sh, or rebuild it.", "OK"); return false;
        }

        [MenuItem("FPSKit/Kesar/Open Kesar (all nine tiles)", false, 1)] public static void OpenAll() { Trial = false; OpenNine(); }
        static void OpenNine()
        {
            if (!Ready() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            foreach (var f in Directory.GetFiles(Path.Combine(Root, TileFolder), Name + "_T_*.unity").OrderBy(f => f, StringComparer.Ordinal)) EditorSceneManager.OpenScene(TileFolder + "/" + Path.GetFileName(f), OpenSceneMode.Additive);
            var p = GameObject.FindGameObjectWithTag("Player"); if (p && SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.LookAt(p.transform.position + Vector3.up * 2, Quaternion.Euler(35, p.transform.eulerAngles.y, 0), 40);
        }

        [MenuItem("FPSKit/Kesar/Open Kesar main scene only", false, 2)] static void OpenMain() { Trial = false; if (Ready() && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single); }
        [MenuItem("FPSKit/Kesar/Rebuild Kesar (long)", false, 20)] static void RebuildMenu() { if (EditorUtility.DisplayDialog("Rebuild Kesar", "This makes the whole scene again from the map and your saved changes. On this laptop it takes long and runs hot; the Studio does it with Tools/kesar-rebuild.sh.", "Rebuild here", "Cancel")) { Trial = false; Rebuild(); } }

        /// <summary>Play starts in Kesar when Kesar is what is open (elsewhere Play starts at the dashboard, as before).</summary>
        [InitializeOnLoadMethod]
        static void PlayHere()
        {
            void See() { if (EditorApplication.isPlayingOrWillChangePlaymode) return; string at = SceneManager.GetActiveScene().path; if (at == "Assets/FPSKit_Generated/Kesar/Kesar.unity" || at == "Assets/FPSKit_Generated/KesarTrial/KesarTrial.unity") { FPSKitPlayMode.SuspendStartScene(); _here = true; } else if (_here) { _here = false; FPSKitPlayMode.RestoreStartScene(); } }
            if (Application.isBatchMode) return; EditorSceneManager.activeSceneChangedInEditMode += (a, b) => See(); EditorApplication.delayCall += () => EditorApplication.delayCall += See;
        }
        static bool _here;

        /// <summary>The Linux player. A development build, because only that can show draw calls; collision shapes are prepared in the build
        /// so a tile arrives without a stall (the project setting is put back).</summary>
        public static int BuildLinux(string outDir, bool release = false) => Build(outDir, BuildTarget.StandaloneLinux64, "Kesar.x86_64", release);

        /// <summary>The demo's Windows build (2026-12-22), made on the Studio; needs Windows Build Support (Tools/Cloud/remote/install-windows.sh).
        /// Without Play_Kesar.sh the save is in the player's own folder (persistentDataPath/Kesar), outside the build folder.</summary>
        public static int BuildWindows(string outDir, bool release = false) => Build(outDir, BuildTarget.StandaloneWindows64, "Kesar.exe", release);

        /// <summary>
        /// WORLD-010 (proposed 2026-12-23): Kesar's streets with their road class, for the AI drivers (KesarRoads), from the approved G3a
        /// street plan (WorldPlan/export/g3a_streets.json, read only). The class follows the plan's own kind: arterial and collector are
        /// main roads, a street is residential, a bazaar lane (pedestrian priority) is the bazaar, a lane with a pol gate or under 7 m is
        /// for people only (closed to traffic), any other lane is an old-city lane. The limits are not written here: WORLD-010's parameters.
        /// </summary>
        public static void ExportRoads()
        {
            var src = Path.Combine(Root, "WorldPlan", "export", "g3a_streets.json"); if (!File.Exists(src)) { Problem("no street plan at " + src); return; }
            var doc = WorldGenStreets.LoadData(src); var sb = new System.Text.StringBuilder();
            sb.Append("{\n  \"_about\": \"Generated by FPSKitKesar.ExportRoads from WorldPlan/export/g3a_streets.json (WORLD-010). Do not edit: rebuild.\",\n  \"roads\": [\n");
            var ci = System.Globalization.CultureInfo.InvariantCulture; int n = 0;
            foreach (var st in doc.streets)
            {
                string cls = st.cls; float w = (float)st.width; bool ped = st.pedestrianPriority, gated = st.gatedAt != null && st.gatedAt.Length > 0;
                string road = cls == "arterial" || cls == "collector" ? "main_road" : cls == "street" ? "residential" : ped ? "bazaar" : gated || w < 7f ? "pedestrian_only" : "old_city_lane";
                sb.Append(n++ > 0 ? ",\n" : "").Append("    {\"key\": \"").Append(st.key).Append("\", \"name\": \"").Append(st.name).Append("\", \"road\": \"").Append(road)
                  .Append("\", \"width\": ").Append(w.ToString(ci)).Append(", \"pts\": [").Append(string.Join(", ", st.pts.Select(v => ((float)v).ToString(ci)))).Append("]}");
            }
            sb.Append("\n  ]\n}\n");
            var dst = Path.Combine(Root, "Assets/Resources/KesarRoads.json"); string text = sb.ToString();
            if (!File.Exists(dst) || File.ReadAllText(dst) != text) { File.WriteAllText(dst, text); AssetDatabase.ImportAsset("Assets/Resources/KesarRoads.json"); }
            Say($"roads: {n} streets with their class (WORLD-010)");
        }

        /// <summary>release: not a development build (the licence audit's demo rule): no development watermark, profiler or script debugging.</summary>
        static int Build(string outDir, BuildTarget target, string exe, bool release)
        {
            var scenes = new[] { MainScene }.Concat(Directory.GetFiles(Path.Combine(Root, TileFolder), Name + "_T_*.unity").Select(f => TileFolder + "/" + Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal)).ToArray(); if (scenes.Length != 10) { Debug.LogError($"[Kesar] FAIL build: {scenes.Length - 1} tile scenes, expected 9"); return 1; }
            ExportRoads();   // WORLD-010: the road classes the AI drivers read, always from the approved street plan
            // the demo sounds are local only (LFS is full): a build without all of them would be silent where he expects sound (M0)
            var missing = KesarAudio.Required.Where(n => !File.Exists(Path.Combine(Root, "Assets/Resources", KesarAudio.Folder, n + ".wav"))).ToArray();
            if (missing.Length > 0) { Debug.LogError($"[Kesar] FAIL build: {missing.Length} of {KesarAudio.Required.Length} demo sounds missing from Assets/Resources/{KesarAudio.Folder} ({string.Join(", ", missing.Take(6))}); copy Docs/demo/audio/*.wav there"); return 1; }
            bool bake = PlayerSettings.bakeCollisionMeshes; try
            {
                PlayerSettings.bakeCollisionMeshes = true; Directory.CreateDirectory(outDir); var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = Path.Combine(outDir, exe), target = target, targetGroup = BuildTargetGroup.Standalone, options = release ? BuildOptions.None : BuildOptions.Development });
                bool ok = r.summary.result == BuildResult.Succeeded; if (ok && target == BuildTarget.StandaloneLinux64) { File.Copy(Path.Combine(Root, "Tools/kesar-play.sh"), Path.Combine(outDir, "Play_Kesar.sh"), true); }
                Debug.Log($"[Kesar] {(ok ? "PASS" : "FAIL")} {target}{(release ? " release" : " development")} build: {r.summary.totalSize / 1048576} MB, {r.summary.totalTime.TotalMinutes:F1} min, {r.summary.totalErrors} errors -> {outDir}"); return ok ? 0 : 1;
            }
            finally { PlayerSettings.bakeCollisionMeshes = bake; }
        }
    }

    /// <summary>A building in the open Kesar scene: what it is, and a change to this one copy, saved by its placement id.</summary>
    [CustomEditor(typeof(KesarBuilding))]
    sealed class KesarBuildingInspector : Editor
    {
        Color _tint = Color.white; bool _closed, _loaded; int _design; List<string> _fits; string _note = "";
        public override void OnInspectorGUI()
        {
            var b = (KesarBuilding)target; if (!b.design || string.IsNullOrEmpty(b.id)) { EditorGUILayout.HelpBox("A building type. Its copies stand in the Kesar tiles.", MessageType.None); DrawDefaultInspector(); return; }
            if (!_loaded) { _loaded = true; _tint = b.tint; _closed = b.closed; var cs = WorldGenPlacements.LoadContracts(); _fits = cs.ByDesign.Values.Where(c => c.hasModel && (c.design == b.design.design || FPSKitKesar.Misfit(cs, b.design.design, c.design) == null)).Select(c => c.design).OrderBy(x => x).ToList(); _design = _fits.IndexOf(b.design.design); _note = FPSKitKesar.LoadChanges().changes.FirstOrDefault(c => c.id == b.id)?.note ?? ""; }
            EditorGUILayout.LabelField(b.id, b.design.title, EditorStyles.boldLabel); EditorGUILayout.LabelField("Plot", b.key); EditorGUILayout.Space(4);
            _design = EditorGUILayout.Popup("Type (those that fit)", _design, _fits.Select(f => f.Replace("design.", "")).ToArray()); _tint = EditorGUILayout.ColorField(new GUIContent("Colour over it"), _tint, true, false, false); _closed = EditorGUILayout.Toggle("Street doors locked", _closed); _note = EditorGUILayout.TextField("Note", _note);
            EditorGUILayout.HelpBox("Changes are kept in WorldPlan/kesar_changes.json by this placement id and come back on every rebuild. Anything else edited in this scene is lost on a rebuild.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save this change"))
                {
                    var all = FPSKitKesar.LoadChanges(); var was = all.changes.FirstOrDefault(c => c.id == b.id); all.changes.RemoveAll(c => c.id == b.id); all.changes.Add(new FPSKitKesar.Change { id = b.id, sign = was?.sign ?? "", design = _fits[_design] == b.design.design ? was?.design ?? "" : _fits[_design], tint = _tint == Color.white ? "" : "#" + ColorUtility.ToHtmlStringRGB(_tint), closed = _closed ? "yes" : "", note = _note, date = DateTime.Now.ToString("yyyy-MM-dd") }); FPSKitKesar.SaveChanges(all);
                    if (!Application.isPlaying) FPSKitKesar.ShowTint(b, _tint); Debug.Log($"[Kesar] change kept for {b.id}; it is in the scene after the next rebuild (the colour shows now)");
                }
                if (GUILayout.Button("Forget its change")) { var all = FPSKitKesar.LoadChanges(); all.changes.RemoveAll(c => c.id == b.id); FPSKitKesar.SaveChanges(all); if (!Application.isPlaying) FPSKitKesar.ShowTint(b, Color.white); _loaded = false; }
            }
        }
    }
}
#endif
