// UFO Base headquarters: the energy glass dome. Built for the top-down gameplay camera: the glass is almost clear
// where it faces the camera (the alien crew under it stays readable) and only the rim, a thin lat/long energy grid,
// a slow sweep band and one soft sun highlight are drawn. One transparent layer (front faces only, no ZWrite, no
// grab pass / refraction), premultiplied blending. Expects a lathe hemisphere: U around, V from rim (0) to top (1).
Shader "AlienDefense/BaseHQ Glass Dome"
{
    Properties
    {
        _Tint ("Glass Tint", Color) = (0.55, 0.92, 1, 1)
        _CenterAlpha ("Alpha Facing Camera", Range(0, 1)) = 0.06
        _RimAlpha ("Alpha At Rim", Range(0, 1)) = 0.55
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.6
        [HDR] _RimColor ("Rim Glow", Color) = (0.35, 1.1, 1.4, 1)
        [HDR] _GridColor ("Grid Lines", Color) = (0.45, 1.3, 1.6, 1)
        _GridU ("Grid Meridians", Float) = 16
        _GridV ("Grid Parallels", Float) = 6
        _GridWidth ("Grid Line Width (px)", Range(0, 3)) = 0.6
        _GridTopFade ("Grid Fade Towards Top", Range(0, 1)) = 0.75
        [HDR] _SweepColor ("Sweep Band", Color) = (0.5, 1.4, 1.7, 1)
        _SweepSpeed ("Sweep Speed (cycles/s)", Float) = 0.12
        _SpecPower ("Highlight Power", Range(8, 256)) = 90
        _SpecStrength ("Highlight Strength", Range(0, 2)) = 0.55
        [HDR] _AlertColor ("Alert Color", Color) = (1.5, 0.2, 0.15, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BaseHqGlassDome"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _CenterAlpha;
                half _RimAlpha;
                half _RimPower;
                half4 _RimColor;
                half4 _GridColor;
                float _GridU;
                float _GridV;
                half _GridWidth;
                half _GridTopFade;
                half4 _SweepColor;
                float _SweepSpeed;
                half _SpecPower;
                half _SpecStrength;
                half4 _AlertColor;
            CBUFFER_END

            half _AlienBaseAlert; // global
            half _AlienBaseDamage; // global 0..1, BaseDamageVfxController (critical base health): unstable dome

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
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(position.positionWS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            // Anti-aliased line every whole unit of x, about widthPx pixels wide.
            half GridLine(float x, half widthPx)
            {
                float distance = abs(frac(x + 0.5) - 0.5) / max(fwidth(x), 1e-5);
                return 1.0h - saturate(distance - widthPx);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = normalize(input.viewWS);
                half facing = saturate(dot(normal, view));
                half fresnel = pow(1.0h - facing, _RimPower);

                half alpha = lerp(_CenterAlpha, _RimAlpha, fresnel);
                half3 color = _Tint.rgb * alpha + _RimColor.rgb * fresnel * 0.6h;

                half topFade = 1.0h - _GridTopFade * smoothstep(0.55h, 0.98h, input.uv.y);
                half grid = max(GridLine(input.uv.x * _GridU, _GridWidth), GridLine(input.uv.y * _GridV, _GridWidth)) * topFade;
                color += _GridColor.rgb * grid * 0.35h;
                alpha += grid * 0.16h;

                half band = input.uv.y - frac(_Time.y * _SweepSpeed);
                half sweep = exp(-band * band * 900.0h) * topFade;
                color += _SweepColor.rgb * sweep * 0.45h;
                alpha += sweep * 0.08h;

                Light sun = GetMainLight();
                half3 halfVector = normalize(sun.direction + view);
                half highlight = pow(saturate(dot(normal, halfVector)), _SpecPower) * _SpecStrength;
                color += sun.color * highlight;
                alpha += highlight * 0.5h;

                half alert = saturate(_AlienBaseAlert) * (0.5h + 0.5h * sin(_Time.y * 14.0h));
                color = lerp(color, _AlertColor.rgb * (fresnel + 0.15h), alert * 0.6h);
                alpha = saturate(alpha + alert * 0.12h);

                // critical base damage: irregular flicker, cyan -> violet drift, a weak ripple running down, a thinner shell
                half damage = saturate(_AlienBaseDamage);
                half flicker = 0.5h + 0.5h * sin(_Time.y * 23.0h) * sin(_Time.y * 7.3h + input.uv.x * 12.0h);
                half unstable = damage * flicker;
                half ripplePos = frac(input.uv.y * 2.5h - _Time.y * 0.85h) - 0.5h;
                half ripple = exp(-ripplePos * ripplePos * 140.0h) * damage;
                color = lerp(color, color * (1.0h - 0.4h * unstable) + half3(0.55h, 0.2h, 1.0h) * (fresnel + 0.2h) * unstable * 0.35h, damage);
                color += half3(0.5h, 0.32h, 1.0h) * ripple * (fresnel + 0.25h) * 0.35h;
                alpha = saturate(alpha * (1.0h - 0.3h * unstable) + ripple * 0.05h);

                color = MixFogColor(color, half3(0, 0, 0), input.fogFactor); // premultiplied: fog fades the glow
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
