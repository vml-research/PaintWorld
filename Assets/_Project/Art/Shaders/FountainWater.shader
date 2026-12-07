// 텍스처 없이 색·법선만 움직이는 수면과 물 커튼. Quest 단일 패스 스테레오 대응.
Shader "JobExperience/FountainWater"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.38, 0.78, 0.94, 1)
        _DeepColor ("Deep Color", Color) = (0.08, 0.34, 0.52, 1)
        _FoamColor ("Foam Color", Color) = (0.9, 0.98, 1, 1)
        _Mode ("Mode (0 Surface, 1 Flow)", Float) = 0
        _FlowSpeed ("Flow Speed", Float) = 1
        _Alpha ("Alpha", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "FountainWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _Mode;
                float _FlowSpeed;
                half _Alpha;
            CBUFFER_END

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
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light light = GetMainLight();
                half3 color;
                half alpha;
                if (_Mode < 0.5)
                {
                    float2 centered = input.uv - 0.5;
                    float radius = length(centered) * 2.0;
                    float phase = radius * 38.0 - _Time.y * 2.8 * _FlowSpeed;
                    half ripple = sin(phase);
                    float2 radial = centered / max(length(centered), 0.001);
                    normal = normalize(normal + float3(radial.x, 0, radial.y) * cos(phase) * 0.12);
                    half rim = smoothstep(0.78, 1.0, radius);
                    color = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(0.5 + ripple * 0.12 + rim * 0.4));
                    color = lerp(color, _FoamColor.rgb, rim * 0.38);
                    half fresnel = pow(1.0 - saturate(abs(dot(normal, view))), 3.0);
                    alpha = _Alpha * (1.0 - fresnel * 0.45);
                }
                else
                {
                    float flow = input.uv.y - _Time.y * _FlowSpeed;
                    half streak = ValueNoise(float2(input.uv.x * 48.0, flow * 3.0)) * 0.65
                        + ValueNoise(float2(input.uv.x * 97.0 + 19.0, flow * 7.0)) * 0.35;
                    half foam = smoothstep(0.85, 1.0, input.uv.y) * (0.6 + streak * 0.4);
                    color = lerp(_DeepColor.rgb, _ShallowColor.rgb, streak);
                    color = lerp(color, _FoamColor.rgb, foam);
                    alpha = _Alpha * lerp(0.15, 1.0, smoothstep(0.2, 0.8, streak));
                    alpha = max(alpha, foam * _Alpha) * smoothstep(0.0, 0.06, input.uv.y);
                }
                half3 halfway = SafeNormalize(light.direction + view);
                half sparkle = pow(saturate(abs(dot(normal, halfway))), 48.0);
                color *= 0.65 + light.color * 0.35;
                color += light.color * sparkle * 0.65;
                return half4(MixFog(color, input.fogFactor), saturate(alpha));
            }
            ENDHLSL
        }
    }
}
