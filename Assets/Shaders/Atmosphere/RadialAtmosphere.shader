// WORLD-009 atmospheric visibility prototype (proposed rule; values come from AtmosphericVisibility's settings, never from
// here). One full-screen pass after the opaque geometry: the haze at each pixel follows its true distance from the eye
// (radial, so the limit is a circle round the player, not a plane), in bands that scale with the radius: clear to b1,
// light dust to b2, increasing haze to b3, heavy dust to the radius, where the haze is complete, so geometry culled beyond it
// is never seen to go. The sky takes the haze toward the horizon. No blur, no volumetric marching.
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

            float4 _HazeColor;      // rgb: dust colour
            float4 _Bands;          // b1 (clear ends), b2 (light dust ends), b3 (haze ends), radius (complete)
            float4 _Levels;         // haze at b2, at b3, curve exponent, sky haze at the horizon
            float4 _Ground;         // x: height fog strength, y: height fog falloff (m), z: eye height, w: unused

            float4 _HeightHaze;     // x: starts this far above the ground at the base, y: complete there, z: 1 = on
            float4 _GroundRect;     // xy: the height map's corner in world x, z; zw: 1 / its size
            TEXTURE2D(_GroundHeights); SAMPLER(sampler_GroundHeights);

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
                float f;
                if (sky)
                {
                    float up = saturate(normalize(dir).y * 4.0);
                    f = _Levels.w * (1.0 - up);
                }
                else
                {
                    float b1 = _Bands.x, b2 = _Bands.y, b3 = _Bands.z, r = _Bands.w;
                    float a = saturate((d - b1) / max(1e-3, b2 - b1)) * _Levels.x;                         // light dust
                    float b = lerp(_Levels.x, _Levels.y, saturate((d - b2) / max(1e-3, b3 - b2)));         // increasing haze
                    float c = lerp(_Levels.y, 1.0, pow(saturate((d - b3) / max(1e-3, r - b3)), _Levels.z)); // heavy, complete at r
                    f = d < b2 ? a : (d < b3 ? b : c);
                    // a little more dust low down (height fog), never past complete
                    float h = _Ground.x * exp(-max(0.0, wp.y - (_Ground.z - 1.6)) / max(0.5, _Ground.y)) * saturate((d - b1) / max(1e-3, r - b1));
                    f = saturate(max(f, h));
                    // height haze: gradual from x to y above the ground under the pixel, so a hill stays and what stands on it fades
                    if (_HeightHaze.z > 0.5)
                    {
                        float base = SAMPLE_TEXTURE2D_LOD(_GroundHeights, sampler_GroundHeights, saturate((wp.xz - _GroundRect.xy) * _GroundRect.zw), 0).r;
                        f = max(f, smoothstep(_HeightHaze.x, _HeightHaze.y, wp.y - base));
                    }
                }
                col.rgb = lerp(col.rgb, _HazeColor.rgb, f);
                return col;
            }
            ENDHLSL
        }
    }
}
