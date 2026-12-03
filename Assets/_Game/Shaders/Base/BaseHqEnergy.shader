// UFO Base headquarters: one cheap unlit "energy" shader for every glowing part of the base - light strips, the
// fence shield, hologram screens, the landing pad's running lights, the energy core, beacons. Everything moves in
// the shader (scroll, pulse, running wave, flipbook, scanlines), so no script touches these materials per frame.
// Output is premultiplied, so one shader covers opaque (One Zero), additive (One One) and alpha (One OneMinusSrcAlpha).
// _AlienBaseAlert (global, 0..1, set by BaseHeadquartersView while the base is hit) blinks parts with
// _AlertResponse > 0 towards _AlertColor.
Shader "AlienDefense/BaseHQ Energy"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.3, 0.9, 1, 1)
        _MainTex ("Mask (RGB tint, A alpha)", 2D) = "white" {}
        _Scroll ("Scroll UV per second (XY)", Vector) = (0, 0, 0, 0)
        _PulseSpeed ("Pulse Speed (Hz)", Float) = 0
        _PulseAmount ("Pulse Amount", Range(0, 1)) = 0
        _PulsePhaseByU ("Running Wave (cycles along U)", Float) = 0
        _Scanlines ("Scanline Density (0 = off)", Float) = 0
        _Flipbook ("Flipbook (columns, rows, fps, -)", Vector) = (1, 1, 0, 0)
        _FresnelEdge ("Fresnel Edge Boost", Range(0, 4)) = 0
        [HDR] _AlertColor ("Alert Color", Color) = (1.6, 0.18, 0.1, 1)
        _AlertResponse ("Alert Response", Range(0, 1)) = 0
        _DamageResponse ("Base Damage Flicker Response (1 = HQ parts, 0 = UFO cockpit)", Range(0, 1)) = 1
        _Alpha ("Alpha", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BaseHqEnergy"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float4 _Scroll;
                half _PulseSpeed;
                half _PulseAmount;
                half _PulsePhaseByU;
                half _Scanlines;
                float4 _Flipbook;
                half _FresnelEdge;
                half4 _AlertColor;
                half _AlertResponse;
                half _DamageResponse;
                half _Alpha;
            CBUFFER_END

            half _AlienBaseAlert; // global
            half _AlienBaseDamage; // global 0..1, BaseDamageVfxController: failing machinery lights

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
                float2 rawUv : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.rawUv = input.uv;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex) + _Scroll.xy * _Time.y;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceViewDir(position.positionWS);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float frames = max(1.0, _Flipbook.x * _Flipbook.y);
                if (frames > 1.0)
                {
                    float frame = fmod(floor(_Time.y * _Flipbook.z), frames);
                    float column = fmod(frame, _Flipbook.x);
                    float row = _Flipbook.y - 1.0 - floor(frame / _Flipbook.x);
                    uv = (frac(uv) + float2(column, row)) / _Flipbook.xy;
                }

                half4 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half wave = 0.5h + 0.5h * sin((_Time.y * _PulseSpeed + input.rawUv.x * _PulsePhaseByU) * 6.2831853h);
                half pulse = 1.0h - _PulseAmount * wave;
                half scan = _Scanlines > 0.0h ? 0.72h + 0.28h * sin(input.rawUv.y * _Scanlines * 6.2831853h - _Time.y * 5.0h) : 1.0h;
                half facing = saturate(abs(dot(normalize(input.normalWS), normalize(input.viewWS))));
                half fresnel = (1.0h - facing) * (1.0h - facing) * _FresnelEdge;

                half3 color = mask.rgb * _Color.rgb * pulse * scan * (1.0h + fresnel);
                half alpha = saturate(mask.a * _Color.a * _Alpha * lerp(1.0h, pulse, 0.5h));

                half alert = saturate(_AlienBaseAlert) * _AlertResponse;
                half blink = 0.5h + 0.5h * sin(_Time.y * 14.0h);
                color = lerp(color, _AlertColor.rgb * (0.35h + 0.65h * blink) * max(mask.a, 0.35h), alert);

                // critical base damage: lights stutter (hash flicker, different per strip position)
                half damage = saturate(_AlienBaseDamage) * _DamageResponse;
                half cell = floor(_Time.y * 9.0h + input.rawUv.x * 3.0h);
                half rnd = frac(sin(cell * 12.9898h) * 43758.5453h);
                half on = step(0.28h, rnd);
                color *= lerp(1.0h, lerp(0.3h, 1.0h, on), damage * 0.75h);

                color = MixFog(color, input.fogFactor);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
