using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// WORLD-009 atmospheric visibility (proposed rule; r4 2026-12-23 holds his provisional targets). Every number is read from
/// data: in the Kesar scene from Resources/KesarWeather.json through <see cref="KesarSky"/> (the hour and the weather), in
/// the D pilot bench from this component's own presets. Nothing typed into gameplay code.
///
/// The haze (stage B1, after PT-0 "dust and fog practically invisible"): one smooth curve on the real scene depth, a circle
/// round the player (<c>Hidden/FPSKit/RadialAtmosphere</c>): clear to clearM, then optical depth a*x + b*x^p, with b solved so
/// the haze is 95 % at the weather's visibility. <b>Fixed metres on every tier</b>: the quality tier never moves the near
/// curve (a higher tier never removes the haze); it only sets the culling distance (<see cref="radiusM"/>), and the curve
/// closes to 100 % by the smaller of that and the weather's end, so nothing culled is ever seen to go. Denser dust low down,
/// sun in-scatter, less saturation with distance, the sky hazed toward the horizon in the same colour (no line).
///
/// Fog is visual only: culling (<see cref="BuildingLodDistances"/>, <see cref="VegetationField"/>), streaming and people read
/// <see cref="EffectiveRadius"/>, the tier's radius, as in M0. Sight (<see cref="SightLimitM"/>) is shared by player, NPCs,
/// enemies and police: the current visibility, never more than the radius. Landmark and mountain silhouettes stay, drawn after
/// the haze with a tint from the hour and the weather.
///
/// The settings kept separate, as his item 14 asks: atmospheric radius, geometry render distance, LOD distances (their own
/// component), detailed-simulation distance, background-simulation distance, streaming/prefetch distance.
/// </summary>
[DisallowMultipleComponent]
public sealed class AtmosphericVisibility : MonoBehaviour
{
    /// <summary>The D pilot bench's own conditions (2026-12-14). The Kesar scene uses KesarWeather.json instead.</summary>
    [Serializable]
    public class Preset
    {
        public string name;
        [Tooltip("Dust colour the distance fades into.")] public Color haze = new Color(0.78f, 0.70f, 0.58f);
        [Tooltip("Multiplier on the radius for this condition (a dust storm shortens it, rain-washed air lengthens it).")] public float radiusScale = 1f;
        [Tooltip("How dusty the near air is (0.18 = an ordinary afternoon); scales the curve's near term.")] [Range(0, 1)] public float lightDust = 0.18f;
        [Tooltip("Kept for old bench reports; the curve is now one shape (see Kesar's weather file).")] [Range(0, 1)] public float haze120 = 0.55f;
        [Tooltip("The curve's shape exponent (above 1: holds back near, closes far).")] public float curve = 2.2f;
        [Tooltip("Haze of the sky toward the horizon.")] [Range(0, 1)] public float skyHaze = 0.6f;
        [Tooltip("Extra dust low down (0 = none).")] [Range(0, 1)] public float groundDust = 0.5f;
        [Tooltip("How much of a landmark silhouette shows through the haze (0 = gone, 1 = solid).")] [Range(0, 1)] public float silhouette = 0.55f;
        [Tooltip("Near dust motes per second (0 = none). Off when KesarDust runs.")] public float motes = 6f;
    }

    /// <summary>What KesarSky hands over each frame: the hour's colours and the weather's numbers.</summary>
    public struct LiveLook
    {
        public Color haze, scatter, silhouetteLight;
        public Vector3 sunDir;   // unit, toward the sun (or the moon at night)
        public float lobe, awayDim, sunKeep, indoor;
        public KesarWeather.State weather;
    }

    /// <summary>The haze curve in metres (the C# mirror of KesarHazeDepth and the closing term in the shader).</summary>
    [Serializable]
    public struct Curve
    {
        public float clearM, a, b, p, closeStartM, closeEndM;
        public override string ToString() => $"clear {clearM:0} m, a {a:0.#####}, b {b:0.#######}, p {p:0.##}, closes {closeStartM:0}-{closeEndM:0} m";
    }

