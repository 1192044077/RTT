using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RTT.Presentation
{
    /// <summary>
    /// X-Ray 被遮挡剪影：<b>自带一张遮挡物线性深度图</b>，不碰 URP 的深度附件与 <c>_CameraDepthTexture</c>。
    /// <para>
    /// 为什么要自建：本工程 URP 14 会在 <c>DrawOpaqueObjects</c> 之后插入一次
    /// <c>Clear(color+depth+stencil)</c>，随后 <c>CopyDepth</c> 拷到空深度——任何依赖
    /// "当前深度附件"或 <c>_CameraDepthTexture</c> 的方案都会失效（实测：Greater 全显示、Less 全不显示）。
    /// </para>
    /// <para>
    /// 两步走：①只把 Obstacle 层刷进一张 R32_SFloat 的 RT，写入<b>视空间距离（米）</b>，
    /// 清屏值 100000 代表"这里没有遮挡物"；②画角色剪影时采样该 RT，
    /// 只保留"比墙更远"的像素。<b>与 Reversed-Z 完全无关</b>（比较的是两个正数）。
    /// </para>
    /// </summary>
    public sealed class XRaySilhouetteFeature : ScriptableRendererFeature
    {
        [Serializable]
        public sealed class Settings
        {
            public RenderPassEvent passEvent = RenderPassEvent.AfterRenderingTransparents;

            [Tooltip("遮挡物层（墙 / 屋檐）。默认 Obstacle(6)。")]
            public LayerMask occluderLayerMask = 1 << 6;

            [Tooltip("英雄模型层。默认 XRayHero(11)。")]
            public LayerMask heroLayerMask = 1 << 11;

            [Tooltip("守卫模型层。默认 XRayGuard(12)。")]
            public LayerMask guardLayerMask = 1 << 12;

            [Tooltip("刷遮挡物线性深度的材质（RTT/XRayOccluderDepth）。")]
            public Material occluderDepthMaterial;

            [Tooltip("英雄剪影材质（RTT/XRaySilhouette，青蓝）。")]
            public Material heroSilhouetteMaterial;

            [Tooltip("守卫剪影材质（RTT/XRaySilhouette，暗红）。")]
            public Material guardSilhouetteMaterial;
        }

        [SerializeField] private Settings _settings = new Settings();

        private XRaySilhouettePass _pass;

        public override void Create()
        {
            _pass = new XRaySilhouettePass(_settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;

            if (_settings.occluderDepthMaterial == null) return;
            if (_settings.heroSilhouetteMaterial == null && _settings.guardSilhouetteMaterial == null) return;

            _pass.renderPassEvent = _settings.passEvent;
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            _pass?.Release();
            _pass = null;
        }

        private sealed class XRaySilhouettePass : ScriptableRenderPass
        {
            private const float NoOccluderDepth = 100000f;

            private static readonly int OccluderDepthId = Shader.PropertyToID("_XRayOccluderDepthTex");

            private static readonly List<ShaderTagId> ShaderTags = new List<ShaderTagId>
            {
                new ShaderTagId("UniversalForward"),
                new ShaderTagId("UniversalForwardOnly"),
                new ShaderTagId("SRPDefaultUnlit"),
                new ShaderTagId("LightweightForward"),
            };

            private readonly Settings _settings;
            private RTHandle _occluderDepthHandle;

            internal XRaySilhouettePass(Settings settings)
            {
                _settings = settings;
                profilingSampler = new ProfilingSampler("RTT.XRaySilhouette");
            }

            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                RenderTextureDescriptor descriptor = renderingData.cameraData.cameraTargetDescriptor;
                descriptor.graphicsFormat = GraphicsFormat.R32_SFloat;
                descriptor.depthStencilFormat = GraphicsFormat.D24_UNorm_S8_UInt;
                descriptor.depthBufferBits = 24;
                descriptor.msaaSamples = 1;
                descriptor.useMipMap = false;
                descriptor.autoGenerateMips = false;

                RenderingUtils.ReAllocateIfNeeded(
                    ref _occluderDepthHandle,
                    descriptor,
                    FilterMode.Point,
                    TextureWrapMode.Clamp,
                    name: "_XRayOccluderDepthTex");
            }

            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_occluderDepthHandle == null) return;

                CommandBuffer cmd = CommandBufferPool.Get("RTT.XRaySilhouette");

                using (new ProfilingScope(cmd, profilingSampler))
                {
                    // ① 清空自建 RT，把所有遮挡物刷成"到相机的线性距离"
                    CoreUtils.SetRenderTarget(cmd, _occluderDepthHandle, ClearFlag.All, new Color(NoOccluderDepth, 0f, 0f, 0f));
                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    if (_settings.occluderLayerMask != 0)
                    {
                        DrawLayer(context, ref renderingData, _settings.occluderLayerMask, _settings.occluderDepthMaterial);
                    }

                    // ② 切回主相机颜色 + 深度目标（不清屏），并把遮挡深度图挂成全局贴图
                    cmd.SetGlobalTexture(OccluderDepthId, _occluderDepthHandle);
                    ScriptableRenderer renderer = renderingData.cameraData.renderer;
                    CoreUtils.SetRenderTarget(cmd, renderer.cameraColorTargetHandle, renderer.cameraDepthTargetHandle);
                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    // ③ 画剪影：Shader 里按遮挡深度 clip，只留被墙挡住的像素
                    if (_settings.heroSilhouetteMaterial != null && _settings.heroLayerMask != 0)
                    {
                        DrawLayer(context, ref renderingData, _settings.heroLayerMask, _settings.heroSilhouetteMaterial);
                    }

                    if (_settings.guardSilhouetteMaterial != null && _settings.guardLayerMask != 0)
                    {
                        DrawLayer(context, ref renderingData, _settings.guardLayerMask, _settings.guardSilhouetteMaterial);
                    }
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            /// <summary>
            /// 按层筛选并强制替换材质绘制一遍。
            /// 注意：过滤用的是<b>原材质</b>的队列（角色 / 墙体都是 Opaque），不是剪影材质的 Transparent 队列。
            /// </summary>
            private void DrawLayer(
                ScriptableRenderContext context,
                ref RenderingData renderingData,
                LayerMask layerMask,
                Material overrideMaterial)
            {
                if (overrideMaterial == null) return;

                DrawingSettings drawingSettings = CreateDrawingSettings(ShaderTags, ref renderingData, SortingCriteria.CommonOpaque);
                drawingSettings.overrideMaterial = overrideMaterial;
                drawingSettings.overrideMaterialPassIndex = 0;

                var filteringSettings = new FilteringSettings(RenderQueueRange.opaque, layerMask.value);
                context.DrawRenderers(renderingData.cullResults, ref drawingSettings, ref filteringSettings);
            }

            internal void Release()
            {
                _occluderDepthHandle?.Release();
                _occluderDepthHandle = null;
            }
        }
    }
}
