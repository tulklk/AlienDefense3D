// Galactic Saucer CARD ARTWORK shader (Editor rendering only - never referenced by a game asset, so it is not built).
// Stylized cartoon look for the offline card illustrations: soft two-tone cel shading with a coloured shadow, a second
// subtle band for volume, a toy-like glossy highlight blob, a top-weighted rim light and a cartoon chrome band on metals
// (reflection-up gradient). The light direction / colours are material properties, so renders do not depend on the
// scene lighting. SaucerCardArtRenderer swaps URP Lit materials for instances of this shader during the render only.
Shader "Hidden/AlienDefense/SaucerCardToon"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _MapStrength ("Texture Strength", Range(0, 1)) = 0.45
        _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _LightDir ("Light Direction (world)", Vector) = (-0.4, 0.8, 0.5, 0)
        _ShadowColor ("Shadow Tint", Color) = (0.42, 0.45, 0.78, 1)
        _ShadowStep ("Shadow Step", Range(0, 1)) = 0.42
        _ShadowSoft ("Shadow Softness", Range(0.01, 0.5)) = 0.14
        _AmbientTop ("Ambient Top", Color) = (0.55, 0.65, 0.95, 1)
        _AmbientBottom ("Ambient Bottom", Color) = (0.2, 0.22, 0.38, 1)
        _SpecPower ("Gloss Size", Range(4, 256)) = 48
        _SpecStrength ("Gloss Strength", Range(0, 2)) = 0.6
        _Metallic ("Metallic", Range(0, 1)) = 0
        _RimColor ("Rim Color", Color) = (0.75, 0.9, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.7
        _Saturation ("Saturation", Range(0, 2)) = 1.12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Name "CardToon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _MapStrength;
                half4 _EmissionColor;
                float4 _LightDir;
                half4 _ShadowColor;
                half _ShadowStep;
                half _ShadowSoft;
                half4 _AmbientTop;
                half4 _AmbientBottom;
                half _SpecPower;
                half _SpecStrength;
                half _Metallic;
                half4 _RimColor;
                half _RimStrength;
                half _Saturation;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                half3 v = normalize(input.viewWS);
                half3 l = normalize(_LightDir.xyz);
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 albedo = _BaseColor.rgb * lerp(half3(1, 1, 1), tex, _MapStrength);

                // two-tone cel shading with a coloured (never black) shadow + a subtle second band for volume
                half w = dot(n, l) * 0.5h + 0.5h;
                half lit = smoothstep(_ShadowStep - _ShadowSoft, _ShadowStep + _ShadowSoft, w);
                half3 col = albedo * lerp(_ShadowColor.rgb, half3(1, 1, 1), lit);
                col *= lerp(0.9h, 1.06h, smoothstep(0.68h, 0.86h, w));
                col += albedo * lerp(_AmbientBottom.rgb, _AmbientTop.rgb, n.y * 0.5h + 0.5h) * 0.28h;

                // cartoon chrome: reflection pointing up = bright band, down = darker (metals only)
                half3 r = reflect(-v, n);
                half band = smoothstep(-0.05h, 0.12h, r.y) - 0.55h * smoothstep(0.55h, 0.75h, r.y) * 0.4h;
                col *= lerp(1.0h, lerp(0.7h, 1.22h, band), _Metallic);

                // toy-like glossy highlight blob
                half3 h = normalize(l + v);
                half s = pow(saturate(dot(n, h)), _SpecPower);
                half spec = smoothstep(0.35h, 0.55h, s) * _SpecStrength;
                col += lerp(half3(1, 1, 1), albedo * 1.4h + 0.3h, _Metallic * 0.5h) * spec;

                // rim light, stronger on the upper side
                half f = pow(1.0h - saturate(dot(n, v)), 3.0h);
                half rim = smoothstep(0.25h, 0.6h, f) * saturate(n.y * 0.7h + 0.55h);
                col += _RimColor.rgb * rim * _RimStrength * 0.6h;

                col += _EmissionColor.rgb;
                half luma = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(luma.xxx, col, _Saturation);
                col = max(col, 0);
                // soft shoulder: whites stay painted (no clipped white blobs), colours keep their hue
                half peak = max(col.r, max(col.g, col.b));
                if (peak > 0.78h)
                {
                    half over = peak - 0.78h;
                    col *= (0.78h + over / (1.0h + over * 3.5h)) / peak;
                }

                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
