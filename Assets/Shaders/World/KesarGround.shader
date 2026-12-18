// The ground, streets, plinths and water of the Kesar tiles: colour from the vertices (the map's own surface colours), broken up
// by one small tiling grey picture read at two sizes in world space, so wide dusty ground and asphalt do not look like flat
// card. The picture's sizes divide 16 m, the step of a floating-origin shift, so the pattern never jumps. No baked light.
Shader "FPSKit/KesarGround"
{
    Properties
    {
        _Detail ("Grey detail (tiling)", 2D) = "gray" {}
        _Strength ("Detail strength", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.08
        _Back ("Depth step back (the open ground under streets)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Offset [_Back], [_Back]
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
        CBUFFER_START(UnityPerMaterial)
            float4 _Detail_ST; half _Strength; half _Smoothness; float _Back;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half4 shFog : TEXCOORD2; half3 color : COLOR; };
            V Vert(A i)
            {
                V o; o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = (half3)TransformObjectToWorldNormal(i.normalOS); o.color = SRGBToLinear(i.color.rgb);
                o.shFog = half4(SampleSHVertex(o.normalWS), ComputeFogFactor(o.positionCS.z)); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                float3 p = i.positionWS; half3 a = abs(n);
                float2 uv = a.y > 0.6 ? p.xz : (a.x > a.z ? p.zy : p.xy);      // walls of kerbs and plinths read it from the side
                half d1 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uv * 0.5).r, d2 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uv * 0.0625).r;
                half3 albedo = i.color * (1 + _Strength * ((d1 - 0.5) * 0.7 + (d2 - 0.5) * 0.9));
                SurfaceData s = (SurfaceData)0; s.albedo = albedo; s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0; d.positionWS = p; d.positionCS = i.positionCS; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                d.shadowCoord = TransformWorldToShadowCoord(p); d.fogCoord = InitializeInputDataFog(float4(p, 1), i.shFog.w);
                d.bakedGI = SampleSHPixel(i.shFog.xyz, n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(d, s); return half4(MixFog(c.rgb, d.fogCoord), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(A i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = (half3)TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 Frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
