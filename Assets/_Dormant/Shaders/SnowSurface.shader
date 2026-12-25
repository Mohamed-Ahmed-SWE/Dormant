// Dormant/SnowSurface: URP lit surface with
//  - world-space triplanar texturing (so scaled blocks never stretch their texture), or ordinary UVs for imported models,
//  - snow that settles on every upward-facing surface (world normal), with its own albedo and sparkle,
//  - optional alpha clip and two-sided lighting for foliage cards.
Shader "Dormant/SnowSurface"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Normal (GL)", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        _ARMMap ("AO (R) Rough (G) Metal (B)", 2D) = "white" {}
        _Smoothness ("Smoothness Scale", Range(0,1)) = 1
        _Metallic ("Metallic Scale", Range(0,1)) = 0
        [Toggle(_TRIPLANAR)] _Triplanar ("World Triplanar", Float) = 0
        _TriTiling ("Triplanar Metres Per Tile", Float) = 4

        _SnowMap ("Snow Albedo", 2D) = "white" {}
        [Normal] _SnowBump ("Snow Normal", 2D) = "bump" {}
        _SnowColor ("Snow Tint", Color) = (0.9,0.93,1,1)
        _SnowTiling ("Snow Metres Per Tile", Float) = 3
        _SnowAmount ("Snow Amount", Range(0,1)) = 0.45
        _SnowSharpness ("Snow Edge Sharpness", Range(1,30)) = 8
        _SnowSmoothness ("Snow Smoothness", Range(0,1)) = 0.35

        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
        TEXTURE2D(_ARMMap);   SAMPLER(sampler_ARMMap);
        TEXTURE2D(_SnowMap);  SAMPLER(sampler_SnowMap);
        TEXTURE2D(_SnowBump); SAMPLER(sampler_SnowBump);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            float _TriTiling;
            half4 _SnowColor;
            float _SnowTiling;
            half _SnowAmount;
            half _SnowSharpness;
            half _SnowSmoothness;
            half _Cutoff;
            half4 _EmissionColor;
        CBUFFER_END

        // alpha only (shadow / depth passes)
        half SampleAlpha(float2 uv, float3 positionWS, float3 normalWS)
        {
        #if defined(_TRIPLANAR)
            float3 b = pow(abs(normalWS), 4); b /= dot(b, 1);
            float s = 1.0 / max(_TriTiling, 0.001);
            half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.zy * s).a * b.x
                   + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.xz * s).a * b.y
                   + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, positionWS.xy * s).a * b.z;
            return a * _BaseColor.a;
        #else
            return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a;
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Whiteout-blended triplanar normal (world space).
            float3 TriNormal(TEXTURE2D_PARAM(tex, samp), float3 pos, float3 n, float s, half scale, float3 blend)
            {
                half3 tx = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, pos.zy * s), scale);
                half3 ty = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, pos.xz * s), scale);
                half3 tz = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, samp, pos.xy * s), scale);
                tx = half3(tx.xy + n.zy, abs(tx.z) * n.x);
                ty = half3(ty.xy + n.xz, abs(ty.z) * n.y);
                tz = half3(tz.xy + n.xy, abs(tz.z) * n.z);
                return normalize(tx.zyx * blend.x + ty.xzy * blend.y + tz.xyz * blend.z);
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 geoN = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 tangent = i.tangentWS.xyz * IS_FRONT_VFACE(face, 1.0, -1.0);

                half4 albedo; half3 arm; float3 N;
            #if defined(_TRIPLANAR)
                float3 blend = pow(abs(geoN), 4); blend /= dot(blend, 1);
                float s = 1.0 / max(_TriTiling, 0.001);
                albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.positionWS.zy * s) * blend.x
                       + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.positionWS.xz * s) * blend.y
                       + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.positionWS.xy * s) * blend.z;
                arm = SAMPLE_TEXTURE2D(_ARMMap, sampler_ARMMap, i.positionWS.zy * s).rgb * blend.x
                    + SAMPLE_TEXTURE2D(_ARMMap, sampler_ARMMap, i.positionWS.xz * s).rgb * blend.y
                    + SAMPLE_TEXTURE2D(_ARMMap, sampler_ARMMap, i.positionWS.xy * s).rgb * blend.z;
                N = TriNormal(TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), i.positionWS, geoN, s, _BumpScale, blend);
            #else
                albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                arm = SAMPLE_TEXTURE2D(_ARMMap, sampler_ARMMap, i.uv).rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 bitangent = i.tangentWS.w * cross(geoN, tangent);
                N = normalize(TransformTangentToWorld(nTS, half3x3(tangent, bitangent, geoN)));
            #endif
                albedo *= _BaseColor;

            #if defined(_ALPHATEST_ON)
                clip(albedo.a - _Cutoff);
            #endif

                // snow: settles where the surface (and the detail normal) faces up
                float up = lerp(geoN.y, N.y, 0.5);
                float threshold = 1.0 - _SnowAmount * 1.4;
                half snow = saturate((up - threshold) * _SnowSharpness);
                snow *= step(0.001, _SnowAmount);
                float2 snowUV = i.positionWS.xz / max(_SnowTiling, 0.001);
                half3 snowAlbedo = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, snowUV).rgb * _SnowColor.rgb;
                half3 snowNTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_SnowBump, sampler_SnowBump, snowUV), 0.6);
                float3 snowN = normalize(float3(snowNTS.x, snowNTS.z, snowNTS.y) + geoN * 0.5);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = lerp(albedo.rgb, snowAlbedo, snow);
                sd.alpha = 1;
                sd.metallic = lerp(arm.b * _Metallic, 0, snow);
                sd.smoothness = lerp((1.0 - arm.g) * _Smoothness, _SnowSmoothness, snow);
                sd.occlusion = lerp(arm.r, 1, snow * 0.7);
                sd.emission = _EmissionColor.rgb;
                sd.specular = 0;
                sd.normalTS = half3(0, 0, 1);

                InputData id = (InputData)0;
                id.positionWS = i.positionWS;
                id.positionCS = i.positionCS;
                id.normalWS = normalize(lerp(N, snowN, snow));
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                id.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                id.fogCoord = i.fogFactor;
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                id.bakedGI = SampleSH(id.normalWS);
                id.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(id, sd);
                color.rgb = MixFog(color.rgb, id.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 L = normalize(_LightPosition - posWS);
            #else
                float3 L = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, L));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.positionWS = posWS;
                o.normalWS = nWS;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
            #if defined(_ALPHATEST_ON)
                clip(SampleAlpha(i.uv, i.positionWS, normalize(i.normalWS)) - _Cutoff);
            #endif
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half Frag(Varyings i) : SV_Target
            {
            #if defined(_ALPHATEST_ON)
                clip(SampleAlpha(i.uv, i.positionWS, normalize(i.normalWS)) - _Cutoff);
            #endif
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
            #if defined(_ALPHATEST_ON)
                clip(SampleAlpha(i.uv, i.positionWS, n) - _Cutoff);
            #endif
                return half4(NormalizeNormalPerPixel(n), 0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
