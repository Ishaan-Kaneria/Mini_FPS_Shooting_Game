using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kesar's sun, moon, sky, ambient light and haze colour by the hour (workstream B, stage B1; experimental until Ishaan approves
/// player screenshots). The hour comes from <c>KesarClock.Instance.HourOfDay</c> ONLY, read every frame (TIME-001: one clock
/// for every light; never cached, never a second time source). With no clock (scenes without a player) the hour is the
/// fixed afternoon, 16:00. The clock itself stops in the single-player pause (TIME-005), so the sun stops with it.
///
/// One directional light serves the sun by day and the moon by night: it fades to nothing at the horizon, turns round while
/// dark, and comes back as the moon, so it never jumps. It turns in small steps (sun_step_deg) so shadows do not crawl; the
/// shadows lengthen and move with the sun's path (latitude and declination in KesarWeather.json). The weather
/// (<see cref="KesarWeather"/>) diffuses it: a dimmer sun, softer shadows, more ambient, less disc.
/// Every frame it hands the haze (<see cref="AtmosphericVisibility.SetLive"/>) and the sky shader (globals) the same colours,
/// so the far haze and the sky meet in one colour.
/// </summary>
[DefaultExecutionOrder(-600)]
public sealed class KesarSky : MonoBehaviour
{
    [Header("Parts (set by FPSKitKesarSky)")]
    [Tooltip("The one directional light: the sun by day, the moon by night. Empty = KesarWorld's sun or RenderSettings.sun.")] public Light sun;
    [Tooltip("The haze pass that takes this sky's colours. Empty = AtmosphericVisibility.Active.")] public AtmosphericVisibility haze;

    [Header("Tuning")]
    [Tooltip("The hour shown when there is no world clock (scenes without a player): today's fixed afternoon.")] [Range(0f, 24f)] public float fallbackHour = 16f;
    [Tooltip("Sun intensity is faded to nothing between these sun elevations (degrees): it sets gently into the dust.")] public Vector2 sunFadeDeg = new Vector2(-0.5f, 5f);
    [Tooltip("The moon light comes in as the sun goes below these elevations (degrees), after the sun light is gone.")] public Vector2 moonFadeDeg = new Vector2(-1.5f, -9f);
    [Tooltip("How much a fully dusty sky (sun_diffuse 1) dims the sun, softens its shadows and lifts the ambient.")] public Vector3 diffuseEffect = new Vector3(0.6f, 0.7f, 0.35f);

    public static KesarSky Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    static readonly int SkyOn = Shader.PropertyToID("_KesarSkyOn"), GHaze = Shader.PropertyToID("_KesarHaze"), GScatter = Shader.PropertyToID("_KesarScatter"),
        GZenith = Shader.PropertyToID("_KesarZenith"), GSunDir = Shader.PropertyToID("_KesarSunDir"), GSunDisc = Shader.PropertyToID("_KesarSunDisc"),
        GMoonDir = Shader.PropertyToID("_KesarMoonDir"), GMoonCol = Shader.PropertyToID("_KesarMoonCol"), GShape = Shader.PropertyToID("_KesarSkyShape");

    /// <summary>What the last frame showed (tests, the review overlay).</summary>
    public double Hour { get; private set; } = -1;
    public Vector3 SunToward { get; private set; }
    public Vector3 MoonToward { get; private set; }
    /// <summary>The light's forward as last applied (after stepping).</summary>
    public Vector3 LightForward { get; private set; }
    public float SunElevationDeg { get; private set; }
    public bool MoonLit { get; private set; }
    public KesarWeather.State Weather { get; private set; }
    public KesarWeather.SkyLook Look { get; private set; }

