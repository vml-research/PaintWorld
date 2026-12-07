// 내가 맞았을 때 눈앞(렌즈)에 튄 물감. 시야 전체를 덮는 판 하나에 최대 8방을 함께 그린다, 텍스처 없음.
//   - 합쳐짐: 덩어리마다 부호 거리를 구해 smooth-min(_Merge)으로 합친다 → 가까운 물감끼리 경계가 녹아 한 막으로 이어짐.
//     색은 가까운 덩어리 쪽으로 부드럽게 섞인다. 마르는 덩어리는 조금 줄어 이음이 자연스럽게 끊긴다
//   - 모양: 잡음으로 비튼(domain warp) UV에 반지름 마스크 → 유기적인 가장자리. 시드마다 비틀림·늘어짐·튄 방향이 다르다.
//   - 튄 자국: 덩어리 둘레의 작은 물방울 (일부는 튄 방향으로 길쭉)
//   - 퍼짐: 처음 0.15초 동안 UV를 1.6배 → 1배로 줄여 바깥으로 튀어 퍼짐
//   - 흘러내림: 덩어리 중심 아래쪽을 아래로 늘여 아랫면 전체가 이어져 흐른다 (x마다 길이가 달라 끝이 들쭉날쭉,
//     몇 곳은 손가락처럼 더 길게). 늘어난 부분의 좌우 흔들림·결은 uv.y + 나이 × 속도로 오프셋해 읽어 아래로 흘러간다
//   - 표현: 납작한 단색 막 + 가장자리 진하게 + 가는 반사 줄 하나 (구슬 하이라이트 없음)
//   - 사라짐: _FadeFrom초부터 탁해지며(마름) 투명해짐
// _Splats[i] = (중심 xy, 크기, 시드), _SplatColors[i] = (색, 나이 초 / 음수 = 비어 있음)는 PaintArena가 매 프레임 넣는다.
// 단위는 시야 반높이 = 1 (_PlaneHalf = 판 반너비·반높이). 덩어리 하나는 예전 판 하나(크기 = 한 변)와 같은 모양이다.
// 판은 회전하지 않아 항상 화면 아래로 흐른다.
Shader "JobExperience/ScreenPaintSplat"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1, 0, 0, 1)
        _Merge ("Merge Distance", Float) = 0.08
        _Life ("Life (s)", Float) = 2.6
        _FadeFrom ("Fade From (s)", Float) = 1.8
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ScreenPaint"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define MAX_SPLATS 8

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Merge;
                float _Life;
                float _FadeFrom;
            CBUFFER_END

            // 배열은 머티리얼 프로퍼티 블록에 못 넣어 CBUFFER 밖 (판 하나뿐이라 SRP 배처 불필요)
            float4 _Splats[MAX_SPLATS];
            float4 _SplatColors[MAX_SPLATS];
            float4 _PlaneHalf;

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float Hash1(float n) { return frac(sin(n) * 43758.5453); }
            float Hash2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise1(float x)
            {
                float i = floor(x);
                float f = frac(x);
                return lerp(Hash1(i), Hash1(i + 1.0), f * f * (3.0 - 2.0 * f));
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x),
                            lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
            }

            // 시드로 정하는 덩어리 성격
            struct Splat
            {
                float seed;
                float radius;   // 덩어리 반지름 (판 반지름 0.5 기준)
                float warp;     // 가장자리 비틀림 세기
                float freq;     // 비틀림 주파수
                float2 stretchDir;
                float stretch;  // 튄 방향으로 늘어짐
            };

            Splat MakeSplat(float seed)
            {
                Splat s;
                s.seed = seed * 13.37;
                s.radius = 0.16 + Hash1(s.seed) * 0.05;
                s.warp = 0.06 + Hash1(s.seed + 1.3) * 0.07;
                s.freq = 3.0 + Hash1(s.seed + 2.1) * 4.0;
                float a = Hash1(s.seed + 3.7) * 6.2831853;
                s.stretchDir = float2(cos(a), sin(a));
                s.stretch = 1.0 + Hash1(s.seed + 4.9) * 0.6;
                return s;
            }

            // 덩어리 부호 거리 (음수 = 안). 비튼 UV + 한 방향으로 늘인 반지름
            float BlobField(float2 p, Splat s)
            {
                float2 q = p + (float2(Noise2(p * s.freq + s.seed), Noise2(p * s.freq + s.seed + 17.0)) - 0.5) * s.warp * 2.0;
                q += (float2(Noise2(p * s.freq * 2.3 + s.seed + 5.0), Noise2(p * s.freq * 2.3 + s.seed + 9.0)) - 0.5) * s.warp * 0.7;
                float along = dot(q, s.stretchDir);
                float2 perp = q - s.stretchDir * along;
                float2 squashed = s.stretchDir * (along / s.stretch) + perp;
                return length(squashed) - s.radius;
            }

            // 튄 물방울: 덩어리 둘레, 일부는 튄 방향으로 길쭉
            float SplashField(float2 p, Splat s)
            {
                float field = 1e5;
                [unroll]
                for (int i = 0; i < 10; i++)
                {
                    float fi = s.seed + i * 7.31;
                    if (Hash1(fi + 0.5) < 0.15) continue; // 6~10개
                    float a = Hash1(fi) * 6.2831853;
                    float2 dir = float2(cos(a), sin(a));
                    float d = s.radius * (1.25 + Hash1(fi + 1.1) * 0.9);
                    float size = 0.008 + Hash1(fi + 2.2) * 0.022;
                    float elongate = 1.0 + step(0.6, Hash1(fi + 3.3)) * (1.5 + Hash1(fi + 4.4) * 2.0);
                    float2 rel = p - dir * d;
                    float along = dot(rel, dir) / elongate;
                    float2 perp = rel - dir * dot(rel, dir);
                    field = min(field, length(dir * along + perp) - size);
                }

                return field;
            }

            // 흘러내림 길이: 덩어리 아래쪽이 x마다 다른 길이로 늘어진다 (대부분 함께 흐르고, 몇 곳은 손가락처럼 더 길게)
            float SagLength(float x, Splat s, float age)
            {
                float run = saturate((age - 0.12) / 1.6);                 // 0 → 1 (1.7초에 거의 다 흐름)
                run = 1.0 - (1.0 - run) * (1.0 - run);                     // 처음엔 빠르게, 점점 느리게
                float broad = 0.55 + 0.45 * Noise1(x * 7.0 + s.seed);       // 넓게 이어지는 아랫면
                float finger = pow(Noise1(x * 21.0 + s.seed * 1.9), 3.0) * 0.9; // 군데군데 더 길게 흐르는 줄기
                return run * (broad + finger) * 0.16;
            }

            // 덩어리 하나의 부호 거리 (덩어리 크기 단위, 음수 = 안). p = 덩어리 판 UV - 0.5
            float SplatField(float2 local, Splat s, float age, out float2 p)
            {
                float grow = saturate(age / 0.15);
                float scale = lerp(1.6, 1.0, 1.0 - (1.0 - grow) * (1.0 - grow)); // 빠르게 튀어 퍼짐
                p = local * scale;

                // 흘러내림: 덩어리 중심 아래쪽을 아래로 늘인다 (q = 늘이기 전 자리) → 아랫면 전체가 이어져 흐름
                float sag = SagLength(p.x, s, age);
                float lower = step(p.y, 0.0);
                float2 q = p;
                q.y = lower > 0.5 ? p.y * s.radius / (s.radius + sag) : p.y;
                // UV 오프셋: 흐름 방향(아래)으로 움직이는 좌우 흔들림 → 흐르는 물감 무늬
                float flowRegion = saturate(-p.y / s.radius) * lower * saturate(sag * 20.0);
                q.x += (Noise1((p.y + age * 0.11) * 24.0 + s.seed) - 0.5) * 0.016 * flowRegion;

                float field = min(BlobField(q, s), SplashField(p, s));
                // 예전 판 가장자리에서 일자로 잘리지 않게 바깥으로 밀어냄
                float2 border = abs(local);
                field += smoothstep(0.42, 0.5, max(border.x, border.y)) * 0.3;
                // 마르면서 조금 줄어 이웃과의 이음이 끊김
                field += smoothstep(_FadeFrom, _Life, age) * 0.04;
                return field;
            }

            float SmoothMin(float a, float b, float k)
            {
                float h = max(k - abs(a - b), 0.0) / k;
                return min(a, b) - h * h * k * 0.25;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 pos = (input.uv - 0.5) * 2.0 * _PlaneHalf.xy;

                float fields[MAX_SPLATS];
                float streaks[MAX_SPLATS];
                float field = 1e5;
                float nearest = 1e5;
                [unroll]
                for (int i = 0; i < MAX_SPLATS; i++)
                {
                    fields[i] = 1e5;
                    streaks[i] = 0.0;
                    float4 sp = _Splats[i];
                    float age = _SplatColors[i].a;
                    float2 local = (pos - sp.xy) / sp.z;
                    // 비었거나 덩어리 판 밖이면 건너뜀 (화면 대부분의 픽셀은 여기서 끝)
                    if (age < 0.0 || age >= _Life || max(abs(local.x), abs(local.y)) >= 0.5) continue;

                    Splat s = MakeSplat(sp.w);
                    float2 p;
                    float f = SplatField(local, s, age, p);
                    float depthLocal = saturate(-f / 0.035);
                    streaks[i] = exp(-abs(dot(p, normalize(float2(1.0, 1.3))) - s.radius * 0.35) * 70.0) * depthLocal;
                    fields[i] = f * sp.z; // 시야 단위로 바꿔야 크기가 다른 덩어리끼리 합칠 수 있다
                    field = SmoothMin(field, fields[i], _Merge);
                    nearest = min(nearest, fields[i]);
                }

                // 색·마름·반사는 가까운 덩어리 쪽으로 부드럽게 섞는다
                half3 color = 0;
                float weightSum = 0, fade = 0, dry = 0, streak = 0, size = 0;
                [unroll]
                for (int k = 0; k < MAX_SPLATS; k++)
                {
                    float w = exp(-(fields[k] - nearest) / 0.02);
                    float age = _SplatColors[k].a;
                    weightSum += w;
                    color += _SplatColors[k].rgb * w;
                    fade += (1.0 - smoothstep(_FadeFrom, _Life, age)) * w;
                    dry += smoothstep(_FadeFrom - 0.2, _Life, age) * w;
                    streak += streaks[k] * w;
                    size += _Splats[k].z * w;
                }
                float inv = 1.0 / max(weightSum, 1e-5);
                color *= inv; fade *= inv; dry *= inv; streak *= inv; size *= inv;

                // 덩어리 판 경계에서 거리가 1e5로 튀면 fwidth가 커져 그 경계에 가는 선이 생긴다 → 몇 픽셀 폭으로 제한
                float aa = min(fwidth(field) * 1.2, 0.01) + 1e-4;
                float cover = 1.0 - smoothstep(-aa, aa, field);
                clip(cover - 0.01);

                // 납작한 물감 막: 가장자리 진하게, 가는 반사 줄 하나
                float depth = saturate(-field / (0.035 * max(size, 1e-3)));
                color *= lerp(0.72, 1.0, depth);
                color += streak * 0.14;

                // 마르면서 탁해지고 사라짐
                half grey = dot(color, half3(0.3, 0.59, 0.11));
                color = lerp(color, lerp(color, grey.xxx, 0.35), dry);
                return half4(color, cover * 0.92 * fade);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
