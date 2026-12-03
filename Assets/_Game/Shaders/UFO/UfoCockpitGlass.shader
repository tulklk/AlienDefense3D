// UFO cockpit canopy glass (mobile): transparent centre so the AlienDrive pilot reads clearly, Fresnel-defined curved
// edges, a soft tinted body, a cheap fake environment reflection (sky / ground gradient by normal), a stylised highlight
// streak and the main light's specular. The back faces are drawn first, very faint, so the dome reads as a thick shell.
// No grab pass, no refraction, no depth texture. Output is premultiplied (Blend One OneMinusSrcAlpha), ZWrite off.
Shader "AlienDefense/UFO Cockpit Glass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.55, 1.0, 0.86, 1)
        _CenterAlpha ("Centre Opacity", Range(0, 1)) = 0.12
        _EdgeAlpha ("Edge Opacity", Range(0, 1)) = 0.72
        _FresnelPower ("Fresnel Power", Range(0.5, 8)) = 2.6
        [HDR] _RimColor ("Rim Glow", Color) = (0.45, 1.6, 1.25, 1)
        _ReflectTop ("Reflection Sky", Color) = (0.82, 0.95, 1.0, 1)
        _ReflectBottom ("Reflection Ground", Color) = (0.2, 0.26, 0.32, 1)
        _ReflectStrength ("Reflection Strength", Range(0, 1)) = 0.45
        _HighlightDir ("Highlight Direction (object)", Vector) = (-0.45, 0.8, 0.4, 0)
        _HighlightStrength ("Highlight Strength", Range(0, 2)) = 0.9
        _SpecPower ("Specular Power", Range(4, 256)) = 90
        _SpecStrength ("Specular Strength", Range(0, 2)) = 0.6
        _BackFaceAlpha ("Back Face Opacity", Range(0, 1)) = 0.06
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _CenterAlpha;
            half _EdgeAlpha;
            half _FresnelPower;
            half4 _RimColor;
            half4 _ReflectTop;
            half4 _ReflectBottom;
            half _ReflectStrength;
            float4 _HighlightDir;
            half _HighlightStrength;
            half _SpecPower;
            half _SpecStrength;
            half _BackFaceAlpha;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : TEXCOORD0;
            float3 viewWS : TEXCOORD1;
            float3 normalOS : TEXCOORD2;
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
            o.normalOS = input.normalOS;
            o.fogFactor = ComputeFogFactor(p.positionCS.z);
            return o;
        }

        half4 Shade(Varyings input, half sign, half alphaScale)
        {
            half3 n = normalize(input.normalWS) * sign;
            half3 v = normalize(input.viewWS);
            half facing = saturate(dot(n, v));
            half fresnel = pow(1.0h - facing, _FresnelPower);

            half alpha = lerp(_CenterAlpha, _EdgeAlpha, fresnel) * alphaScale;
            half3 color = _Tint.rgb * alpha;

            // cheap environment: sky above, ground below, stronger at grazing angles
            half3 env = lerp(_ReflectBottom.rgb, _ReflectTop.rgb, saturate(n.y * 0.5h + 0.5h));
            color += env * _ReflectStrength * (0.25h + 0.75h * fresnel) * alphaScale;

            // stylised highlight streak (object space, so it stays on the dome as the UFO turns slightly)
            half3 no = normalize(input.normalOS) * sign;
            half streak = smoothstep(0.86h, 0.97h, dot(no, normalize(_HighlightDir.xyz)));
            color += streak * _HighlightStrength * alphaScale;
            alpha += streak * 0.35h * alphaScale;

            Light sun = GetMainLight();
            half3 h = normalize(sun.direction + v);
            half spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecStrength;
            color += sun.color * spec * alphaScale;
            alpha += spec * 0.4h * alphaScale;

            color += _RimColor.rgb * fresnel * 0.35h * alphaScale;
            alpha = saturate(alpha);
            color = MixFogColor(color, half3(0, 0, 0), input.fogFactor);
            return half4(color, alpha);
        }
        ENDHLSL

        // inner wall first, very faint: the dome reads as a shell with thickness
        Pass
        {
            Name "GlassBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragBack
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 FragBack(Varyings input) : SV_Target { return Shade(input, -1.0h, _BackFaceAlpha / max(_EdgeAlpha, 0.01h)); }
            ENDHLSL
        }

        Pass
        {
            Name "GlassFront"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragFront
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            half4 FragFront(Varyings input) : SV_Target { return Shade(input, 1.0h, 1.0h); }
            ENDHLSL
        }
    }

    FallBack Off
}
