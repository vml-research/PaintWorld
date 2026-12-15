// 미로 귀신 (지시서 054): 불투명 + 알파 클립이라 반투명 겹침이 없다 (Quest).
// 몸은 어두운 색, 윤곽(프레넬)은 흐린 빛. 윤곽 쪽은 움직이는 노이즈로 조각조각 흩어진다(_Dissolve).
// _Gentle(전역 _MazeGentle과 곱): "무서움 줄이기"에서 바둑판 디더로 절반만 그려 흐릿하게 보인다. 안개는 받는다.
Shader "JobExperience/MazeGhost"
{
    Properties
    {
        _BaseColor ("Body", Color) = (0.05, 0.05, 0.07, 1)
        _RimColor ("Rim", Color) = (0.55, 0.6, 0.7, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _Dissolve ("Dissolve", Range(0, 1)) = 0.5
        _NoiseScale ("Noise Scale", Float) = 9
        _Lit ("Flashlight Response", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _Dissolve;
                float _NoiseScale;
                half _Lit;
            CBUFFER_END
            half _MazeGentle;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }
            float Noise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.screenPos = ComputeScreenPos(p.positionCS);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = pow(1.0 - saturate(dot(n, v)), _RimPower);
                // 윤곽 쪽일수록 노이즈로 구멍 (위로 흘러가는 조각)
                float noise = Noise(input.positionWS * _NoiseScale + float3(0, -_Time.y * 1.3, _Time.y * 0.4));
                clip(noise - rim * _Dissolve * 1.15);
                // 무서움 줄이기: 화면 바둑판 반만 그림
                float2 pixel = floor(input.screenPos.xy / max(input.screenPos.w, 1e-4) * _ScreenParams.xy);
                clip(0.5 - _MazeGentle * fmod(pixel.x + pixel.y, 2.0));

                half3 color = _BaseColor.rgb + _RimColor.rgb * rim;
                // 손전등(추가 광원)을 받으면 살짝 드러남
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light light = GetAdditionalLight(i, input.positionWS);
                    color += _Lit * light.color * light.distanceAttenuation * saturate(dot(n, light.direction)) * 0.25;
                }
                #endif
                return half4(MixFog(color, input.fogFactor), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V VertDepth(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half4 FragDepth(V input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
