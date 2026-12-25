Shader "Dormant/Water"
{
    // Simple dark-sea shader for the Nightmare maps (URP, forward, transparent).
    // Rolling swell normals from a few analytic sine waves (no textures), fresnel reflection, moonlight glints, faint foam, fog.
    Properties
    {
        _DeepColor ("Deep colour", Color) = (0.015, 0.05, 0.075, 1)
        _ShallowColor ("Shallow colour", Color) = (0.05, 0.16, 0.20, 1)
        _SkyColor ("Reflection colour", Color) = (0.22, 0.30, 0.40, 1)
        _WaveScale ("Wave steepness", Range(0, 1)) = 0.22
        _WaveSpeed ("Wave speed", Range(0, 3)) = 0.7
        _Opacity ("Opacity", Range(0, 1)) = 0.88
        _GlintTightness ("Glint tightness", Range(8, 500)) = 110
        _Foam ("Foam", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _SkyColor;
                float _WaveScale;
                float _WaveSpeed;
                half _Opacity;
                float _GlintTightness;
                half _Foam;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // one sine wave: returns height, accumulates slope
            float Wave(float2 p, float2 dir, float freq, float speed, float amp, float t, inout float2 slope)
            {
                float k = 6.2831853 * freq;
                float ph = dot(p, normalize(dir)) * k + t * speed;
                slope += normalize(dir) * (cos(ph) * k * amp);
                return sin(ph) * amp;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 p = i.positionWS.xz;
                float2 slope = 0;
                float h = 0;
                h += Wave(p, float2(0.9, 0.4), 0.055, 0.8, 1.00, t, slope);
                h += Wave(p, float2(-0.5, 0.8), 0.13, 1.1, 0.55, t, slope);
                h += Wave(p, float2(0.2, -0.9), 0.31, 1.5, 0.22, t, slope);

                float3 camPos = GetCameraPositionWS();
                float dist = distance(camPos, i.positionWS);
                float far = saturate(dist / 220.0);
                float steep = _WaveScale * (1.0 - 0.85 * far);          // calmer with distance, avoids shimmering
                float3 n = normalize(float3(-slope.x * steep, 1.0, -slope.y * steep));
                float3 V = normalize(camPos - i.positionWS);
                Light mainLight = GetMainLight();
                float fres = pow(1.0 - saturate(dot(n, V)), 3.5);

                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(0.30 + far * 0.7));
                col = lerp(col, _SkyColor.rgb, saturate(fres * 0.9 + far * 0.2));
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(n, H)), max(_GlintTightness, 8.0));
                col += mainLight.color * spec * 1.3;

                float crest = smoothstep(0.62, 0.95, h / 1.77 * 0.5 + 0.5);
                col += crest * _Foam * (1.0 - far) * half3(0.42, 0.50, 0.55);

                half alpha = saturate(lerp(_Opacity * 0.82, 1.0, fres) + crest * _Foam * 0.2);
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
