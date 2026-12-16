using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

/// <summary>
/// WORLD-009 atmospheric visibility, PROTOTYPE (his brief 2026-12-14, items 9-16; the rule stays proposed until he approves
/// it through the rules keeper). Every number here is this prototype's own setting, read from its fields and presets, never
/// typed into gameplay code; nothing in the game reads it yet except the D pilot scene.
///
/// A circle round the player, moving with them: the haze follows each pixel's true distance (a full-screen pass after the
/// opaque geometry, <c>Hidden/FPSKit/RadialAtmosphere</c>), in bands that scale with the radius (at 156 m: clear to 12 m,
/// clear but simplified to 40 m, light dust to 80 m, increasing haze to 120 m, heavy dust to 156 m, complete there).
/// Ordinary buildings and trees are culled beyond the radius once the haze hides them (<see cref="BuildingLodDistances"/>,
/// <see cref="VegetationField"/>), so nothing pops. Landmark and mountain silhouettes (<see cref="silhouettes"/>) stay,
/// drawn after the haze with their own tint, and are hidden by nearer geometry like anything else.
///
/// The settings kept separate, as his item 14 asks: atmospheric radius, geometry render distance, LOD distances (their own
/// component), detailed-simulation distance, background-simulation distance, streaming/prefetch distance.
/// </summary>
[DisallowMultipleComponent]
public sealed class AtmosphericVisibility : MonoBehaviour
{
    [Serializable]
    public class Preset
    {
        public string name;
        [Tooltip("Dust colour the distance fades into.")] public Color haze = new Color(0.78f, 0.70f, 0.58f);
        [Tooltip("Multiplier on the radius for this condition (a dust storm shortens it, rain-washed air lengthens it).")] public float radiusScale = 1f;
        [Tooltip("Haze reached at the end of the light-dust band.")] [Range(0, 1)] public float lightDust = 0.18f;
        [Tooltip("Haze reached at the end of the increasing-haze band.")] [Range(0, 1)] public float haze120 = 0.55f;
        [Tooltip("Shape of the last band (1 = straight, above 1 = holds back then closes).")] public float curve = 1.4f;
        [Tooltip("Haze of the sky at the horizon.")] [Range(0, 1)] public float skyHaze = 0.6f;
        [Tooltip("Extra dust low down (0 = none).")] [Range(0, 1)] public float groundDust = 0.15f;
        [Tooltip("How much of a landmark silhouette shows through the haze (0 = gone, 1 = solid).")] [Range(0, 1)] public float silhouette = 0.55f;
        [Tooltip("Near dust motes per second (0 = none).")] public float motes = 6f;
    }

    [Header("Radius (metres): his candidates, for approval")]
    [Tooltip("The radius in use now (Low/Medium start: 156 m).")] public float radiusM = 156f;
    [Tooltip("Take the radius from the quality tier (Resources/WorldSettings.json, provisional) when switched on. Off in the pilot bench, which sets its own.")] public bool radiusFromTier;
    [Tooltip("Band ends at a 156 m radius; they scale with the radius.")] public Vector4 bandsAt156 = new Vector4(40f, 80f, 120f, 156f);
    [Tooltip("Up to here (at 156 m) the highest detail; scales with the radius.")] public float highestDetailAt156 = 12f;

    [Header("Separate distances (item 14)")]
    [Tooltip("Ordinary geometry is drawn to here; by default the radius itself.")] public float geometryRenderM = -1f;
    [Tooltip("Detailed NPC simulation within this distance (recorded only; no system reads it yet).")] public float detailedSimulationM = 60f;
    [Tooltip("Background simulation within this distance (recorded only).")] public float backgroundSimulationM = 512f;
    [Tooltip("Streaming prefetch distance (recorded only; the world grid: 128 m cells, 256 m tiles).")] public float prefetchM = 384f;

    [Header("Conditions")]
    public List<Preset> presets = new List<Preset>();
    [Tooltip("Index of the preset in use.")] public int preset = 1;
    [Tooltip("Haze on (off = culling only, for the cost comparison).")] public bool hazeOn = true;
    [Tooltip("Cull ordinary buildings and trees beyond the radius (off = haze only, for the comparison).")] public bool cullOn = true;

