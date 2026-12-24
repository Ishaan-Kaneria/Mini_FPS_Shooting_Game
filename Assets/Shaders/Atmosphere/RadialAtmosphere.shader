// WORLD-009 atmospheric visibility (proposed rule; every value comes from AtmosphericVisibility, never from here). One
// full-screen pass after the opaque geometry and the skybox. Per pixel, on the real scene depth:
//   1. one smooth haze curve on the true distance from the eye (radial, a circle round the player, never a plane): clear to
//      clearM, then optical depth a*x + b*x^p, fixed in metres whatever the quality tier;
//   2. denser dust low down (the ray's average height above the ground), thinner from a roof;
//   3. a closing term that reaches 100 % at the culling distance, so nothing culled is ever seen to go;
//   4. less saturation and contrast with distance, then the dust colour of the ray (sun in-scatter, greyer away from the sun);
//   5. the height haze from WorldSettings: what stands high above its own ground fades into the dust.
// The sky takes the same colour toward the horizon (full at the horizon, so ground and sky meet with no line) and up to the
// preset's reach angle. No blur, no volumetric marching, no extra texture reads beyond the height map.
Shader "Hidden/FPSKit/RadialAtmosphere"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "RadialAtmosphere"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "KesarAtmosphere.hlsl"

            float4 _HazeColor;      // rgb: dust colour of the hour and weather
            float4 _ScatterColor;   // rgb: the dust's colour toward the sun
            float4 _SunDirLobe;     // xyz: unit ray toward the sun (or the moon), w: in-scatter strength
            float4 _Shade;          // x: dimmer away from the sun, y: desaturation at full haze, z: sun disc kept through sky haze, w: unused
            float4 _Curve;          // x: clear to (m), y: a (per m), z: b, w: p
            float4 _Close;          // x: closing starts (m), y: complete (m), z: sin(sky reach), w: sky haze amount
            float4 _Ground;         // x: ground dust, y: its height scale (m), z: eye's ground height when no map, w: 1 = map
            float4 _HeightHaze;     // x: starts this far above the ground at the base, y: complete there, z: 1 = on
            float4 _GroundRect;     // xy: the height map's corner in world x, z; zw: 1 / its size
            TEXTURE2D(_GroundHeights); SAMPLER(sampler_GroundHeights);

            float GroundAt(float2 xz)
            {
                return SAMPLE_TEXTURE2D_LOD(_GroundHeights, sampler_GroundHeights, saturate((xz - _GroundRect.xy) * _GroundRect.zw), 0).r;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-7;
                #else
                    bool sky = raw >= 1 - 1e-7;
                #endif
                float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 dir = wp - _WorldSpaceCameraPos;
                float d = length(dir);
                float3 v = dir / max(1e-4, d);
                float3 hc = KesarHazeColour(v, _HazeColor.rgb, _ScatterColor.rgb, _SunDirLobe, _Shade.x);
                float f;
                if (sky)
                {
                    // full at the horizon (meets the far ground), the preset's amount up to its reach angle, less on the sun's disc
                    float e = v.y;
                    f = max(1.0 - smoothstep(0.0, 0.07, e), _Close.w * (1.0 - smoothstep(0.0, max(0.05, _Close.z), e)));
                    // the discs: with KesarSky (C2) their colour already carries the dust, so the haze leaves them; else the old hole
                    float disc = _KesarSkyOn > 0.5 ? KesarDiscsMask(v) : _Shade.z * smoothstep(0.9990, 0.9998, dot(v, _SunDirLobe.xyz));
                    f *= 1.0 - disc;
                }
                else
                {
                    bool map = _Ground.w > 0.5;
                    float eyeGround = map ? GroundAt(_WorldSpaceCameraPos.xz) : _Ground.z;
                    float pixGround = map ? GroundAt(wp.xz) : _Ground.z;
                    float tau = KesarHazeDepth(d, _Curve) * KesarHeightFactor(_WorldSpaceCameraPos.y - eyeGround, wp.y - pixGround, _Ground.x, _Ground.y);
                    f = 1.0 - exp(-tau);
                    float c = smoothstep(_Close.x, _Close.y, d); c *= c;
                    f = 1.0 - (1.0 - f) * (1.0 - c);
                    if (_HeightHaze.z > 0.5 && map) f = max(f, smoothstep(_HeightHaze.x, _HeightHaze.y, wp.y - pixGround));
                    float lum = dot(col.rgb, float3(0.2126, 0.7152, 0.0722));
                    col.rgb = lerp(col.rgb, lum.xxx, saturate(f * _Shade.y));
                }
                col.rgb = lerp(col.rgb, hc, saturate(f));
                return col;
            }
            ENDHLSL
        }
    }
}
