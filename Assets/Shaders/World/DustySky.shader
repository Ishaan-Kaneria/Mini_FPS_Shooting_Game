// Kesar's dusty sky (workstream B, stage B1). With KesarSky running (global _KesarSkyOn = 1) every colour comes from the hour
// and the weather: the horizon is the haze pass's own dust colour along the same ray (KesarHazeColour, shared include), so the
// far haze and the sky meet with no line; an ochre-grey zenith by day (never clear blue), amber at sunset, deep blue-grey at
// night; the sun and moon discs as their light after the air and the dust (lane C stage C2: KesarSky.DiscLight), so a dust
// storm hides the sun as in the Doha reference and a dusty sunset leaves a dim orange ball. Without KesarSky (editor scene view, other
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
            // the KesarSky globals (_KesarSkyOn, _KesarSunDir, _KesarDiscs, ...) are declared in KesarAtmosphere.hlsl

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
                // C2: the sun's disc and aureole, the moon with its seas. KesarSky decides their colours (the light after the air
                // and the dust); here only the shape: a limb-darkened disc whose edge the dust blurs, cut at the horizon.
                float horizon = smoothstep(-0.003, 0.003, d.y);
                float aS = KesarAngleTo(d, _KesarSunDir.xyz);
                float aa = max(fwidth(aS), 1e-5);
                float rS = _KesarDiscs.x, bS = _KesarDiscs.z;
                c += _KesarSunDisc.rgb * KesarDiscCover(aS, rS, bS, aa) * KesarLimb(aS, rS, bS, _KesarDiscLook.x) * horizon;
                c += _KesarAureole.rgb * KesarAureoleShape(dot(d, _KesarSunDir.xyz), _KesarAureole.w);
                float3 mDir = _KesarMoonDir.xyz;
                float aM = KesarAngleTo(d, mDir);
                float rM = _KesarDiscs.y, bM = _KesarDiscs.w;
                float aaM = max(fwidth(aM), 1e-5);   // outside the branch: derivatives are undefined in divergent flow
                [branch] if (_KesarMoonDir.w > 0.0 && aM < 2.0 * rM + bM)
                {
                    float3 east = normalize(cross(abs(mDir.y) > 0.99 ? float3(1, 0, 0) : float3(0, 1, 0), mDir));
                    float3 north = cross(mDir, east);
                    float2 p = float2(dot(d, east), dot(d, north)) / max(1e-5, rM);
                    float seas = 1.0 - _KesarDiscLook.z * KesarMaria(p) * (rM / (rM + bM));
                    c += _KesarMoonCol.rgb * _KesarMoonDir.w * KesarDiscCover(aM, rM, bM, aaM) * KesarLimb(aM, rM, bM, _KesarDiscLook.y) * seas * horizon;
                }
                // a faint halo round the moon in the dust
                c += _KesarMoonCol.rgb * _KesarMoonDir.w * 0.04 * pow(saturate(dot(d, mDir)), 64);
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
