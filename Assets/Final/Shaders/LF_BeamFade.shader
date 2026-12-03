// [기말] ⑤ 조명 2: 빛줄기 원뿔 셰이더 (중간 계획 + 갤러리 워크 코멘트 반영)
// 코멘트: "빛줄기가 도형처럼 선명하다", "끝으로 갈수록 흐려지면 좋겠다", "원뿔 테두리를 흐리게"
// 원뿔 메시는 v = 0(조명 쪽, 좁음) -> v = 1(바닥 쪽, 넓음)이므로 아래 두 값을 곱해 알파를 정한다.
//  1) 길이 감쇠:  along = (1 - v)^FadePower          ... 끝으로 갈수록 흐려짐
//  2) 시선 감쇠:  edge  = |dot(N, V)|^EdgePower      ... 원뿔 테두리(시선과 수직인 부분)일수록 흐려짐, 가운데는 밝음
//  alpha = BaseColor.a * Gain * along * edge, 색은 더하기 블렌딩으로 얹는다
Shader "CG/LF_BeamFade"
{
    Properties
    {
        _BaseColor ("Beam Color", Color) = (1, 0.55, 0.15, 0.07)
        _Gain ("Gain", Range(0, 20)) = 6
        _FadePower ("Length Fade Power", Range(0.2, 6)) = 1.5
        _EdgePower ("Edge Softness Power", Range(0.1, 8)) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "BeamFade"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Gain;
                float _FadePower;
                float _EdgePower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float3 N = normalize(input.normalWS);
                float3 V = normalize(GetCameraPositionWS() - input.positionWS);
                float edge = pow(saturate(abs(dot(N, V))), _EdgePower);
                float along = pow(saturate(1.0 - input.uv.y), _FadePower);
                float alpha = saturate(_BaseColor.a * _Gain * along * edge);
                return float4(_BaseColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