    [Header("Radius (metres): the tier's culling distance")]
    [Tooltip("The radius in use now: ordinary buildings and trees are culled beyond it and the haze is complete by it.")] public float radiusM = 156f;
    [Tooltip("Take the radius from the quality tier (Resources/WorldSettings.json, provisional), also after a tier change in the menu. Off in the pilot bench, which sets its own.")] public bool radiusFromTier;
    [Tooltip("Unused since B1 (the near curve no longer scales with the radius); kept so old scenes load.")] public Vector4 bandsAt156 = new Vector4(40f, 80f, 120f, 156f);
    [Tooltip("Up to here the highest detail (recorded only).")] public float highestDetailAt156 = 12f;
    [Tooltip("The closing term starts at this share of the end distance and reaches 100 % at the end.")] [Range(0.3f, 0.95f)] public float closeFrom = 0.65f;

    [Header("Separate distances (item 14)")]
    [Tooltip("Ordinary geometry is drawn to here; by default the radius itself.")] public float geometryRenderM = -1f;
    [Tooltip("Detailed NPC simulation within this distance (recorded only; no system reads it yet).")] public float detailedSimulationM = 60f;
    [Tooltip("Background simulation within this distance (recorded only).")] public float backgroundSimulationM = 512f;
    [Tooltip("Streaming prefetch distance (recorded only; the world grid: 128 m cells, 256 m tiles).")] public float prefetchM = 384f;

    [Header("Conditions (D pilot bench; Kesar takes KesarWeather.json through KesarSky)")]
    public List<Preset> presets = new List<Preset>();
    [Tooltip("Index of the preset in use (bench only).")] public int preset = 1;
    [Tooltip("Haze on (off = culling only, for the cost comparison).")] public bool hazeOn = true;
    [Tooltip("Cull ordinary buildings and trees beyond the radius (off = haze only, for the comparison).")] public bool cullOn = true;

    [Header("Height haze (large buildings fade into the dust above their own base)")]
    [Tooltip("The ground's height over the area (one channel, metres). None = no height haze and no ground-following dust.")] public Texture2D groundHeights;
    [Tooltip("The map's south-west corner in true world x and z, then its size in metres.")] public Vector4 groundRect;
    [Tooltip("Vara Spire and Kesar Qila keep a faint outline above the haze.")] public bool landmarkOutline = true;

    [Header("Parts")]
    [Tooltip("The full-screen haze material (Hidden/FPSKit/RadialAtmosphere). A copy is used at runtime, so the asset is never written.")] public Material hazeMaterial;
    [Tooltip("Landmark and mountain silhouettes (drawn after the haze, tinted by the hour and weather).")] public Renderer[] silhouettes = new Renderer[0];
    [Tooltip("Those of them that are tall landmarks: hidden when the outline is off.")] public Renderer[] tallLandmarks = new Renderer[0];

