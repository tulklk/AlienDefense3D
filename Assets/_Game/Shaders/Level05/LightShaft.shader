// Level 05 underwater sun shaft: a soft additive ribbon of light falling through the water. The mesh is a unit quad
// (x -0.5..0.5, y 0..1); the vertex shader turns it round the object's own up axis to face the camera (cylindrical
// billboard), so a shaft keeps its width from the high gameplay camera. Object scale: x = width, y = length; tilt
// the object to lean the shaft. Soft edges, faded ends, slow drifting streaks and a gentle breathing pulse; fades
// out near the camera so it never fills the screen. No depth write, no textures. Not for static batching (the
// object matrix is the shaft frame).
Shader "AlienDefense/Level05/LightShaft"
{
    Properties
    {
        _Color ("Colour (alpha = strength)", Color) = (0.6, 1, 0.95, 0.22)
        _StreakSpeed ("Streak Speed", Float) = 0.12
        _Pulse ("Pulse Amount", Range(0, 1)) = 0.35
        _NearFade ("Camera Fade Distance (m)", Float) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _L05CausticsOff;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _StreakSpeed;
                half _Pulse;
                float _NearFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 data : TEXCOORD1; // x = camera fade, y = phase, z = unused
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                float3 axis = mul((float3x3)GetObjectToWorldMatrix(), float3(0, 1, 0));
                float width = length(mul((float3x3)GetObjectToWorldMatrix(), float3(1, 0, 0)));
                float3 toCamera = _WorldSpaceCameraPos - (origin + axis * 0.5);
                float3 right = cross(normalize(axis), normalize(toCamera));
                right = dot(right, right) > 1e-5 ? normalize(right) : float3(1, 0, 0);
                float3 positionWS = origin + axis * input.positionOS.y + right * input.positionOS.x * width;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = float2(input.positionOS.x + 0.5, input.positionOS.y);
                float distanceToCamera = length(_WorldSpaceCameraPos - positionWS);
                output.data = float3(saturate((distanceToCamera - _NearFade * 0.5) / max(_NearFade, 0.1)), dot(origin.xz, float2(0.13, 0.29)), 0);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float x = input.uv.x * 2.0 - 1.0;
                half side = saturate(1.0 - x * x);
                side *= side;
                half ends = smoothstep(0.0, 0.25, input.uv.y) * smoothstep(1.0, 0.55, input.uv.y);
                float t = _Time.y * _StreakSpeed + input.data.y;
                half streaks = 0.65 + 0.35 * sin(x * 7.0 + sin(input.uv.y * 3.0 + t * 2.0) * 1.5 + t * 6.0);
                half pulse = 1.0 - _Pulse * (0.5 + 0.5 * sin(_Time.y * 0.5 + input.data.y * 3.0));
                half alpha = _Color.a * side * ends * streaks * pulse * input.data.x * (1.0 - _L05CausticsOff * 0.5);
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
