Shader "RTT/VisionCone"
{
    // 守卫视野锥：一张扇形 Mesh 上同时表达"实线区"与"虚线区"。
    // 分区依据是片元到眼睛的水平距离，而不是两套几何：几何分割会在内外圈之间留下接缝，
    // 且警戒配色要改两处；用同一张 Mesh 只在片元里做分支，边界天然对齐。
    //
    // 目标管线：URP（项目已切到 Universal RP 14.2.0-t1）。
    Properties
    {
        [Header(Colors)]
        _ColorCalm ("Calm Color (Awareness 0)", Color) = (0.20, 0.95, 0.40, 1)
        _ColorWary ("Wary Color (Awareness 0.5)", Color) = (1.00, 0.80, 0.15, 1)
        _ColorAlert ("Alert Color (Awareness 1)", Color) = (1.00, 0.18, 0.12, 1)

        _Awareness ("Awareness (0-1)", Range(0, 1)) = 0

        [Header(Ranges)]
        _SolidRange ("Solid Range", Float) = 7
        _DashedRange ("Dashed Range", Float) = 14
        _EyePosition ("Eye Position (world)", Vector) = (0, 0, 0, 0)

        [Header(Fill)]
        _AlphaNear ("Solid Alpha", Range(0, 1)) = 0.34
        _AlphaFar ("Dashed Alpha", Range(0, 1)) = 0.24
        _StripeScale ("Stripe Scale", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"

            // 顶点位置要转到世界空间算距离，关掉批处理避免 unity_ObjectToWorld 被合批改写。
            "DisableBatching" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Off

        // 深度偏移：Mesh 与地面几乎共面，不加这一行必然 Z-Fighting（移动镜头时地面闪烁）。
        Offset -1, -1

        Pass
        {
            Name "VisionCone"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ColorCalm;
                float4 _ColorWary;
                float4 _ColorAlert;
                float _Awareness;
                float _SolidRange;
                float _DashedRange;
                float4 _EyePosition;
                float _AlphaNear;
                float _AlphaFar;
                float _StripeScale;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = positionInputs.positionCS;
                OUT.positionWS = positionInputs.positionWS;
                return OUT;
            }

            float4 frag(Varyings IN) : SV_Target
            {
                float2 toEye = IN.positionWS.xz - _EyePosition.xz;
                float dist = length(toEye);

                // 警戒配色：0 → 绿，0.5 → 黄，1 → 红。两段 lerp 保证中间点精确命中黄色。
                float3 color = lerp(_ColorCalm.rgb, _ColorWary.rgb, saturate(_Awareness * 2.0));
                color = lerp(color, _ColorAlert.rgb, saturate((_Awareness - 0.5) * 2.0));

                float alpha;
                if (dist <= _SolidRange)
                {
                    // 实线区：连续半透明填充。
                    alpha = _AlphaNear;
                }
                else
                {
                    // 虚线区：用世界空间斜纹裁切。用世界坐标而不是 UV，
                    // 守卫转身时纹路不会跟着一起"游动"。
                    float stripe = frac((IN.positionWS.x + IN.positionWS.z) * _StripeScale);
                    alpha = _AlphaFar * step(0.5, stripe);
                }

                // 外缘收口：末端淡出，避免扇形外沿一刀切的硬边。
                alpha *= 1.0 - smoothstep(_DashedRange * 0.92, _DashedRange, dist);

                return float4(color, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
