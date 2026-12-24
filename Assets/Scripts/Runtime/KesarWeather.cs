using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kesar's weather presets and the sky's keyframes by hour, from Resources/KesarWeather.json (workstream B, stage B1; all
/// experimental, WORLD-009 r4 is proposed). The one place that says which preset is in use:
/// <list type="bullet">
/// <item><see cref="Pick"/>("dust_storm") from the pause menu or a test step; <see cref="Pick"/>("auto") returns to the
/// hour's own schedule (the default).</item>
/// <item><see cref="Ids"/> / <see cref="DisplayName"/> for a menu list; <see cref="Cycle"/> steps to the next one.</item>
/// <item><c>-kesarWeather &lt;id&gt;</c> on the command line picks one at the start (read by <see cref="KesarSky"/>).</item>
/// <item><c>-kesarLook &lt;id&gt;</c> (development players and the editor only) holds one look of the approval pictures: the
/// clock is stopped at the look's hour through <c>KesarClock.SetHourForReview</c> and its weather picked (<see cref="KesarSky"/>).</item>
/// </list>
/// The hour is never kept here: callers pass <c>KesarClock.Instance.HourOfDay</c> (TIME-001, no second clock). A picked
/// preset blends in over <c>transition_s</c> real seconds (unscaled, so it is seen behind the pause menu).
/// </summary>
public static class KesarWeather
{
    public const string ResourceName = "KesarWeather";
    public const string Auto = "auto";

    // ---------------------------------------------------------------- the file
    [Serializable] public class SunPathDoc { public float latitude_deg = 23.5f, declination_deg = 12f, solar_noon_h = 12.17f, north_offset_deg, sun_step_deg = 0.25f; public string moon_colour = "#9FB2DA"; public float moon_intensity = 0.18f, moon_shadow_strength = 0.45f; }
    [Serializable] public class SkyKeyDoc { public float hour; public string name, haze, scatter, zenith, sun, amb_sky, amb_equator, amb_ground; public float lobe, away_dim, sun_intensity, shadow_strength, reflection, speck_light; }
    [Serializable] public class AutoStepDoc { public float from_h; public string preset; [Tooltip("Hours this step takes to blend in (0 = the schedule's blend_h).")] public float blend_h; }
    [Serializable] public class AutoDoc { public float blend_h = 1f; public AutoStepDoc[] schedule = new AutoStepDoc[0]; }
    /// <summary>One kind of day for the weather calendar (C1): its weight and its own schedule by hour.</summary>
    [Serializable] public class DayTypeDoc { public string id, name; public float weight = 1f, blend_h = 1f; public AutoStepDoc[] schedule = new AutoStepDoc[0]; }
    /// <summary>The weather calendar (C1): which kind of day each game day is, fixed by the day number and the seed, so every
    /// player of a world (and every reload) sees the same weather on the same day with nothing saved.</summary>
    [Serializable] public class CalendarDoc { public int seed = 7319; public string first_day = "normal"; public DayTypeDoc[] days = new DayTypeDoc[0]; }
    [Serializable] public class PresetDoc
    {
        public string id, name, haze_tint = "#FFFFFF";
        public float visibility_m = 175, clear_m = 10, near_per_m = 0.0016f, shape = 2.3f, end_factor = 1.25f;
        public float[] rule_range_m = new float[0];
        public float sky_haze = 0.9f, sky_reach_deg = 40, desaturate = 0.6f, ground_dust = 0.8f, ground_height_m = 5, sun_diffuse = 0.25f, lobe_scale = 1, silhouette = 0.6f;
        public float specks_per_s, puffs_per_s, gust_puffs, wind_mps = 2, wind_dir_deg = 250;
        public float[] gust_every_s = { 20, 50 };
        // C2: the dust between the eye and the sun or moon (optical depth straight up at 550 nm) and how far the dust takes the
        // top of the sky: sky_top_dust 1 = overhead is the dust colour itself, lifted by top_lift and greyed by top_grey (Doha)
        public float sun_veil = 0.5f, sky_top_dust = 0.15f, top_lift, top_grey;
    }
    /// <summary>The sun and moon discs (lane C stage C2, provisional): see the file's discs._about.</summary>
    [Serializable] public class DiscsDoc
    {
        public float sun_diameter_deg = 0.9f, moon_diameter_deg = 0.9f; public string sun_colour = "#FFF6EA";
        public float sun_intensity = 8f, moon_intensity = 1.1f, eye_compress = 0.45f, rayleigh_tau_550 = 0.097f, dust_angstrom = 0.35f, airmass_max = 12f;
        public float limb_darkening = 0.6f, moon_limb_darkening = 0.15f, moon_maria = 0.28f, edge_deg = 0.03f, blur_deg_per_veil = 0.15f, aureole_g = 0.9f, aureole_strength = 0.08f;
    }
    [Serializable] public class DustDoc
    {
        public float speck_box_m = 9, speck_alpha = 0.55f, speck_max = 300, puff_alpha = 0.1f, puff_max = 60, gust_s = 3, gust_wind_scale = 2.2f, low_scale = 0.5f, medium_scale = 0.75f, indoor_fade_s = 0.6f;
        public float[] speck_size_m = { 0.012f, 0.035f }, speck_life_s = { 5, 9 }, puff_ring_m = { 3.5f, 16 }, puff_size_m = { 0.8f, 2.6f }, puff_life_s = { 5, 9 };
        // dust raised by the driven car (C1): puffs per metre driven at the rear wheels, from this speed up, scaled by the weather's ground_dust
        public float car_puffs_per_m = 0.5f, car_min_mps = 3f, car_full_mps = 8f, car_puff_max = 40f, car_alpha = 0.12f, car_rise_mps = 0.35f;
        public float[] car_size_m = { 0.6f, 1.8f }, car_life_s = { 2f, 4f };
    }
    /// <summary>One look for the approval pictures (B2): an hour of the one clock and a weather, held while the tour runs.</summary>
    [Serializable] public class LookDoc { public string id, name, weather = Auto; public float hour = 16f; }
    /// <summary>The approval pictures (B2): the eight places (tour spot names) and the looks; <c>his_set</c> is the five he asked for.</summary>
    [Serializable] public class LooksDoc { public string[] places = new string[0], his_set = new string[0]; public LookDoc[] looks = new LookDoc[0]; }
    // ---- night lighting (B4, provisional; no lamp model exists or is approved: nothing reads these to place a light yet)
    [Serializable] public class LampColourDoc { public string id, name; public float kelvin = 2000f; }
    [Serializable] public class LampClassDoc { public string cls, fitting = "pole", sides = "one"; public float height_m = 7f, spacing_m = 30f, pool_radius_m = 10f, intensity = 2f; }
    [Serializable] public class KeepClearDoc { public string why; public float x, z, r = 6f; }
    [Serializable]
    public class NightLightsDoc
    {
        public string status = "provisional", colour_choice = "";
        public int[] real_lights = { 0, 12, 24 }, shadowed = { 0, 0, 0 };
        public float[] real_within_m = { 0f, 45f, 70f }, switch_delay_s = { 0f, 8f };
        public LampColourDoc[] colours = new LampColourDoc[0];
        public LampClassDoc[] classes = new LampClassDoc[0];
        public float on_h = 18.5f, off_h = 6f;
        public float head_glow = 3f, glow_card_from_m = 30f, glow_card_size_m = 1.2f, glow_card_alpha = 0.35f, low_pool_quad_alpha = 0.25f;
        public float door_clear_m = 2f, zebra_clear_m = 4f, mouth_clear_m = 2f, lamp_gap_m = 3f, bay_clear_m = 6f;
        public KeepClearDoc[] keep_clear = new KeepClearDoc[0];
    }
    [Serializable] public class Doc { public string status, rule; public NightLightsDoc night_lights = new NightLightsDoc(); public SunPathDoc sun_path = new SunPathDoc(); public SkyKeyDoc[] sky = new SkyKeyDoc[0]; public AutoDoc auto = new AutoDoc(); public CalendarDoc calendar = new CalendarDoc(); public float transition_s = 6f; public PresetDoc[] presets = new PresetDoc[0]; public DustDoc dust = new DustDoc(); public LooksDoc looks = new LooksDoc(); public DiscsDoc discs = new DiscsDoc(); }

    /// <summary>One preset's numbers, blended: what the haze, the sky and the dust read (no colours of the hour).</summary>
    [Serializable]
    public struct State
    {
        public float visibilityM, clearM, nearPerM, shape, endFactor, skyHaze, skyReachDeg, desaturate, groundDust, groundHeightM, sunDiffuse, lobeScale, silhouette;
        public float specksPerS, puffsPerS, gustMinS, gustMaxS, gustPuffs, windMps, windDirDeg;
        public float sunVeil, skyTopDust, topLift, topGrey;   // C2
        public Color hazeTint;

        public static State Lerp(State a, State b, float t)
        {
            float L(float x, float y) => x + (y - x) * t;
            return new State
            {
                // visibility blends in log space, so 45 m -> 320 m does not spend most of the blend near 300 m
                visibilityM = Mathf.Exp(L(Mathf.Log(Mathf.Max(1f, a.visibilityM)), Mathf.Log(Mathf.Max(1f, b.visibilityM)))),
                clearM = L(a.clearM, b.clearM), nearPerM = L(a.nearPerM, b.nearPerM), shape = L(a.shape, b.shape), endFactor = L(a.endFactor, b.endFactor),
                skyHaze = L(a.skyHaze, b.skyHaze), skyReachDeg = L(a.skyReachDeg, b.skyReachDeg), desaturate = L(a.desaturate, b.desaturate),
                groundDust = L(a.groundDust, b.groundDust), groundHeightM = L(a.groundHeightM, b.groundHeightM), sunDiffuse = L(a.sunDiffuse, b.sunDiffuse),
                lobeScale = L(a.lobeScale, b.lobeScale), silhouette = L(a.silhouette, b.silhouette), specksPerS = L(a.specksPerS, b.specksPerS), puffsPerS = L(a.puffsPerS, b.puffsPerS),
                gustMinS = L(a.gustMinS, b.gustMinS), gustMaxS = L(a.gustMaxS, b.gustMaxS), gustPuffs = L(a.gustPuffs, b.gustPuffs), windMps = L(a.windMps, b.windMps),
                windDirDeg = a.windDirDeg + Mathf.DeltaAngle(a.windDirDeg, b.windDirDeg) * t, hazeTint = Color.Lerp(a.hazeTint, b.hazeTint, t),
                // the veil blends in log space too: the disc goes as exp(-veil), so 6 -> 0.55 must not hide the sun for most of the blend
                sunVeil = Mathf.Exp(L(Mathf.Log(Mathf.Max(0.01f, a.sunVeil)), Mathf.Log(Mathf.Max(0.01f, b.sunVeil)))),
                skyTopDust = L(a.skyTopDust, b.skyTopDust), topLift = L(a.topLift, b.topLift), topGrey = L(a.topGrey, b.topGrey),
            };
        }
    }

    static Doc _doc;
    static string _selected = Auto;
    static State _from, _last; static bool _hasLast; static float _blendStart = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { _doc = null; _selected = Auto; _hasLast = false; _blendStart = -1f; _from = default; _last = default; Changed = null; }

    /// <summary>Raised after <see cref="Pick"/> with the new id ("auto" included).</summary>
    public static event Action<string> Changed;

    public static Doc Data => _doc ??= Load();

    static Doc Load()
    {
        var t = Resources.Load<TextAsset>(ResourceName);
        if (!t) { Debug.LogWarning($"[KesarWeather] Resources/{ResourceName}.json is missing: built-in afternoon only"); return Fallback(); }
        try { return Parse(t.text); }
        catch (Exception e) { Debug.LogWarning($"[KesarWeather] {ResourceName}.json unreadable ({e.Message}): built-in afternoon only"); return Fallback(); }
    }

    public static Doc Parse(string json)
    {
        var d = JsonUtility.FromJson<Doc>(json) ?? throw new FormatException("empty");
        if (d.presets == null || d.presets.Length == 0) throw new FormatException("no presets");
        if (d.sky == null || d.sky.Length == 0) throw new FormatException("no sky keys");
        Array.Sort(d.sky, (a, b) => a.hour.CompareTo(b.hour));
        return d;
    }

    static Doc Fallback() => new Doc
    {
        presets = new[] { new PresetDoc { id = "dusty_afternoon", name = "Normal dusty afternoon" } },
        sky = new[] { new SkyKeyDoc { hour = 16, name = "golden afternoon", haze = "#CEB692", scatter = "#FFD696", zenith = "#AAA08C", sun = "#FFE3B8", amb_sky = "#C2BFBA", amb_equator = "#BFAD91", amb_ground = "#7D6B57", lobe = 0.4f, away_dim = 0.14f, sun_intensity = 1.55f, shadow_strength = 0.92f, reflection = 0.7f, speck_light = 0.95f } },
    };

    /// <summary>Forget the parsed file (tests that swap it).</summary>
    public static void Reload() { _doc = null; _hasLast = false; }

    // ---------------------------------------------------------------- the menu's API
    /// <summary>The preset ids in file order, with "auto" first.</summary>
    public static string[] Ids { get { var p = Data.presets; var r = new string[p.Length + 1]; r[0] = Auto; for (int i = 0; i < p.Length; i++) r[i + 1] = p[i].id; return r; } }
    public static string DisplayName(string id) { if (id == Auto) return "By the hour"; var p = Find(id); return p != null ? p.name : id; }
    /// <summary>"auto" or a preset id.</summary>
    public static string Selected => _selected;

    /// <summary>The one call: pick a preset by id ("auto" = follow the hour). Unknown ids are refused (false). It blends in
    /// over the file's transition_s unless <paramref name="instant"/> (test steps and screenshots).</summary>
    public static bool Pick(string id, bool instant = false)
    {
        if (string.IsNullOrEmpty(id)) return false;
        id = id.Trim().ToLowerInvariant();
        if (id != Auto && Find(id) == null) { Debug.LogWarning($"[KesarWeather] no preset '{id}' (have: {string.Join(", ", Ids)})"); return false; }
        if (_hasLast && !instant) { _from = _last; _blendStart = Now; } else _blendStart = -1f;
        _selected = id;
        Debug.Log($"[KesarWeather] {DisplayName(id)} ({id}){(instant ? ", at once" : "")} — experimental (WORLD-009 proposed)");
        Changed?.Invoke(id);
        return true;
    }

    /// <summary>Steps to the next id (auto, then each preset) and returns its display name.</summary>
    public static string Cycle() { var ids = Ids; int i = Array.IndexOf(ids, _selected); Pick(ids[(i + 1) % ids.Length]); return DisplayName(_selected); }

    static float Now => Time.unscaledTime;

    public static PresetDoc Find(string id) { foreach (var p in Data.presets) if (p.id == id) return p; return null; }

    /// <summary>A look of the approval pictures by id (B2), or null.</summary>
    public static LookDoc FindLook(string id)
    {
        var l = Data.looks?.looks; if (l == null || string.IsNullOrEmpty(id)) return null; id = id.Trim().ToLowerInvariant();
        foreach (var x in l) if (x.id == id) return x; return null;
    }

    // ---------------------------------------------------------------- evaluation
    public static State FromPreset(PresetDoc p) => new State
    {
        visibilityM = p.visibility_m, clearM = p.clear_m, nearPerM = p.near_per_m, shape = p.shape, endFactor = p.end_factor, skyHaze = p.sky_haze, skyReachDeg = p.sky_reach_deg,
        desaturate = p.desaturate, groundDust = p.ground_dust, groundHeightM = p.ground_height_m, sunDiffuse = p.sun_diffuse, lobeScale = p.lobe_scale, silhouette = p.silhouette,
        specksPerS = p.specks_per_s, puffsPerS = p.puffs_per_s, gustMinS = p.gust_every_s != null && p.gust_every_s.Length > 0 ? p.gust_every_s[0] : 30, gustMaxS = p.gust_every_s != null && p.gust_every_s.Length > 1 ? p.gust_every_s[1] : 60,
        gustPuffs = p.gust_puffs, windMps = p.wind_mps, windDirDeg = p.wind_dir_deg, hazeTint = Hex(p.haze_tint, Color.white),
        sunVeil = p.sun_veil, skyTopDust = p.sky_top_dust, topLift = p.top_lift, topGrey = p.top_grey,
    };

    /// <summary>A preset's state by id, or the first preset.</summary>
    public static State PresetState(string id) => FromPreset(Find(id) ?? Data.presets[0]);

    /// <summary>The hour's own weather on day 1 (a normal day): kept for callers without a day.</summary>
    public static State AutoState(double hour) => AutoState(1, hour);

    /// <summary>The kind of day a game day is (C1): day 1 is always <c>first_day</c>; later days are drawn from the calendar's
    /// weights by a hash of the seed and the day number (deterministic: no state, nothing saved, the same for every player).
    /// Null when the file has no calendar (then the old single "auto" schedule is used).</summary>
    public static DayTypeDoc DayType(int day)
    {
        var c = Data.calendar; if (c == null || c.days == null || c.days.Length == 0) return null;
        if (day <= 1) foreach (var t in c.days) if (t.id == c.first_day) return t;
        float total = 0f; foreach (var t in c.days) total += Mathf.Max(0f, t.weight);
        if (total <= 0f) return c.days[0];
        uint h = 2166136261u; unchecked { foreach (int v in new[] { c.seed, day, c.seed ^ 0x5bd1e995 }) for (int b = 0; b < 4; b++) { h ^= (uint)((v >> (8 * b)) & 0xff); h *= 16777619u; } }
        float u = (h % 1000003u) / 1000003f * total, acc = 0f;
        foreach (var t in c.days) { acc += Mathf.Max(0f, t.weight); if (u < acc) return t; }
        return c.days[c.days.Length - 1];
    }

    /// <summary>The weather of a game day and hour by itself (no pick): the day type's schedule, each step blended in over its
    /// own hours from its start; before a day's first step the previous day's last step holds, so midnight never jumps when
    /// every day type ends on the same night preset (checked by VerifyKesarSky CALENDAR-SMOOTH).</summary>
    public static State AutoState(int day, double hour)
    {
        var t = DayType(day); var s = t != null ? t.schedule : Data.auto?.schedule; float defBlend = t != null ? t.blend_h : Data.auto?.blend_h ?? 1f;
        if (s == null || s.Length == 0) return FromPreset(Data.presets[0]);
        float h = Wrap((float)hour); int cur = -1;
        for (int i = 0; i < s.Length; i++) if (h >= s[i].from_h) cur = i;
        AutoStepDoc step, prev; float since;
        if (cur < 0)
        {   // before today's first step: yesterday's last step (and its own blend, if still under way)
            var y = t != null ? DayType(day - 1)?.schedule ?? s : s; step = y[y.Length - 1]; prev = y.Length > 1 ? y[y.Length - 2] : step; since = h + 24f - step.from_h;
        }
        else { step = s[cur]; since = h - step.from_h; if (cur > 0) prev = s[cur - 1]; else { var y = t != null ? DayType(day - 1)?.schedule ?? s : s; prev = y[y.Length - 1]; } }
        float blend = Mathf.Max(0.01f, step.blend_h > 0f ? step.blend_h : defBlend);
        var a = PresetState(prev.preset); var b = PresetState(step.preset);
        return since >= blend ? b : State.Lerp(a, b, Smooth(since / blend));
    }

    /// <summary>The weather now, for this hour of the clock (pass KesarClock.Instance.HourOfDay and DayNumber): the selection,
    /// blended from the last state over the transition after a pick.</summary>
    public static State Evaluate(double hour, int day = 1)
    {
        var target = _selected == Auto ? AutoState(day, hour) : PresetState(_selected);
        if (_blendStart >= 0f)
        {
            float k = (Now - _blendStart) / Mathf.Max(0.01f, Data.transition_s);
            if (k >= 1f) _blendStart = -1f; else target = State.Lerp(_from, target, Smooth(k));
        }
        _last = target; _hasLast = true;
        return target;
    }

    // ---------------------------------------------------------------- the sky of the hour
    /// <summary>What the sky shows at an hour: its colours and light (from SkyAt).</summary>
    public struct SkyLook
    {
        public Color haze, scatter, zenith, sun, ambSky, ambEquator, ambGround;
        public float lobe, awayDim, sunIntensity, shadowStrength, reflection, speckLight;
    }

    /// <summary>The sky's colours and light at an hour, through the file's keyframes (wrapping at midnight). C1: a monotone
    /// cubic (Fritsch-Butland) per channel, so dawn and dusk blend through each key without the pause an eased step gives
    /// there, and never overshoot past a key (no colour brighter or bluer than both its neighbours).</summary>
    public static SkyLook SkyAt(double hour)
    {
        var k = Data.sky; int n = k.Length; float h = Wrap((float)hour);
        if (n == 1) return Look(k[0]);
        int b = 0; while (b < n && k[b].hour <= h) b++;
        int a = (b - 1 + n) % n; b %= n;
        // key hours unwrapped round the segment: a-1, a, b, b+1
        float ha = k[a].hour, hb = k[b].hour; if (hb <= ha) hb += 24f; float x = h < ha ? h + 24f : h;
        int am = (a - 1 + n) % n, bp = (b + 1) % n;
        float hm = k[am].hour; if (hm >= ha) hm -= 24f; float hp = k[bp].hour; while (hp <= hb) hp += 24f;
        float t = (x - ha) / Mathf.Max(1e-4f, hb - ha);
        SkyKeyDoc M = k[am], A = k[a], B = k[b], P = k[bp];
        float F(float vm, float va, float vb, float vp) => Hermite(t, hb - ha, va, vb, Slope(vm, va, vb, ha - hm, hb - ha), Slope(va, vb, vp, hb - ha, hp - hb));
        Color C(string m, string x0, string x1, string p) { Color cm = Hex(m, Color.gray), ca = Hex(x0, Color.gray), cb = Hex(x1, Color.gray), cp = Hex(p, Color.gray); return new Color(Mathf.Clamp01(F(cm.r, ca.r, cb.r, cp.r)), Mathf.Clamp01(F(cm.g, ca.g, cb.g, cp.g)), Mathf.Clamp01(F(cm.b, ca.b, cb.b, cp.b)), 1f); }
        return new SkyLook
        {
            haze = C(M.haze, A.haze, B.haze, P.haze), scatter = C(M.scatter, A.scatter, B.scatter, P.scatter), zenith = C(M.zenith, A.zenith, B.zenith, P.zenith), sun = C(M.sun, A.sun, B.sun, P.sun),
            ambSky = C(M.amb_sky, A.amb_sky, B.amb_sky, P.amb_sky), ambEquator = C(M.amb_equator, A.amb_equator, B.amb_equator, P.amb_equator), ambGround = C(M.amb_ground, A.amb_ground, B.amb_ground, P.amb_ground),
            lobe = Mathf.Max(0f, F(M.lobe, A.lobe, B.lobe, P.lobe)), awayDim = Mathf.Max(0f, F(M.away_dim, A.away_dim, B.away_dim, P.away_dim)), sunIntensity = Mathf.Max(0f, F(M.sun_intensity, A.sun_intensity, B.sun_intensity, P.sun_intensity)),
            shadowStrength = Mathf.Clamp01(F(M.shadow_strength, A.shadow_strength, B.shadow_strength, P.shadow_strength)), reflection = Mathf.Max(0f, F(M.reflection, A.reflection, B.reflection, P.reflection)), speckLight = Mathf.Max(0f, F(M.speck_light, A.speck_light, B.speck_light, P.speck_light)),
        };
    }

    static SkyLook Look(SkyKeyDoc A) => new SkyLook
    {
        haze = Hex(A.haze, Color.gray), scatter = Hex(A.scatter, Color.gray), zenith = Hex(A.zenith, Color.gray), sun = Hex(A.sun, Color.gray), ambSky = Hex(A.amb_sky, Color.gray), ambEquator = Hex(A.amb_equator, Color.gray), ambGround = Hex(A.amb_ground, Color.gray),
        lobe = A.lobe, awayDim = A.away_dim, sunIntensity = A.sun_intensity, shadowStrength = A.shadow_strength, reflection = A.reflection, speckLight = A.speck_light,
    };

    /// <summary>The monotone slope at a key between two intervals (Fritsch-Butland): 0 at a peak or a dip, so nothing overshoots.</summary>
    public static float Slope(float vPrev, float v, float vNext, float hPrev, float hNext)
    {
        float d0 = (v - vPrev) / Mathf.Max(1e-4f, hPrev), d1 = (vNext - v) / Mathf.Max(1e-4f, hNext);
        if (d0 * d1 <= 0f) return 0f;
        return 3f * (hPrev + hNext) / ((2f * hNext + hPrev) / d0 + (hNext + 2f * hPrev) / d1);
    }

    /// <summary>Cubic Hermite between two values over an interval of length <paramref name="len"/>, at fraction t.</summary>
    public static float Hermite(float t, float len, float v0, float v1, float m0, float m1)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * v0 + (t3 - 2f * t2 + t) * len * m0 + (-2f * t3 + 3f * t2) * v1 + (t3 - t2) * len * m1;
    }

    // ---------------------------------------------------------------- night lights (B4, provisional)
    public static NightLightsDoc NightLights => Data.night_lights ?? new NightLightsDoc();

    /// <summary>Real (per-pixel) lights allowed near the eye on a tier (Low: none; its Forward renderer takes 4 lights per object).</summary>
    public static int RealLights(GameSettings.Quality tier) { var a = NightLights.real_lights; int i = (int)tier; return a != null && i >= 0 && i < a.Length ? Mathf.Max(0, a[i]) : 0; }
    public static float RealLightsWithinM(GameSettings.Quality tier) { var a = NightLights.real_within_m; int i = (int)tier; return a != null && i >= 0 && i < a.Length ? Mathf.Max(0f, a[i]) : 0f; }
    public static LampClassDoc LampClass(string cls) { foreach (var c in NightLights.classes ?? new LampClassDoc[0]) if (c.cls == cls) return c; return null; }
    public static LampColourDoc LampColourOption(string id) { foreach (var c in NightLights.colours ?? new LampColourDoc[0]) if (c.id == id) return c; return null; }

    /// <summary>A lamp colour option's light colour from its temperature (Unity's black-body curve), or warm white if unknown.</summary>
    public static Color LampColour(string id) { var c = LampColourOption(id); return c != null ? Mathf.CorrelatedColorTemperatureToRGB(Mathf.Clamp(c.kelvin, 1000f, 20000f)) : new Color(1f, 0.8f, 0.6f); }

    /// <summary>A lamp's own switching delay in real seconds, fixed by its id (the same lamp always switches the same moment
    /// after the hour), so the street does not light all at once.</summary>
    public static float LampDelayS(string lampId)
    {
        uint h = 2166136261u; foreach (char ch in lampId ?? "") { h ^= ch; h *= 16777619u; }
        var r = NightLights.switch_delay_s; float lo = r != null && r.Length > 0 ? r[0] : 0f, hi = r != null && r.Length > 1 ? r[1] : lo;
        return Mathf.Lerp(lo, hi, (h % 10000u) / 9999f);
    }

    /// <summary>Is the lamp lit at this hour of the world clock (pass KesarClock.Instance.HourOfDay and its DayMinutes; TIME-001):
    /// on from on_h to off_h across midnight, each lamp its own delay later.</summary>
    public static bool LampOn(double hour, string lampId, double dayMinutes)
    {
        var n = NightLights; double delayH = LampDelayS(lampId) / (Math.Max(1.0, dayMinutes) * 60.0) * 24.0;
        double h = ((hour - delayH) % 24.0 + 24.0) % 24.0, on = n.on_h, off = n.off_h;
        return on > off ? h >= on || h < off : h >= on && h < off;
    }

    // ---------------------------------------------------------------- helpers
    public static float Wrap(float h) { h %= 24f; return h < 0 ? h + 24f : h; }
    public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    public static Color Hex(string s, Color fallback) => !string.IsNullOrEmpty(s) && ColorUtility.TryParseHtmlString(s, out var c) ? c : fallback;
    public static DustDoc Dust => Data.dust ?? new DustDoc();
}
