// The fixed dusty afternoon's sky: the haze's own colour along the horizon, a pale dulled blue overhead, and a soft bright patch
// round the sun. A plain gradient, so the far haze and the sky meet in one colour (Skybox/Procedural stayed deep blue above it).
Shader "FPSKit/DustySky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.80, 0.71, 0.57, 1)
        _Zenith ("Overhead", Color) = (0.56, 0.70, 0.86, 1)
        _SunGlow ("Sun glow", Color) = (1.0, 0.86, 0.62, 1)
        _Curve ("How high the dust reaches", Range(0.2, 2)) = 0.85
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Horizon, _Zenith, _SunGlow; half _Curve;
            CBUFFER_END
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); half3 c = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), _Curve));
                float s = saturate(dot(d, _MainLightPosition.xyz)); c = lerp(c, _SunGlow.rgb, saturate(0.35 * pow(s, 12) + 0.6 * pow(s, 180))); c += _SunGlow.rgb * 2.0 * smoothstep(0.99955, 0.99975, s);
                // a hair of noise, so the gradient does not band on 8 bits
                c += (frac(52.9829189 * frac(dot(i.p.xy, float2(0.06711056, 0.00583715)))) - 0.5) / 255.0; return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
