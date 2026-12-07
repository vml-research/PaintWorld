// 멀미 방지 비네트. 눈 앞의 구(안쪽 면)에 그려, 시선 중심에서 멀어질수록 검게 덮는다.
// _Intensity 0 = 안 보임, 1 = 가운데 약 55°는 맑고 바깥으로 갈수록 어두워짐(최대 85%). 양쪽 눈(Single Pass Instanced) 모두 각자의 시선 기준으로 계산한다.
Shader "JobExperience/ComfortVignette"
{
    Properties
    {
        _Intensity ("Intensity", Range(0, 1)) = 0
        _Color ("Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Vignette"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionVS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.directionVS = TransformWorldToView(positionWS); // 이 눈 기준 방향 (시선 = -z)
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.directionVS);
                float angle = acos(clamp(-dir.z, -1.0, 1.0));         // 시선과의 각도 (라디안)
                float inner = lerp(1.4, 0.95, _Intensity);            // 맑게 남는 반경: 약 80° → 55°
                half alpha = saturate((angle - inner) / 0.5) * step(0.001, _Intensity) * 0.85; // 가장자리도 완전히 검지 않게
                return half4(_Color.rgb, alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
