// Galactic Saucer pearlescent armour (mobile): Lambert main light + spherical-harmonics ambient, Blinn specular, and a
// view-angle iridescent sheen (cyan -> violet -> gold palette) that grows towards the silhouette. Optional panel texture
// (RGB multiplier). Opaque, one pass, no shadow sampling, SRP Batcher compatible.
Shader "AlienDefense/Saucer Pearl"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.96, 0.95, 0.98, 1)
        _BaseMap ("Panel Texture (RGB multiplier)", 2D) = "white" {}
        _IriStrength ("Iridescence Strength", Range(0, 1.5)) = 0.65
        _IriScale ("Iridescence Bands", Range(0.2, 4)) = 1.3
        _IriOffset ("Iridescence Hue Offset", Range(0, 1)) = 0.55
        _FresnelPower ("Fresnel Power", Range(0.5, 6)) = 2.2
        _SpecPower ("Specular Power", Range(4, 256)) = 64
        _SpecStrength ("Specular Strength", Range(0, 2)) = 0.7
        _Ambient ("Ambient Boost", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "Pearl"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _IriStrength;
                half _IriScale;
                half _IriOffset;
                half _FresnelPower;
                half _SpecPower;
                half _SpecStrength;
                half _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(input.viewWS);
                half3 albedo = _BaseColor.rgb * SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;

                Light sun = GetMainLight();
                half ndl = saturate(dot(n, sun.direction));
                half3 color = albedo * (sun.color * ndl + SampleSH(n) * _Ambient);

                half facing = saturate(dot(n, v));
                half fresnel = pow(1.0h - facing, _FresnelPower);
                half t = fresnel * _IriScale + _IriOffset + n.y * 0.15h;
                half3 iri = 0.5h + 0.5h * cos(6.2831h * (t + half3(0.0h, 0.33h, 0.67h)));
                color = lerp(color, color * 0.6h + iri * 0.75h, saturate(fresnel * _IriStrength));

                half3 h = normalize(sun.direction + v);
                color += sun.color * pow(saturate(dot(n, h)), _SpecPower) * _SpecStrength;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Unlit"
}
