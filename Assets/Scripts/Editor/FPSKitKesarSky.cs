#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Workstream B (atmosphere, sky and world lighting), stage B1: the part of the Kesar main-scene builder that sets up the
    /// sky by the hour (<see cref="KesarSky"/>), the haze's live look and the local dust (<see cref="KesarDust"/>); and the
    /// headless checks of their numbers (<see cref="VerifySky"/>). FPSKitKesarMain calls <see cref="SkyAndDust"/> once, right
    /// after it makes the haze. Streetlights are stage B2, not here. Everything is experimental: WORLD-009 is proposed and the
    /// look is approved only from player screenshots on a real GPU; the checks below prove numbers, never the look.
    /// </summary>
    public static partial class FPSKitKesar
    {
        /// <summary>The sky, the sun and moon, the haze's colours and the dust, on the scene FPSKitKesarMain is building.
        /// Call after the haze exists: <c>SkyAndDust(mg, kw, sun, atm);</c>. The scene as saved shows the fixed afternoon
        /// (16:00), which is also what KesarSky shows with no clock; in play the clock takes over in the first frame.</summary>
        public static KesarSky SkyAndDust(GameObject managers, KesarWorld kw, Light sun, AtmosphericVisibility atm)
        {
            if (!atm || !sun) throw new Exception("SkyAndDust needs the sun and the haze");
            KesarWeather.Reload();
            var sky = atm.gameObject.AddComponent<KesarSky>(); sky.sun = sun; sky.haze = atm;

            // the saved scene's light: the afternoon of the sky file, so the editor view and the first frame agree
            var path = KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc(); double h = sky.fallbackHour;
            var look = KesarWeather.SkyAt(h);
            sun.transform.rotation = Quaternion.LookRotation(-KesarSky.SunDirection(h, path), Vector3.up);
            sun.color = look.sun; sun.intensity = look.sunIntensity; sun.shadowStrength = look.shadowStrength;
            if (kw) { kw.sky = look.ambSky; kw.horizon = look.ambEquator; kw.ground = look.ambGround; }
            RenderSettings.ambientSkyColor = look.ambSky; RenderSettings.ambientEquatorColor = look.ambEquator; RenderSettings.ambientGroundColor = look.ambGround;
            RenderSettings.reflectionIntensity = look.reflection;
            var sb = RenderSettings.skybox;
            if (sb && sb.shader && sb.shader.name == "FPSKit/DustySky") { sb.SetColor("_Horizon", look.haze); sb.SetColor("_Zenith", look.zenith); sb.SetColor("_SunGlow", look.scatter); EditorUtility.SetDirty(sb); }   // never clear blue overhead

            // the dust round the eye; its materials are assets, so their shader variants go into the build
            var dg = new GameObject("Dust round the eye"); if (managers) dg.transform.SetParent(managers.transform, false);
            var dust = dg.AddComponent<KesarDust>();
            dust.speckMaterial = DustMaterial("DustSpeck", SpeckTexture(), soft: 0.3f, fadeNear: 0.25f, fadeFar: 0.8f);
            dust.puffMaterial = DustMaterial("DustDrift", PuffTexture(), soft: 1.2f, fadeNear: 1.0f, fadeFar: 3.5f);

            Say($"sky and dust: {KesarWeather.Data.sky.Length} sky keys, {KesarWeather.Data.presets.Length} weather presets ({string.Join(", ", KesarWeather.Data.presets.Select(p => p.id))}), sun at {h:0.0} h {KesarSky.SunElevation(h, path):0.#} deg up, bearing {KesarSky.SunAzimuth(h, path):0}");
            return sky;
        }

        /// <summary>A transparent URP particle material: alpha blended, soft against the scene's depth, fading near the eye.</summary>
        static Material DustMaterial(string name, Texture2D tex, float soft, float fadeNear, float fadeFar)
        {
            return Mat(name, "Universal Render Pipeline/Particles/Unlit", m =>
            {
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ColorMode", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                // soft particles: no hard line where a puff meets the ground or a wall (the Kesar camera keeps a depth texture)
                m.SetFloat("_SoftParticlesEnabled", 1f); m.SetFloat("_SoftParticlesNearFadeDistance", 0f); m.SetFloat("_SoftParticlesFarFadeDistance", soft);
                m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / Mathf.Max(0.01f, soft), 0f, 0f)); m.EnableKeyword("_SOFTPARTICLES_ON");
                // camera fade: nothing fills the screen when it drifts through the eye
                m.SetFloat("_CameraFadingEnabled", 1f); m.SetFloat("_CameraNearFadeDistance", fadeNear); m.SetFloat("_CameraFarFadeDistance", fadeFar);
                m.SetVector("_CameraFadeParams", new Vector4(fadeNear, 1f / Mathf.Max(0.01f, fadeFar - fadeNear), 0f, 0f)); m.EnableKeyword("_FADING_ON");
            });
        }

        static Texture2D SaveTexture(string name, int n, Func<int, int, float> alpha)
        {
            string p = $"{MaterialFolder}/{name}.asset";
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x, y))));
            t.Apply(true);
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (old) { EditorUtility.CopySerialized(t, old); UnityEngine.Object.DestroyImmediate(t); EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(t, p); return t;
        }

        /// <summary>A fine speck: a soft round dot.</summary>
        static Texture2D SpeckTexture() => SaveTexture("DustSpeck_tex", 16, (x, y) => { float d = new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f; return Mathf.SmoothStep(1f, 0f, d); });

        /// <summary>A drifting puff: a soft, uneven blob (fixed noise, so every rebuild gives the same picture).</summary>
        static Texture2D PuffTexture() => SaveTexture("DustDrift_tex", 64, (x, y) =>
        {
            float u = (x - 31.5f) / 31.5f, v = (y - 31.5f) / 31.5f, r = Mathf.Sqrt(u * u + v * v);
            float n = 0.55f * Mathf.PerlinNoise(x * 0.09f + 11.3f, y * 0.09f + 4.1f) + 0.3f * Mathf.PerlinNoise(x * 0.21f + 2.7f, y * 0.21f + 9.9f) + 0.15f * Mathf.PerlinNoise(x * 0.45f + 7.7f, y * 0.45f + 1.3f);
            return Mathf.SmoothStep(1f, 0f, r) * Mathf.Lerp(0.45f, 1.1f, n);
        });


        // ================================================================== B2: the eight places of the approval pictures

        /// <summary>
        /// The three places of the approval pictures that the scene's tour spots do not have yet (B2; Ishaan's eight places,
        /// DECISIONS 2026-12-23: home street, bazaar, long road, police station, rooftop, riverbank, interior, landmark view).
        /// The other five are existing spots (family_home, bazaar, long_street, police_station, home_interior). Deterministic: the
        /// same plan gives the same cameras, so every look is shot from identical cameras.
        /// <list type="bullet">
        /// <item><c>rooftop</c>: the eye on the highest flat roof within 40 m of the bazaar place, turned to its longest open view
        /// (WORLD-009 question 4: what a player above the height haze sees). The body stays on the street (fromEye), so the tour
        /// streams and stands as at any spot.</item>
        /// <item><c>riverbank</c>: on dry ground at Station Ghat (else the ghat nearest the middle of the area), looking across the
        /// Vara.</item>
        /// <item><c>landmark_view</c>: of the riverbank stands, the places and the spots, the one with the longest clear sight
        /// toward Vara Spire (else the tallest landmark), looking at it.</item>
        /// </list>
        /// A adds the call in FPSKitKesar's build, right after <c>var edges = Edges(n, src, ax, az);</c> (the tiles' colliders
        /// are open there): <c>LookPlaces(src, ax, az, places, edges.spots);</c>. A place it cannot find is reported, not made up,
        /// and never fails the build.
        /// </summary>
        static void LookPlaces(WorldGenTerrain.Source src, double ax, double az, List<KesarWorld.Place> places, List<KesarTour.Spot> spots)
        {
            string[] mine = { "rooftop", "riverbank", "landmark_view" }; spots.RemoveAll(x => mine.Contains(x.name));
            const QueryTriggerInteraction NoTriggers = QueryTriggerInteraction.Ignore;
            bool Inside(double x, double z) => x > ax + 4 && x < ax + AreaM - 4 && z > az + 4 && z < az + AreaM - 4;
            bool Free(Vector3 q) => !Physics.CheckCapsule(q + Vector3.up * 0.45f, q + Vector3.up * 1.5f, 0.32f, Physics.DefaultRaycastLayers, NoTriggers);
            bool Dry(double x, double z, float y) { double l = src.WaterLevelAt(x, z, 0); return double.IsNaN(l) || y > l + 0.1; }
            float YawTo(Vector3 a, Vector3 b) => Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            float ClearM(Vector3 eye, Vector3 dir, float max) => Physics.Raycast(eye, dir.normalized, out var h, max, Physics.DefaultRaycastLayers, NoTriggers) ? h.distance : max;
            bool Ground(string name) => name == "ground" || name == "streets" || name == "plinths";
            var said = new List<string>();

            // ---- riverbank: the ghats inside the area, each with its nearest point on the river
            Vector3 RiverNear(double x, double z)
            {
                double best = double.MaxValue; var at = new Vector3((float)x, 0, (float)z);
                foreach (var r in src.D.rivers) for (int i = 0; r.pts != null && i + 3 < r.pts.Length; i += 2)
                    {
                        double x0 = r.pts[i], z0 = r.pts[i + 1], dx = r.pts[i + 2] - x0, dz = r.pts[i + 3] - z0, L = dx * dx + dz * dz;
                        double t = L > 0 ? Math.Max(0, Math.Min(1, ((x - x0) * dx + (z - z0) * dz) / L)) : 0, px = x0 + t * dx, pz = z0 + t * dz, d2 = (px - x) * (px - x) + (pz - z) * (pz - z);
                        if (d2 < best) { best = d2; at = new Vector3((float)px, 0, (float)pz); }
                    }
                return at;
            }
            var banks = new List<(string key, string name, Vector3 at, Vector3 water)>();
            double mx = ax + AreaM / 2, mz = az + AreaM / 2;
            foreach (var g in src.D.ghats.Where(g => g.poly != null && g.poly.Length >= 6))
            {
                int k = g.poly.Length / 2; double cx = 0, cz = 0; for (int i = 0; i < k; i++) { cx += g.poly[2 * i]; cz += g.poly[2 * i + 1]; } cx /= k; cz /= k;
                if (!Inside(cx, cz)) continue;
                var water = RiverNear(cx, cz); var u = new Vector3(water.x - (float)cx, 0, water.z - (float)cz); if (u.sqrMagnitude < 1e-4f) continue; u.Normalize();
                for (float b = 0f; b <= 30f; b += 0.5f)
                {
                    double x = cx - u.x * b, z = cz - u.z * b; if (!Inside(x, z) || !Top(x, z, out var h)) continue;
                    var q = h.point; if (!Dry(x, z, q.y) || !Free(q)) continue;
                    water.y = (float)g.waterLevel; banks.Add((g.key, g.name, q, water)); break;
                }
            }
            var bank = banks.OrderBy(b => b.key == "slot.k.ghat-station" ? 0 : 1).ThenBy(b => (b.at.x - mx) * (b.at.x - mx) + (b.at.z - mz) * (b.at.z - mz)).Select(b => ((string key, string name, Vector3 at, Vector3 water)?)b).FirstOrDefault();
            if (bank.HasValue) { var b = bank.Value; spots.Add(new KesarTour.Spot { name = "riverbank", at = b.at, yaw = YawTo(b.at, b.water), pitch = 4f }); said.Add($"riverbank at {b.name} ({b.at.ToString("F1")}), looking across the river"); }
            else said.Add("NO riverbank: no ghat inside the area has dry free ground within 30 m (no picture there)");

            // ---- rooftop: the highest flat, free roof within 40 m of the bazaar place
            var baz = places.FirstOrDefault(p => p.name == "Bazaar"); bool hasBaz = !string.IsNullOrEmpty(baz.name);
            if (hasBaz)
            {
                Vector3? roof = null; float bestY = float.MinValue, bestD = float.MaxValue;
                for (float dx = -40f; dx <= 40f; dx += 2f) for (float dz = -40f; dz <= 40f; dz += 2f)
                    {
                        float x = baz.at.x + dx, z = baz.at.z + dz; if (!Inside(x, z) || !Top(x, z, out var gnd)) continue;
                        if (!Physics.Raycast(new Vector3(x, 900f, z), Vector3.down, out var h, 1800f, Physics.DefaultRaycastLayers, NoTriggers)) continue;
                        if (Ground(h.collider.name) || h.normal.y < 0.95f || h.point.y < gnd.point.y + 5f || !Free(h.point)) continue;
                        bool flat = true; foreach (var o in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                            if (!Physics.Raycast(new Vector3(x, 900f, z) + o, Vector3.down, out var n2, 1800f, Physics.DefaultRaycastLayers, NoTriggers) || Mathf.Abs(n2.point.y - h.point.y) > 0.3f) flat = false;
                        if (!flat) continue;
                        float d = dx * dx + dz * dz; if (h.point.y > bestY + 0.01f || (Mathf.Abs(h.point.y - bestY) <= 0.01f && d < bestD)) { bestY = h.point.y; bestD = d; roof = h.point; }
                    }
                var eye = (roof ?? baz.at + Vector3.up * 12f) + Vector3.up * 1.65f; float bestYaw = baz.yaw, far = -1f;
                for (int i = 0; i < 16; i++) { float yaw = i * 22.5f; var dir = Quaternion.Euler(3f, yaw, 0f) * Vector3.forward; float c = ClearM(eye, dir, 400f); if (c > far + 0.5f) { far = c; bestYaw = yaw; } }
                spots.Add(new KesarTour.Spot { name = "rooftop", at = baz.at, yaw = bestYaw, pitch = 6f, fromEye = true, eye = eye });
                said.Add(roof.HasValue ? $"rooftop: eye on a roof {roof.Value.y - baz.at.y:0.0} m above the bazaar street ({eye.ToString("F1")}), turned {bestYaw:0} deg to {far:0} m of open view" : $"rooftop: NO flat free roof within 40 m of the bazaar; eye 12 m above the street instead ({eye.ToString("F1")})");
            }
            else said.Add("NO rooftop: no Bazaar place");

            // ---- landmark view: the longest clear sight toward Vara Spire
            var lm = src.D.landmarks.FirstOrDefault(l => l.key == "sky.k.tower") ?? src.D.landmarks.OrderByDescending(l => l.height).FirstOrDefault();
            if (lm != null)
            {
                var target = new Vector3((float)lm.x, (float)(lm.ground + lm.height * 0.5), (float)lm.z);
                var cands = banks.Select(b => (name: "bank " + b.name, at: b.at)).Concat(places.Select(p => (name: p.name, at: p.at))).Concat(spots.Where(x => !x.fromEye && x.name != "riverbank").Select(x => (name: x.name, at: x.at))).ToList();
                (string name, Vector3 at) best = default; float bestClear = -1f;
                foreach (var c in cands) { var eye = c.at + Vector3.up * 1.65f; float m = ClearM(eye, target - eye, 600f); if (m > bestClear + 0.5f) { bestClear = m; best = c; } }
                if (bestClear >= 0f)
                {
                    var eye = best.at + Vector3.up * 1.65f; var to = target - eye; float elev = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                    spots.Add(new KesarTour.Spot { name = "landmark_view", at = best.at, yaw = YawTo(best.at, target), pitch = -Mathf.Clamp(elev * 0.6f, 0f, 12f) });
                    said.Add($"landmark_view: toward {lm.name} from {best.name}, {bestClear:0} m clear (of {cands.Count} stands)");
                }
                else said.Add("NO landmark_view: no stand to look from");
            }
            else said.Add("NO landmark_view: no landmark in the plan");
            Say("look places (B2, approval pictures): " + string.Join("; ", said));
        }

        // ================================================================== B4: streetlight placement data (provisional, no models)

        /// <summary>The provisional lamp ledger: lane B's own data, not the frozen M4 plan, never read by a scene until lamps are approved.</summary>
        public const string StreetLightsPath = "Docs/direction/b/streetlights_provisional.json";

        [Serializable] public class G3aOrigin { public double x, z, size; }
        [Serializable] public class G3aWalk { public string cls; public double width; }
        [Serializable] public class G3aStreet { public string id, key, name, cls; public double width; public double[] pts = new double[0]; }
        [Serializable] public class G3aCrossing { public string id, street; public double x, z; }
        [Serializable] public class G3aLane { public string key, kind; public double width; public double[] pts = new double[0]; }
        [Serializable] public class G3aPoint { public string id, key; public double x, z, r; }
        [Serializable] public class G3aDoc { public G3aOrigin origin = new G3aOrigin(); public G3aWalk[] sidewalks = new G3aWalk[0]; public G3aStreet[] streets = new G3aStreet[0]; public G3aCrossing[] crossings = new G3aCrossing[0]; public G3aLane[] lanes = new G3aLane[0]; public G3aPoint[] chowks = new G3aPoint[0], gates = new G3aPoint[0]; }
        [Serializable] public class M4Slot { public string id; public double[] poly = new double[0], entrances = new double[0]; }
        [Serializable] public class M4Doc { public M4Slot[] slots = new M4Slot[0]; }
        [Serializable] public class HomeParkingDoc { public string road, side; public double[] near = new double[0]; }

        [Serializable] public class Lamp { public string id, cls, street, side, fitting; public float x, z, height_m, pool_radius_m; }
        [Serializable] public class LampSkip { public string street, why; public float at_m; }
        [Serializable] public class LampLedger { public string _about, status = "provisional", generated_utc, source, counts; public int next = 1; public List<string> retired = new List<string>(); public List<Lamp> lamps = new List<Lamp>(); public List<LampSkip> skipped = new List<LampSkip>(); }

        /// <summary>Everything the placement keeps clear of, from the plan's own data (no scene).</summary>
        public sealed class LampWorld
        {
            public G3aDoc g; public List<M4Slot> slots; public List<Vector2> doors = new List<Vector2>(), zebras = new List<Vector2>(); public List<(Vector2 at, float r, string why)> keep = new List<(Vector2, float, string)>();
            public Dictionary<string, float> footway = new Dictionary<string, float>(); public KesarWeather.NightLightsDoc n;

            public static LampWorld Load()
            {
                string root = WorldGenMap.ProjectRoot; var w = new LampWorld { n = KesarWeather.NightLights };
                w.g = JsonUtility.FromJson<G3aDoc>(System.IO.File.ReadAllText(System.IO.Path.Combine(root, "WorldPlan/export/g3a_streets.json")));
                w.slots = JsonUtility.FromJson<M4Doc>(System.IO.File.ReadAllText(WorldGenMap.DefaultMapPath)).slots.Where(s => s.poly != null && s.poly.Length >= 6).ToList();
                foreach (var s in JsonUtility.FromJson<M4Doc>(System.IO.File.ReadAllText(WorldGenMap.DefaultMapPath)).slots) for (int i = 0; s.entrances != null && i + 1 < s.entrances.Length; i += 2) w.doors.Add(new Vector2((float)s.entrances[i], (float)s.entrances[i + 1]));
                foreach (var c in w.g.crossings) w.zebras.Add(new Vector2((float)c.x, (float)c.z));
                foreach (var sw in w.g.sidewalks) w.footway[sw.cls] = (float)sw.width;
                // ITEM-005: the home bay, from the rule's own data, and the car centre as the builder places it (WorldPlan and the rule untouched)
                var row = JsonUtility.FromJson<RuleParams.Doc>(System.IO.File.ReadAllText(System.IO.Path.Combine(root, RuleParams.ProjectPath))).rules.FirstOrDefault(r => r.id == "ITEM-005");
                var prm = row?.parameters?.FirstOrDefault(q => q.name == "home_parking");
                if (prm != null) { var hp = JsonUtility.FromJson<HomeParkingDoc>(prm.value); if (hp.near != null && hp.near.Length == 2) w.keep.Add((new Vector2((float)hp.near[0], (float)hp.near[1]), w.n.bay_clear_m, "ITEM-005 home_parking.near")); }
                foreach (var k in w.n.keep_clear ?? new KesarWeather.KeepClearDoc[0]) w.keep.Add((new Vector2(k.x, k.z), k.r, k.why));
                return w;
            }

            public bool InArea(Vector2 p) => p.x > g.origin.x + 2 && p.x < g.origin.x + g.origin.size - 2 && p.y > g.origin.z + 2 && p.y < g.origin.z + g.origin.size - 2;

            /// <summary>Why a lamp may not stand here (null = it may). Others: the lamps placed so far.</summary>
            public string Blocked(Vector2 p, IEnumerable<Lamp> others)
            {
                if (!InArea(p)) return "outside the area";
                foreach (var s in slots) if (Inside(p, s.poly)) return "on plot " + s.id;
                foreach (var d in doors) if ((d - p).sqrMagnitude < n.door_clear_m * n.door_clear_m) return "doorway";
                foreach (var z in zebras) if ((z - p).sqrMagnitude < n.zebra_clear_m * n.zebra_clear_m) return "zebra";
                foreach (var k in keep) if ((k.at - p).sqrMagnitude < k.r * k.r) return k.why;
                foreach (var o in others) if ((new Vector2(o.x, o.z) - p).sqrMagnitude < n.lamp_gap_m * n.lamp_gap_m) return "another lamp";
                return null;
            }

            /// <summary>Inside a carriageway it may not be: a street's (between its footways) or a shared lane other than its own.</summary>
            public string OnRoad(Vector2 p, string ownStreet)
            {
                foreach (var st in g.streets)
                {
                    var (s, lat, L) = LampAlong(p, st.pts[0], st.pts[1], st.pts[2], st.pts[3]); if (s < -0.5 || s > L + 0.5) continue;
                    bool kerbed = footway.TryGetValue(st.cls, out var fw);
                    if (kerbed && Mathf.Abs(lat) < st.width / 2 - fw) return "in the carriageway of " + st.key;
                    if (!kerbed && st.key != ownStreet && Mathf.Abs(lat) < st.width / 2 - 0.6) return "in the lane " + st.key;
                }
                return null;
            }
        }

        static bool Inside(Vector2 p, double[] poly)
        {
            bool c = false; int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = poly[2 * i], zi = poly[2 * i + 1], xj = poly[2 * j], zj = poly[2 * j + 1];
                if ((zi > p.y) != (zj > p.y) && p.x < (xj - xi) * (p.y - zi) / (zj - zi) + xi) c = !c;
            }
            return c;
        }

        /// <summary>Distance along a segment, signed offset (left positive) and its length.</summary>
        static (float s, float lat, float L) LampAlong(Vector2 p, double x0, double z0, double x1, double z1)
        {
            float dx = (float)(x1 - x0), dz = (float)(z1 - z0), L = Mathf.Sqrt(dx * dx + dz * dz); if (L < 1e-4f) return (0f, 0f, 0f);
            float ux = dx / L, uz = dz / L, px = p.x - (float)x0, pz = p.y - (float)z0;
            return (px * ux + pz * uz, -px * uz + pz * ux, L);
        }

        /// <summary>The lamps the plan asks for (no ids yet), and those it could not place with why. Deterministic: streets in the
        /// plan's order, then the galis (passages left dark for his decision), then one at each chowk and pol gate.</summary>
        public static (List<Lamp> lamps, List<LampSkip> skipped) PlanLamps(LampWorld w)
        {
            var lamps = new List<Lamp>(); var skipped = new List<LampSkip>();
            var polys = w.g.streets.Select(s => (s.key, w: (float)s.width, s.pts)).Concat(w.g.lanes.Select(l => (l.key, w: (float)l.width, l.pts))).ToList();
            float[] tries = { 0f, 0.5f, -0.5f, 1f, -1f, 1.5f, -1.5f, 2f, -2f, 3f, -3f, 4f, -4f, 5f, -5f, 6f, -6f };

            void Line(string key, string sid, string cls, float width, double[] pts, Func<int, float> offset)
            {
                var k = KesarWeather.LampClass(cls); if (k == null || k.spacing_m <= 0f) return;
                var P = new List<Vector2>(); for (int i = 0; i + 1 < pts.Length; i += 2) { var v = new Vector2((float)pts[i], (float)pts[i + 1]); if (P.Count == 0 || (v - P[P.Count - 1]).sqrMagnitude > 1e-6f) P.Add(v); }
                if (P.Count < 2) return; var cum = new List<float> { 0f }; for (int i = 1; i < P.Count; i++) cum.Add(cum[i - 1] + (P[i] - P[i - 1]).magnitude); float L = cum[cum.Count - 1];
                if (L < 8f || (cls != "gali" && L < k.spacing_m * 0.6f)) return;
                (Vector2 at, Vector2 u) At(float t) { int i = 1; while (i < P.Count - 1 && cum[i] < t) i++; float l = cum[i] - cum[i - 1]; float f = (t - cum[i - 1]) / l; return (Vector2.Lerp(P[i - 1], P[i], f), (P[i] - P[i - 1]) / l); }
                // lane mouths: where another street or gali meets this one's edge (straight streets only), per side
                var mouths = new List<(int side, float s, float half)>(); var zs = new List<float>();
                if (P.Count == 2)
                {
                    foreach (var o in polys) if (o.key != key)
                            for (int i = 0; i + 3 < o.pts.Length; i += 2)
                            {
                                var a = new Vector2((float)o.pts[i], (float)o.pts[i + 1]); var b = new Vector2((float)o.pts[i + 2], (float)o.pts[i + 3]); int m = Mathf.Max(1, (int)(a - b).magnitude);
                                for (int j = 0; j <= m; j++) { var q = Vector2.Lerp(a, b, j / (float)m); var (s, lat, LL) = LampAlong(q, P[0].x, P[0].y, P[1].x, P[1].y); if (s >= -2f && s <= LL + 2f && Mathf.Abs(lat) >= width / 2 - 1.5f && Mathf.Abs(lat) <= width / 2 + 3f) mouths.Add((lat > 0 ? 1 : -1, s, o.w / 2 + w.n.mouth_clear_m)); }
                            }
                    if (sid != null) foreach (var c in w.g.crossings.Where(c => c.street == sid)) zs.Add(LampAlong(new Vector2((float)c.x, (float)c.z), P[0].x, P[0].y, P[1].x, P[1].y).s);
                }
                int n = 0;
                for (float s = Mathf.Min(k.spacing_m / 2f, L / 2f); s <= L - Mathf.Min(k.spacing_m / 4f, L / 2f) + 1e-4f; s += k.spacing_m, n++)
                {
                    var plan = k.sides == "both" ? new[] { (1, s), (-1, s + k.spacing_m / 2f) } : k.sides == "alternate" ? new[] { (n % 2 == 0 ? 1 : -1, s) } : new[] { (1, s) };
                    foreach (var (side, ss) in plan)
                    {
                        if (ss > L - 1f) continue; string why = "no room"; bool done = false;
                        foreach (float d in tries)
                        {
                            float t = ss + d; if (t < 1f || t > L - 1f) continue;
                            if (mouths.Any(m => m.side == side && Mathf.Abs(t - m.s) < m.half)) { why = "lane mouth"; continue; }
                            if (zs.Any(z => Mathf.Abs(t - z) < w.n.zebra_clear_m)) { why = "zebra"; continue; }
                            var (at, u) = At(t); float off = offset(side); var p = at + new Vector2(-u.y, u.x) * off;
                            why = w.Blocked(p, lamps) ?? w.OnRoad(p, key); if (why != null) continue;
                            lamps.Add(new Lamp { cls = cls, street = key, side = side > 0 ? "left" : "right", fitting = k.fitting, x = Round2(p.x), z = Round2(p.y), height_m = k.height_m, pool_radius_m = k.pool_radius_m }); done = true; break;
                        }
                        if (!done) skipped.Add(new LampSkip { street = key, at_m = Round2(ss), why = why });
                    }
                }
            }

            foreach (var st in w.g.streets)
            {
                float wd = (float)st.width; bool kerbed = w.footway.TryGetValue(st.cls, out var fw);
                Line(st.key, st.id, st.cls, wd, st.pts, side => side * (kerbed ? wd / 2 - fw + 0.5f : wd / 2 - 0.15f));   // on the footway half a metre from the kerb; a bracket at a shared lane's edge
            }
            foreach (var l in w.g.lanes) { if (l.kind == "passage") continue; float wd = (float)l.width; Line(l.key, null, "gali", wd, l.pts, side => side * (wd / 2 - 0.1f)); }
            void One(string cls, string key, double x, double z)
            {
                var k = KesarWeather.LampClass(cls); if (k == null) return; var p = new Vector2((float)x, (float)z); string why = w.Blocked(p, lamps);
                if (why != null) { skipped.Add(new LampSkip { street = key, at_m = 0, why = why }); return; }
                lamps.Add(new Lamp { cls = cls, street = key, side = "", fitting = k.fitting, x = Round2(p.x), z = Round2(p.y), height_m = k.height_m, pool_radius_m = k.pool_radius_m });
            }
            foreach (var c in w.g.chowks) One("chowk", c.key, c.x, c.z);
            foreach (var gt in w.g.gates) One("gate", gt.key, gt.x, gt.z);
            return (lamps, skipped);
        }

        static float Round2(float v) => Mathf.Round(v * 100f) / 100f;

        /// <summary>WORLD-006 for lamps: each new lamp takes the id of the old lamp within <paramref name="matchM"/> (nearest pairs first),
        /// the rest get new ids from <c>next</c>; old ids left over are retired, never reused. Deterministic.</summary>
        public static void MatchLedger(LampLedger old, List<Lamp> fresh, LampLedger into, float matchM = 2f)
        {
            into.next = Math.Max(1, old?.next ?? 1); into.retired = new List<string>(old?.retired ?? new List<string>());
            var prev = old?.lamps ?? new List<Lamp>(); var pairs = new List<(float d, int o, int f)>();
            for (int o = 0; o < prev.Count; o++) for (int f = 0; f < fresh.Count; f++) { float d = new Vector2(prev[o].x - fresh[f].x, prev[o].z - fresh[f].z).magnitude; if (d <= matchM) pairs.Add((d, o, f)); }
            var usedO = new HashSet<int>(); var usedF = new HashSet<int>();
            foreach (var p in pairs.OrderBy(p => p.d).ThenBy(p => p.o).ThenBy(p => p.f)) { if (usedO.Contains(p.o) || usedF.Contains(p.f)) continue; usedO.Add(p.o); usedF.Add(p.f); fresh[p.f].id = prev[p.o].id; }
            foreach (var f in fresh) if (string.IsNullOrEmpty(f.id)) f.id = $"LMP-{into.next++:000000}";
            for (int o = 0; o < prev.Count; o++) if (!usedO.Contains(o) && !into.retired.Contains(prev[o].id)) into.retired.Add(prev[o].id);
            into.retired.Sort(StringComparer.Ordinal); into.lamps = fresh;
        }

        /// <summary>The clash check of a ledger against the plan (doorways, plots, zebras, the home bay, carriageways, spacing), and
        /// its ids (unique, well formed, none retired, all below next). Returns the problems.</summary>
        public static List<string> CheckLedger(LampLedger led, LampWorld w)
        {
            var bad = new List<string>(); var seen = new HashSet<string>();
            for (int i = 0; i < led.lamps.Count; i++)
            {
                var l = led.lamps[i]; var p = new Vector2(l.x, l.z);
                if (string.IsNullOrEmpty(l.id) || !System.Text.RegularExpressions.Regex.IsMatch(l.id, @"^LMP-\d{6}$")) bad.Add($"lamp {i}: bad id '{l.id}'");
                else { if (!seen.Add(l.id)) bad.Add(l.id + ": duplicate id"); if (led.retired.Contains(l.id)) bad.Add(l.id + ": a retired id reused"); if (int.Parse(l.id.Substring(4)) >= led.next) bad.Add(l.id + ": at or above next"); }
                var others = led.lamps.Where((o, j) => j != i);
                string why = w.Blocked(p, others) ?? (l.cls == "chowk" || l.cls == "gate" ? null : w.OnRoad(p, l.street)); if (why != null) bad.Add($"{l.id} at {l.x:0.0},{l.z:0.0}: {why}");
            }
            return bad;
        }

        /// <summary>
        /// Writes the provisional streetlight ledger (<see cref="StreetLightsPath"/>) from the plan's data: positions per street class
        /// (KesarWeather.json night_lights.classes), clear of doorways, plots, zebras, lane mouths and the ITEM-005 home bay; ids kept
        /// from the last ledger within 2 m (WORLD-006), then the clash check. Places nothing in any scene: lamps are not approved.
        /// Needs no scene and no tile; seconds. FPSKitBatch.KesarStreetLights => FPSKitKesar.StreetLights(). Exits 0 when clean (batch).
        /// </summary>
        public static void StreetLights()
        {
            int code = 1;
            try
            {
                KesarWeather.Reload(); var w = LampWorld.Load(); var (fresh, skipped) = PlanLamps(w);
                string path = System.IO.Path.Combine(WorldGenMap.ProjectRoot, StreetLightsPath);
                var old = System.IO.File.Exists(path) ? JsonUtility.FromJson<LampLedger>(System.IO.File.ReadAllText(path)) : null;
                var led = new LampLedger
                {
                    _about = "PROVISIONAL streetlight positions (workstream B, B4): no lamp model is approved and nothing places these in a scene. Generated by FPSKitKesar.StreetLights from WorldPlan/export/g3a_streets.json, m4_map.json (plots, doorways) and ITEM-005's home bay, per class from Assets/Resources/KesarWeather.json night_lights. Ids are stable (WORLD-006): a regenerated lamp within 2 m keeps its id; removed ids are retired, never reused. True x/z, ground height at placement.",
                    generated_utc = DateTime.UtcNow.ToString("o"), source = "g3a_streets.json + m4_map.json + RuleParameters ITEM-005 + KesarWeather.json night_lights", skipped = skipped,
                };
                MatchLedger(old, fresh, led);
                led.counts = string.Join(", ", led.lamps.GroupBy(l => l.cls).Select(g => $"{g.Key} {g.Count()}")) + $"; {led.lamps.Count} lamps, {skipped.Count} skipped ({string.Join(", ", skipped.GroupBy(s => s.why.StartsWith("on plot") ? "plot" : s.why).Select(g => $"{g.Key} {g.Count()}"))}), {led.retired.Count} retired";
                var bad = CheckLedger(led, w);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); System.IO.File.WriteAllText(path, JsonUtility.ToJson(led, true));
                int kept = old == null ? 0 : led.lamps.Count(l => old.lamps.Any(o => o.id == l.id));
                Debug.Log($"[KesarLights] {(bad.Count == 0 ? "PASS" : "FAIL")} streetlights (provisional): {led.counts}; ids kept {kept}, new {led.lamps.Count - kept}; {bad.Count} clashes{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(12)) : "")} -> {StreetLightsPath}");
                code = bad.Count == 0 ? 0 : 1;
            }
            catch (Exception e) { Debug.LogError("[KesarLights] FAIL streetlights: " + e); }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // ================================================================== headless checks (numbers only: never the look)

        /// <summary>
        /// Headless checks of stage B1, meaningful without a GPU: the weather file, the haze curve at given depths per tier and
        /// preset (the C# mirror of RadialAtmosphere.shader), the sun's path at the key hours, its pace under the TIME-001 day
        /// lengths, a held hour holding the sun (the TIME-005 pause stops the clock, and the sky reads nothing else), the moon
        /// at night, the dust's indoor rule, and the weather API. It proves the numbers and the C# mirror only: whether the
        /// shader on a real GPU looks like WORLD-009's targets is for Ishaan's screenshots. Exits 0 when all pass (batch).
        /// FPSKitBatch.VerifyKesarSky => FPSKitKesar.VerifySky()
        /// </summary>
        public static void VerifySky()
        {
            var fails = new List<string>(); int n = 0;
            void Check(string id, bool ok, string what) { n++; Debug.Log($"[KesarSky] {(ok ? "PASS" : "FAIL")} {id}: {what}"); if (!ok) fails.Add(id); }
            string was = KesarWeather.Selected;
            try
            {
                KesarWeather.Reload();
                var d = KesarWeather.Data;

                // ---- the file
                string[] want = { "clear_morning", "dusty_afternoon", "heavy_golden_haze", "dust_storm", "dusty_sunset", "night_haze", "clear_after_rain" };
                var missing = want.Where(id => KesarWeather.Find(id) == null).ToArray();
                Check("SKY-FILE", missing.Length == 0 && d.sky.Length >= 7, $"{d.presets.Length} presets, {d.sky.Length} sky keys{(missing.Length > 0 ? ", missing " + string.Join(",", missing) : "")}");
                foreach (var p in d.presets.Where(p => p.rule_range_m != null && p.rule_range_m.Length == 2))
                    Check("SKY-RANGE " + p.id, p.visibility_m >= p.rule_range_m[0] && p.visibility_m <= p.rule_range_m[1], $"visibility {p.visibility_m} m within WORLD-009 r4's {p.rule_range_m[0]}-{p.rule_range_m[1]} m");

                // ---- the haze curve on every tier (WORLD-009)
                var tiers = new[] { GameSettings.Quality.Low, GameSettings.Quality.Medium, GameSettings.Quality.High }.Select(t => (t, r: WorldSettings.VisibilityRadiusM(t))).ToArray();
                foreach (var p in d.presets)
                {
                    var w = KesarWeather.FromPreset(p);
                    var curves = tiers.Select(t => AtmosphericVisibility.CurveFor(w, t.r)).ToArray();
                    float nearEnd = curves.Min(c => c.closeStartM);
                    bool clear = curves.All(c => AtmosphericVisibility.HazeAt(Mathf.Max(0f, p.clear_m - 0.01f), c) < 1e-4f);
                    bool mono = true, smooth = true, same = true, complete = true; float worstStep = 0f;
                    for (int i = 0; i < curves.Length; i++)
                    {
                        float prev = 0f;
                        for (float m = 0f; m <= 400f; m += 0.5f)
                        {
                            float f = AtmosphericVisibility.HazeAt(m, curves[i]);
                            if (f < prev - 1e-5f) mono = false;
                            worstStep = Mathf.Max(worstStep, f - prev); prev = f;
                            if (m < nearEnd && Mathf.Abs(f - AtmosphericVisibility.HazeAt(m, curves[0])) > 1e-4f) same = false;
                        }
                        if (AtmosphericVisibility.HazeAt(curves[i].closeEndM, curves[i]) < 0.995f || curves[i].closeEndM > tiers[i].r + 0.01f) complete = false;
                    }
                    smooth = worstStep < 0.03f;   // no more than 3 % per half metre anywhere: no ring, no band, no pop
                    Check("HAZE-CURVE " + p.id, clear && mono && smooth && same && complete,
                        $"clear to {p.clear_m} m {clear}; rising {mono}; largest step {worstStep * 100f:0.0} % per 0.5 m; same on every tier to {nearEnd:0} m {same}; complete by the cull radius {complete} " +
                        $"[{string.Join(" | ", tiers.Select((t, i) => $"{t.t} {t.r:0} m: " + string.Join(" ", new[] { 10f, 30f, 60f, 100f, 156f }.Select(m => $"{m:0}m {AtmosphericVisibility.HazeAt(m, curves[i]) * 100f:0}%"))))}]");
                }
                {   // his targets on the normal dusty afternoon (provisional, WORLD-009 r4)
                    var c = AtmosphericVisibility.CurveFor(KesarWeather.PresetState("dusty_afternoon"), WorldSettings.VisibilityRadiusM(GameSettings.Quality.Medium));
                    float H(float m) => AtmosphericVisibility.HazeAt(m, c);
                    Check("HAZE-BANDS afternoon", H(10f) < 0.005f && H(20f) > 0.003f && H(20f) < 0.08f && H(30f) >= 0.02f && H(30f) <= 0.12f && H(60f) >= 0.12f && H(60f) <= 0.35f && H(100f) >= 0.35f && H(100f) <= 0.75f && H(156f) >= 0.85f,
                        $"0-10 m clear ({H(10f) * 100f:0.0} %), 20 m subtle ({H(20f) * 100f:0.0} %), 30 m {H(30f) * 100f:0} %, 60 m {H(60f) * 100f:0} %, 100 m {H(100f) * 100f:0} %, 156 m {H(156f) * 100f:0} % (Medium)");
                    var storm = AtmosphericVisibility.CurveFor(KesarWeather.PresetState("dust_storm"), 250f); var rain = AtmosphericVisibility.CurveFor(KesarWeather.PresetState("clear_after_rain"), 250f);
                    Check("HAZE-ORDER", AtmosphericVisibility.HazeAt(40f, storm) > 0.8f && AtmosphericVisibility.HazeAt(40f, c) > AtmosphericVisibility.HazeAt(40f, rain),
                        $"at 40 m: storm {AtmosphericVisibility.HazeAt(40f, storm) * 100f:0} %, afternoon {H(40f) * 100f:0} %, after rain {AtmosphericVisibility.HazeAt(40f, rain) * 100f:0} %");
                    float street = AtmosphericVisibility.HeightFactor(1.6f, 1.6f, 0.8f, 5f), roof = AtmosphericVisibility.HeightFactor(15f, 1.6f, 0.8f, 5f);
                    Check("HAZE-GROUND", Mathf.Abs(street - 1f) < 1e-4f && roof < street, $"street-level factor {street:0.000}, from a 15 m roof {roof:0.000} (dust is densest low down)");
                }

                // ---- the sun's path at the key hours (provisional key times)
                var path = d.sun_path ?? new KesarWeather.SunPathDoc();
                float El(double h) => KesarSky.SunElevation(h, path); float Az(double h) => KesarSky.SunAzimuth(h, path);
                Check("SUN-0500 dawn", El(5) < 0f && El(5) > -15f, $"05:00 {El(5):0.0} deg (twilight, below the horizon)");
                Check("SUN-0700 morning", El(7) > 8f && El(7) < 30f && Az(7) > 45f && Az(7) < 135f, $"07:00 {El(7):0.0} deg up, bearing {Az(7):0} (east)");
                Check("SUN-1200 bright", El(12) > 65f, $"12:00 {El(12):0.0} deg up");
                Check("SUN-1600 afternoon", El(16) > 20f && El(16) < 45f && Az(16) > 200f && Az(16) < 300f, $"16:00 {El(16):0.0} deg up, bearing {Az(16):0} (west)");
                Check("SUN-1830 sunset", Mathf.Abs(El(18.5)) < 3f, $"18:30 {El(18.5):0.0} deg");
                Check("SUN-2000 evening", El(20) < -8f, $"20:00 {El(20):0.0} deg");
                Check("SUN-0000 night", El(0) < -30f, $"00:00 {El(0):0.0} deg");
                float Shadow(double h) => 1f / Mathf.Tan(El(h) * Mathf.Deg2Rad);
                Check("SUN-SHADOWS", Shadow(16) > 2f * Shadow(12) && Shadow(7) > 2f * Shadow(12), $"shadow of a 1 m post: 07:00 {Shadow(7):0.00} m, 12:00 {Shadow(12):0.00} m, 16:00 {Shadow(16):0.00} m (they lengthen and move)");

                // ---- the day length drives it (TIME-001 presets from the rule's parameters)
                double[] presets; try { presets = KesarClock.Presets; } catch (Exception) { presets = new double[] { 30, 45, 60, 120 }; }
                var moved = new List<string>(); bool pace = true; double refRate = -1;
                foreach (double mins in presets.Concat(new double[] { 30, 60, 120 }).Distinct().OrderBy(x => x))
                {
                    double h0 = 8.0, h1 = 8.0 + 60.0 / (mins * 60.0) * 24.0;   // one real minute on the clock (KesarClock: GameDay += dt / 60 / DayMinutes)
                    float deg = Vector3.Angle(KesarSky.SunDirection(h0, path), KesarSky.SunDirection(h1, path));
                    double rate = deg * mins; if (refRate < 0) refRate = rate; else if (Math.Abs(rate - refRate) > 0.1 * refRate) pace = false;
                    moved.Add($"{mins:0} min day: {deg:0.0} deg per real minute");
                }
                Check("SUN-PACE", pace, string.Join("; ", moved) + " (only the hour drives the sky)");

                // ---- a held hour holds the sun; the moon at night (a light and a sky on a throwaway object)
                var go = new GameObject("KesarSky check") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    var light = go.AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.Soft;
                    var sky = go.AddComponent<KesarSky>(); sky.sun = light;
                    KesarWeather.Pick(KesarWeather.Auto, instant: true);
                    sky.Tick(14.0); var f0 = sky.LightForward; bool held = true;
                    for (int i = 0; i < 50; i++) { sky.Tick(14.0); if (sky.LightForward != f0) held = false; }
                    sky.Tick(14.0 + 0.001); bool stepHeld = sky.LightForward == f0;
                    sky.Tick(14.5); bool turns = Vector3.Angle(sky.LightForward, f0) > 5f;
                    Check("SUN-HELD (TIME-005)", held && stepHeld && turns, $"same hour x50: unchanged {held}; +3.6 game s: still {stepHeld} (stepped, no crawl); +30 game min: turned {Vector3.Angle(sky.LightForward, f0):0.0} deg. The pause stops KesarClock (KS-CLOCK-PAUSE), and the sky reads only its hour");
                    sky.Tick(0.0); bool moonUp = sky.MoonLit && sky.LightForward.y < 0f && light.intensity > 0f && light.intensity < 0.5f;
                    float moonI = light.intensity;
                    sky.Tick(12.0); bool sunUp = !sky.MoonLit && sky.LightForward.y < -0.9f && light.intensity > 1f;
                    float sunI = light.intensity;
                    Check("SUN-MOON", moonUp && sunUp, $"00:00 moon lit {sky.MoonLit}, intensity {moonI:0.00}; 12:00 sun from overhead, intensity {sunI:0.00}");
                    sky.Tick(16.0); var day = RenderSettings.ambientEquatorColor; sky.Tick(23.0); var night = RenderSettings.ambientEquatorColor;
                    Check("SKY-DAY-NIGHT", day.grayscale > night.grayscale * 3f, $"ambient 16:00 {day.grayscale:0.00}, 23:00 {night.grayscale:0.00}");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); Shader.SetGlobalFloat("_KesarSkyOn", 0f); }

                // ---- the sky's keys are smooth and differ by the hour; never clear blue overhead by day
                float worst = 0f; var last = KesarWeather.SkyAt(0);
                for (double h = 0.01; h <= 24.0; h += 0.01) { var s = KesarWeather.SkyAt(h); worst = Mathf.Max(worst, Diff(s.haze, last.haze), Diff(s.zenith, last.zenith), Diff(s.ambSky, last.ambSky), Mathf.Abs(s.sunIntensity - last.sunIntensity) / 2f); last = s; }
                Check("SKY-SMOOTH", worst < 0.01f, $"largest change per 36 game seconds {worst:0.0000} (no jump at any hour, midnight included)");
                var noon = KesarWeather.SkyAt(12).zenith; var mid = KesarWeather.SkyAt(0).zenith;
                Check("SKY-ZENITH", noon.b - noon.r < 0.05f && noon.grayscale > 4f * mid.grayscale, $"noon zenith #{ColorUtility.ToHtmlStringRGB(noon)} (ochre-grey, not blue), midnight #{ColorUtility.ToHtmlStringRGB(mid)}");

                // ---- the weather API (what the pause menu and the test steps call)
                bool bad = !KesarWeather.Pick("no_such_weather", instant: true);
                KesarWeather.Pick("dust_storm", instant: true); float storm45 = KesarWeather.Evaluate(16).visibilityM;
                KesarWeather.Pick(KesarWeather.Auto, instant: true); float noonVis = KesarWeather.Evaluate(13).visibilityM, nightVis = KesarWeather.Evaluate(2).visibilityM;
                float jump = 0f; float prevV = KesarWeather.AutoState(0).visibilityM;
                for (double h = 0.01; h <= 24.0; h += 0.01) { float v = KesarWeather.AutoState(h).visibilityM; jump = Mathf.Max(jump, Mathf.Abs(v - prevV)); prevV = v; }
                Check("WEATHER-API", bad && storm45 == 45f && noonVis == KesarWeather.PresetState("dusty_afternoon").visibilityM && nightVis == KesarWeather.PresetState("night_haze").visibilityM && jump < 5f,
                    $"unknown refused {bad}; storm {storm45} m; auto 13:00 {noonVis} m, 02:00 {nightVis} m; largest auto step {jump:0.00} m per 36 game s; ids {string.Join(",", KesarWeather.Ids)}");


                // ---- B2: each weather preset's own curve against WORLD-009 r4 (weather_visibility_m; a higher tier never removes the haze)
                foreach (var p in d.presets)
                {
                    var w = KesarWeather.FromPreset(p);
                    var bare = AtmosphericVisibility.MakeCurve(w.clearM, w.nearPerM, w.visibilityM, w.shape, 1e6f);   // the curve with no tier closing it
                    float reach = -1f; for (float m = 0f; m <= 1000f; m += 0.25f) if (AtmosphericVisibility.HazeAt(m, bare) >= 0.95f) { reach = m; break; }
                    bool graded = p.rule_range_m != null && p.rule_range_m.Length == 2, inRange = !graded || (reach >= p.rule_range_m[0] && reach <= p.rule_range_m[1]);
                    bool keeps = true; float worstLoss = 0f;
                    foreach (var t in tiers)
                    {
                        var c = AtmosphericVisibility.CurveFor(w, t.r);
                        for (float m = 0f; m <= 400f; m += 0.5f) { float loss = AtmosphericVisibility.HazeAt(m, bare) - AtmosphericVisibility.HazeAt(m, c); if (loss > 1e-5f) { keeps = false; worstLoss = Mathf.Max(worstLoss, loss); } }
                    }
                    Check("WORLD009-WEATHER " + p.id, reach > 0f && inRange && keeps,
                        $"95 % haze at {reach:0.##} m on the curve itself (file: {p.visibility_m} m){(graded ? $", WORLD-009 r4 range {p.rule_range_m[0]}-{p.rule_range_m[1]} m" : ", range TBD in WORLD-009 r4: reported, not graded")}; " +
                        $"no tier has less haze than the curve at any depth: {keeps}{(keeps ? "" : $" (worst {worstLoss * 100f:0.0} % less)")}");
                }
                {   // the weathers in order at every band mark: after rain <= clear morning <= afternoon <= heavy haze <= storm
                    string[] ladder = { "clear_after_rain", "clear_morning", "dusty_afternoon", "heavy_golden_haze", "dust_storm" };
                    var have = ladder.Where(id => KesarWeather.Find(id) != null).ToArray(); bool ordered = have.Length == ladder.Length; var rows = new List<string>();
                    float med = WorldSettings.VisibilityRadiusM(GameSettings.Quality.Medium);
                    foreach (float m in new[] { 10f, 30f, 60f, 100f, 156f })
                    {
                        float prev = -1f; var row = new List<string>();
                        foreach (var id in have) { float f = AtmosphericVisibility.HazeAt(m, AtmosphericVisibility.CurveFor(KesarWeather.PresetState(id), med)); if (f < prev - 1e-4f) ordered = false; prev = f; row.Add($"{f * 100f:0}"); }
                        rows.Add($"{m:0} m {string.Join("/", row)} %");
                    }
                    Check("WORLD009-LADDER", ordered, $"haze rises from after rain to storm at every band mark ({string.Join(", ", have)}; Medium): {string.Join("; ", rows)}");
                }

                // ---- B2: night ambient and moon driven by a real KesarClock (not a passed-in hour), and the approval looks held on it
                var lookDoc = d.looks ?? new KesarWeather.LooksDoc();
                {
                    var ids = lookDoc.looks.Select(l => l.id).ToArray(); var badLooks = lookDoc.looks.Where(l => string.IsNullOrEmpty(l.id) || l.hour < 0f || l.hour >= 24f || (l.weather != KesarWeather.Auto && KesarWeather.Find(l.weather) == null)).Select(l => l.id).ToArray();
                    var badSet = lookDoc.his_set.Where(x => x != "m0" && KesarWeather.FindLook(x) == null).ToArray();
                    Check("LOOKS-FILE", lookDoc.places.Length == 8 && lookDoc.places.Distinct().Count() == 8 && lookDoc.his_set.Length == 5 && badSet.Length == 0 && badLooks.Length == 0 && ids.Distinct().Count() == ids.Length && ids.Length >= 5,
                        $"{lookDoc.places.Length} places ({string.Join(", ", lookDoc.places)}); his five: {string.Join(", ", lookDoc.his_set)}{(badSet.Length > 0 ? " (unknown " + string.Join(",", badSet) + ")" : "")}; looks {string.Join(", ", lookDoc.looks.Select(l => $"{l.id} {l.hour:0.##} h {l.weather}"))}{(badLooks.Length > 0 ? " (bad " + string.Join(",", badLooks) + ")" : "")}");
                }
                var instProp = typeof(KesarClock).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static); var wasClock = KesarClock.Instance;
                var cgo = new GameObject("KesarClock check") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    var clock = cgo.AddComponent<KesarClock>();
                    typeof(KesarClock).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(clock, null);   // edit mode does not wake it: what play does first
                    var light = cgo.AddComponent<Light>(); light.type = LightType.Directional; light.shadows = LightShadows.Soft;
                    var sky = cgo.AddComponent<KesarSky>(); sky.sun = light; sky.fallbackHour = 16f;
                    KesarWeather.Pick(KesarWeather.Auto, instant: true);

                    var night = new List<string>(); bool nightOk = true;
                    foreach (double h in new[] { 23.0, 0.5, 3.0 })
                    {
                        bool set = clock.SetHourForReview(h); double read = sky.HourNow(); sky.Tick(read);
                        var amb = RenderSettings.ambientEquatorColor.grayscale; var moonDir = Shader.GetGlobalVector("_KesarMoonDir"); var hz = Shader.GetGlobalColor("_KesarHaze").grayscale;
                        bool ok = set && Math.Abs(read - h) < 1e-3 && sky.MoonLit && sky.LightForward.y < -0.2f && light.intensity > 0.02f && light.intensity < 0.5f && amb > 0.03f && amb < 0.35f && RenderSettings.reflectionIntensity < 0.3f && moonDir.w > 0.05f && hz < 0.3f;
                        nightOk &= ok; night.Add($"{h:00.0} h: clock read {read:0.00}, moon {sky.MoonLit}, light {light.intensity:0.00} from {sky.LightForward.y:0.00} down, ambient {amb:0.00}, reflection {RenderSettings.reflectionIntensity:0.00}, moon in sky {moonDir.w:0.00}, haze {hz:0.00}");
                    }
                    clock.SetHourForReview(7.0); sky.Tick(sky.HourNow()); bool morning = !sky.MoonLit && light.intensity > 0.5f;
                    Check("NIGHT-CLOCK (TIME-001)", nightOk && morning, string.Join("; ", night) + $"; 07:00 on the same clock: sun again {morning} ({light.intensity:0.00}); the sky's fallback 16:00 never used while a clock exists");

                    // the looks: held on this clock (stopped at the hour, weather picked), the sun or moon each hour needs
                    var rowsL = new List<string>(); bool looksOk = lookDoc.looks.Length > 0; var path2 = d.sun_path ?? new KesarWeather.SunPathDoc();
                    foreach (var l in lookDoc.looks)
                    {
                        clock.SetHourForReview(8.0); clock.Running = true;
                        bool held = KesarSky.HoldLook(clock, l); double day0 = clock.GameDay; bool again = KesarSky.HoldLook(clock, l) && clock.GameDay == day0;
                        bool picked = KesarWeather.Pick(l.weather, instant: true); double hr = sky.HourNow(); sky.Tick(hr);
                        float el = KesarSky.SunElevation(hr, path2); float vis = KesarWeather.Evaluate(hr).visibilityM;
                        float wantVis = l.weather == KesarWeather.Auto ? KesarWeather.AutoState(hr).visibilityM : KesarWeather.PresetState(l.weather).visibilityM;
                        bool light2 = el < -9f ? sky.MoonLit : el > 5f ? !sky.MoonLit && light.intensity > 0.3f : true;
                        bool ok = held && again && picked && !clock.Running && Math.Abs(hr - l.hour) < 1e-3 && Mathf.Abs(vis - wantVis) < 0.01f && light2;
                        looksOk &= ok; rowsL.Add($"{l.id} {hr:0.00} h ({el:0} deg) {l.weather} {vis:0} m {(sky.MoonLit ? "moon" : "sun")} {light.intensity:0.00}{(ok ? "" : " FAIL")}");
                    }
                    Check("LOOKS-HELD", looksOk, "each look stops the world clock at its hour and holds it (a second hold changes nothing), picks its weather at once, and shows the sun or the moon its hour needs: " + string.Join("; ", rowsL));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(cgo); instProp?.SetValue(null, wasClock); Shader.SetGlobalFloat("_KesarSkyOn", 0f); KesarWeather.Pick(KesarWeather.Auto, instant: true);
                }

                // ---- B4: a tier change applies to the haze at once (GameSettings.Changed), with no Update and no reload
                if (Application.isBatchMode)
                {
                    var hgo = new GameObject("haze tier check") { hideFlags = HideFlags.HideAndDontSave }; var atmT = hgo.AddComponent<AtmosphericVisibility>(); atmT.radiusFromTier = true;
                    const string key = "settings.quality"; bool had = PlayerPrefs.HasKey(key); int was0 = PlayerPrefs.GetInt(key, -1);
                    var on = typeof(AtmosphericVisibility).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic); var off = typeof(AtmosphericVisibility).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                    try
                    {
                        on.Invoke(atmT, null); var t0 = QualityTiers.Current; float r0 = atmT.radiusM;
                        var t1 = t0 == GameSettings.Quality.High ? GameSettings.Quality.Medium : GameSettings.Quality.High;
                        GameSettings.QualityTier = (int)t1; float r1 = atmT.radiusM, want1 = WorldSettings.VisibilityRadiusM(t1);
                        GameSettings.QualityTier = (int)GameSettings.Quality.Low; float r2 = atmT.radiusM, want2 = WorldSettings.VisibilityRadiusM(GameSettings.Quality.Low);
                        Check("HAZE-TIER-FOLLOW (WORLD-009)", Mathf.Approximately(r0, WorldSettings.VisibilityRadiusM(t0)) && Mathf.Approximately(r1, want1) && Mathf.Approximately(r2, want2) && Mathf.Approximately(atmT.EffectiveRadius, want2),
                            $"{t0} {r0:0} m; picked {t1}: {r1:0} m at once (want {want1:0}); picked Low: {r2:0} m (want {want2:0}); no Update ran, so only the settings event can have done it");
                    }
                    finally
                    {
                        off.Invoke(atmT, null); if (had) PlayerPrefs.SetInt(key, was0); else PlayerPrefs.DeleteKey(key);
                        UnityEngine.Object.DestroyImmediate(hgo);
                    }
                }
                else Check("HAZE-TIER-FOLLOW (WORLD-009)", true, "SKIPPED outside batch mode (it writes the quality setting; run it on the Studio)");

                // ---- B4: night lighting levels (provisional numbers; no lamp exists)
                var nl = KesarWeather.NightLights;
                {
                    int L0 = KesarWeather.RealLights(GameSettings.Quality.Low), L1 = KesarWeather.RealLights(GameSettings.Quality.Medium), L2 = KesarWeather.RealLights(GameSettings.Quality.High);
                    float W1 = KesarWeather.RealLightsWithinM(GameSettings.Quality.Medium), W2 = KesarWeather.RealLightsWithinM(GameSettings.Quality.High);
                    bool budget = L0 == 0 && L1 <= L2 && L1 > 0 && W1 > 0 && W1 <= W2 && W1 <= WorldSettings.VisibilityRadiusM(GameSettings.Quality.Medium) && W2 <= WorldSettings.VisibilityRadiusM(GameSettings.Quality.High) && (nl.shadowed ?? new int[0]).All(x => x == 0);
                    var so = KesarWeather.LampColourOption("sodium"); var le = KesarWeather.LampColourOption("led"); Color cs = KesarWeather.LampColour("sodium"), cl = KesarWeather.LampColour("led");
                    bool colours = so != null && le != null && so.kelvin >= 1800 && so.kelvin <= 2300 && le.kelvin >= 3500 && le.kelvin <= 4500 && cs.r / Mathf.Max(0.01f, cs.b) > cl.r / Mathf.Max(0.01f, cl.b) && (string.IsNullOrEmpty(nl.colour_choice) || KesarWeather.LampColourOption(nl.colour_choice) != null);
                    var drive = new[] { "arterial", "collector", "street", "lane" }; var rowsN = new List<string>(); bool classes = true;
                    foreach (var cls in drive.Concat(new[] { "gali", "chowk", "gate" }))
                    {
                        var k = KesarWeather.LampClass(cls); if (k == null) { classes = false; rowsN.Add(cls + " missing"); continue; }
                        float gap = k.spacing_m - 2f * k.pool_radius_m; bool ok = k.height_m > 2f && k.pool_radius_m >= k.height_m * 0.5f && k.intensity > 0f && (!drive.Contains(cls) || gap <= 12f);
                        classes &= ok; rowsN.Add($"{cls} {k.fitting} {k.height_m} m every {k.spacing_m} m ({k.sides}), pool {k.pool_radius_m} m{(drive.Contains(cls) ? $", dark gap {gap:0} m" : "")}{(ok ? "" : " BAD")}");
                    }
                    bool glow = nl.head_glow > 0 && nl.glow_card_from_m > 0 && nl.glow_card_size_m > 0 && nl.glow_card_alpha > 0 && nl.glow_card_alpha <= 1 && nl.low_pool_quad_alpha > 0 && nl.low_pool_quad_alpha <= 1;
                    Check("NIGHT-LIGHTS (provisional)", budget && colours && classes && glow && nl.status == "provisional",
                        $"real lights Low/Medium/High {L0}/{L1}/{L2} within {W1}/{W2} m, shadowed none {budget}; colours sodium {so?.kelvin} K, LED {le?.kelvin} K, choice '{nl.colour_choice}' (his) {colours}; {string.Join("; ", rowsN)}; glow {glow}");
                }
                {   // lamps switch on the one clock (TIME-001), each its own fixed delay later
                    var sp = d.sun_path ?? new KesarWeather.SunPathDoc(); float elOn = KesarSky.SunElevation(nl.on_h, sp), elOff = KesarSky.SunElevation(nl.off_h, sp);
                    var ids = Enumerable.Range(1, 300).Select(i => $"LMP-{i:000000}").ToArray(); double mins = 60.0;
                    var delays = ids.Select(KesarWeather.LampDelayS).ToArray(); bool fixedDelay = ids.All(i => KesarWeather.LampDelayS(i) == KesarWeather.LampDelayS(i));
                    float lo = nl.switch_delay_s[0], hi = nl.switch_delay_s[1]; bool inRange = delays.All(x => x >= lo - 1e-4f && x <= hi + 1e-4f), spread = delays.Max() - delays.Min() > 0.5f * (hi - lo);
                    double half = (hi / 2.0) / (mins * 60.0) * 24.0, full = (hi + 0.5) / (mins * 60.0) * 24.0;
                    int onAtHalf = ids.Count(i => KesarWeather.LampOn(nl.on_h + half, i, mins)), onAtFull = ids.Count(i => KesarWeather.LampOn(nl.on_h + full, i, mins));
                    int atNoon = ids.Count(i => KesarWeather.LampOn(12.0, i, mins)), midnight = ids.Count(i => KesarWeather.LampOn(0.0, i, mins)), dawnOff = ids.Count(i => KesarWeather.LampOn(nl.off_h + full, i, mins));
                    bool ok = elOn < 3f && elOff > 0f && fixedDelay && inRange && spread && onAtHalf > 0 && onAtHalf < ids.Length && onAtFull == ids.Length && atNoon == 0 && midnight == ids.Length && dawnOff == 0;
                    Check("LAMP-SWITCH (TIME-001)", ok, $"on {nl.on_h:0.00} h (sun {elOn:0.0} deg), off {nl.off_h:0.00} h (sun {elOff:0.0} deg); delays {delays.Min():0.0}-{delays.Max():0.0} s, fixed per id {fixedDelay}; of 300 lamps on a 60 min day: {onAtHalf} lit half way through the delay, {onAtFull} after it; noon {atNoon}, midnight {midnight}, after dawn {dawnOff}");
                }

                // ---- B4: "a day in 2 minutes" drives the one clock
                {
                    double H0 = KesarSky.DayDemoHour(8, 0, 120), H1 = KesarSky.DayDemoHour(8, 60, 120), H2 = KesarSky.DayDemoHour(8, 120, 120), H3 = KesarSky.DayDemoHour(8, 30, 120);
                    bool pure = Math.Abs(H0 - 8) < 1e-9 && Math.Abs(H1 - 20) < 1e-9 && Math.Abs(H2 - 8) < 1e-9 && Math.Abs(H3 - 14) < 1e-9;
                    var dgo = new GameObject("day demo check") { hideFlags = HideFlags.HideAndDontSave }; var instP = typeof(KesarClock).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static); var prevC = KesarClock.Instance; bool onClock = false, refused = false; string got = "";
                    try
                    {
                        var c = dgo.AddComponent<KesarClock>(); typeof(KesarClock).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(c, null);
                        bool s1 = KesarSky.DayDemoStep(c, 8, 45, 120); double h1 = c.HourOfDay; bool s2 = KesarSky.DayDemoStep(c, 8, 105, 120); double h2 = c.HourOfDay;
                        onClock = s1 && s2 && Math.Abs(h1 - 17) < 1e-3 && Math.Abs(h2 - 5) < 1e-3 && !c.Running; refused = !KesarSky.DayDemoStep(c, 8, 10, 0) && !KesarSky.DayDemoStep(null, 8, 10, 120);
                        got = $"45 s -> {h1:0.00} h, 105 s -> {h2:0.00} h, clock stopped {!c.Running}";
                    }
                    finally { UnityEngine.Object.DestroyImmediate(dgo); instP?.SetValue(null, prevC); }
                    Check("DAY-DEMO (TIME-001)", pure && onClock && refused, $"pure 0/30/60/120 s of a 120 s day from 08:00: {H0:0}/{H3:0}/{H1:0}/{H2:0} h {pure}; on a KesarClock: {got}; no length or no clock refused {refused}. A release player's refusal is KesarClock.SetHourForReview's own (not testable in the editor)");
                }

                // ---- B4: lamp ids (WORLD-006), on a made-up ledger, then the real provisional ledger if it has been generated
                {
                    var old = new LampLedger { next = 3, lamps = new List<Lamp> { new Lamp { id = "LMP-000001", x = 0, z = 0 }, new Lamp { id = "LMP-000002", x = 10, z = 0 } } };
                    var fresh = new List<Lamp> { new Lamp { x = 0.5f, z = 0 }, new Lamp { x = 30, z = 0 }, new Lamp { x = 11.9f, z = 0 } };
                    var a1 = new LampLedger(); MatchLedger(old, fresh, a1);
                    var again = new List<Lamp> { new Lamp { x = 0.5f, z = 0 }, new Lamp { x = 30, z = 0 }, new Lamp { x = 11.9f, z = 0 } }; var a2 = new LampLedger(); MatchLedger(a1, again, a2);
                    var fewer = new List<Lamp> { new Lamp { x = 0.5f, z = 0 }, new Lamp { x = 30, z = 0 } }; var a3 = new LampLedger(); MatchLedger(a2, fewer, a3);
                    var back = new List<Lamp> { new Lamp { x = 0.5f, z = 0 }, new Lamp { x = 30, z = 0 }, new Lamp { x = 11.9f, z = 0 } }; var a4 = new LampLedger(); MatchLedger(a3, back, a4);
                    bool ok = a1.lamps[0].id == "LMP-000001" && a1.lamps[2].id == "LMP-000002" && a1.lamps[1].id == "LMP-000003" && a1.next == 4 && a1.retired.Count == 0
                        && a2.lamps.Select(l => l.id).SequenceEqual(a1.lamps.Select(l => l.id)) && a2.next == 4
                        && a3.retired.SequenceEqual(new[] { "LMP-000002" }) && a4.lamps[2].id == "LMP-000004" && a4.retired.Contains("LMP-000002") && a4.next == 5;
                    Check("LAMP-IDS (WORLD-006)", ok, $"within 2 m keeps its id ({string.Join(",", a1.lamps.Select(l => l.id))}); the same plan again: the same ids; a lamp taken away retires its id ({string.Join(",", a3.retired)}); put back, it gets a new id ({a4.lamps[2].id}), never the retired one");
                }
                {
                    string lp = System.IO.Path.Combine(WorldGenMap.ProjectRoot, StreetLightsPath);
                    if (!System.IO.File.Exists(lp)) Check("STREETLIGHTS-FILE", true, $"not generated yet ({StreetLightsPath}): run FPSKitBatch.KesarStreetLights");
                    else
                    {
                        var led = JsonUtility.FromJson<LampLedger>(System.IO.File.ReadAllText(lp)); var clashes = CheckLedger(led, LampWorld.Load());
                        Check("STREETLIGHTS-FILE", clashes.Count == 0 && led.lamps.Count > 0 && led.status == "provisional", $"{led.lamps.Count} provisional lamps, {led.counts}; {clashes.Count} clashes{(clashes.Count > 0 ? ": " + string.Join("; ", clashes.Take(8)) : "")}");
                    }
                }

                // ---- C1: weather that changes from day to day (the calendar), blended over hours, never a jump at midnight
                {
                    var cal = d.calendar; var types = cal?.days ?? new KesarWeather.DayTypeDoc[0];
                    bool shape = types.Length >= 2 && types.All(t => t.schedule != null && t.schedule.Length >= 2 && t.schedule[0].from_h >= 4f && t.schedule[t.schedule.Length - 1].preset == types[0].schedule[types[0].schedule.Length - 1].preset && Mathf.Approximately(t.schedule[t.schedule.Length - 1].from_h, 20f) && t.schedule.All(st => KesarWeather.Find(st.preset) != null) && t.schedule.Zip(t.schedule.Skip(1), (a, b) => b.from_h > a.from_h).All(x => x));
                    bool first = KesarWeather.DayType(1)?.id == cal?.first_day; bool same = Enumerable.Range(1, 200).All(x => KesarWeather.DayType(x) == KesarWeather.DayType(x));
                    var counts = types.ToDictionary(t => t.id, t => 0); for (int day = 2; day <= 801; day++) { var t = KesarWeather.DayType(day); if (t != null) counts[t.id]++; }
                    float total = types.Sum(t => Mathf.Max(0f, t.weight)); bool fair = types.All(t => { float want = 800f * t.weight / total; return counts[t.id] >= want * 0.6f && counts[t.id] <= want * 1.4f; });
                    Check("CALENDAR-DAYS", shape && first && same && fair, $"{types.Length} kinds of day, each from 04:00 or later and ending on {types.FirstOrDefault()?.schedule.LastOrDefault()?.preset} at 20:00 {shape}; day 1 is {KesarWeather.DayType(1)?.id} {first}; fixed by the day number {same}; days 2-801: {string.Join(", ", counts.Select(c => $"{c.Key} {c.Value}"))} (weights {string.Join("/", types.Select(t => t.weight))}) {fair}");

                    float worstV = 0f, worstAt = 0f; int worstDay = 0; var prevS = KesarWeather.AutoState(1, 0.0);
                    for (int day = 1; day <= 60; day++) for (int i = (day == 1 ? 1 : 0); i < 2400; i++)
                        {
                            var st = KesarWeather.AutoState(day, i / 100.0); float dv = Mathf.Abs(st.visibilityM - prevS.visibilityM) + 200f * Mathf.Abs(st.nearPerM - prevS.nearPerM) + Mathf.Abs(st.clearM - prevS.clearM);
                            if (dv > worstV) { worstV = dv; worstAt = i / 100f; worstDay = day; }
                            prevS = st;
                        }
                    Check("CALENDAR-SMOOTH", worstV < 5f, $"60 game days at 36 game s steps, across every midnight: largest change {worstV:0.00} (visibility metres + near haze + clear zone) on day {worstDay} at {worstAt:0.00} h");

                    int storm = Enumerable.Range(2, 400).FirstOrDefault(x => KesarWeather.DayType(x)?.id == "dust_storm"), normal = Enumerable.Range(2, 400).FirstOrDefault(x => KesarWeather.DayType(x)?.id == "normal");
                    float s15 = storm > 0 ? KesarWeather.AutoState(storm, 15.0).visibilityM : -1f, s11 = storm > 0 ? KesarWeather.AutoState(storm, 11.5).visibilityM : -1f, s13 = storm > 0 ? KesarWeather.AutoState(storm, 13.75).visibilityM : -1f;
                    float normalMin = normal > 0 ? Enumerable.Range(0, 240).Min(i => KesarWeather.AutoState(normal, i / 10.0).visibilityM) : -1f;
                    bool storms = storm > 0 && Mathf.Abs(s15 - KesarWeather.PresetState("dust_storm").visibilityM) < 0.01f && s11 > 150f && s13 < s11 && s13 > s15 && normalMin >= 100f;
                    Check("CALENDAR-STORM", storms, $"first storm day {storm}: 11:30 {s11:0} m, 13:45 {s13:0} m (building), 15:00 {s15:0} m (the storm); a normal day (day {normal}) never below {normalMin:0} m");
                }
                {   // C1: dawn and dusk blend through the sky keys with no pause and no overshoot
                    var keys = d.sky.OrderBy(x => x.hour).ToArray(); float worstKink = 0f, worstOver = 0f; string kinkAt = "";
                    float Ch(double h, int c) { var s = KesarWeather.SkyAt(h); return c == 0 ? s.haze.r : c == 1 ? s.haze.g : c == 2 ? s.zenith.b : c == 3 ? s.ambEquator.g : s.sunIntensity / 2f; }
                    float Kc(KesarWeather.SkyKeyDoc k, int c) { var hz = KesarWeather.Hex(k.haze, Color.gray); return c == 0 ? hz.r : c == 1 ? hz.g : c == 2 ? KesarWeather.Hex(k.zenith, Color.gray).b : c == 3 ? KesarWeather.Hex(k.amb_equator, Color.gray).g : k.sun_intensity / 2f; }
                    for (int c = 0; c < 5; c++)
                        for (int i = 0; i < keys.Length; i++)
                        {
                            double h = keys[i].hour; const double e = 0.002;
                            float left = (Ch(h, c) - Ch(h - e, c)) / (float)e, right = (Ch(h + e, c) - Ch(h, c)) / (float)e; float kink = Mathf.Abs(left - right);
                            if (kink > worstKink) { worstKink = kink; kinkAt = $"{keys[i].name} channel {c}"; }
                            var nb = keys[(i + 1) % keys.Length]; double span = ((nb.hour - h) % 24 + 24) % 24; float lo = Mathf.Min(Kc(keys[i], c), Kc(nb, c)), hi = Mathf.Max(Kc(keys[i], c), Kc(nb, c));
                            for (int j = 1; j < 50; j++) { float v = Ch(h + span * j / 50.0, c); worstOver = Mathf.Max(worstOver, lo - v, v - hi); }
                        }
                    Check("SKY-C1 (dawn, dusk)", worstKink < 0.05f && worstOver < 0.004f, $"largest change of slope at a key {worstKink:0.0000} per game hour ({kinkAt}); largest overshoot past a key {Mathf.Max(0f, worstOver):0.0000}: the colours move through each key without a pause or a bump");
                }
                {   // C1: dust the driven car raises
                    var dd = KesarWeather.Dust; float aft = KesarWeather.PresetState("dusty_afternoon").groundDust, sto = KesarWeather.PresetState("dust_storm").groundDust;
                    float r2 = KesarDust.CarDustPerS(2f, aft, 1f, 1f, dd), r5 = KesarDust.CarDustPerS(5f, aft, 1f, 1f, dd), r12 = KesarDust.CarDustPerS(12f, aft, 1f, 1f, dd), rs = KesarDust.CarDustPerS(12f, sto, 1f, 1f, dd);
                    float rIn = KesarDust.CarDustPerS(12f, aft, 1f, 0f, dd), rLow = KesarDust.CarDustPerS(12f, aft, dd.low_scale, 1f, dd), rNone = KesarDust.CarDustPerS(12f, 0f, 1f, 1f, dd);
                    bool ok = r2 == 0f && r5 > 0f && r12 > r5 && rs > r12 && rIn == 0f && rNone == 0f && Mathf.Abs(rLow - r12 * dd.low_scale) < 1e-3f && r12 * dd.car_life_s[1] <= dd.car_puff_max * 1.5f;
                    Check("CAR-DUST", ok, $"puffs a second at 2/5/12 m/s on a dusty afternoon {r2:0.0}/{r5:0.0}/{r12:0.0}, in a storm at 12 m/s {rs:0.0}; indoors {rIn}, no ground dust {rNone}, Low {rLow:0.0}; alive at 12 m/s about {r12 * dd.car_life_s[1]:0} of {dd.car_puff_max}");
                }

                FPSKitKesarSkyTools.SkyDiscChecks(Check);   // C2 (in its own class: names added to this partial could clash with lane A's)

                // ---- dust indoors
                Check("DUST-INDOOR", KesarDust.AllowedFor(1f) == 0f && KesarDust.AllowedFor(0.5f) == 0f && KesarDust.AllowedFor(0f) == 1f, "no dust under a roof (KesarWorld.Indoor >= 0.5), full outdoors; particles are depth-tested and soft, so none shows through a wall (seen only on a GPU)");
            }
            catch (Exception e) { Check("SKY-EXCEPTION", false, e.ToString()); }
            finally { KesarWeather.Pick(was, instant: true); }

            Debug.Log($"[KesarSky] {(fails.Count == 0 ? "ALL PASS" : "FAILED " + string.Join(", ", fails))} ({n} checks). Headless: proves the numbers and the C# mirror of the shader, never the look on a GPU.");
            if (Application.isBatchMode) EditorApplication.Exit(fails.Count == 0 ? 0 : 1);
        }

        static float Diff(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
    }

    /// <summary>Lane C's own editor code (kept out of the FPSKitKesar partial, whose names belong to lane A too): the C2 checks
    /// of the sun and moon discs and the top of the sky against the Doha reference. Called from VerifySky.</summary>
    static class FPSKitKesarSkyTools
    {
        static float Lum(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
        static float Sat(Color c) { float hi = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), lo = Mathf.Min(c.r, Mathf.Min(c.g, c.b)); return hi > 1e-6f ? 1f - lo / hi : 0f; }

        /// <summary>The sky's colour right round the sun (linear), the C# mirror of DustySky's Live without the discs: the haze
        /// colour toward the sun (KesarHazeColour at s = 1 is the full lobe) blended to the zenith by height.</summary>
        static Color SkyNearSun(double hour, int day, string preset)
        {
            var look = KesarWeather.SkyAt(hour); var w = preset != null ? KesarWeather.PresetState(preset) : KesarWeather.Evaluate(hour, day);
            var path = KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc();
            float el = KesarSky.SunElevation(hour, path), sunUp = Mathf.InverseLerp(-3f, 1f, el);
            Color hazeCol = look.haze * w.hazeTint; hazeCol.a = 1f;
            float lobe = Mathf.Clamp01(look.lobe * w.lobeScale * Mathf.Max(0.15f, sunUp));
            Color hz = Color.Lerp(hazeCol.linear, look.scatter.linear, lobe);
            float up = Mathf.Clamp01(Mathf.Sin(Mathf.Max(0f, el) * Mathf.Deg2Rad) / Mathf.Max(0.05f, Mathf.Sin(Mathf.Clamp(w.skyReachDeg, 3f, 89f) * Mathf.Deg2Rad)));
            return Color.Lerp(hz, KesarSky.Zenith(look.zenith, hazeCol, w).linear, Mathf.Pow(up, 0.85f));
        }

        static Color SunDisc(double hour, float veil)
        {
            var d = KesarWeather.Data.discs ?? new KesarWeather.DiscsDoc(); var path = KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc();
            float el = KesarSky.SunElevation(hour, path);
            return KesarSky.DiscLight(KesarWeather.Hex(d.sun_colour, Color.white).linear, d.sun_intensity, el, veil, d) * Mathf.InverseLerp(-2f, 0.5f, el);
        }

        public static void SkyDiscChecks(Action<string, bool, string> Check)
        {
            var d = KesarWeather.Data.discs ?? new KesarWeather.DiscsDoc();
            float V(string id) => KesarWeather.PresetState(id).sunVeil;
            {   // C2: the dust decides how much of the sun gets through (Doha: none in a storm)
                Color rain = SunDisc(16, V("clear_after_rain")), aft = SunDisc(16, V("dusty_afternoon")), heavy = SunDisc(16, V("heavy_golden_haze")), storm = SunDisc(15, V("dust_storm"));
                Color skyAft = SkyNearSun(16, 1, "dusty_afternoon"), skyHeavy = SkyNearSun(16, 1, "heavy_golden_haze"), skyStorm = SkyNearSun(15, 1, "dust_storm");
                bool order = Lum(rain) > Lum(aft) && Lum(aft) > Lum(heavy) && Lum(heavy) > Lum(storm);
                bool ok = order && Lum(aft) > 2f * Lum(skyAft) && Lum(heavy) > Lum(skyHeavy) && Sat(heavy) < 0.45f && Lum(storm) < 0.08f * Lum(skyStorm);
                Check("SKY-C2-DISC-DUST (WORLD-009)", ok, $"disc over the sky round it (linear luminance): after rain {Lum(rain):0.00}, dusty afternoon {Lum(aft):0.00} over {Lum(skyAft):0.00}, heavy haze {Lum(heavy):0.00} over {Lum(skyHeavy):0.00} (a pale sun, saturation {Sat(heavy):0.00}), dust storm {Lum(storm):0.000} over {Lum(skyStorm):0.00} (hidden, as in the Doha reference)");
            }
            {   // C2: a lower sun goes through more air: dimmer and redder, still a dim orange ball at the dusty sunset look
                var top = KesarWeather.Hex(d.sun_colour, Color.white).linear; float veil = V("dusty_sunset"); bool mono = true; float lastRb = 0f, lastL = float.MaxValue;
                for (int e = 60; e >= 0; e -= 2) { var c = KesarSky.DiscLight(top, d.sun_intensity, e, veil, d); float rb = c.r / Mathf.Max(1e-6f, c.b); if (rb < lastRb - 1e-4f || Lum(c) > lastL + 1e-4f) mono = false; lastRb = rb; lastL = Lum(c); }
                Color set = SunDisc(18.5, veil), sky = SkyNearSun(18.5, 1, "dusty_sunset"), at16 = SunDisc(16, veil);
                float rbSet = set.r / Mathf.Max(1e-6f, set.b), rb16 = at16.r / Mathf.Max(1e-6f, at16.b);
                Check("SKY-C2-DISC-SUNSET", mono && rbSet > 2.5f && rbSet > rb16 && Lum(set) > 0.5f * Lum(sky), $"60 -> 0 deg: dimmer and redder every step {mono}; 18:30 dusty sunset disc {Lum(set):0.00} on a sky of {Lum(sky):0.00}, red/blue {rbSet:0.0} (16:00 {rb16:0.0})");
            }
            {   // C2: no pop in the disc through whole days, a storm day included (the veil blends in log space)
                int stormDay = -1; for (int day = 2; day < 400 && stormDay < 0; day++) if (KesarWeather.DayType(day)?.id == "dust_storm") stormDay = day;
                float worst = 0f; string at = "";
                foreach (int day in new[] { 1, stormDay })
                {
                    if (day < 1) continue; Color last = SunDisc(0, KesarWeather.Evaluate(0, day).sunVeil);
                    for (double h = 0.01; h <= 24.0; h += 0.01) { var c = SunDisc(h, KesarWeather.Evaluate(h, day).sunVeil); float step = Mathf.Abs(Lum(c) - Lum(last)); if (step > worst) { worst = step; at = $"day {day} {h:0.00} h"; } last = c; }
                }
                Check("SKY-C2-DISC-SMOOTH", stormDay > 0 && worst < 0.12f * d.sun_intensity / 8f, $"largest disc step per 0.6 game minutes {worst:0.000} (linear luminance, at {at}) over day 1 and storm day {stormDay}");
            }
            {   // C2: Doha: in a storm the sky overhead is the dust, a little lighter and greyer than at the horizon
                var look = KesarWeather.SkyAt(15); var w = KesarWeather.PresetState("dust_storm"); Color hz = look.haze * w.hazeTint; hz.a = 1f;
                Color top = KesarSky.Zenith(look.zenith, hz, w); var doha = new Color(203f / 255f, 181f / 255f, 125f / 255f);
                var rainW = KesarWeather.PresetState("clear_after_rain"); Color rainTop = KesarSky.Zenith(KesarWeather.SkyAt(15).zenith, KesarWeather.SkyAt(15).haze * rainW.hazeTint, rainW);
                bool ok = Lum(top.linear) > Lum(hz.linear) && Sat(top) < Sat(hz) && Diff3(hz, doha) < 0.06f && Diff3(rainTop, KesarWeather.SkyAt(15).zenith) < 0.01f;
                Check("SKY-C2-ZENITH (Doha)", ok, $"storm 15:00 horizon #{ColorUtility.ToHtmlStringRGB(hz)} (Doha photo's #{ColorUtility.ToHtmlStringRGB(doha)}, off by {Diff3(hz, doha):0.000}), overhead #{ColorUtility.ToHtmlStringRGB(top)}: lighter {Lum(top.linear) > Lum(hz.linear)}, greyer {Sat(top) < Sat(hz)}; after rain the hour's own zenith");
            }
            {   // C2: the moon through the same air: dim and warm low down, gone in a storm
                var mc = KesarWeather.Hex((KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc()).moon_colour, Color.gray).linear;
                Color high = KesarSky.DiscLight(mc, d.moon_intensity, 50f, V("night_haze"), d), low = KesarSky.DiscLight(mc, d.moon_intensity, 3f, V("night_haze"), d), storm = KesarSky.DiscLight(mc, d.moon_intensity, 50f, V("dust_storm"), d);
                float night = Lum(KesarWeather.SkyAt(23).zenith.linear);
                bool ok = Lum(high) > 4f * night && Lum(low) < Lum(high) && low.r / low.b > high.r / high.b && Lum(storm) < 0.2f * Lum(high) && d.moon_maria > 0f && d.moon_maria < 0.6f;
                Check("SKY-C2-MOON", ok, $"night haze moon at 50 deg {Lum(high):0.00} on a sky of {night:0.000}, at 3 deg {Lum(low):0.00} and warmer; storm {Lum(storm):0.000}; seas {d.moon_maria}");
            }
            {   // C2: the shaders agree with the C# side: one declaration of the globals, the discs drawn, the haze leaves them
                string Read(string path) => System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "";
                string inc = Read("Assets/Shaders/Atmosphere/KesarAtmosphere.hlsl"), sky = Read("Assets/Shaders/World/DustySky.shader"), haze = Read("Assets/Shaders/Atmosphere/RadialAtmosphere.shader");
                int decl = System.Text.RegularExpressions.Regex.Matches(inc + sky + haze, @"float4[^;\n]*_KesarDiscs\b").Count;
                bool ok = decl == 1 && sky.Contains("KesarLimb(") && sky.Contains("KesarMaria(") && sky.Contains("KesarAureoleShape(") && haze.Contains("KesarDiscsMask(") && !sky.Contains("float4 _KesarSunDir");
                Check("SKY-C2-SHADERS", ok, $"_KesarDiscs declared {decl} time(s) (the include only); sky draws limb, seas, aureole: {sky.Contains("KesarLimb(") && sky.Contains("KesarMaria(")}; haze pass keeps the discs: {haze.Contains("KesarDiscsMask(")}");
            }
            {   // C2: what one live frame hands the GPU is the static maths (no second path)
                var go = new GameObject("KesarSky C2 check") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    var light = go.AddComponent<Light>(); light.type = LightType.Directional; var sky = go.AddComponent<KesarSky>(); sky.sun = light;
                    KesarWeather.Pick("heavy_golden_haze", instant: true); sky.Tick(16.0);
                    Color want = SunDisc(16, V("heavy_golden_haze")); var discs = Shader.GetGlobalVector("_KesarDiscs");
                    bool ok = Diff3(sky.SunDiscShown, want) < 1e-3f && Mathf.Abs(discs.x - d.sun_diameter_deg * 0.5f * Mathf.Deg2Rad) < 1e-6f && Mathf.Abs(discs.y - d.moon_diameter_deg * 0.5f * Mathf.Deg2Rad) < 1e-6f
                        && Mathf.Abs(discs.z - KesarSky.Blur(V("heavy_golden_haze"), d) * Mathf.Deg2Rad) < 1e-6f && Lum(sky.AureoleShown) > 0f;
                    Check("SKY-C2-LIVE", ok, $"heavy haze 16:00: disc handed {Lum(sky.SunDiscShown):0.000} = static {Lum(want):0.000}; radii {discs.x * Mathf.Rad2Deg * 2f:0.00}/{discs.y * Mathf.Rad2Deg * 2f:0.00} deg, blur {discs.z * Mathf.Rad2Deg:0.000} deg; aureole {Lum(sky.AureoleShown):0.000}");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); Shader.SetGlobalFloat("_KesarSkyOn", 0f); }
            }
        }

        static float Diff3(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
    }
}
#endif
