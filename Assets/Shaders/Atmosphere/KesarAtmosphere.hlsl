// Shared by the haze pass (RadialAtmosphere.shader) and the sky (World/DustySky.shader), so the far haze and the sky meet in
// exactly the same colour along every ray: no horizon line (WORLD-009, workstream B stage B1). The C# mirror of every
// function here is in AtmosphericVisibility (HazeAt, HeightFactor) and is what the batch checks test; keep them in step.
#ifndef KESAR_ATMOSPHERE_INCLUDED
#define KESAR_ATMOSPHERE_INCLUDED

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

#endif
