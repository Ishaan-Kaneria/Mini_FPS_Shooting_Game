using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Local dust round the camera (workstream B, stage B1; WORLD-009's "dust near the ground", experimental). Two small particle
/// systems, no full-screen volumetrics: fine suspended specks floating in a box round the eye, and soft ground-drift puffs
/// rolling along the ground in the wind; now and then a gust sends a burst of puffs across and lifts the wind for a few
/// seconds. Rates, wind and gusts come from the weather (<see cref="KesarWeather"/>, through <see cref="KesarSky"/>); the
/// colour is the dust's own, lit by the sun and the ambient of the hour (night dust is barely seen; lamps later, B2).
/// Under a roof (<c>KesarWorld.Indoor</c>) both fade out, so no dust floats in rooms; particles are depth-tested and soft, so
/// none is seen through a wall. Counts are the High tier's; Low and Medium take a share (KesarWeather.json "dust").
/// The materials are assets made by the builder (FPSKitKesarSky), so their shader variants are in the build.
/// </summary>
[DefaultExecutionOrder(-550)]
public sealed class KesarDust : MonoBehaviour
{
    [Header("Parts (set by FPSKitKesarSky)")]
    [Tooltip("Material of the fine specks (URP Particles/Unlit, transparent, soft).")] public Material speckMaterial;
    [Tooltip("Material of the ground-drift puffs (URP Particles/Unlit, transparent, soft particles and camera fade).")] public Material puffMaterial;

    [Header("Tuning")]
    [Tooltip("Puffs roll this high above the ground under the eye (metres).")] public float puffHeightM = 0.45f;
    [Tooltip("How far down the ground under the eye is looked for (metres).")] public float groundProbeM = 12f;
    [Tooltip("How much the wind wanders from its direction (degrees) and how fast (cycles per second).")] public Vector2 windWander = new Vector2(25f, 0.03f);
    [Tooltip("Specks also rise and fall this fast (metres per second) in the turbulence.")] public float speckTurbulence = 0.18f;

    public static KesarDust Instance { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; }

    /// <summary>0 = none (indoors) to 1 = full, as last applied (tests).</summary>
    public float Shown => _fade;
    /// <summary>The wind in use, metres per second, world x and z (tests, later cars and flags).</summary>
    public Vector2 Wind { get; private set; }
    public bool Gusting => Time.time < _gustUntil;
    public float SpeckRate { get; private set; }
    public float PuffRate { get; private set; }

    ParticleSystem _specks, _puffs;
    ParticleSystemRenderer _speckR, _puffR;
    MaterialPropertyBlock _mpb;
    MaterialPropertyBlock Mpb => _mpb ??= new MaterialPropertyBlock();
    float _fade = 1f, _nextGust, _gustUntil, _ground, _nextProbe, _nextTier, _tierScale = 1f;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    ParticleSystem.Particle[] _buf;
    WorldStreamer _streamer;

    void Awake() { Instance = this; }
    void OnDestroy() { if (_streamer) _streamer.Shifted -= OnShift; if (Instance == this) Instance = null; }

    /// <summary>The floating origin moved the scene back by <paramref name="by"/>: world-space particles follow it.</summary>
    void OnShift(Vector3 by) { Move(_specks, by); Move(_puffs, by); }

    void Move(ParticleSystem ps, Vector3 by)
    {
        if (!ps) return;
        int max = ps.main.maxParticles; if (_buf == null || _buf.Length < max) _buf = new ParticleSystem.Particle[max];
        int n = ps.GetParticles(_buf); for (int i = 0; i < n; i++) _buf[i].position -= by; ps.SetParticles(_buf, n);
    }

    void Start()
    {
        var d = KesarWeather.Dust;
        _specks = MakeSystem("dust specks", speckMaterial, out _speckR);
        {
            var m = _specks.main; m.startLifetime = Range(d.speck_life_s, 5f, 9f); m.startSpeed = 0f; m.startSize = Range(d.speck_size_m, 0.012f, 0.035f);
            m.startColor = new Color(1f, 1f, 1f, d.speck_alpha);
            var sh = _specks.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(d.speck_box_m * 2f, d.speck_box_m, d.speck_box_m * 2f);
            var n = _specks.noise; n.enabled = true; n.strength = speckTurbulence; n.frequency = 0.35f; n.scrollSpeed = 0.1f; n.quality = ParticleSystemNoiseQuality.Low; n.damping = true;
        }
        _puffs = MakeSystem("dust drift", puffMaterial, out _puffR);
        {
            var m = _puffs.main; m.startLifetime = Range(d.puff_life_s, 5f, 9f); m.startSpeed = 0f; m.startSize = Range(d.puff_size_m, 0.8f, 2.6f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); m.startColor = new Color(1f, 1f, 1f, d.puff_alpha);
            float outer = d.puff_ring_m != null && d.puff_ring_m.Length > 1 ? d.puff_ring_m[1] : 16f, inner = d.puff_ring_m != null && d.puff_ring_m.Length > 0 ? d.puff_ring_m[0] : 3.5f;
            var sh = _puffs.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = outer; sh.radiusThickness = Mathf.Clamp01(1f - inner / Mathf.Max(0.1f, outer)); sh.rotation = new Vector3(90f, 0f, 0f);
            var so = _puffs.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));
            var ro = _puffs.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        }
        ReadTier();
        _nextGust = Time.time + Random.Range(5f, 15f);
        _streamer = WorldStreamer.Instance; if (_streamer) _streamer.Shifted += OnShift;
    }

    static ParticleSystem.MinMaxCurve Range(float[] r, float a, float b) => r != null && r.Length > 1 ? new ParticleSystem.MinMaxCurve(r[0], r[1]) : new ParticleSystem.MinMaxCurve(a, b);

    ParticleSystem MakeSystem(string name, Material mat, out ParticleSystemRenderer r)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.playOnAwake = true; m.loop = true; m.scalingMode = ParticleSystemScalingMode.Hierarchy; m.gravityModifier = 0f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = 0f; v.y = 0f; v.z = 0f;
        r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.maxParticleSize = 0.5f;
        if (mat) r.sharedMaterial = mat; else r.enabled = false;   // no material: nothing drawn (a scene not built by FPSKitKesarSky)
        ps.Play();
        return ps;
    }

    void ReadTier()
    {
        var d = KesarWeather.Dust; var t = QualityTiers.Current;
        _tierScale = t == GameSettings.Quality.Low ? d.low_scale : t == GameSettings.Quality.Medium ? d.medium_scale : 1f;
        var a = _specks.main; a.maxParticles = Mathf.Max(1, Mathf.RoundToInt(d.speck_max * _tierScale));
        var b = _puffs.main; b.maxParticles = Mathf.Max(1, Mathf.RoundToInt(d.puff_max * _tierScale));
    }

    void LateUpdate()
    {
        if (!_specks) return;
        var cam = Camera.main; if (!cam) return;
        if (Time.unscaledTime >= _nextTier) { _nextTier = Time.unscaledTime + 1f; ReadTier(); }
        var d = KesarWeather.Dust;
        var sky = KesarSky.Instance;
        var w = sky && sky.Hour >= 0 ? sky.Weather : KesarWeather.PresetState("dusty_afternoon");

        // indoors: fade out (KesarWorld.Indoor is 0 outdoors, 1 under a roof)
        var kw = KesarWorld.Instance; float indoor = kw ? kw.Indoor : 0f;
        float want = AllowedFor(indoor);
        _fade = Mathf.MoveTowards(_fade, want, Time.unscaledDeltaTime / Mathf.Max(0.05f, d.indoor_fade_s));

        // follow the eye; puffs follow the ground under it
        var eye = cam.transform.position;
        if (Time.time >= _nextProbe)
        {
            _nextProbe = Time.time + 0.25f;
            _ground = Physics.Raycast(eye, Vector3.down, out var hit, groundProbeM, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : eye.y - 1.65f;
        }
        _specks.transform.position = eye;
        _puffs.transform.position = new Vector3(eye.x, _ground + puffHeightM, eye.z);

        // wind: the weather's, wandering slowly; a gust now and then
        if (Time.time >= _nextGust)
        {
            _nextGust = Time.time + Random.Range(Mathf.Max(1f, w.gustMinS), Mathf.Max(w.gustMinS + 1f, w.gustMaxS));
            if (w.gustPuffs > 0f && _fade > 0.5f) { _gustUntil = Time.time + d.gust_s; Gust(Mathf.RoundToInt(w.gustPuffs * _tierScale), w); }
        }
        float wander = (Mathf.PerlinNoise(Time.time * windWander.y, 3.7f) - 0.5f) * 2f * windWander.x;
        float from = (w.windDirDeg + wander) * Mathf.Deg2Rad;   // the bearing the wind blows FROM (as weather reports give it)
        float speed = w.windMps * (Gusting ? d.gust_wind_scale : 1f);
        var wind = new Vector2(-Mathf.Sin(from), -Mathf.Cos(from)) * speed; Wind = wind;
        SetVelocity(_specks, wind * 0.6f); SetVelocity(_puffs, wind);

        // rates: the weather's, the tier's share, faded indoors
        SpeckRate = w.specksPerS * _tierScale * _fade; PuffRate = w.puffsPerS * _tierScale * _fade;
        var e1 = _specks.emission; e1.rateOverTime = SpeckRate;
        var e2 = _puffs.emission; e2.rateOverTime = PuffRate;

        // colour: the dust's own, lit by the sun and the ambient of the hour; alpha follows the indoor fade
        Color dust = sky && sky.Hour >= 0 ? sky.Look.haze * w.hazeTint : new Color(0.81f, 0.71f, 0.57f);
        var sun = RenderSettings.sun; float sunI = sun ? sun.intensity : 1f; Color sunC = sun ? sun.color : Color.white;
        float light = sky && sky.Hour >= 0 ? sky.Look.speckLight : 1f;
        Color lit = (RenderSettings.ambientEquatorColor * 0.7f + sunC * sunI * 0.3f) * light;
        Tint(_speckR, new Color(Mathf.Clamp01(dust.r * lit.r * 1.4f), Mathf.Clamp01(dust.g * lit.g * 1.4f), Mathf.Clamp01(dust.b * lit.b * 1.4f), _fade));
        Tint(_puffR, new Color(Mathf.Clamp01(dust.r * lit.r * 1.2f), Mathf.Clamp01(dust.g * lit.g * 1.2f), Mathf.Clamp01(dust.b * lit.b * 1.2f), _fade));
    }

    /// <summary>How much dust is allowed at an indoor value (pure; tested headless): none under a roof.</summary>
    public static float AllowedFor(float indoor) => indoor >= 0.5f ? 0f : 1f - Mathf.Clamp01(indoor * 2f);

    void Tint(ParticleSystemRenderer r, Color c) { if (!r || !r.enabled) return; r.GetPropertyBlock(Mpb); Mpb.SetColor(BaseColor, c); r.SetPropertyBlock(Mpb); }

    static void SetVelocity(ParticleSystem ps, Vector2 v)
    {
        var vel = ps.velocityOverLifetime; vel.x = new ParticleSystem.MinMaxCurve(v.x * 0.8f, v.x * 1.2f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f); vel.z = new ParticleSystem.MinMaxCurve(v.y * 0.8f, v.y * 1.2f);
    }

    /// <summary>A burst of puffs on the upwind side, so they blow across the player.</summary>
    void Gust(int count, KesarWeather.State w)
    {
        if (count <= 0 || !_puffR || !_puffR.enabled) return;
        float from = w.windDirDeg * Mathf.Deg2Rad; var up = new Vector3(Mathf.Sin(from), 0f, Mathf.Cos(from));
        var side = new Vector3(up.z, 0f, -up.x); var c = _puffs.transform.position;
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            p.position = c + up * Random.Range(6f, 14f) + side * Random.Range(-10f, 10f) + Vector3.up * Random.Range(-0.2f, 0.8f);
            p.startSize = Random.Range(1.2f, 3.2f); p.startLifetime = Random.Range(3.5f, 6f); p.applyShapeToPosition = false;
            _puffs.Emit(p, 1);
        }
    }
}
