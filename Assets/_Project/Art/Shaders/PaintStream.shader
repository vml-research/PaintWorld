Shader "JobExperience/PaintStream"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _FlowSpeed ("Flow Speed", Float) = 6
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _FlowSpeed;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float Hash(float p)
            {
                return frac(sin(p * 127.1) * 43758.5453);
            }
            float Noise(float p)
            {
                float cell = floor(p);
                float t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(Hash(cell), Hash(cell + 1.0), t);
            }
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float flow = _Time.y * _FlowSpeed;
                float wave = (Noise(input.uv.x - flow) * 0.65 +
                    Noise(input.uv.x * 2.13 - flow * 1.37 + 17.0) * 0.35) * 2.0 - 1.0;
                float across = (2.0 * input.uv.y - 1.0) / (1.0 + wave * 0.15);
                float n = sqrt(saturate(1.0 - across * across));
                float edge = smoothstep(0.0, 0.25, n);
                float highlight = (1.0 - smoothstep(0.0, 0.08, abs(input.uv.y - 0.35))) * 0.5;
                half4 color = input.color * _BaseColor;
                color.rgb *= lerp(0.65, 1.0, n) * (1.0 + wave * 0.12);
                color.rgb = lerp(color.rgb, half3(1, 1, 1), highlight);
                float tail = saturate((0.7 - input.color.a) / 0.35);
                float breaks = smoothstep(0.25, 0.55, Noise(input.uv.x * 3.7 - flow * 1.8));
                color.a *= edge * lerp(1.0, breaks, tail);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
