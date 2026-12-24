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
        GMoonDir = Shader.PropertyToID("_KesarMoonDir"), GMoonCol = Shader.PropertyToID("_KesarMoonCol"), GShape = Shader.PropertyToID("_KesarSkyShape"),
        GDiscs = Shader.PropertyToID("_KesarDiscs"), GDiscLook = Shader.PropertyToID("_KesarDiscLook"), GAureole = Shader.PropertyToID("_KesarAureole");   // C2

    /// <summary>What the last frame showed (tests, the review overlay).</summary>
    public double Hour { get; private set; } = -1;
    /// <summary>The game day of the last frame (the weather calendar's).</summary>
    public int Day { get; private set; } = 1;
    public Vector3 SunToward { get; private set; }
    public Vector3 MoonToward { get; private set; }
    /// <summary>The light's forward as last applied (after stepping).</summary>
    public Vector3 LightForward { get; private set; }
    public float SunElevationDeg { get; private set; }
    public bool MoonLit { get; private set; }
    /// <summary>C2: the linear colours handed to the sky this frame (disc peaks after air and dust; aureole peak; overhead).</summary>
    public Color SunDiscShown { get; private set; }
    public Color MoonDiscShown { get; private set; }
    public Color AureoleShown { get; private set; }
    public Color ZenithShown { get; private set; }
    public KesarWeather.State Weather { get; private set; }
    public KesarWeather.SkyLook Look { get; private set; }

    LightShadows _shadowType = LightShadows.Soft;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (!sun) sun = KesarWorld.Instance && KesarWorld.Instance.sun ? KesarWorld.Instance.sun : RenderSettings.sun;
        if (sun && sun.shadows != LightShadows.None) _shadowType = sun.shadows;
        var a = Environment.GetCommandLineArgs();
        int l = Array.IndexOf(a, "-kesarLook"); if (l >= 0 && l + 1 < a.Length) StartLook(a[l + 1], a);
        int dd = Array.IndexOf(a, "-kesarDayDemo");
        if (dd >= 0) StartDayDemo(dd + 1 < a.Length && double.TryParse(a[dd + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var secs) ? secs : 120.0);
        int i = Array.IndexOf(a, "-kesarWeather");
        if (i >= 0 && i + 1 < a.Length) KesarWeather.Pick(a[i + 1], instant: true);   // test steps and screenshot rounds
    }

    // ------------------------------------------------------------------ the approval pictures (B2): one look held for a tour
    /// <summary>The look held for the approval pictures (null in a normal game).</summary>
    public KesarWeather.LookDoc HeldLook { get; private set; }
    bool _lookRefused; int _lookFps;

    [Serializable] sealed class Cameras { public string look; public KesarTour.Spot[] spots = new KesarTour.Spot[0]; }

    /// <summary><c>-kesarLook id</c>: hold that look's hour and weather for the whole run, so every place of the tour is shot in it.
    /// The hour is the world clock's own (TIME-001: <c>KesarClock.SetHourForReview</c>, stopped), never a second time here;
    /// a release player refuses it and says so. With <c>-kesarTour dir</c> it also writes dir/cameras.json: the eight places'
    /// cameras, so another player (the M0 build) can be shot from identical cameras with <c>-kesarSpots</c>.</summary>
    void StartLook(string id, string[] args)
    {
        var look = KesarWeather.FindLook(id);
        if (look == null) { Debug.LogError($"[KesarSky] FAIL look: no look '{id}' in {KesarWeather.ResourceName}.json"); return; }
        HeldLook = look; KesarWeather.Pick(look.weather, instant: true);
        // the thermal cap for picture runs on his laptop: the tour itself uncaps the frame rate, so a held look keeps the play cap
        // (WorldSettings kesar.pc_fps, 30) unless -kesarFps says otherwise. vsync stays off: with it on Unity ignores the cap.
        int f = Array.IndexOf(args, "-kesarFps"); _lookFps = f >= 0 && f + 1 < args.Length && int.TryParse(args[f + 1], out var fps) && fps > 0 ? fps : SafeFps();
        Debug.Log($"[KesarSky] look {look.id} ({look.name}): {look.hour:0.00} h on the world clock, weather {look.weather}, frame cap {_lookFps} fps (experimental, WORLD-009 proposed)");
        int t = Array.IndexOf(args, "-kesarTour"); var tour = FindAnyObjectByType<KesarTour>();
        if (t < 0 || t + 1 >= args.Length || !tour) return;
        try
        {
            var want = KesarWeather.Data.looks?.places ?? new string[0];
            var cams = new Cameras { look = look.id, spots = Array.FindAll(tour.spots, s => Array.IndexOf(want, s.name) >= 0) };
            System.IO.Directory.CreateDirectory(args[t + 1]); System.IO.File.WriteAllText(System.IO.Path.Combine(args[t + 1], "cameras.json"), JsonUtility.ToJson(cams, true));
            var missing = Array.FindAll(want, n => Array.FindIndex(cams.spots, s => s.name == n) < 0);
            if (missing.Length > 0) Debug.LogWarning($"[KesarSky] look {look.id}: the scene has no tour spot for {string.Join(", ", missing)} (rebuild the Kesar scene with LookPlaces)");
        }
        catch (Exception e) { Debug.LogWarning("[KesarSky] cameras.json not written: " + e.Message); }
    }

    // ------------------------------------------------------------------ "a day in 2 minutes" (B4): development players only
    double _demoSeconds = -1, _demoFrom, _demoStart;

    /// <summary><c>-kesarDayDemo [seconds]</c> (default 120): the world clock runs one whole day in that many real seconds, from
    /// the hour it had at the start, for his accelerated day-and-night demonstration. It drives the one clock through
    /// <c>KesarClock.SetHourForReview</c> (TIME-001: no second clock), which a release player refuses; then this says so and
    /// the clock keeps its own pace. Not with <c>-kesarLook</c> (a held look wins). Use a throwaway KESAR_HOME: the clock is
    /// saved as it is.</summary>
    void StartDayDemo(double seconds)
    {
        if (HeldLook != null) { Debug.LogWarning("[KesarSky] -kesarDayDemo ignored: a look is held (-kesarLook)"); return; }
        if (!(seconds >= 10.0 && seconds <= 3600.0)) { Debug.LogError($"[KesarSky] FAIL day demo: {seconds} s is outside 10-3600 s"); return; }
        _demoSeconds = seconds; _demoStart = -1;
        Debug.Log($"[KesarSky] day demo: one day in {seconds:0} real seconds (development players only; experimental)");
    }

    /// <summary>The demo's hour after <paramref name="elapsedS"/> real seconds (pure; tested headless).</summary>
    public static double DayDemoHour(double fromHour, double elapsedS, double daySeconds) => daySeconds > 0 ? (((fromHour + Math.Max(0, elapsedS) / daySeconds * 24.0) % 24.0) + 24.0) % 24.0 : fromHour;

    /// <summary>One step of the demo on the clock: stopped (so its own pace does not add), set to the demo's hour. False when the
    /// clock refuses (a release player) or the length is not positive.</summary>
    public static bool DayDemoStep(KesarClock clock, double fromHour, double elapsedS, double daySeconds)
    {
        if (!clock || !(daySeconds > 0)) return false;
        clock.Running = false; return clock.SetHourForReview(DayDemoHour(fromHour, elapsedS, daySeconds));
    }

    static int SafeFps() { try { return Mathf.Max(1, WorldSettings.Kesar.pc_fps); } catch (Exception) { return 30; } }

    /// <summary>Keeps the world clock stopped at the look's hour (public for the batch checks). False when the clock refuses
    /// (a release player) or there is no clock.</summary>
    public static bool HoldLook(KesarClock clock, KesarWeather.LookDoc look)
    {
        if (!clock || look == null) return false;
        clock.Running = false;
        double want = ((look.hour % 24.0) + 24.0) % 24.0, now = clock.HourOfDay;
        double off = Math.Abs(now - want); off = Math.Min(off, 24.0 - off);
        return off < 1e-4 || clock.SetHourForReview(want);
    }

    void OnDisable() { Shader.SetGlobalFloat(SkyOn, 0f); }

    /// <summary>The hour now: the world clock's, or the fixed afternoon. Read every frame, never kept (TIME-001).</summary>
    public double HourNow() { var c = KesarClock.Instance; return c ? c.HourOfDay : fallbackHour; }

    void LateUpdate()
    {
        if (HeldLook != null && !HoldLook(KesarClock.Instance, HeldLook) && !_lookRefused && KesarClock.Instance)
        { _lookRefused = true; Debug.LogError($"[KesarSky] FAIL look {HeldLook.id}: the clock refused the review hour (a release player); the pictures show the clock's own hour"); }
        if (_demoSeconds > 0 && KesarClock.Instance)
        {
            var c = KesarClock.Instance; double now = Time.realtimeSinceStartupAsDouble;
            if (_demoStart < 0) { _demoStart = now; _demoFrom = c.HourOfDay; }
            if (!DayDemoStep(c, _demoFrom, now - _demoStart, _demoSeconds)) { Debug.LogError("[KesarSky] FAIL day demo: the clock refused the review hour (a release player); the clock keeps its own pace"); _demoSeconds = -1; c.Running = true; }
        }
        if (HeldLook != null && _lookFps > 0) { if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0; if (Application.targetFrameRate != _lookFps) Application.targetFrameRate = _lookFps; }
        Tick(HourNow(), DayNow());
    }

    /// <summary>The world clock's day number (1 with no clock): the weather calendar's day (C1). Read every frame, never kept.</summary>
    public int DayNow() { var c = KesarClock.Instance; return c ? c.DayNumber : 1; }

    /// <summary>Everything for one hour of the clock. Public for the batch checks; the game calls it from LateUpdate.</summary>
    public void Tick(double hour, int day = 1)
    {
        var path = KesarWeather.Data.sun_path ?? new KesarWeather.SunPathDoc();
        var look = KesarWeather.SkyAt(hour); var w = KesarWeather.Evaluate(hour, day); Day = day;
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
        Shader.SetGlobalColor(GHaze, hazeCol); Shader.SetGlobalColor(GScatter, look.scatter); var zen = Zenith(look.zenith, hazeCol, w); ZenithShown = zen.linear; Shader.SetGlobalColor(GZenith, zen);
        Shader.SetGlobalVector(GSunDir, new Vector4(toSun.x, toSun.y, toSun.z, lobe));
        // C2: each disc is its light after the air and the dust on its way to the eye (DiscLight); the dust blurs and spreads it
        var dd = KesarWeather.Data.discs ?? new KesarWeather.DiscsDoc();
        float veil = Mathf.Max(0f, w.sunVeil), moonEl = -sunEl;
        Color sunTop = KesarWeather.Hex(dd.sun_colour, new Color(1f, 0.965f, 0.92f)).linear;
        Color disc = DiscLight(sunTop, dd.sun_intensity, sunEl, veil, dd) * Mathf.InverseLerp(-2f, 0.5f, sunEl);
        SunDiscShown = disc; Shader.SetGlobalVector(GSunDisc, new Vector4(disc.r, disc.g, disc.b, 1f - diffuse));
        Color aure = Aureole(sunTop, dd.sun_intensity, sunEl, veil, dd) * Mathf.InverseLerp(-3f, 0.5f, sunEl); AureoleShown = aure;
        Shader.SetGlobalVector(GAureole, new Vector4(aure.r, aure.g, aure.b, Mathf.Clamp(dd.aureole_g, 0f, 0.98f)));
        float moonVis = Mathf.Clamp01(moonK) * Mathf.InverseLerp(-2f, 4f, moonEl);
        Color moonDisc = DiscLight(moonCol.linear, dd.moon_intensity, moonEl, veil, dd); MoonDiscShown = moonDisc * moonVis;
        Shader.SetGlobalVector(GMoonDir, new Vector4(toMoon.x, toMoon.y, toMoon.z, moonVis)); Shader.SetGlobalVector(GMoonCol, new Vector4(moonDisc.r, moonDisc.g, moonDisc.b, 1f));
        float blur = Blur(veil, dd) * Mathf.Deg2Rad;
        Shader.SetGlobalVector(GDiscs, new Vector4(dd.sun_diameter_deg * 0.5f * Mathf.Deg2Rad, dd.moon_diameter_deg * 0.5f * Mathf.Deg2Rad, blur, blur));
        Shader.SetGlobalVector(GDiscLook, new Vector4(Mathf.Clamp01(dd.limb_darkening), Mathf.Clamp01(dd.moon_limb_darkening), Mathf.Clamp01(dd.moon_maria), 0f));
        Shader.SetGlobalVector(GShape, new Vector4(0.85f, look.awayDim, Mathf.Sin(Mathf.Clamp(w.skyReachDeg, 3f, 89f) * Mathf.Deg2Rad), 0f));

        var atm = haze ? haze : AtmosphericVisibility.Active;
        if (atm)
        {
            float lum = look.ambEquator.r * 0.2126f + look.ambEquator.g * 0.7152f + look.ambEquator.b * 0.0722f;
            float silK = Mathf.Clamp(lum / 0.70f, 0.05f, 1.2f);
            atm.SetLive(new AtmosphericVisibility.LiveLook
            {
                haze = hazeCol, scatter = look.scatter, silhouetteLight = new Color(silK, silK, silK, 1f),
                sunDir = toSun, lobe = lobe, awayDim = look.awayDim, sunKeep = 1f,   // C2: the disc colour already carries the dust indoor = indoor, weather = w,
            });
        }
    }

    // ------------------------------------------------------------------ the discs and the top of the sky (C2; pure, tested headless)
    /// <summary>Relative air mass toward an elevation (Kasten and Young 1989), capped at <paramref name="max"/> (a stylised
    /// horizon: 38 real air masses would hide any dusty sunset sun).</summary>
    public static float Airmass(float elevationDeg, float max)
    {
        float e = Mathf.Max(-1f, elevationDeg);
        float m = 1f / (Mathf.Sin(e * Mathf.Deg2Rad) + 0.50572f * Mathf.Pow(e + 6.07995f, -1.6364f));
        return Mathf.Clamp(m, 1f, Mathf.Max(1f, max));
    }

    /// <summary>Direct transmittance at 650 / 550 / 450 nm: clean air (Rayleigh, wavelength^-4) plus the dust veil
    /// (Angstrom exponent: coarse dust is nearly grey).</summary>
    public static Vector3 Transmittance(float elevationDeg, float veil, KesarWeather.DiscsDoc d)
    {
        float m = Airmass(elevationDeg, d.airmass_max);
        float T(float wl) { float x = wl / 550f; return Mathf.Exp(-m * (d.rayleigh_tau_550 * Mathf.Pow(x, -4f) + Mathf.Max(0f, veil) * Mathf.Pow(x, -d.dust_angstrom))); }
        return new Vector3(T(650f), T(550f), T(450f));
    }

    /// <summary>How far the dust blurs a disc's edge, degrees.</summary>
    public static float Blur(float veil, KesarWeather.DiscsDoc d) => Mathf.Max(0.001f, d.edge_deg + Mathf.Max(0f, veil) * d.blur_deg_per_veil);

    /// <summary>A disc's peak colour (linear) at an elevation through a veil: its top-of-air colour times the transmittance
    /// raised to eye_compress (the eye adapts, so a hazy sun is pale, not gone), spread out by the blur.</summary>
    public static Color DiscLight(Color topLinear, float intensity, float elevationDeg, float veil, KesarWeather.DiscsDoc d)
    {
        var t = Transmittance(elevationDeg, veil, d); float k = Mathf.Max(0.05f, d.eye_compress);
        float r = Mathf.Max(0.01f, d.sun_diameter_deg * 0.5f), spread = r / (r + Blur(veil, d)); spread *= spread;
        float s = intensity * spread;
        return new Color(topLinear.r * s * Mathf.Pow(t.x, k), topLinear.g * s * Mathf.Pow(t.y, k), topLinear.b * s * Mathf.Pow(t.z, k), 1f);
    }

    /// <summary>The aureole's peak (linear): light the dust scatters forward round the sun, so none without dust and little
    /// when almost none gets through.</summary>
    public static Color Aureole(Color topLinear, float intensity, float elevationDeg, float veil, KesarWeather.DiscsDoc d)
    {
        var t = Transmittance(elevationDeg, veil, d); float k = Mathf.Max(0.05f, d.eye_compress);
        float scattered = 1f - Mathf.Exp(-Airmass(elevationDeg, d.airmass_max) * Mathf.Max(0f, veil));
        float s = intensity * d.aureole_strength * scattered;
        return new Color(topLinear.r * s * Mathf.Pow(t.x, k), topLinear.g * s * Mathf.Pow(t.y, k), topLinear.b * s * Mathf.Pow(t.z, k), 1f);
    }

    /// <summary>The colour overhead (sRGB): the hour's zenith, taken toward the dust colour by the weather's sky_top_dust; the
    /// dust overhead is lighter and greyer than at the horizon (top_lift, top_grey), as in the Doha reference.</summary>
    public static Color Zenith(Color hourZenith, Color hazeCol, KesarWeather.State w)
    {
        float lum = hazeCol.r * 0.2126f + hazeCol.g * 0.7152f + hazeCol.b * 0.0722f;
        Color top = Color.Lerp(hazeCol, new Color(lum, lum, lum, 1f), Mathf.Clamp01(w.topGrey)) * (1f + Mathf.Max(0f, w.topLift));
        top.r = Mathf.Clamp01(top.r); top.g = Mathf.Clamp01(top.g); top.b = Mathf.Clamp01(top.b); top.a = 1f;
        return Color.Lerp(hourZenith, top, Mathf.Clamp01(w.skyTopDust));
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
