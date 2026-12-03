// Level 05 "Abyssal Nexus" opaque material for every SeaKit model (buildings, coral, kelp, creatures, vehicles).
// Stylised lit (soft wrap diffuse + SH ambient + small Blinn highlight + emission + fog) plus two underwater touches:
//  - animated CAUSTICS projected straight down in world space (two scrolling layers of one tileable texture,
//    min-combined), strongest on upward faces, so roofs, domes, coral and the base all catch the moving light;
//  - optional SWAY for kelp / soft coral: a world-space bend that grows with height above _SwayBaseY. It works on
//    static-batched meshes too (only world positions are used).
// Low quality tier: AlienDefense.Environment.UnderwaterAmbienceQuality sets the global _L05CausticsOff = 1.
// One pass + DepthOnly; no textures besides the shared caustics map; SRP-Batcher compatible.
Shader "AlienDefense/Level05/SeaLit"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _CausticsMap ("Caustics (R)", 2D) = "black" {}
        _CausticsColor ("Caustics Colour", Color) = (0.55, 1, 0.95, 1)
        _CausticsStrength ("Caustics Strength", Range(0, 2)) = 0.6
        _CausticsScale ("Caustics World Scale (m)", Float) = 7
        _CausticsSpeed ("Caustics Speed", Float) = 0.05
        _Sway ("Sway (m at 6 m height)", Range(0, 1.5)) = 0
        _SwayBaseY ("Sway Ground Height", Float) = 2
        _SwaySpeed ("Sway Speed", Float) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Smoothness;
            float4 _CausticsMap_ST;
            half4 _CausticsColor;
            half _CausticsStrength;
            float _CausticsScale;
            float _CausticsSpeed;
            float _Sway;
            float _SwayBaseY;
            float _SwaySpeed;
        CBUFFER_END

        float3 ApplySway(float3 positionWS)
        {
            float h = saturate((positionWS.y - _SwayBaseY) / 6.0);
            float bend = h * h * _Sway;
            float phase = dot(positionWS.xz, float2(0.21, 0.17));
            float t = _Time.y * _SwaySpeed;
            // the current flows mostly along +Z (screen right) with a slower cross wobble
            positionWS.z += (sin(t + phase) * 0.7 + 0.35) * bend;
            positionWS.x += sin(t * 0.73 + phase * 1.7) * 0.45 * bend;
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CausticsMap);
            SAMPLER(sampler_CausticsMap);
            float _L05CausticsOff;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Sway > 0.0)
                {
                    positionWS = ApplySway(positionWS);
                }

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 n = normalize(input.normalWS);
                Light light = GetMainLight();
                half ndl = dot(n, light.direction);
                half wrap = saturate(ndl * 0.7 + 0.3);
                half3 albedo = _BaseColor.rgb;
                half3 colour = albedo * (SampleSH(n) + light.color * wrap);

                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 h = normalize(light.direction + viewDir);
                half specPower = exp2(_Smoothness * 9.0 + 1.0);
                colour += light.color * pow(saturate(dot(n, h)), specPower) * _Smoothness * 0.35;

                // caustics: two layers scrolling against each other, min() gives the sharp bright web
                float2 uv = input.positionWS.xz / max(_CausticsScale, 0.5);
                float t = _Time.y * _CausticsSpeed;
                half c1 = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, uv + float2(t, t * 0.6)).r;
                half c2 = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, uv * 1.37 + float2(-t * 0.8, t * 0.45) + 0.31).r;
                half caustic = min(c1, c2);
                half facing = saturate(n.y * 0.75 + 0.3);
                colour += _CausticsColor.rgb * pow(caustic, 1.4) * _CausticsStrength * facing * (1.0 - _L05CausticsOff) * 2.2;

                colour += _EmissionColor.rgb;
                colour = MixFog(colour, input.fog);
                return half4(colour, 1.0);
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(DepthAttributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Sway > 0.0)
                {
                    positionWS = ApplySway(positionWS);
                }

                return TransformWorldToHClip(positionWS);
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