    LightShadows _shadowType = LightShadows.Soft;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (!sun) sun = KesarWorld.Instance && KesarWorld.Instance.sun ? KesarWorld.Instance.sun : RenderSettings.sun;
        if (sun && sun.shadows != LightShadows.None) _shadowType = sun.shadows;
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kesarWeather");
        if (i >= 0 && i + 1 < a.Length) KesarWeather.Pick(a[i + 1], instant: true);   // test steps and screenshot rounds
    }

    void OnDisable() { Shader.SetGlobalFloat(SkyOn, 0f); }

    /// <summary>The hour now: the world clock's, or the fixed afternoon. Read every frame, never kept (TIME-001).</summary>
    public double HourNow() { var c = KesarClock.Instance; return c ? c.HourOfDay : fallbackHour; }

    void LateUpdate() => Tick(HourNow());

    /// <summary>Everything for one hour of the clock. Public for the batch checks; the game calls it from LateUpdate.</summary>
    public void Tick(double hour)
    {
        var path = KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc();
        var look = KesarWeather.SkyAt(hour); var w = KesarWeather.Evaluate(hour);
        Hour = hour; Look = look; Weather = w;

        Vector3 toSun = SunDirection(hour, path), toMoon = -toSun;   // a full moon, opposite the sun
        SunToward = toSun; MoonToward = toMoon;
        float sunEl = Mathf.Asin(Mathf.Clamp(toSun.y, -1f, 1f)) * Mathf.Rad2Deg; SunElevationDeg = sunEl;
        float diffuse = Mathf.Clamp01(w.sunDiffuse);

        // ---- the light: sun, or moon once the sun light is gone
        float sunK = Mathf.InverseLerp(sunFadeDeg.x, sunFadeDeg.y, sunEl); sunK = sunK * sunK * (3f - 2f * sunK);
        float moonK = Mathf.InverseLerp(moonFadeDeg.x, moonFadeDeg.y, sunEl); moonK = moonK * moonK * (3f - 2f * moonK);
        bool moon = sunK <= 0f && moonK > 0f; MoonLit = moon;
        Color moonCol = KesarWeather.Hex(path.moon_colour, new Color(0.62f, 0.70f, 0.85f));
        if (sun)
        {
            Vector3 want = moon ? -toMoon : -toSun;
            float step = Mathf.Max(0f, path.sun_step_deg);
            // turn in steps (shadows do not crawl); while it is dark (the swap from sun to moon) turn at once
            bool dark = sunK <= 0f && moonK <= 0f;
            if (step <= 0f || dark || Vector3.Angle(sun.transform.forward, want) >= step) sun.transform.rotation = Quaternion.LookRotation(want, Vector3.up);
            LightForward = sun.transform.forward;
            float intensity = moon ? path.moon_intensity * moonK : look.sunIntensity * sunK * (1f - diffuseEffect.x * diffuse);
            sun.color = moon ? moonCol : look.sun;
            sun.intensity = intensity;
            sun.shadowStrength = Mathf.Clamp01((moon ? path.moon_shadow_strength : look.shadowStrength) * (1f - diffuseEffect.y * diffuse));
            var shadows = intensity > 0.002f ? _shadowType : LightShadows.None;
            if (sun.shadows != shadows) sun.shadows = shadows;
        }

        // ---- ambient (KesarWorld's indoor lift kept: its fields take the hour's colours, so its own update agrees)
        float lift = 1f + diffuseEffect.z * diffuse;
        Color hazeCol = look.haze * w.hazeTint; hazeCol.a = 1f;
        Color sky = Color.Lerp(look.ambSky, hazeCol, 0.25f * diffuse) * lift, eq = Color.Lerp(look.ambEquator, hazeCol, 0.25f * diffuse) * lift, gr = look.ambGround * lift;
        var kw = KesarWorld.Instance; float indoor = 0f;
        if (kw)
        {
            kw.sky = sky; kw.horizon = eq; kw.ground = gr; indoor = kw.Indoor;
            float k = Mathf.Lerp(1f, kw.indoorLift, indoor);
            RenderSettings.ambientSkyColor = sky * k; RenderSettings.ambientEquatorColor = eq * k; RenderSettings.ambientGroundColor = gr * Mathf.Lerp(1f, kw.indoorLift * 1.25f, indoor);
        }
        else { RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = eq; RenderSettings.ambientGroundColor = gr; }
        RenderSettings.reflectionIntensity = look.reflection;

        // ---- sky shader globals and the haze: one colour along every ray
        float sunUp = Mathf.InverseLerp(-3f, 1f, sunEl); float lobe = look.lobe * w.lobeScale * Mathf.Max(0.15f, sunUp);   // the same lobe for the sky and the haze: one colour per ray
        Shader.SetGlobalFloat(SkyOn, 1f);
        Shader.SetGlobalColor(GHaze, hazeCol); Shader.SetGlobalColor(GScatter, look.scatter); Shader.SetGlobalColor(GZenith, Color.Lerp(look.zenith, hazeCol, 0.6f * diffuse));
        Shader.SetGlobalVector(GSunDir, new Vector4(toSun.x, toSun.y, toSun.z, lobe));
        Color disc = look.sun * sunUp * (1f - 0.75f * diffuse); Shader.SetGlobalVector(GSunDisc, new Vector4(disc.linear.r, disc.linear.g, disc.linear.b, 1f - diffuse));
        float moonVis = Mathf.Clamp01(moonK) * Mathf.InverseLerp(-2f, 4f, Mathf.Asin(Mathf.Clamp(toMoon.y, -1f, 1f)) * Mathf.Rad2Deg) * (1f - 0.8f * diffuse);
        Shader.SetGlobalVector(GMoonDir, new Vector4(toMoon.x, toMoon.y, toMoon.z, moonVis)); Shader.SetGlobalColor(GMoonCol, moonCol);
        Shader.SetGlobalVector(GShape, new Vector4(0.85f, look.awayDim, Mathf.Sin(Mathf.Clamp(w.skyReachDeg, 3f, 89f) * Mathf.Deg2Rad), 0f));

        var atm = haze ? haze : AtmosphericVisibility.Active;
        if (atm)
        {
            float lum = look.ambEquator.r * 0.2126f + look.ambEquator.g * 0.7152f + look.ambEquator.b * 0.0722f;
            float silK = Mathf.Clamp(lum / 0.70f, 0.05f, 1.2f);
            atm.SetLive(new AtmosphericVisibility.LiveLook
            {
                haze = hazeCol, scatter = look.scatter, silhouetteLight = new Color(silK, silK, silK, 1f),
                sunDir = toSun, lobe = lobe, awayDim = look.awayDim, sunKeep = 1f - diffuse, indoor = indoor, weather = w,
            });
        }
    }

    // ------------------------------------------------------------------ the sun's path (pure; tested headless)
    /// <summary>Unit vector toward the sun at a clock hour, world axes (x east, y up, z north, turned by north_offset_deg).
    /// Hour angle from solar noon, a fixed latitude and declination: the textbook formula, no time of year.</summary>
    public static Vector3 SunDirection(double hour, KesarWeather.SunPathDoc p)
    {
        double H = (hour - p.solar_noon_h) * 15.0 * Math.PI / 180.0, phi = p.latitude_deg * Math.PI / 180.0, dec = p.declination_deg * Math.PI / 180.0;
        double x = -Math.Cos(dec) * Math.Sin(H);
        double y = Math.Sin(phi) * Math.Sin(dec) + Math.Cos(phi) * Math.Cos(dec) * Math.Cos(H);
        double z = Math.Cos(phi) * Math.Sin(dec) - Math.Sin(phi) * Math.Cos(dec) * Math.Cos(H);
        var v = new Vector3((float)x, (float)y, (float)z).normalized;
        return Quaternion.Euler(0f, p.north_offset_deg, 0f) * v;
    }

    /// <summary>Sun elevation in degrees at an hour.</summary>
    public static float SunElevation(double hour, KesarWeather.SunPathDoc p) => Mathf.Asin(Mathf.Clamp(SunDirection(hour, p).y, -1f, 1f)) * Mathf.Rad2Deg;

    /// <summary>Compass bearing of the sun (degrees clockwise from north).</summary>
    public static float SunAzimuth(double hour, KesarWeather.SunPathDoc p) { var v = SunDirection(hour, p); float a = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; return a < 0 ? a + 360f : a; }
}
