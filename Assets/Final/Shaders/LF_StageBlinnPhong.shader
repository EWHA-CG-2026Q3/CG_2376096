// [기말] ⑤ 조명 1: 무대 조명 Blinn-Phong
// 수업의 Phong/Blinn-Phong은 메인 라이트 1개만 계산했다.
// 이 셰이더는 메인 라이트와 무대의 모든 추가 라이트(스포트 조명)를 반복문으로 모두 더하고,
//  - 반사광: half vector H = normalize(L + V), pow(dot(N, H), gloss)
//  - 노멀 맵으로 표면 법선을 흔들고
//  - 라이트의 거리 감쇠와 그림자를 곱해서 라이트마다 따로 계산한다.
Shader "CG/LF_StageBlinnPhong"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1
        _SpecularColor ("Specular Color", Color) = (1, 1, 1, 1)
        _SpecStrength ("Specular Strength", Range(0, 4)) = 1
        _Gloss ("Gloss (Shininess)", Range(1, 256)) = 64
        _Ambient ("Ambient", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _BumpScale;
                float4 _SpecularColor;
                float _SpecStrength;
                float _Gloss;
                float _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = vn.normalWS;
                o.tangentWS = float4(vn.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            // 라이트 하나의 Blinn-Phong: (albedo * 확산 + 반사광) * 라이트 색 * 감쇠
            float3 BlinnPhong(Light light, float3 N, float3 V, float3 albedo)
            {
                float3 L = light.direction;
                float ndl = saturate(dot(N, L));
                float3 H = normalize(L + V);                                  // half vector
                float spec = pow(saturate(dot(N, H)), _Gloss) * _SpecStrength * step(0.0001, ndl);
                float atten = light.distanceAttenuation * light.shadowAttenuation;
                return (albedo * ndl + _SpecularColor.rgb * spec) * light.color * atten;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                float3 albedo = baseSample.rgb;

                // 노멀 맵 -> 월드 법선
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 bitangent = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
                float3x3 tbn = float3x3(input.tangentWS.xyz, bitangent, input.normalWS);
                float3 N = normalize(TransformTangentToWorld(nTS, tbn));
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                half4 shadowMask = half4(1, 1, 1, 1);
                AmbientOcclusionFactor aoFactor = (AmbientOcclusionFactor)0;
                aoFactor.indirectAmbientOcclusion = 1;
                aoFactor.directAmbientOcclusion = 1;

                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
                float3 color = albedo * _Ambient + BlinnPhong(mainLight, N, V, albedo);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                        color += BlinnPhong(light, N, V, albedo);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
                        color += BlinnPhong(light, N, V, albedo);
                    LIGHT_LOOP_END
                #endif

                return float4(color, 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
