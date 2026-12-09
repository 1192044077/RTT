Shader "RTT/XRayOccluderDepth"
{
    // 把"遮挡物"（墙 / 屋檐，Layer 6）的视空间线性距离（单位：米，恒为正）刷进一张 R32_SFloat 的 RT。
    // 这张 RT 由 XRaySilhouetteFeature 自己创建与清屏，与 URP 的深度附件、_CameraDepthTexture 完全无关。
    //
    // 为什么不写硬件深度：Reversed-Z / Normal-Z / 平台差异会让 ZTest 的方向反掉；
    // 直接存"米"就不会有方向问题，比较时也只是两个正数相减。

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

            ZWrite On
            ZTest LEqual
            Cull Back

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
