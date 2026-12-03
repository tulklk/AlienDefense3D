// Level 05 sea-floor caustics: one additive quad laid a few centimetres over the flat sea floor (terrain + roads)
// of the play area. Projects the same tileable caustics map as SeaLit in world XZ (two scrolling layers,
// min-combined, squared for a sharp web), tinted, faded out with fog so the far haze stays clean. Things standing on
// the floor hide it through the depth test. Global _L05CausticsOff = 1 (Low quality tier) switches it off.
Shader "AlienDefense/Level05/CausticsOverlay"
{
    Properties
    {
        _CausticsMap ("Caustics (R)", 2D) = "black" {}
        _CausticsColor ("Colour", Color) = (0.5, 1, 0.92, 1)
        _CausticsStrength ("Strength", Range(0, 2)) = 0.55
        _CausticsScale ("World Scale (m)", Float) = 7
        _CausticsSpeed ("Speed", Float) = 0.05
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Caustics"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CausticsMap);
            SAMPLER(sampler_CausticsMap);
            float _L05CausticsOff;

            CBUFFER_START(UnityPerMaterial)
                float4 _CausticsMap_ST;
                half4 _CausticsColor;
                half _CausticsStrength;
                float _CausticsScale;
                float _CausticsSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 worldXZ : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.worldXZ = positionWS.xz;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.worldXZ / max(_CausticsScale, 0.5);
                float t = _Time.y * _CausticsSpeed;
                half c1 = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, uv + float2(t, t * 0.6)).r;
                half c2 = SAMPLE_TEXTURE2D(_CausticsMap, sampler_CausticsMap, uv * 1.37 + float2(-t * 0.8, t * 0.45) + 0.31).r;
                half caustic = min(c1, c2);
                half3 colour = _CausticsColor.rgb * pow(caustic, 1.4) * _CausticsStrength * 2.4 * (1.0 - _L05CausticsOff);
                // additive: fade towards black (no light) in the fog instead of towards the fog colour
                colour = MixFogColor(colour, half3(0, 0, 0), input.fog);
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