    [Header("Height haze (large buildings fade into the dust above their own base)")]
    [Tooltip("The ground's height over the area (one channel, metres). None = no height haze.")] public Texture2D groundHeights;
    [Tooltip("The map's south-west corner in true world x and z, then its size in metres.")] public Vector4 groundRect;
    [Tooltip("Vara Spire and Kesar Qila keep a faint outline above the haze.")] public bool landmarkOutline = true;

    [Header("Parts")]
    [Tooltip("The full-screen haze material (Hidden/FPSKit/RadialAtmosphere).")] public Material hazeMaterial;
    [Tooltip("Landmark and mountain silhouettes (drawn after the haze, tinted by the preset).")] public Renderer[] silhouettes = new Renderer[0];
    [Tooltip("Those of them that are tall landmarks: hidden when the outline is off.")] public Renderer[] tallLandmarks = new Renderer[0];

    /// <summary>The sight limit everyone shares (players, NPCs, enemies, police): host-authoritative in co-op, the same on
    /// every device whatever its graphics; physical line of sight is still needed inside it, and hearing is separate.
    /// A proposal for WORLD-009, read by nothing yet.</summary>
    public static float SightLimitM = float.PositiveInfinity;
    public static AtmosphericVisibility Active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { SightLimitM = float.PositiveInfinity; Active = null; }

    /// <summary>Whether a viewer can see a target as far as the atmosphere goes (line of sight is checked separately).</summary>
    public static bool WithinSight(Vector3 viewer, Vector3 target) => (target - viewer).sqrMagnitude <= SightLimitM * SightLimitM;

    HazePass _pass;
    ParticleSystem _motes;
    MaterialPropertyBlock _mpb;
    MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();

    public Preset Current => presets.Count == 0 ? null : presets[Mathf.Clamp(preset, 0, presets.Count - 1)];
    public float EffectiveRadius => radiusM * (Current?.radiusScale ?? 1f);

    public static List<Preset> DefaultPresets() => new List<Preset>
    {
        new Preset { name = "clear morning", haze = new Color(0.80f, 0.82f, 0.84f), radiusScale = 1.25f, lightDust = 0.08f, haze120 = 0.35f, curve = 1.8f, skyHaze = 0.35f, groundDust = 0.25f, silhouette = 0.8f, motes = 2f },
        new Preset { name = "normal dusty afternoon", haze = new Color(0.80f, 0.71f, 0.57f), radiusScale = 1f, lightDust = 0.18f, haze120 = 0.55f, curve = 1.4f, skyHaze = 0.6f, groundDust = 0.15f, silhouette = 0.55f, motes = 6f },
        new Preset { name = "dusty evening", haze = new Color(0.72f, 0.52f, 0.38f), radiusScale = 0.9f, lightDust = 0.22f, haze120 = 0.62f, curve = 1.3f, skyHaze = 0.7f, groundDust = 0.2f, silhouette = 0.5f, motes = 8f },
        new Preset { name = "thick dust storm", haze = new Color(0.68f, 0.55f, 0.40f), radiusScale = 0.45f, lightDust = 0.4f, haze120 = 0.85f, curve = 1f, skyHaze = 1f, groundDust = 0.4f, silhouette = 0.05f, motes = 40f },
        new Preset { name = "clear after rain", haze = new Color(0.72f, 0.78f, 0.84f), radiusScale = 1.4f, lightDust = 0.04f, haze120 = 0.25f, curve = 2f, skyHaze = 0.25f, groundDust = 0.05f, silhouette = 0.9f, motes = 0f },
        new Preset { name = "industrial haze", haze = new Color(0.62f, 0.62f, 0.60f), radiusScale = 0.8f, lightDust = 0.25f, haze120 = 0.65f, curve = 1.2f, skyHaze = 0.75f, groundDust = 0.3f, silhouette = 0.35f, motes = 4f },
    };

