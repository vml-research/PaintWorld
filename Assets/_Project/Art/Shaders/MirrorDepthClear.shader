// 거울 영역(스텐실 = _StencilRef)의 깊이를 가장 먼 값으로 비운다 (색은 쓰지 않음).
// 거울 속 아바타는 거울면 "뒤"에 있으므로, 거울이 벽에 붙어 있으면 벽 깊이에 가려 보이지 않는다.
// MirrorStencilMask(큐 2498) 다음, 거울 속 아바타(AfterRenderingOpaques)보다 먼저 그려져 그 문제를 막는다.
// 거울 영역의 빈 곳에는 이후 하늘(skybox)이 그려진다.
Shader "JobExperience/MirrorDepthClear"
{
    Properties
    {
        [IntRange] _StencilRef ("Stencil Ref", Range(0, 255)) = 64
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+499" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "MirrorDepthClear"
            Tags { "LightMode" = "UniversalForward" }

            ColorMask 0
            ZWrite On
            ZTest Always
            Cull Back

            Stencil
            {
                Ref [_StencilRef]
                Comp Equal
                Pass Keep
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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input, out float depth : SV_Depth) : SV_Target
            {
                #if UNITY_REVERSED_Z
                    depth = 0.0;
                #else
                    depth = 1.0;
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
