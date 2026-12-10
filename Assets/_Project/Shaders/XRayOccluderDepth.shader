Shader "RTT/XRayOccluderDepth"
{
    // 把"遮挡物"（墙 / 屋檐 / 不透明草丛）的视空间线性距离（单位：米，恒为正）刷进一张 R32_SFloat 的 RT。
    // 这张 RT 由 XRaySilhouetteFeature 自己创建与清屏，与 URP 的深度附件、_CameraDepthTexture 完全无关。
    //
    // 为什么不用硬件深度：Reversed-Z / Normal-Z / 平台差异会让 ZTest 的方向反掉；
    // 直接存"米"就不会有方向问题，比较时也只是两个正数相减。
    //
    // 为什么关闭深度测试、改用 BlendOp Min：
    //   同一个像素上可能有多层遮挡物（草丛在房间内、墙在房间外）。必须取"最近的那一层"，
    //   否则角色会被判成"比遮挡物更近"而被剪影裁掉——这正是"蹲进草丛看不到自己剪影"的根因。
    //   靠 ZTest 取最近不可靠：Unity 在 D3D 是 Reversed-Z（近处深度值大），
    //   ZTest LEqual 反而会让更远的墙覆盖更近的草。改用颜色缓冲的逐像素 MIN 混合，
    //   与 Z 方向、平台、绘制顺序全部无关（清屏值 NoOccluderDepth=10000 天然作为上界）。

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "XRayOccluderDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZWrite Off
            ZTest Always
            Cull Back

            BlendOp Min
            Blend One One
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float viewDepth : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

                output.positionCS = TransformWorldToHClip(positionWS);
                // 视空间前向为 -Z，取反得到恒为正的线性距离（米）
                output.viewDepth = -TransformWorldToView(positionWS).z;
                return output;
            }

            float Frag(Varyings input) : SV_Target
            {
                return input.viewDepth;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
