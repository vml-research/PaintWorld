// 벽·바닥에 맞은 물감 자국 (텍스처 없음, 자국마다 모양이 다름). 면에 붙은 사각 판에 그린다.
//   - 모양: 시드로 비튼 덩어리 + 바깥으로 뻗는 튄 갈래 + 주변 작은 방울. 비스듬히 맞으면 날아온 방향(_Dir)으로 길게(_Stretch)
//   - 퍼짐: 맞은 뒤 0.18초 동안 작은 방울에서 끝 크기까지 퍼진다 (_BirthTime, _Time.y 기준)
//   - 흘러내림: 기운 면이면 덩어리 아랫부분을 판 안의 아래 방향(_Down, 길이 = 기울기)으로 늘인다. 늘이는 길이가
//     가로로 부드럽게 바뀌는 노이즈라 덩어리에 붙은 채 굵기가 점점 가늘어지는 줄기들이 서로 다른 속도로 0.15~2.5초 흐른다
//   - 색은 한 가지 (겹친 같은 색 자국이 이어져 보이게)
//   - 면 밖 자르기: 맞은 물체가 상자 충돌이면 그 면 밖(_ClipMatrix 단위 상자, _ClipAxes 면 방향 축)은 그리지 않는다
// 값은 모두 MaterialPropertyBlock으로 넣는다 (PaintArena.AddWorldSplat).
Shader "JobExperience/PaintSplatLiquid"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0, 0, 1)
        _Seed ("Seed", Float) = 0
        _BirthTime ("Birth Time", Float) = -100
        _Dir ("Travel Dir (quad xy)", Vector) = (0, 1, 0, 0)
        _Stretch ("Stretch", Float) = 1
        _Down ("Down (quad xy, length = slope)", Vector) = (0, 0, 0, 0)
        _ClipAxes ("Clip Axes (0 = off)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "PaintSplatLiquid"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Seed;
                float _BirthTime;
                float4 _Dir;
                float _Stretch;
                float4 _Down;
                float4 _ClipAxes;
                float4x4 _ClipMatrix;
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
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // 원 둘레 각도 노이즈 (각도가 한 바퀴 돌면 이어지게 원 위 좌표로 샘플)
            float AngleNoise(float2 unit, float frequency, float seed)
            {
                return ValueNoise(unit * frequency + seed);
            }

            // 판 좌표 → 덩어리 좌표: 날아온 방향으로 늘이고 그쪽으로 조금 밀린 모양
            float2 BlobSpace(float2 p)
            {
                float2 dir = normalize(_Dir.xy + float2(1e-4, 0.0));
                float2 side = float2(-dir.y, dir.x);
                return float2(dot(p, side), (dot(p, dir) - 0.08 * (_Stretch - 1.0)) / _Stretch);
            }

            // 덩어리 (안쪽이 양수, 덩어리 좌표 단위): 울퉁불퉁 둘레 + 뻗는 갈래(앞쪽이 더 길게)
            float BlobShape(float2 q, float seed, float spread, float radius)
            {
                float2 warp = float2(ValueNoise(q * 3.0 + seed), ValueNoise(q * 3.0 + seed + 7.7)) - 0.5;
                float dist = length(q + warp * 0.18);
                float2 unit = q / max(length(q), 1e-4);
                float lumpy = AngleNoise(unit, 2.5, seed) * 0.28;
                float arms = pow(AngleNoise(unit, 6.0, seed + 3.1), 5.0) * (0.55 + 0.45 * saturate(unit.y)) * 0.9;
                return radius * (0.85 + lumpy + arms * spread) - dist;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // 맞은 상자 면 밖은 자른다 (모서리에서 판이 허공에 걸치지 않게)
                float3 boxPos = mul(_ClipMatrix, float4(input.positionWS, 1.0)).xyz;
                clip(0.5 - max(max(abs(boxPos.x) * _ClipAxes.x, abs(boxPos.y) * _ClipAxes.y), abs(boxPos.z) * _ClipAxes.z));

                float age = _Time.y - _BirthTime;
                float spread = 1.0 - pow(1.0 - saturate(age / 0.18), 3.0);
                float seed = _Seed * 17.31;

                float2 p = input.uv * 2.0 - 1.0; // 판 좌표 (-1~1)
                float radius = 0.38 * lerp(0.3, 1.0, spread);

                // 흘러내림 (기운 면만): 중심보다 아래 점은 위로 최대 sag만큼 당겨 덩어리를 읽는다 = 덩어리를 아래로 늘인 모양
                float slope = length(_Down.xy);
                float sag = 0.0;
                if (slope > 0.05)
                {
                    float2 down = _Down.xy / slope;
                    float v = dot(p, down);                    // 아래로
                    float u = dot(p, float2(-down.y, down.x)); // 가로
                    u += 0.015 * sin(v * 9.0 + seed);          // 살짝 구불구불
                    float fingers = pow(saturate(ValueNoise(float2(u * 9.0 + seed, seed * 0.37))), 2.0); // 가로로 부드럽게 바뀌는 줄기 길이
                    float speed = 1.2 + 1.3 * ValueNoise(float2(u * 3.0 + seed * 2.0, 1.7));  // 줄기마다 흐르는 시간
                    float flow = 1.0 - pow(1.0 - saturate((age - 0.15) / speed), 2.0);
                    float reach = (0.08 + 1.0 * fingers) * slope * flow;
                    sag = clamp(v, 0.0, reach);
                    p -= down * sag;
                }

                float2 q = BlobSpace(p);
                float blob = BlobShape(q, seed, spread, radius) - sag * 0.18; // 내려갈수록 가늘게 (끝이 뾰족해지며 덩어리에서 이어진 줄기)

                // 주변 작은 방울 8개 (흘러내리지 않는다)
                float2 q0 = BlobSpace(input.uv * 2.0 - 1.0);
                float drops = -1.0;
                [unroll]
                for (int i = 0; i < 8; i++)
                {
                    float h = Hash(float2(i, seed));
                    float angle = (i + h * 0.8) * 0.785398;
                    float2 at = float2(cos(angle), sin(angle)) * radius * (1.25 + Hash(float2(seed, i)) * 0.9) * spread;
                    float size = (0.018 + 0.035 * Hash(float2(i + 4.0, seed))) * spread;
                    drops = max(drops, size - length(q0 - at));
                }

                float shape = max(blob, drops);
                float aa = fwidth(shape) * 1.2 + 1e-4;
                float alpha = smoothstep(-aa, aa, shape);
                clip(alpha - 0.01);

                // 한 가지 색 (가장자리 어둡게·하이라이트 없음) → 같은 색 자국끼리 겹치면 경계 없이 한 덩어리로 보인다
                half3 color = MixFog(_BaseColor.rgb, input.fogFactor);
                return half4(color, alpha * _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
