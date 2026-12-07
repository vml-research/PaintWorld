// 월드 바닥(땅·길·광장) 손그림 텍스처. 블록마다 크기가 달라 큐브 UV 대신 월드 좌표로 투영한다.
//   - 윗면은 xz, 옆면은 xy / zy 중 법선에 맞는 면 (_TileSize m마다 한 번 반복)
//   - 반복 무늬 없애기 (Inigo Quilez "texture repetition" 3번 방식): 저주파 노이즈로 땅을 구역으로 나누고
//     구역마다 다른 오프셋으로 두 번 샘플해 부드럽게 섞는다 (샘플 2번 + 계산 노이즈, 노이즈 텍스처 없음)
//   - 큰 얼룩 밝기 변화 (_Variation, _PatchSize m)
//   - 멀리서 보이는 줄무늬(붓 자국이 타일마다 반복): _FarStart~_FarEnd m에서 텍스처 평균색(가장 작은 밉)으로 바꾼다
//   - 흙 섞기 (_MaskStrength 1인 땅만): WorldBuilder가 구운 위에서 본 마스크(R 길, G 광장, B 마을 흙)를
//     노이즈로 흔든 경계로 잔디와 섞는다 → 길 가장자리가 들쭉날쭉 자연스럽게 번진다
//   - 조명: 메인 라이트 램버트 + 구면 조화 앰비언트 (URP Lit과 비슷한 톤, 그림자 없음 — 월드 블록은 그림자를 끈다)
Shader "JobExperience/WorldGround"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _TileSize ("Tile Size (m)", Float) = 4
        _PatchSize ("Patch Size (m)", Float) = 12
        _Variation ("Brightness Variation", Range(0, 0.5)) = 0.12
        _FarStart ("Far Fade Start (m)", Float) = 8
        _FarEnd ("Far Fade End (m)", Float) = 35

        [Header(Dirt Mask)]
        _MaskStrength ("Mask Strength", Range(0, 1)) = 0
        [NoScaleOffset] _GroundMask ("Mask (R path, G plaza, B village)", 2D) = "black" {}
        _MaskRect ("Mask Rect (minX, minZ, sizeX, sizeZ)", Vector) = (0, 0, 1, 1)
        _EdgeNoise ("Edge Noise", Range(0, 1)) = 0.45
        _EdgeSharpness ("Edge Sharpness", Float) = 4
        [NoScaleOffset] _PathMap ("Path Texture", 2D) = "white" {}
        _PathTile ("Path Tile (m)", Float) = 3
        [NoScaleOffset] _PlazaMap ("Plaza Texture", 2D) = "white" {}
        _PlazaTile ("Plaza Tile (m)", Float) = 5
        [NoScaleOffset] _VillageMap ("Village Texture", 2D) = "white" {}
        _VillageTile ("Village Tile (m)", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "WorldGround"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_GroundMask); SAMPLER(sampler_GroundMask);
            TEXTURE2D(_PathMap);    SAMPLER(sampler_PathMap);
            TEXTURE2D(_PlazaMap);   SAMPLER(sampler_PlazaMap);
            TEXTURE2D(_VillageMap); SAMPLER(sampler_VillageMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _TileSize;
                float _PatchSize;
                half _Variation;
                float _FarStart;
                float _FarEnd;
                half _MaskStrength;
                float4 _MaskRect;
                half _EdgeNoise;
                half _EdgeSharpness;
                float _PathTile;
                float _PlazaTile;
                float _VillageTile;
            CBUFFER_END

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
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // 0~1 값 노이즈 (부드러운 보간)
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            // 반복 무늬 없는 샘플: region(노이즈 × 8)의 정수 부분마다 다른 오프셋, 소수 부분으로 두 샘플을 섞는다.
            // 구역 경계에서 오프셋이 튀므로 원래 좌표의 미분(dCoords, 분기 밖에서 계산)으로 밉을 고른다. far가 1이면 평균색만 쓴다.
            half3 SampleNoTile(TEXTURE2D_PARAM(tex, samp), float2 coords, float4 dCoords, float tileSize, float region, half far)
            {
                float2 uv = coords / tileSize;
                half3 average = SAMPLE_TEXTURE2D_LOD(tex, samp, uv, 12).rgb;
                UNITY_BRANCH
                if (far >= 0.999h)
                {
                    return average;
                }

                float ia = floor(region);
                float blend = frac(region);
                float2 dx = dCoords.xy / tileSize;
                float2 dy = dCoords.zw / tileSize;
                half3 colorA = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv + sin(float2(3.0, 7.0) * ia), dx, dy).rgb;
                half3 colorB = SAMPLE_TEXTURE2D_GRAD(tex, samp, uv + sin(float2(3.0, 7.0) * (ia + 1.0)), dx, dy).rgb;
                half3 diff = colorA - colorB;
                half3 color = lerp(colorA, colorB, smoothstep(0.2h, 0.8h, blend - 0.1h * (diff.r + diff.g + diff.b)));
                return lerp(color, average, far);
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
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS);
                half3 a = abs(n);
                float2 coords = a.y >= a.x && a.y >= a.z ? input.positionWS.xz : (a.x >= a.z ? input.positionWS.zy : input.positionWS.xy);

                float4 dCoords = float4(ddx(coords), ddy(coords));
                float2 patch = coords / _PatchSize;
                float region = ValueNoise(patch) * 8.0;
                half far = smoothstep(_FarStart, _FarEnd, distance(input.positionWS, GetCameraPositionWS()));
                half3 albedo = SampleNoTile(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), coords, dCoords, _TileSize, region, far);

                UNITY_BRANCH
                if (_MaskStrength > 0.0h)
                {
                    half3 mask = SAMPLE_TEXTURE2D(_GroundMask, sampler_GroundMask, (input.positionWS.xz - _MaskRect.xy) / _MaskRect.zw).rgb * _MaskStrength;
                    // 1 m·0.4 m 두 겹 노이즈로 경계를 흔든다 (마스크 0.5가 원래 경계)
                    half edge = ValueNoise(coords * 1.0) * 0.65h + ValueNoise(coords * 2.5 + 31.0) * 0.35h - 0.5h;
                    half3 weight = saturate((mask - 0.5h + edge * _EdgeNoise) * _EdgeSharpness + 0.5h);

                    UNITY_BRANCH
                    if (weight.r > 0.0h)
                    {
                        albedo = lerp(albedo, SampleNoTile(TEXTURE2D_ARGS(_PathMap, sampler_PathMap), coords, dCoords, _PathTile, region, far), weight.r);
                    }

                    UNITY_BRANCH
                    if (weight.g > 0.0h)
                    {
                        albedo = lerp(albedo, SampleNoTile(TEXTURE2D_ARGS(_PlazaMap, sampler_PlazaMap), coords, dCoords, _PlazaTile, region, far), weight.g);
                    }

                    UNITY_BRANCH
                    if (weight.b > 0.0h)
                    {
                        albedo = lerp(albedo, SampleNoTile(TEXTURE2D_ARGS(_VillageMap, sampler_VillageMap), coords, dCoords, _VillageTile, region, far), weight.b);
                    }
                }

                // 큰 얼룩 밝기 (다른 배율 노이즈라 구역 경계와 겹치지 않는다)
                albedo *= 1.0h + _Variation * (ValueNoise(patch * 0.37 + 17.0) * 2.0 - 1.0);
                albedo *= _BaseColor.rgb;

                Light mainLight = GetMainLight();
                half3 lighting = mainLight.color * saturate(dot(n, mainLight.direction)) + SampleSH(n);
                half3 color = MixFog(albedo * lighting, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