    /// <summary>The sight limit everyone shares (players, NPCs, enemies, police): host-authoritative in co-op, the same on
    /// every device whatever its graphics; physical line of sight is still needed inside it, and hearing is separate.
    /// The current visibility (WORLD-009), never more than the radius. Read by nothing yet.</summary>
    public static float SightLimitM = float.PositiveInfinity;
    public static AtmosphericVisibility Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SightLimitM = float.PositiveInfinity; Active = null; }

    /// <summary>Whether a viewer can see a target as far as the atmosphere goes (line of sight is checked separately).</summary>
    public static bool WithinSight(Vector3 viewer, Vector3 target) => (target - viewer).sqrMagnitude <= SightLimitM * SightLimitM;

    /// <summary>Optical depth of 95 % haze: -ln(0.05).</summary>
    public const float Tau95 = 2.9957323f;

    HazePass _pass;
    ParticleSystem _motes;
    MaterialPropertyBlock _mpb;
    MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();
    Material _mat, _matSource;
    LiveLook _live; bool _hasLive; float _nextSilhouettes, _nextTierCheck; GameSettings.Quality _tier;

    public Preset Current => presets.Count == 0 ? null : presets[Mathf.Clamp(preset, 0, presets.Count - 1)];
    /// <summary>The culling and streaming radius: the tier's (Kesar), or the bench preset's scaled radius.</summary>
    public float EffectiveRadius => _hasLive ? radiusM : radiusM * (Current?.radiusScale ?? 1f);
    /// <summary>The current visibility in metres (95 % haze), never more than the radius.</summary>
    public float VisibilityM => _hasLive ? Mathf.Min(_live.weather.visibilityM, radiusM) : EffectiveRadius;
    /// <summary>Whether KesarSky drives the look (the Kesar scene).</summary>
    public bool Live => _hasLive;
    /// <summary>The curve in use now (tests and the review overlay).</summary>
    public Curve CurrentCurve { get; private set; }

    public static List<Preset> DefaultPresets() => new List<Preset>
    {
        new Preset { name = "clear morning", haze = new Color(0.80f, 0.82f, 0.84f), radiusScale = 1.25f, lightDust = 0.08f, haze120 = 0.35f, curve = 2.3f, skyHaze = 0.35f, groundDust = 0.5f, silhouette = 0.8f, motes = 2f },
        new Preset { name = "normal dusty afternoon", haze = new Color(0.80f, 0.71f, 0.57f), radiusScale = 1f, lightDust = 0.18f, haze120 = 0.55f, curve = 2.3f, skyHaze = 0.6f, groundDust = 0.8f, silhouette = 0.55f, motes = 6f },
        new Preset { name = "dusty evening", haze = new Color(0.72f, 0.52f, 0.38f), radiusScale = 0.9f, lightDust = 0.22f, haze120 = 0.62f, curve = 2.2f, skyHaze = 0.7f, groundDust = 0.9f, silhouette = 0.5f, motes = 8f },
        new Preset { name = "thick dust storm", haze = new Color(0.68f, 0.55f, 0.40f), radiusScale = 0.45f, lightDust = 0.6f, haze120 = 0.85f, curve = 1.6f, skyHaze = 1f, groundDust = 1.2f, silhouette = 0.05f, motes = 40f },
        new Preset { name = "clear after rain", haze = new Color(0.72f, 0.78f, 0.84f), radiusScale = 1.4f, lightDust = 0.04f, haze120 = 0.25f, curve = 2.4f, skyHaze = 0.25f, groundDust = 0.15f, silhouette = 0.9f, motes = 0f },
        new Preset { name = "industrial haze", haze = new Color(0.62f, 0.62f, 0.60f), radiusScale = 0.8f, lightDust = 0.25f, haze120 = 0.65f, curve = 2.0f, skyHaze = 0.75f, groundDust = 1.0f, silhouette = 0.35f, motes = 4f },
    };

    // ------------------------------------------------------------------ the curve (C# mirror of the shader; tested headless)
    /// <summary>The curve for a weather: clear to <paramref name="clearM"/>, near term <paramref name="nearPerM"/> per metre,
    /// 95 % at <paramref name="visibilityM"/>, shape <paramref name="shape"/>; closing to 100 % at <paramref name="endM"/>.
    /// The tier enters only through <paramref name="endM"/>, which never changes the curve before the closing starts.</summary>
    public static Curve MakeCurve(float clearM, float nearPerM, float visibilityM, float shape, float endM, float closeFrom = 0.65f)
    {
        clearM = Mathf.Max(0f, clearM); shape = Mathf.Clamp(shape, 1f, 4f); nearPerM = Mathf.Max(0f, nearPerM);
        float x = Mathf.Max(1f, visibilityM - clearM);
        float a = Mathf.Min(nearPerM, 0.9f * Tau95 / x);               // the near term alone never reaches 95 % first
        float b = (Tau95 - a * x) / Mathf.Pow(x, shape);
        endM = Mathf.Max(clearM + 2f, endM);
        return new Curve { clearM = clearM, a = a, b = b, p = shape, closeStartM = Mathf.Max(clearM + 1f, endM * Mathf.Clamp(closeFrom, 0.3f, 0.95f)), closeEndM = endM };
    }

    /// <summary>The curve for a weather state and a culling radius.</summary>
    public static Curve CurveFor(in KesarWeather.State w, float radiusM, float closeFrom = 0.65f)
        => MakeCurve(w.clearM, w.nearPerM, w.visibilityM, w.shape, Mathf.Min(radiusM, w.visibilityM * Mathf.Max(1f, w.endFactor)), closeFrom);

    /// <summary>Haze amount 0..1 at a distance (street level unless a height factor is given), with the closing term.</summary>
    public static float HazeAt(float d, Curve c, float heightFactor = 1f)
    {
        float x = Mathf.Max(0f, d - c.clearM);
        float tau = (c.a * x + c.b * Mathf.Pow(x, c.p)) * heightFactor;
        float f = 1f - Mathf.Exp(-tau);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.closeStartM, c.closeEndM, d)); k *= k;
        return 1f - (1f - f) * (1f - k);
    }

    /// <summary>Mirror of KesarHeightFactor: the ray's dust against a street-level eye (1 at street level, less from a roof).</summary>
    public static float HeightFactor(float y0, float y1, float groundDust, float H)
    {
        H = Mathf.Max(0.5f, H); y0 = Mathf.Max(0f, y0); y1 = Mathf.Max(0f, y1);
        float e0 = Mathf.Exp(-y0 / H), e1 = Mathf.Exp(-y1 / H);
        float avg = Mathf.Abs(y1 - y0) < 0.01f ? e0 : H * (e0 - e1) / (y1 - y0);
        return Mathf.Clamp((1f + groundDust * avg) / (1f + groundDust * Mathf.Exp(-1.6f / H)), 0.4f, 2f);
    }

    /// <summary>The bench presets in the new curve: the old radius scale sets the visibility, light dust the near term.</summary>
    public static KesarWeather.State StateFromPreset(Preset p, float radiusM) => new KesarWeather.State
    {
        visibilityM = radiusM * p.radiusScale * 0.85f, clearM = 10f, nearPerM = 0.0016f * p.lightDust / 0.18f, shape = p.curve, endFactor = 1.25f,
        skyHaze = p.skyHaze, skyReachDeg = 35f, desaturate = 0.55f, groundDust = p.groundDust, groundHeightM = 5f, sunDiffuse = 0.2f, lobeScale = 1f, silhouette = p.silhouette,
        hazeTint = Color.white, sunVeil = 0.5f, skyTopDust = 0.15f,
    };

    // ------------------------------------------------------------------ life cycle
    void OnEnable()
    {
        if (presets.Count == 0) presets = DefaultPresets();
        if (radiusFromTier) ReadTier();
        Active = this;
        _pass ??= new HazePass();
        RenderPipelineManager.beginCameraRendering += Enqueue;
        GameSettings.Changed += OnSettingChanged;   // a tier picked in the pause menu applies at once (B4; WORLD-009: the radius is the tier's)
        Apply();
    }

    void OnSettingChanged(string key) { if (key == "quality" || key == "*") FollowTier(); }

    /// <summary>Takes the tier's radius if the tier changed since it was read: culling caps, sight and the haze's closing follow
    /// at once (Apply). Called on every quality change (GameSettings.Changed) and, as a safety net, once a second.
    /// True when it changed something.</summary>
    public bool FollowTier()
    {
        if (!radiusFromTier || QualityTiers.Current == _tier) return false;
        ReadTier(); Apply(); return true;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        GameSettings.Changed -= OnSettingChanged;
        if (Active == this) { Active = null; SightLimitM = float.PositiveInfinity; BuildingLodDistances.CullCapM = -1f; VegetationField.DistanceCapM = -1f; }
    }

    void OnDestroy() { if (_mat) Destroy(_mat); }

    void ReadTier() { _tier = QualityTiers.Current; radiusM = WorldSettings.VisibilityRadiusM(_tier); landmarkOutline = WorldSettings.LandmarkOutline; }

    /// <summary>KesarSky's hand-over, each frame before the cameras render.</summary>
    public void SetLive(in LiveLook look)
    {
        bool first = !_hasLive; _live = look; _hasLive = true;
        SightLimitM = VisibilityM;
        if (first) Apply();
        else if (Time.unscaledTime >= _nextSilhouettes) { _nextSilhouettes = Time.unscaledTime + 0.25f; Silhouettes(); }
    }

    /// <summary>Pushes the settings out: culling caps, sight limit, silhouette tint, near dust. Cheap; call after a change.</summary>
    public void Apply()
    {
        var p = Current; if (p == null && !_hasLive) return;
        float r = EffectiveRadius;
        float geo = geometryRenderM > 0 ? geometryRenderM * (_hasLive ? 1f : p.radiusScale) : r;
        BuildingLodDistances.CullCapM = cullOn ? geo : -1f;
        VegetationField.DistanceCapM = cullOn ? geo : -1f;
        SightLimitM = VisibilityM;
        Silhouettes();
        Motes(p);
    }

    void Silhouettes()
    {
        var p = Current;
        Color haze = _hasLive ? _live.haze : p.haze; float keep = _hasLive ? _live.weather.silhouette : p.silhouette;
        Color light = _hasLive ? _live.silhouetteLight : Color.white;
        foreach (var s in silhouettes)
        {
            if (!s) continue;
            s.GetPropertyBlock(Mpb);
            var baseCol = s.sharedMaterial && s.sharedMaterial.HasProperty("_BaseColor") ? s.sharedMaterial.GetColor("_BaseColor") : Color.gray;
            var c = hazeOn ? Color.Lerp(haze, baseCol * light, keep) : baseCol; c.a = 1;
            Mpb.SetColor("_BaseColor", c);
            s.SetPropertyBlock(Mpb);
            s.enabled = !hazeOn || (keep > 0.02f && (landmarkOutline || Array.IndexOf(tallLandmarks, s) < 0));
        }
    }

    /// <summary>A see-through, soft round speck. The shader is opaque unless told otherwise, which drew every speck as a solid square.</summary>
    static Material SoftSpeck()
    {
        const int n = 16; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "dust speck", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f; tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, d))); }
        tex.Apply(false, true);
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "dust speck", hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent };
        m.SetTexture("_BaseMap", tex); m.SetFloat("_Surface", 1f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        return m;
    }

    /// <summary>The bench's old near specks; off in Kesar, where KesarDust does this job.</summary>
    void Motes(Preset p)
    {
        if (p == null || p.motes <= 0f || !hazeOn || _hasLive || KesarDust.Instance) { if (_motes) _motes.gameObject.SetActive(false); return; }
        if (!_motes)
        {
            var go = new GameObject("near dust"); go.transform.SetParent(transform, false);
            _motes = go.AddComponent<ParticleSystem>();
            var main = _motes.main; main.maxParticles = 120; main.startLifetime = 6f; main.startSpeed = 0.2f; main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = true;
            var sh = _motes.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 8f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = SoftSpeck(); r.shadowCastingMode = ShadowCastingMode.Off;
        }
        _motes.gameObject.SetActive(true);
        var m = _motes.main; m.startColor = new Color(p.haze.r, p.haze.g, p.haze.b, 0.35f);
        var em = _motes.emission; em.rateOverTime = p.motes;
    }

    void Update()
    {
        // a tier change in the pause menu takes effect here, not at the next scene load (audit 2026-12-23)
        if (radiusFromTier && Time.unscaledTime >= _nextTierCheck)
        {
            _nextTierCheck = Time.unscaledTime + 1f;
            FollowTier();
        }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam && _motes) _motes.transform.position = cam.transform.position;
    }

    Material Mat
    {
        get
        {
            if (!hazeMaterial) return null;
            if (!_mat || _matSource != hazeMaterial) { if (_mat) Destroy(_mat); _mat = new Material(hazeMaterial) { name = hazeMaterial.name + " (runtime)", hideFlags = HideFlags.DontSave }; _matSource = hazeMaterial; }
            return _mat;
        }
    }

    void Enqueue(ScriptableRenderContext ctx, Camera cam)
    {
        if (!hazeOn || cam.cameraType != CameraType.Game || (!_hasLive && Current == null)) return;
        var mat = Mat; if (mat == null) return;
        var data = cam.GetUniversalAdditionalCameraData(); if (data == null) return;

        KesarWeather.State w; Color haze, scatter; Vector3 sunDir; float lobe, awayDim, sunKeep, indoor;
        if (_hasLive) { w = _live.weather; haze = _live.haze; scatter = _live.scatter; sunDir = _live.sunDir; lobe = _live.lobe; awayDim = _live.awayDim; sunKeep = _live.sunKeep; indoor = _live.indoor; }
        else
        {
            var p = Current; w = StateFromPreset(p, radiusM); haze = p.haze; scatter = Color.Lerp(p.haze, new Color(1f, 0.86f, 0.62f), 0.5f);
            var sun = RenderSettings.sun; sunDir = sun ? -sun.transform.forward : Vector3.up; lobe = 0.35f; awayDim = 0.12f; sunKeep = 0.8f; indoor = 0f;
        }
        var c = CurveFor(w, EffectiveRadius, closeFrom);
        c.a *= 1f - 0.8f * Mathf.Clamp01(indoor);   // under a roof the near dust thins; the far haze through a door stays
        CurrentCurve = c;

        mat.SetColor("_HazeColor", haze);
        mat.SetColor("_ScatterColor", scatter);
        mat.SetVector("_SunDirLobe", new Vector4(sunDir.x, sunDir.y, sunDir.z, lobe));
        mat.SetVector("_Shade", new Vector4(awayDim, w.desaturate, sunKeep, 0f));
        mat.SetVector("_Curve", new Vector4(c.clearM, c.a, c.b, c.p));
        mat.SetVector("_Close", new Vector4(c.closeStartM, c.closeEndM, Mathf.Sin(Mathf.Clamp(w.skyReachDeg, 3f, 89f) * Mathf.Deg2Rad), w.skyHaze));
        mat.SetVector("_Ground", new Vector4(w.groundDust, w.groundHeightM, cam.transform.position.y - 1.6f, groundHeights ? 1f : 0f));
        var origin = WorldStreamer.Instance ? WorldStreamer.Instance.Origin : Vector3.zero;
        mat.SetVector("_HeightHaze", groundHeights ? new Vector4(WorldSettings.HeightHazeStartM, WorldSettings.HeightHazeFullM, 1f, 0f) : Vector4.zero);
        if (groundHeights) { mat.SetTexture("_GroundHeights", groundHeights); mat.SetVector("_GroundRect", new Vector4(groundRect.x - origin.x, groundRect.y - origin.z, 1f / Mathf.Max(1f, groundRect.z), 1f / Mathf.Max(1f, groundRect.w))); }
        _pass.Material = mat;
        _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        data.scriptableRenderer.EnqueuePass(_pass);
    }

    /// <summary>After the opaque geometry and the skybox (and before transparents, so silhouettes, drawn in the transparent
    /// queue, sit over the haze): the camera's colour through the haze material into a new texture, which becomes the camera's colour.</summary>
    sealed class HazePass : ScriptableRenderPass
    {
        public Material Material;
        public HazePass() { renderPassEvent = RenderPassEvent.AfterRenderingSkybox; }

        class Data { public TextureHandle src, depth; public Material mat; }

        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
        {
            var res = frameData.Get<UniversalResourceData>();
            if (Material == null || res.isActiveTargetBackBuffer) return;
            var src = res.activeColorTexture;
            var desc = rg.GetTextureDesc(src); desc.name = "RadialAtmosphere"; desc.clearBuffer = false;
            var dst = rg.CreateTexture(desc);
            using (var b = rg.AddRasterRenderPass<Data>("Radial atmosphere", out var d))
            {
                d.src = src; d.depth = res.cameraDepthTexture; d.mat = Material;
                b.UseTexture(src);
                if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture);
                b.SetRenderAttachment(dst, 0);
                b.SetRenderFunc((Data x, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, x.src, new Vector4(1, 1, 0, 0), x.mat, 0));
            }
            res.cameraColor = dst;
        }
    }
}
