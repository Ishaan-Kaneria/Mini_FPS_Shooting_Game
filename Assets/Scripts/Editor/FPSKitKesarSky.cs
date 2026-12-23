#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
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
}
#endif
