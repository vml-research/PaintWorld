// 거울 유리 영역 중 실제로 보이는 곳(앞에 가린 물체가 없는 곳)에 스텐실 값만 쓴다 (색/깊이는 쓰지 않음).
// 불투명 물체를 다 그린 뒤(큐 2498) 그려야 거울 뒤 벽이 아닌, 거울 앞을 가린 물체만 걸러진다.
// 이어서 MirrorDepthClear(큐 2499)가 이 영역의 깊이를 비우고,
// URP Renderer의 "MirrorReflection" RenderObjects 피처가 이 스텐실 값이 있는 곳에만 거울 속 아바타를 그린다.
Shader "JobExperience/MirrorStencilMask"
{
    Properties
    {
        [IntRange] _StencilRef ("Stencil Ref", Range(0, 255)) = 64
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+498" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "StencilMask"
            Tags { "LightMode" = "UniversalForward" }

            ColorMask 0
            ZWrite Off
            Cull Back

            Stencil
            {
                Ref [_StencilRef]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO // Quest Single Pass Instanced: 양쪽 눈 모두 그리기
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
