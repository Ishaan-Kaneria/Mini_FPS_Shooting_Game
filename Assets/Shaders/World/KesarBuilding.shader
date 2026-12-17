// The 22 finished Kesar buildings (trial, 2026-12-16): FPSKit/BuildingArray with two things a copy has of its own, both packed in
// one number per renderer (MeshRenderer.SetShaderUserValue), so copies share meshes and materials and stay in one SRP batch:
//   bit 0 painted, bits 1-5 wall, 6-10 band, 11-14 roof colour (KesarPaint, from the placement's permanent id);
//   bits 16-21 how far a fade is, bit 22 fading out (only the _KESAR_FADE variant, used for the half second of a change).
// The surface is in the mesh: uv0 = texture uv, uv1.x = slice / 255, uv1.y = smoothness, uv1.z = part / 255 (1 wall, 2 band,
// 3 roof), colour rgb = tint (sRGB), colour a = metallic.
Shader "FPSKit/KesarBuilding"
{
    Properties
    {
        [NoScaleOffset] _Surfaces ("Surface array", 2DArray) = "white" {}
        _Tint ("This copy's colour (white = as designed)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D_ARRAY(_Surfaces); SAMPLER(sampler_Surfaces);
        CBUFFER_START(UnityPerMaterial)
            float4 _Surfaces_TexelSize; half4 _Tint;
        CBUFFER_END

        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float4 part : TEXCOORD1; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };

        float4 _KesarWalls[32], _KesarBands[32], _KesarRoofs[16];   // linear rgb, and the surface slice (0 = keep the model's)

        // the tint and the slice of this vertex, in this copy's colours
        void Paint(A i, out half3 tint, out float slice)
        {
            tint = SRGBToLinear(i.color.rgb); slice = round(i.part.x * 255.0);
            uint u = unity_RendererUserValue, part = (uint)round(i.part.z * 255.0);
            if ((u & 1u) == 0u || part == 0u) return;
            float4 c = part == 1u ? _KesarWalls[(u >> 1) & 31u] : part == 2u ? _KesarBands[(u >> 6) & 31u] : _KesarRoofs[(u >> 11) & 15u];
            tint = (half3)c.rgb; if (c.w > 0.5) slice = c.w;
        }

        void Fade(float4 positionCS)
        {
            #if defined(_KESAR_FADE)
                uint u = unity_RendererUserValue; float f = ((u >> 16) & 63u) / 63.0;
                float n = InterleavedGradientNoise(positionCS.xy, 0) * 0.98 + 0.01;
                clip((u >> 22) & 1u ? n - f : f - n);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_local_fragment _ _KESAR_FADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct V
            {
                float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2;
                half4 fogAndVertexLight : TEXCOORD3; half3 sh : TEXCOORD4; half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
            };

            V Vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = (half3)TransformObjectToWorldNormal(i.normalOS);
                half3 tint; float slice; Paint(i, tint, slice);
                o.uv = float4(i.uv, slice, i.part.y);
                o.color = half4(tint, i.color.a);
                o.fogAndVertexLight = half4(ComputeFogFactor(o.positionCS.z), VertexLighting(o.positionWS, o.normalWS));
                o.sh = SampleSHVertex(o.normalWS);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                Fade(i.positionCS);
                SurfaceData s = (SurfaceData)0;
                s.albedo = SAMPLE_TEXTURE2D_ARRAY(_Surfaces, sampler_Surfaces, i.uv.xy, round(i.uv.z)).rgb * i.color.rgb * _Tint.rgb;
                s.metallic = i.color.a; s.smoothness = i.uv.w; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = (InputData)0;
                d.positionWS = i.positionWS; d.positionCS = i.positionCS;
                d.normalWS = NormalizeNormalPerPixel(i.normalWS);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.fogAndVertexLight.x);
                d.vertexLighting = i.fogAndVertexLight.yzw;
                d.bakedGI = SampleSHPixel(i.sh, d.normalWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, d.fogCoord);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 Vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.positionOS.xyz); float3 n = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 l = normalize(_LightPosition - p);
                #else
                    float3 l = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return 0; }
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
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _KESAR_FADE
            float4 Vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { Fade(positionCS); return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _KESAR_FADE
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V Vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = (half3)TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 Frag(V i) : SV_Target { Fade(i.positionCS); return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
