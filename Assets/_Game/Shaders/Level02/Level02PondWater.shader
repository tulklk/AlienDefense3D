// Stylized fish-lake surface for Level 02. One transparent draw: vertex colour (deep teal centre -> light rim,
// alpha lower in the shallows so the lake bed and the fish read through), two scrolling sine ripple fields that
// tilt a fake normal for a moving sun glint, ambient SH + main light + fog. No reflections, no depth texture, no
// textures - cheap enough for mid-range Android. Vertex colours are authored as sRGB (Linear project).
Shader "AlienDefense/Level02/PondWater"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _RippleScale ("Ripple Scale", Range(0.1, 4)) = 1.3
        _RippleSpeed ("Ripple Speed", Range(0, 4)) = 0.8
        _RippleStrength ("Ripple Normal Strength", Range(0, 1)) = 0.35
        _GlintColor ("Glint Colour", Color) = (1, 1, 0.92, 1)
        _GlintPower ("Glint Power", Range(4, 256)) = 48
        _GlintStrength ("Glint Strength", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _RippleScale;
                half _RippleSpeed;
                half _RippleStrength;
                half4 _GlintColor;
                half _GlintPower;
                half _GlintStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                half4 c = input.color;
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c.rgb = SRGBToLinear(c.rgb);
            #endif
                output.color = c * _Tint;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz * _RippleScale;
                float t = _Time.y * _RippleSpeed;
                // two crossing wave trains -> slope of a height field = fake normal
                float2 d1 = float2(0.8, 0.6);
                float2 d2 = float2(-0.45, 0.9);
                float w1 = cos(dot(p, d1) * 2.1 + t * 1.7);
                float w2 = cos(dot(p, d2) * 3.3 - t * 1.3);
                float2 slope = (d1 * w1 * 0.6 + d2 * w2 * 0.4) * _RippleStrength;
                half3 normal = normalize(half3(-slope.x, 1.0, -slope.y));

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(normal, mainLight.direction));
                half3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 halfDir = normalize(mainLight.direction + viewDir);
                half glint = pow(saturate(dot(normal, halfDir)), _GlintPower) * _GlintStrength;

                half3 color = input.color.rgb * (mainLight.color * (0.55h + 0.45h * ndl) + SampleSH(normal) * 0.6h);
                color += _GlintColor.rgb * mainLight.color * glint;
                // faint lighter crests
                color += (w1 * w2 > 0.6 ? 0.04h : 0.0h);
                color = MixFog(color, input.fogFactor);
                half alpha = saturate(input.color.a + glint * 0.3h);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
