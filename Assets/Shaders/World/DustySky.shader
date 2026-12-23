// Kesar's dusty sky (workstream B, stage B1). With KesarSky running (global _KesarSkyOn = 1) every colour comes from the hour
// and the weather: the horizon is the haze pass's own dust colour along the same ray (KesarHazeColour, shared include), so the
// far haze and the sky meet with no line; an ochre-grey zenith by day (never clear blue), amber at sunset, deep blue-grey at
// night; a soft sun disc that the dust dims and spreads; a dim moon opposite it. Without KesarSky (editor scene view, other
// scenes) it is the material's fixed gradient, as before.
Shader "FPSKit/DustySky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.80, 0.71, 0.57, 1)
        _Zenith ("Overhead", Color) = (0.67, 0.63, 0.55, 1)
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
            #include "Assets/Shaders/Atmosphere/KesarAtmosphere.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Horizon, _Zenith, _SunGlow; half _Curve;
            CBUFFER_END
            // globals from KesarSky (not material properties, so the shared material asset is never written at runtime)
            float _KesarSkyOn;
            float4 _KesarHaze, _KesarScatter, _KesarZenith;
            float4 _KesarSunDir;      // xyz toward the sun, w in-scatter lobe
            float4 _KesarSunDisc;     // rgb disc colour (0 below the horizon), w: 1 = sharp, 0 = spread by dust
            float4 _KesarMoonDir;     // xyz toward the moon, w: how visible (0..1)
            float4 _KesarMoonCol;     // rgb moon colour
            float4 _KesarSkyShape;    // x: gradient curve, y: away dim, z: sin(dust reach), w: unused

            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.p = TransformObjectToHClip(i.p.xyz); o.d = i.p.xyz; return o; }

            half3 Fixed(float3 d)
            {
                half3 c = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(d.y), _Curve));
                float s = saturate(dot(d, _MainLightPosition.xyz)); c = lerp(c, _SunGlow.rgb, saturate(0.35 * pow(s, 12) + 0.6 * pow(s, 180))); c += _SunGlow.rgb * 2.0 * smoothstep(0.99955, 0.99975, s);
                return c;
            }

            half3 Live(float3 d)
            {
                float3 hz = KesarHazeColour(d, _KesarHaze.rgb, _KesarScatter.rgb, _KesarSunDir, _KesarSkyShape.y);
                // the dust holds the horizon colour up to its reach, then the zenith takes over
                float up = saturate(d.y / max(0.05, _KesarSkyShape.z));
                float3 c = lerp(hz, _KesarZenith.rgb, pow(up, max(0.2, _KesarSkyShape.x)));
                if (d.y < 0) c = hz * lerp(1.0, 0.85, saturate(-d.y * 4));   // below the horizon: the dust, a little darker
                // the sun: a disc that the dust dims and spreads (the in-scatter lobe already brightens round it)
                float s = dot(d, _KesarSunDir.xyz);
                float sharp = _KesarSunDisc.w;
                float disc = smoothstep(lerp(0.9985, 0.99955, sharp), lerp(0.9993, 0.99975, sharp), s);
                c += _KesarSunDisc.rgb * disc * lerp(0.8, 2.0, sharp);
                // the moon: a small pale disc and a faint halo
                float m = dot(d, _KesarMoonDir.xyz);
                c += _KesarMoonCol.rgb * _KesarMoonDir.w * (smoothstep(0.99975, 0.99988, m) * 0.9 + 0.06 * pow(saturate(m), 64));
                return c;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                half3 c = _KesarSkyOn > 0.5 ? Live(d) : Fixed(d);
                // a hair of noise, so the gradient does not band on 8 bits
                c += (frac(52.9829189 * frac(dot(i.p.xy, float2(0.06711056, 0.00583715)))) - 0.5) / 255.0; return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
