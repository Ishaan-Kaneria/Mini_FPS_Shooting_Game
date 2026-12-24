// Shared by the haze pass (RadialAtmosphere.shader) and the sky (World/DustySky.shader), so the far haze and the sky meet in
// exactly the same colour along every ray: no horizon line (WORLD-009, workstream B stage B1). The C# mirror of every
// function here is in AtmosphericVisibility (HazeAt, HeightFactor) and is what the batch checks test; keep them in step.
#ifndef KESAR_ATMOSPHERE_INCLUDED
#define KESAR_ATMOSPHERE_INCLUDED

// Globals from KesarSky (never material properties, so no shared material asset is written at runtime). Declared once here
// for the sky and the haze pass. Zero (KesarSky absent) means _KesarSkyOn = 0 and both shaders keep their fixed looks.
float _KesarSkyOn;
float4 _KesarHaze, _KesarScatter, _KesarZenith;
float4 _KesarSunDir;      // xyz toward the sun, w in-scatter lobe
float4 _KesarSunDisc;     // rgb the disc's linear peak after the air and the dust (C2), w kept for older code (1 - diffuse)
float4 _KesarMoonDir;     // xyz toward the moon, w: how visible (0..1)
float4 _KesarMoonCol;     // rgb the moon disc's linear peak after the air and the dust (C2)
float4 _KesarSkyShape;    // x: gradient curve, y: away dim, z: sin(dust reach), w: unused
float4 _KesarDiscs;       // C2: x sun radius, y moon radius, z sun edge blur, w moon edge blur (radians)
float4 _KesarDiscLook;    // C2: x sun limb darkening, y moon limb darkening, z how dark the moon's seas are
float4 _KesarAureole;     // C2: rgb the aureole's linear peak round the sun, w Henyey-Greenstein asymmetry g

// The colour the dust takes along a view ray: greyer and dimmer away from the sun, brighter and warmer toward it (a broad
// lobe plus a tight one round the sun, the cheap stand-in for forward scattering).
//   v: unit view ray; sunDirLobe: xyz unit ray toward the sun, w lobe strength; awayDim: 0..1
float3 KesarHazeColour(float3 v, float3 haze, float3 scatter, float4 sunDirLobe, float awayDim)
{
    float s = dot(v, sunDirLobe.xyz);
    float toward = saturate(s), away = saturate(-s);
    float lum = dot(haze, float3(0.2126, 0.7152, 0.0722));
    float3 c = lerp(haze, lum.xxx, 0.35 * away) * (1.0 - awayDim * away);
    float lobe = sunDirLobe.w * (0.55 * pow(toward, 6.0) + 0.45 * pow(toward, 48.0));
    return lerp(c, scatter, saturate(lobe));
}

// Optical depth of the distance haze: clear to clearM, then a * x + b * x^p (x = metres past clearM). One smooth curve.
float KesarHazeDepth(float d, float4 curve)
{
    float x = max(0.0, d - curve.x);
    return curve.y * x + curve.z * pow(x, curve.w);
}

// Average dust density along the ray, against a street-level reference, from the eye's height above its ground (y0) to the
// point's height above its ground (y1): dust is densest at the ground (exp(-y / H)). 1 at street level; less from a roof.
float KesarHeightFactor(float y0, float y1, float groundDust, float H)
{
    H = max(0.5, H); y0 = max(0.0, y0); y1 = max(0.0, y1);
    float e0 = exp(-y0 / H), e1 = exp(-y1 / H);
    float avg = abs(y1 - y0) < 0.01 ? e0 : H * (e0 - e1) / (y1 - y0);
    float reference = exp(-1.6 / H);          // a 1.6 m eye looking at the street
    return clamp((1.0 + groundDust * avg) / (1.0 + groundDust * reference), 0.4, 2.0);
}

// ---- the discs (lane C stage C2). The C# side (KesarSky.DiscLight, Aureole) decides their colours once a frame; these
// only draw the shape. Angles are the chord |v - dir| = sqrt(2 - 2 cos), equal to the angle in radians at these sizes.
float KesarAngleTo(float3 v, float3 dir) { return length(v - dir); }   // = sqrt(2 - 2 cos), without its rounding near 1

// How much of a disc of radius r covers this ray, edge softened by the dust's blur (and at least aa, one pixel).
float KesarDiscCover(float a, float r, float blur, float aa)
{
    float w = max(aa, blur);
    return 1.0 - smoothstep(r - w, r + w, a);
}

// Darker toward the edge: I = 1 - u (1 - mu), mu = cos of the angle from the disc's centre on its surface. The dust's blur
// washes it out (shown in proportion to how sharp the disc still is).
float KesarLimb(float a, float r, float blur, float u)
{
    float x = saturate(a / max(1e-5, r));
    float mu = sqrt(1.0 - x * x);
    return lerp(1.0, 1.0 - u * (1.0 - mu), r / (r + blur));
}

// The aureole: Henyey-Greenstein forward scattering, scaled to 1 on the sun's centre.
float KesarAureoleShape(float cosA, float g)
{
    float k = 1.0 + g * g - 2.0 * g * cosA;
    return (1.0 - g) * (1.0 - g) * (1.0 - g) / max(1e-6, k * sqrt(k));
}

// The full moon's seas (maria), roughly where they lie on the near side: a few soft dark patches in disc coordinates
// (x east along the horizon, y up, radius 1). Cheap; only worked where the moon is.
float KesarMaria(float2 p)
{
    float m = 0.0;
    m += exp(-dot(p - float2(-0.35, 0.42), p - float2(-0.35, 0.42)) / 0.06);    // Imbrium
    m += exp(-dot(p - float2( 0.18, 0.38), p - float2( 0.18, 0.38)) / 0.03);    // Serenitatis
    m += exp(-dot(p - float2( 0.32, 0.10), p - float2( 0.32, 0.10)) / 0.04);    // Tranquillitatis
    m += exp(-dot(p - float2( 0.66, 0.30), p - float2( 0.66, 0.30)) / 0.012);   // Crisium
    m += exp(-dot(p - float2(-0.58, 0.00), p - float2(-0.58, 0.00)) / 0.10);    // Procellarum
    m += exp(-dot(p - float2(-0.18,-0.36), p - float2(-0.18,-0.36)) / 0.03);    // Nubium
    m += exp(-dot(p - float2( 0.50,-0.16), p - float2( 0.50,-0.16)) / 0.02);    // Fecunditatis
    return saturate(m);
}

// For the haze pass over the sky: 1 on a disc (its colour already carries the dust, so the sky haze must not dim it twice).
float KesarDiscsMask(float3 v)
{
    float s = KesarDiscCover(KesarAngleTo(v, _KesarSunDir.xyz), _KesarDiscs.x, _KesarDiscs.z, 0.0005) * step(1e-4, dot(_KesarSunDisc.rgb, 1.0));
    float m = KesarDiscCover(KesarAngleTo(v, _KesarMoonDir.xyz), _KesarDiscs.y, _KesarDiscs.w, 0.0005) * saturate(_KesarMoonDir.w * 4.0);
    return max(s, m);
}

#endif
