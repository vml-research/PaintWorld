// 물감 레이어(RenderTexture)에 물감 한 방울을 찍는다 (PaintStamper가 CommandBuffer로 그림).
// 메시를 UV 좌표 그대로 펼쳐 그리고, 각 텍셀의 실제 3D 위치가 맞은 지점에서 가까우면 칠한다.
// 그래서 물감이 UV 조각 경계를 넘어 자연스럽게 이어지고, 맞은 쪽을 향한 면에만 묻는다.
//   패스 0: 색 (미리 곱한 알파로 쌓음)
//   패스 1: 칠한 시각 (RFloat 레이어, 아바타 물감이 몇 초 뒤 사라지게 할 때)
Shader "Hidden/JobExperience/PaintStamp"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        float4x4 _MeshToWorld;
        float4 _HitPos;      // xyz = 맞은 지점(월드), w = 반지름(m)
        float4 _HitNormal;   // xyz = 맞은 면 바깥 방향, w = 모양 시드
        float4 _TexelOffset; // xy = 클립 공간 이동 (UV 조각 가장자리 바깥으로 1텍셀 번지게 해 이음선을 없앤다)
        float _StampTime;    // 패스 1에 쓰는 지금 시각 (_Time.y와 같은 기준)
        half4 _Color;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        Varyings Vert(Attributes input)
        {
            Varyings o;
            float2 uv = input.uv;
            #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1.0 - uv.y;
            #endif
            o.positionCS = float4(uv * 2.0 - 1.0 + _TexelOffset.xy, 0.5, 1.0);
            o.positionWS = mul(_MeshToWorld, float4(input.positionOS.xyz, 1.0)).xyz;
            o.normalWS = mul((float3x3)_MeshToWorld, input.normalOS);
            return o;
        }

        float Hash(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float Noise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                             lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                             lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
        }

        // 이 텍셀에 묻는 물감 양 (0~1): 들쭉날쭉한 덩어리 + 바깥 방울, 맞은 쪽을 향한 면만
        float StampAlpha(Varyings input)
        {
            float3 offset = (input.positionWS - _HitPos.xyz) / _HitPos.w;
            float distance = length(offset);
            float3 seed = float3(_HitNormal.w, _HitNormal.w * 1.7, _HitNormal.w * 2.3);

            float edge = 0.7 + Noise(offset * 2.5 + seed) * 0.6;
            float blob = saturate((edge - distance) * 8.0);
            // 튄 방울: 부드러운 문턱 (계단처럼 깨지지 않게)
            float drops = smoothstep(0.74, 0.82, Noise(offset * 6.0 + seed * 3.0)) * saturate((1.6 - distance) * 4.0);

            float facing = dot(normalize(input.normalWS), _HitNormal.xyz);
            return max(blob, drops) * saturate(facing * 3.0 + 1.2) * _Color.a;
        }
        ENDHLSL

        Pass
        {
            Name "Color"
            Cull Off
            ZWrite Off
            ZTest Always
            // 레이어는 미리 곱한 알파(premultiplied)로 쌓는다 → 겹쳐 칠해도 가장자리가 어두워지지 않음
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            half4 Frag(Varyings input) : SV_Target
            {
                float alpha = StampAlpha(input);
                return half4(_Color.rgb * alpha, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Time"
            Cull Off
            ZWrite Off
            ZTest Always
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                clip(StampAlpha(input) - 0.02);
                return float4(_StampTime, 0.0, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
