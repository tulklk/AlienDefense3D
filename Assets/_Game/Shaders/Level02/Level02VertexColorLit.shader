// Flat-coloured low-poly surfaces for Level_02 (cliffs and the generated building/prop kit). The meshes carry one
// colour per face in their vertex colours, so a whole building - or a whole cliff chunk - is one draw with one shared
// material. Main light (with its shadows) + ambient SH + fog, a ShadowCaster and a DepthOnly pass. SRP-Batcher
// compatible, mobile-friendly: no textures at all.
// Optional wind sway (farm crops): vertices whose colour alpha is below 1 bend sideways by (1 - alpha) * _WindStrength.
// Every older mesh has alpha 1 and the default _WindStrength is 0, so nothing else moves.
Shader "AlienDefense/Level02/VertexColorLit"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _AmbientBoost ("Ambient Boost", Range(0, 2)) = 1.0
        _ShadowStrength ("Received Shadow Strength", Range(0, 1)) = 0.6
        _WindStrength ("Wind Strength (m)", Range(0, 1)) = 0
        _WindSpeed ("Wind Speed", Range(0, 6)) = 1.6
        _WindFrequency ("Wind Spatial Frequency", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _AmbientBoost;
            half _ShadowStrength;
            half _WindStrength;
            half _WindSpeed;
            half _WindFrequency;
        CBUFFER_END

        // Sideways sway in world space; sway = 1 - vertex alpha (0 for every rigid mesh).
        float3 ApplyWind(float3 positionWS, half sway)
        {
            float phase = _Time.y * _WindSpeed + dot(positionWS.xz, float2(0.37, 0.23)) * _WindFrequency * 6.0;
            float wave = sin(phase) + 0.45 * sin(phase * 2.3 + 1.7);
            positionWS.xz += float2(0.8, 0.45) * (wave * _WindStrength * sway);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), 1.0h - input.color.a);
                float4 positionCS = TransformWorldToHClip(positionWS);
                output.positionCS = positionCS;
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // Vertex colours are authored as sRGB; Unity does not convert them, so do it here in Linear projects.
                half4 vertexColor = input.color;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                vertexColor.rgb = SRGBToLinear(vertexColor.rgb);
            #endif
                output.color = vertexColor * _BaseColor;
                output.fogFactor = ComputeFogFactor(positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = lerp(1.0h, mainLight.shadowAttenuation, _ShadowStrength);
                half ndl = saturate(dot(normal, mainLight.direction));
                half3 lighting = mainLight.color * (ndl * shadow) + SampleSH(normal) * _AmbientBoost;
                half3 color = input.color.rgb * lighting;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(ShadowAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(ApplyWind(TransformObjectToWorld(input.positionOS.xyz), 1.0h - input.color.a));
            }

            half DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