    void OnEnable()
    {
        if (presets.Count == 0) presets = DefaultPresets();
        if (radiusFromTier) { radiusM = WorldSettings.VisibilityRadiusM(QualityTiers.Current); landmarkOutline = WorldSettings.LandmarkOutline; }
        Active = this;
        _pass ??= new HazePass();
        RenderPipelineManager.beginCameraRendering += Enqueue;
        Apply();
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        if (Active == this) { Active = null; SightLimitM = float.PositiveInfinity; BuildingLodDistances.CullCapM = -1f; VegetationField.DistanceCapM = -1f; }
    }

    /// <summary>Pushes the settings out: culling caps, sight limit, silhouette tint, near dust. Cheap; call after a change.</summary>
    public void Apply()
    {
        var p = Current; if (p == null) return;
        float r = EffectiveRadius;
        float geo = geometryRenderM > 0 ? geometryRenderM * (p.radiusScale) : r;
        BuildingLodDistances.CullCapM = cullOn ? geo : -1f;
        VegetationField.DistanceCapM = cullOn ? geo : -1f;
        SightLimitM = r;
        foreach (var s in silhouettes)
        {
            if (!s) continue;
            s.GetPropertyBlock(Mpb);
            var baseCol = s.sharedMaterial && s.sharedMaterial.HasProperty("_BaseColor") ? s.sharedMaterial.GetColor("_BaseColor") : Color.gray;
            var c = hazeOn ? Color.Lerp(p.haze, baseCol, p.silhouette) : baseCol; c.a = 1;
            Mpb.SetColor("_BaseColor", c);
            s.SetPropertyBlock(Mpb);
            s.enabled = !hazeOn || (p.silhouette > 0.02f && (landmarkOutline || System.Array.IndexOf(tallLandmarks, s) < 0));
        }
        Motes(p);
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

    void Motes(Preset p)
    {
        if (p.motes <= 0f || !hazeOn) { if (_motes) _motes.gameObject.SetActive(false); return; }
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

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam && _motes) _motes.transform.position = cam.transform.position;
    }

    void Enqueue(ScriptableRenderContext ctx, Camera cam)
    {
        if (!hazeOn || hazeMaterial == null || cam.cameraType != CameraType.Game || Current == null) return;
        var data = cam.GetUniversalAdditionalCameraData(); if (data == null) return;
        var p = Current; float r = EffectiveRadius, k = r / Mathf.Max(1f, bandsAt156.w);
        hazeMaterial.SetColor("_HazeColor", p.haze);
        hazeMaterial.SetVector("_Bands", new Vector4(bandsAt156.x * k, bandsAt156.y * k, bandsAt156.z * k, r));
        hazeMaterial.SetVector("_Levels", new Vector4(p.lightDust, p.haze120, p.curve, p.skyHaze));
        hazeMaterial.SetVector("_Ground", new Vector4(p.groundDust, 6f, cam.transform.position.y, 0));
        var origin = WorldStreamer.Instance ? WorldStreamer.Instance.Origin : Vector3.zero;
        hazeMaterial.SetVector("_HeightHaze", groundHeights ? new Vector4(WorldSettings.HeightHazeStartM, WorldSettings.HeightHazeFullM, 1f, 0f) : Vector4.zero);
        if (groundHeights) { hazeMaterial.SetTexture("_GroundHeights", groundHeights); hazeMaterial.SetVector("_GroundRect", new Vector4(groundRect.x - origin.x, groundRect.y - origin.z, 1f / Mathf.Max(1f, groundRect.z), 1f / Mathf.Max(1f, groundRect.w))); }
        _pass.Material = hazeMaterial;
        _pass.ConfigureInput(ScriptableRenderPassInput.Depth);
        data.scriptableRenderer.EnqueuePass(_pass);
    }

    /// <summary>After the opaque geometry (and before transparents, so silhouettes, drawn in the transparent queue, sit over
    /// the haze): the camera's colour through the haze material into a new texture, which becomes the camera's colour.</summary>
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
