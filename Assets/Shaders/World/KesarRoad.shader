// Kesar's streets, one surface per tile: paving, lane paint, kerb stone, repairs, drains and damp are all drawn in this one opaque
// picture, so nothing lies on top of the road and nothing can flicker against it. What lies where is in the mesh
// (FPSKitKesarRoads.cs): a surface and at most one detail per face, and the place across and along the street for paint and dust.
Shader "FPSKit/KesarRoad"
{
    Properties
    {
        _Surfaces ("Surfaces (tiling)", 2DArray) = "" {}
        _Details ("Details (cut out)", 2DArray) = "" {}
        _Detail ("Grey detail (tiling)", 2D) = "gray" {}
        _Strength ("Detail strength", Range(0, 1)) = 0.5
        _Dust ("Dust", Color) = (0.69, 0.58, 0.44, 1)
        _Paint ("Road paint", Color) = (0.89, 0.88, 0.84, 1)
        _KerbStone ("Kerb stone: width, surface, size", Vector) = (0.15, 4, 1.5, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #pragma target 3.5
        #pragma require 2darray
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D_ARRAY(_Surfaces); SAMPLER(sampler_Surfaces); TEXTURE2D_ARRAY(_Details); SAMPLER(sampler_Details); TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
        CBUFFER_START(UnityPerMaterial)
            float4 _Detail_ST; half4 _Dust; half4 _Paint; float4 _KerbStone; half _Strength;
        CBUFFER_END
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
            struct A
            {
                float4 positionOS : POSITION; float4 normalOS : NORMAL; half4 tint : COLOR;   // normal.w: how worn (0 to 1); tint.a: how much dust lies along the edge
                float2 uv : TEXCOORD0;      // on the surface picture
                float4 detail : TEXCOORD1;  // on the detail picture; its shine; the surface's shine
                float4 street : TEXCOORD2;  // metres across from the middle, along (0 to 14), half the width, lane width (0: one lane each way)
                float4 codes : TEXCOORD3;   // surface, detail + 1, paint, dust
            };
            struct V
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 normalWS : TEXCOORD1; half4 shFog : TEXCOORD2; float2 uv : TEXCOORD3;
                float4 detail : TEXCOORD4; float4 street : TEXCOORD5; nointerpolation half4 codes : TEXCOORD6; half4 tint : COLOR;
            };
            V Vert(A i)
            {
                V o; o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = half4(TransformObjectToWorldNormal(i.normalOS.xyz), i.normalOS.w);
                o.tint = half4(SRGBToLinear(i.tint.rgb), i.tint.a); o.uv = i.uv; o.detail = i.detail; o.street = i.street; o.codes = half4(round(i.codes.xyz * 255), i.codes.w);
                o.shFog = half4(SampleSHVertex(o.normalWS.xyz), ComputeFogFactor(o.positionCS.z)); return o;
            }
            // how much of this pixel lies within `half width` of the line at zero; never thinner than the pixel, so far paint fades instead of sparkling
            float Line(float x, float halfWidth) { float w = max(fwidth(x), 1e-4); return saturate((halfWidth - abs(x)) / w + 0.5) * saturate(2 * halfWidth / w + 0.35); }
            half4 Frag(V i) : SV_Target
            {
                half3 n = NormalizeNormalPerPixel(i.normalWS.xyz); half wear = i.normalWS.w; float3 p = i.positionWS; half3 an = abs(n);
                float2 w = an.y > 0.6 ? p.xz : (an.x > an.z ? p.zy : p.xy);
                half fine = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, w * 0.5).r - 0.5, broad = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, w * 0.0625).r - 0.5;
                float across = i.street.x, along = i.street.y, halfW = i.street.z, lane = i.street.w; float edge = halfW - abs(across); int paint = (int)i.codes.z;

                // the stone along a footway's road side is kerb stone (codes: paint 4, across = metres from the kerb's face)
                float layer = i.codes.x; float2 uv = i.uv; if (paint == 4 && across < _KerbStone.x) layer = _KerbStone.y;
                half3 c = SAMPLE_TEXTURE2D_ARRAY(_Surfaces, sampler_Surfaces, uv, layer).rgb * i.tint.rgb; half shine = (half)i.detail.w;
                c *= 1 + _Strength * (fine * 0.35 + broad * 0.8);

                // pavements, kerb tops and kerb faces: cracks here and there, more where the street is old. One crack picture in some of the 1.7 m squares, its edge clear, so no seam shows
                if (paint == 4 || paint == 7)
                {
                    float2 q = w / 1.7, cell = floor(q), gx = ddx(q), gy = ddy(q); float h = frac(sin(dot(cell, float2(12.99, 78.23))) * 437.58), h2 = frac(h * 91.7);
                    if (paint == 7) { cell.y = 0; h = frac(sin(cell.x * 12.99 + 3.1) * 437.58); h2 = frac(h * 91.7); q.y = across / 1.7 + 0.2 + h2 * 0.5; } else q = frac(q);
                    q.x = frac(q.x); if (h2 > 0.5) { q.x = 1 - q.x; gx.x = -gx.x; gy.x = -gy.x; }
                    half crack = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Details, sampler_Details, q, _KerbStone.w, gx, gy).a; c *= 1 - crack * 0.6 * (half)step(h, wear * 0.9) * (0.5 + wear);
                }
                // a kerb's face: splashed and dusty at its foot
                if (paint == 7) c = lerp(c, _Dust.rgb * (0.42 + fine * 0.3), (half)saturate(1 - across / 0.11 + broad * 1.2 + fine * 0.5) * (0.3 + 0.5 * wear));

                // wheels polish two bands in each lane; dust gathers where nobody drives
                if (paint == 1 || paint == 6)
                {
                    float own = lane > 0 ? abs(frac(abs(across) / lane) - 0.5) * lane : abs(abs(across) - halfW * 0.5);
                    half track = (half)saturate(1 - abs(own - 0.8) / 0.45); c *= 1 - 0.10 * track * (0.7 + broad); shine += 0.05 * track;
                }
                half dust = (half)saturate((1 - edge / 1.1) * 0.9 * i.tint.a + broad * 1.3 + fine * 0.6) * i.codes.w; dust = max(dust, i.codes.w * (half)saturate(broad * 1.6 - 0.1) * 0.5);
                c = lerp(c, _Dust.rgb * (0.85 + fine * 0.5), dust * 0.7); shine *= 1 - dust * 0.6;

                // paint: 1 the dashed middle and lane lines, 2 a crossing's bars, 3 a stop line
                float white = 0;
                if (paint == 1)
                {
                    float m = along - 6 * floor(along / 6), f = max(fwidth(along), 1e-4), dash = saturate(min(m, 3 - m) / f + 0.5);
                    white = max(Line(across, 0.06), lane > 0 ? Line(abs(across) - lane, 0.05) : 0) * dash;
                }
                else if (paint == 2) { float b = frac(across) - 0.25, f = max(fwidth(across), 1e-4); white = lerp(saturate((0.25 - abs(b)) / f + 0.5), 0.5, saturate(f * 1.5 - 0.4)); }
                else if (paint == 3) white = 1;
                half worn = (half)saturate(0.93 + fine * 0.9 + broad * 0.7); c = lerp(c, _Paint.rgb * (0.94 + fine * 0.2), (half)white * worn * (1 - dust * 0.5));

                // one repair, drain, leaf or damp patch, in the same surface
                float2 dx = ddx(i.detail.xy), dy = ddy(i.detail.xy);
                UNITY_BRANCH if (i.codes.y > 0.5)
                {
                    half4 t = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Details, sampler_Details, i.detail.xy, i.codes.y - 1, dx, dy);
                    c = lerp(c, t.rgb, t.a); shine = lerp(shine, (half)i.detail.z, t.a);
                }
                SurfaceData s = (SurfaceData)0; s.albedo = c; s.smoothness = shine; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0; d.positionWS = p; d.positionCS = i.positionCS; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                d.shadowCoord = TransformWorldToShadowCoord(p); d.fogCoord = InitializeInputDataFog(float4(p, 1), i.shFog.w);
                d.bakedGI = SampleSHPixel(i.shFog.xyz, n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1, 1, 1, 1);
                half4 o = UniversalFragmentPBR(d, s); return half4(MixFog(o.rgb, d.fogCoord), 1);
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
            float4 Vert(float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(v.xyz); }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = (half3)TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 Frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
