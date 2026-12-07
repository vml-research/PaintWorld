// 물감 레이어를 원래 표면(캐릭터·바닥·물체) 위에 덧그린다. 같은 메시에 두 번째 머티리얼로 붙어 같은 면을 한 번 더 그린다.
// 젖은 물감처럼 보이게:
//   - 두께: 물감 양(알파)을 높이로 보고 주변 텍셀 기울기로 법선을 만든다 → 가장자리가 볼록하게 솟음 (탄젠트는 화면 미분으로 계산)
//   - 광택: 주 조명 하이라이트 + 환경 반사(프레넬). 가장자리는 살짝 진하게.
//   - 사라짐(_UseFade): 텍셀마다 칠한 시각(_PaintTime)을 보고 _FadeStart~_FadeEnd초 사이에 흐려진다 (아바타 몸)
//   - 발 물결(_Ripples): 전역 _PaintRipples[16] (xyz 발 위치, w 발걸음 시각) 주변에 동심원 물결 (바닥 등 위를 향한 면)
// 레이어는 미리 곱한 알파(premultiplied).
Shader "JobExperience/PaintLayerOverlay"
{
    Properties
    {
        _PaintLayer ("Paint Layer", 2D) = "black" {}
        _PaintTime ("Paint Time (RFloat)", 2D) = "black" {}
        _Wrap ("Light Wrap", Range(0, 1)) = 0.5
        _Bump ("Thickness Bump", Range(0, 4)) = 1.0
        _Gloss ("Gloss", Range(0, 1)) = 0.85
        [Toggle] _UseFade ("Fade Over Time", Float) = 0
        _FadeStart ("Fade Start (s)", Float) = 8
        _FadeEnd ("Fade End (s)", Float) = 10
        [Toggle] _Ripples ("Foot Ripples", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+1" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _PaintLayer_ST;
                float4 _PaintLayer_TexelSize;
                float4 _PaintTime_ST;
                half _Wrap;
                half _Bump;
                half _Gloss;
                half _UseFade;
                float _FadeStart;
                float _FadeEnd;
                half _Ripples;
            CBUFFER_END

            TEXTURE2D(_PaintLayer);
            SAMPLER(sampler_PaintLayer);
            TEXTURE2D(_PaintTime);
            SAMPLER(sampler_PaintTime);

            #define MAX_RIPPLES 16
            float4 _PaintRipples[MAX_RIPPLES];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half PaintHeight(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_PaintLayer, sampler_PaintLayer, uv).a;
            }

            // 발걸음마다 1초 동안 퍼지는 동심원 물결 → 법선 기울기 (월드 xz)
            float2 RippleSlope(float3 positionWS)
            {
                float2 slope = 0;
                [loop]
                for (int i = 0; i < MAX_RIPPLES; i++)
                {
                    float4 r = _PaintRipples[i];
                    float age = _Time.y - r.w;
                    if (r.w <= 0 || age < 0 || age > 1.0)
                    {
                        continue;
                    }

                    float2 d = positionWS.xz - r.xz;
                    float dist = length(d);
                    float ring = dist - age * 1.2;
                    float wave = cos(ring * 28.0) * exp(-abs(ring) * 9.0) * (1.0 - age) * step(abs(positionWS.y - r.y), 0.6);
                    slope += (d / max(dist, 1e-3)) * wave;
                }

                return slope;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 paint = SAMPLE_TEXTURE2D(_PaintLayer, sampler_PaintLayer, input.uv);
                half alpha = paint.a;

                if (_UseFade > 0.5)
                {
                    float stamped = SAMPLE_TEXTURE2D(_PaintTime, sampler_PaintTime, input.uv).r;
                    float age = _Time.y - stamped;
                    alpha *= stamped > 0 ? 1.0 - saturate((age - _FadeStart) / max(0.01, _FadeEnd - _FadeStart)) : 0.0;
                }

                clip(alpha - 0.01h);
                half3 albedo = paint.rgb / max(paint.a, 0.001h); // 미리 곱한 알파 → 원래 색

                // 탄젠트 공간: 화면 미분으로 계산 (탄젠트가 없는 메시도 됨)
                float3 n = normalize(input.normalWS);
                float3 dp1 = ddx(input.positionWS);
                float3 dp2 = ddy(input.positionWS);
                float2 duv1 = ddx(input.uv);
                float2 duv2 = ddy(input.uv);
                float3 dp2perp = cross(dp2, n);
                float3 dp1perp = cross(n, dp1);
                float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 b = dp2perp * duv1.y + dp1perp * duv2.y;
                float invMax = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-12));
                t *= invMax;
                b *= invMax;

                // 물감 두께 기울기 → 볼록한 가장자리
                float2 texel = _PaintLayer_TexelSize.xy * 2.0; // 넓게 봐서 저해상도 레이어에서도 매끈한 볼록함
                half dx = PaintHeight(input.uv + float2(texel.x, 0)) - PaintHeight(input.uv - float2(texel.x, 0));
                half dy = PaintHeight(input.uv + float2(0, texel.y)) - PaintHeight(input.uv - float2(0, texel.y));
                float3 bumped = normalize(n - (t * dx + b * dy) * _Bump);

                if (_Ripples > 0.5 && n.y > 0.7)
                {
                    float2 slope = RippleSlope(input.positionWS) * 0.35 * alpha;
                    bumped = normalize(bumped - float3(slope.x, 0, slope.y));
                }

                Light light = GetMainLight();
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                half wrapped = saturate((dot(bumped, light.direction) + _Wrap) / (1.0h + _Wrap));
                half3 diffuse = albedo * (light.color * wrapped + SampleSH(bumped));

                // 젖은 광택: 하이라이트 + 환경 반사 (비스듬히 볼수록 강하게)
                float3 halfDir = normalize(light.direction + viewDir);
                half specular = pow(saturate(dot(bumped, halfDir)), lerp(16.0, 160.0, _Gloss)) * _Gloss;
                half fresnel = 0.04h + 0.96h * pow(1.0h - saturate(dot(bumped, viewDir)), 5.0h);
                half3 reflection = GlossyEnvironmentReflection(reflect(-viewDir, bumped), 1.0h - _Gloss, 1.0h);

                // 가장자리는 얇아서 살짝 진하게
                half thickness = smoothstep(0.2h, 0.9h, paint.a);
                half3 color = diffuse * lerp(0.82h, 1.05h, thickness) + light.color * specular * 0.8h + reflection * fresnel * 0.6h;
                color = MixFog(color, input.fogFactor);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
