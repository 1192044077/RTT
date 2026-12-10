Shader "RTT/XRaySilhouette"
{
    // 被遮挡轮廓透视（X-Ray）剪影。
    //
    // 与自建遮挡物深度图（RTT/XRayOccluderDepth + XRaySilhouetteFeature）配合：
    //   _XRayOccluderDepthTex.r = 该像素上"最近的墙"距相机的视空间距离（米），没有墙时为 100000。
    // 只有"片元比墙更远"（即被墙挡住）的像素才保留，其余全部 clip 掉 → 只透出被遮挡的部分，
    // 且墙壁不在遮挡图里，所以不存在角色自遮挡穿帮。
    //
    // 全程不读硬件深度、不看 Reversed-Z，ZTest 固定 Always。

    Properties
    {
        [HDR] _BaseColor ("剪影颜色", Color) = (0.35, 0.86, 1.0, 0.55)
        [HDR] _RimColor ("边缘颜色", Color) = (0.82, 0.97, 1.0, 1.0)
        _RimPower ("边缘锐度", Range(0.5, 8.0)) = 2.2
        _RimStrength ("边缘强度", Range(0.0, 3.0)) = 1.5
        _PulseSpeed ("呼吸速度", Range(0.0, 8.0)) = 2.2
        _PulseAmount ("呼吸幅度", Range(0.0, 0.6)) = 0.10
        _DepthBias ("遮挡深度偏移(米)", Range(0.0, 0.5)) = 0.05
        [Enum(Normal,0,DrawCheck,1,OccluderDepth,2,OcclusionTest,3)]
        _DebugMode ("调试模式", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "XRaySilhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_XRayOccluderDepthTex);
            SAMPLER(sampler_XRayOccluderDepthTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _PulseSpeed;
                half _PulseAmount;
                float _DepthBias;
                float _DebugMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float viewDepth : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.screenPos = ComputeScreenPos(positionInputs.positionCS);
                output.viewDepth = -TransformWorldToView(positionInputs.positionWS).z;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 只画"比最近的墙更远"的像素；空地上 occluderDepth = 100000，必然被剔除。
                // 用 unity 的屏幕 UV 约定：ortho 相机下投影除法会出错，改用 ComputeScreenPos 的标准换算。
                float2 uv = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                float occluderDepth = SAMPLE_TEXTURE2D(_XRayOccluderDepthTex, sampler_XRayOccluderDepthTex, uv).r;

                // —— 调试模式（排查时用，正式跑请设回 0）——
                // 1 = 洋红：只验证"角色有没有被画进来"，与遮挡完全无关
                // 2 = 红色亮度 = 该像素上墙的距离（白≈没有墙 / 黑≈贴着相机），用来确认遮挡图有没有内容
                // 3 = 绿 = 判定为被遮挡、红 = 判定为没被遮挡
                if (_DebugMode > 0.5)
                {
                    if (_DebugMode < 1.5) return half4(1, 0, 1, 1);
                    if (_DebugMode < 2.5) return half4(saturate(occluderDepth / 40.0), 0, 0, 1);
                    return input.viewDepth > occluderDepth + _DepthBias
                        ? half4(0, 1, 0, 1)
                        : half4(1, 0, 0, 1);
                }

                clip(input.viewDepth - occluderDepth - _DepthBias);

                float3 viewWS = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 normalWS = normalize(input.normalWS);

                half fresnel = pow(saturate(1.0 - saturate(dot(normalWS, viewWS))), _RimPower);
                half pulse = 1.0 + _PulseAmount * sin(_Time.y * _PulseSpeed);

                half3 color = _BaseColor.rgb * pulse + _RimColor.rgb * fresnel * _RimStrength;
                half alpha = saturate(_BaseColor.a * pulse + fresnel * 0.35);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
