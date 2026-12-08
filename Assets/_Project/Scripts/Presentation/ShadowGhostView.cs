using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 单个英雄的幽灵预览视觉：半透明胶囊残影 + 虚线 + 落点圆环。
    /// <para>
    /// 从 <see cref="ShadowGhostPresenter"/> 拆出来的原因：Presenter 只该管"什么时候亮、亮在哪"，
    /// 而"胶囊怎么缩放、材质怎么配、虚线多长一段"属于纯视觉构造。分开后两边都能守住 250 行软红线，
    /// Phase 4 把胶囊换成真模型时也只需要改这一个文件。
    /// </para>
    /// <para>
    /// 资源（胶囊 / 两条线 / 三份材质）在构造时创建一次，之后只 <c>SetActive</c> 与写坐标，
    /// 规划期零 Instantiate / Destroy。
    /// </para>
    /// </summary>
    internal sealed class ShadowGhostView
    {
        private const float GhostHeight = 1.8f;
        private const float GhostRadius = 0.35f;
        private const float RingRadius = 0.45f;
        private const int RingSegments = 40;
        private const float DashLength = 0.4f;
        private const float GroundOffset = 0.06f;
        private const float LineHeight = 1f;

        private readonly GameObject _ghost;
        private readonly LineRenderer _line;
        private readonly LineRenderer _ring;

        private readonly Material _ghostMaterial;
        private readonly Material _lineMaterial;
        private readonly Material _ringMaterial;

        internal ShadowGhostView(HeroId hero, Color color, Transform parent)
        {
            _ghostMaterial = WhiteBoxVisuals.CreateTransparentMaterial(color);
            _lineMaterial = PresentationLines.CreateLineMaterial(color, true);
            _ringMaterial = PresentationLines.CreateLineMaterial(color, false);

            _ghost = CreateGhost(hero, _ghostMaterial);
            _line = PresentationLines.CreateLine($"ShadowLine_{hero}", parent, 0.05f, _lineMaterial, 2, false);
            _ring = PresentationLines.CreateLine($"ShadowRing_{hero}", parent, 0.045f, _ringMaterial, RingSegments, true);

            SetVisible(false);
        }

        /// <summary>显示 / 隐藏整组视觉。</summary>
        internal void SetVisible(bool visible)
        {
            if (_ghost != null) _ghost.SetActive(visible);
            if (_line != null) _line.gameObject.SetActive(visible);
            if (_ring != null) _ring.gameObject.SetActive(visible);
        }

        /// <summary>把残影放到目标位、连线指向英雄。<paramref name="bob"/> 是悬浮偏移。</summary>
        internal void Apply(Vector3 heroPosition, Vector3 targetPosition, float bob)
        {
            if (_ghost != null)
            {
                _ghost.transform.position = targetPosition + Vector3.up * (GhostHeight * 0.5f + bob);
            }

            PresentationLines.SetDashedSegment(
                _line,
                heroPosition + Vector3.up * LineHeight,
                targetPosition + Vector3.up * LineHeight,
                DashLength);

            PresentationLines.SetCircle(_ring, targetPosition, RingRadius, GroundOffset);
        }

        /// <summary>销毁全部运行时资源。</summary>
        internal void Dispose()
        {
            if (_ghost != null) Object.Destroy(_ghost);
            if (_line != null) Object.Destroy(_line.gameObject);
            if (_ring != null) Object.Destroy(_ring.gameObject);

            if (_ghostMaterial != null) Object.Destroy(_ghostMaterial);
            if (_lineMaterial != null) Object.Destroy(_lineMaterial);
            if (_ringMaterial != null) Object.Destroy(_ringMaterial);
        }

        /// <summary>白盒幽灵：一个去碰撞体的半透明胶囊。</summary>
        private static GameObject CreateGhost(HeroId hero, Material material)
        {
            GameObject ghost = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            ghost.name = $"ShadowGhost_{hero}";

            Collider primitiveCollider = ghost.GetComponent<Collider>();
            if (primitiveCollider != null) Object.Destroy(primitiveCollider);

            // 胶囊原始高度 2、半径 0.5 → 缩放成身高 1.8 / 半径 0.35。
            ghost.transform.localScale = new Vector3(GhostRadius * 2f, GhostHeight * 0.5f, GhostRadius * 2f);

            var meshRenderer = ghost.GetComponent<MeshRenderer>();
            if (meshRenderer != null && material != null)
            {
                meshRenderer.sharedMaterial = material;
                meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }

            return ghost;
        }
    }
}
