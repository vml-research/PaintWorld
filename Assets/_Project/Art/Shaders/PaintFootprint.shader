// 물감 발자국 하나 (텍스처 없이 신발 바닥 모양). 바닥에 누운 판에 그린다 — 판 UV y = 앞(발끝) 방향.
//   - 모양: 뒤꿈치는 좁고 앞은 넓은 신발 밑창(굵어지는 캡슐) + 가로 밑창 무늬, 잡음으로 번진 가장자리, 왼발은 좌우 반전(_Mirror)
//   - 진하기(_Strength): 물감을 밟은 뒤 걸음마다 옅어짐
//   - 사라짐: 찍힌 시각(_BirthTime, _Time.y 기준)에서 8~10초 사이
// 색·진하기·시각은 MaterialPropertyBlock으로 넣는다 (PaintFootsteps).
Shader "JobExperience/PaintFootprint"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0, 0, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _BirthTime ("Birth Time", Float) = 0
        _Mirror ("Mirror (left foot)", Float) = 0
        _Seed ("Seed", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Footprint"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Strength;
                float _BirthTime;
                half _Mirror;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x),
                            lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 판은 폭 0.12 m × 길이 0.26 m → 길이 기준 좌표로 바꿔 모양이 찌그러지지 않게 (y + = 발끝)
                float2 p = input.uv - 0.5;
                p.x *= 0.12 / 0.26;
                p.x = _Mirror > 0.5 ? -p.x : p.x;
                p.x += p.y * 0.06; // 발 안쪽으로 살짝 휜 모양

                // 신발 밑창: 뒤꿈치는 좁고 앞은 넓은 둥근 막대 (점점 굵어지는 캡슐)
                float y = clamp(p.y, -0.32, 0.26);
                float t = (y + 0.32) / 0.58;
                float radius = lerp(0.12, 0.17, smoothstep(0.2, 0.75, t)) * lerp(0.92, 1.0, smoothstep(0.0, 0.25, t));
                float field = length(p - float2(0.0, y)) - radius;
                field += (Noise2(p * 22.0 + _Seed) - 0.5) * 0.025; // 번진 가장자리

                float aa = fwidth(field) * 1.2 + 1e-4;
                float cover = 1.0 - smoothstep(-aa, aa, field);
                // 밑창 무늬: 가로 줄 (어느 쪽이 발끝인지 보이게 앞쪽 줄이 더 촘촘)
                float tread = frac((p.y + 0.5) * lerp(10.0, 16.0, saturate(t)));
                cover *= lerp(0.6, 1.0, smoothstep(0.35, 0.5, abs(tread - 0.5) * 2.0));

                float age = _Time.y - _BirthTime;
                float fade = 1.0 - smoothstep(8.0, 10.0, age);
                half alpha = cover * _Strength * fade * 0.9;
                clip(alpha - 0.01);

                // 물감 느낌: 가장자리 진하게 + 주 조명 밝기
                half depth = saturate(-field / 0.05);
                Light light = GetMainLight();
                half3 color = _BaseColor.rgb * lerp(0.75, 1.0, depth) * (light.color * 0.6 + 0.5);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
