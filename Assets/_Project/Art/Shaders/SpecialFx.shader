Shader "JobExperience/SpecialFx"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Mode ("Mode", Float) = 0
        _Progress ("Progress", Range(0,1)) = 1
        _Width ("Ring Width", Range(0.001,1)) = 0.08
        _Dashes ("Dashes", Float) = 0
        _Spin ("Degrees Per Second", Float) = 0
        _Intensity ("Intensity", Float) = 1
        [HideInInspector] _Particle ("Particle Custom Color", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Mode, _Progress, _Width, _Dashes, _Spin, _Intensity, _Particle;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 uv : TEXCOORD0;
                float2 customTail : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4 customColor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv.xy;
                o.customColor = half4(input.uv.zw, input.customTail.xy);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 p = input.uv - 0.5;
                float r = length(p) * 2.0;
                half4 color = lerp(_Color, input.customColor, _Particle);
                float mask;
                float core = 0.0;
                if (_Mode < 0.5)
                {
                    float width = max(0.001, _Width);
                    mask = 1.0 - smoothstep(0.0, width, abs(r - 1.0 + width));
                    float angle = frac(atan2(p.x, p.y) / TWO_PI + 1.0);
                    mask *= step(angle, saturate(_Progress));
                    if (_Dashes > 0.0)
                    {
                        float dash = frac((angle - _Time.y * _Spin / 360.0) * _Dashes);
                        mask *= smoothstep(0.0, 0.08, dash) * (1.0 - smoothstep(0.68, 0.8, dash));
                    }
                    core = pow(saturate(1.0 - abs(r - 1.0 + width) / width), 6.0) * 0.65;
                }
                else if (_Mode < 1.5)
                {
                    float fresnel = pow(1.0 - saturate(abs(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS)))), 2.0);
                    mask = 0.35 + fresnel * 0.65;
                    core = fresnel * 0.6;
                }
                else
                {
                    mask = 1.0 - smoothstep(0.0, 1.0, r);
                    core = pow(saturate(1.0 - r), 4.0);
                }
                return half4(lerp(color.rgb, half3(1,1,1), core) * _Intensity, color.a * mask);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
