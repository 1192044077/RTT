using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 英雄本体的材质集合：把蹲伏染色与隐身透明度一次性写到全部渲染器上。
    /// <para>
    /// <b>必须覆盖全部渲染器</b>：这套低模把头和身体拆成两个 <see cref="SkinnedMeshRenderer"/>，
    /// 只改第一个会出现"身子透明、头还是实体"的怪相。
    /// </para>
    /// <para>
    /// 每个渲染器都用 <c>renderer.material</c> 实例化材质——改 <c>sharedMaterial</c> 会把另一个英雄一起改掉。
    /// </para>
    /// </summary>
    internal sealed class HeroBodyMaterials
    {
        private readonly Material[] _materials;
        private readonly Color[] _baseColors;

        private HeroBodyMaterials(Material[] materials, Color[] baseColors)
        {
            _materials = materials;
            _baseColors = baseColors;
        }

        internal bool IsValid => _materials != null && _materials.Length > 0;

        /// <summary>第一个渲染器的节点，作为旧白盒"纵向压缩"的作用目标。</summary>
        internal Transform FirstTransform { get; private set; }

        /// <summary>收集宿主下所有需要染色的渲染器并实例化材质。没有渲染器时返回无效实例。</summary>
        internal static HeroBodyMaterials Create(Component owner)
        {
            Renderer[] renderers = CollectRenderers(owner);
            if (renderers.Length == 0) return new HeroBodyMaterials(null, null);

            var materials = new Material[renderers.Length];
            var baseColors = new Color[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                materials[i] = renderers[i].material;
                baseColors[i] = WhiteBoxVisuals.GetColor(materials[i]);
            }

            return new HeroBodyMaterials(materials, baseColors) { FirstTransform = renderers[0].transform };
        }

        /// <summary>写入颜色（可叠加蹲伏染色）与整体透明度。</summary>
        internal void Apply(Color tint, float blend, float alpha, bool useTint)
        {
            if (_materials == null) return;

            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] == null) continue;

                Color color = useTint ? Color.Lerp(_baseColors[i], tint, blend) : _baseColors[i];
                color.a = alpha;
                WhiteBoxVisuals.SetColor(_materials[i], color);
            }
        }

        /// <summary>切换全部材质的透明模式（切换只发生在状态边沿，不是每帧）。</summary>
        internal void SetTransparent(bool transparent)
        {
            if (_materials == null) return;

            for (int i = 0; i < _materials.Length; i++)
            {
                WhiteBoxVisuals.SetTransparent(_materials[i], transparent);
            }
        }

        /// <summary>还原成原始颜色与不透明。</summary>
        internal void Restore()
        {
            SetTransparent(false);
            Apply(Color.white, 0f, 1f, false);
        }

        /// <summary>销毁运行时克隆出来的材质实例，避免每次进出关卡累积。</summary>
        internal void Destroy()
        {
            if (_materials == null) return;

            for (int i = 0; i < _materials.Length; i++)
            {
                if (_materials[i] != null) Object.Destroy(_materials[i]);
            }
        }

        /// <summary>优先取蒙皮网格（换模型后的正常情况），没有则退回宿主自身的渲染器（白盒时代）。</summary>
        private static Renderer[] CollectRenderers(Component owner)
        {
            var skinned = owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned.Length > 0) return skinned;

            Renderer self = owner.GetComponent<Renderer>();
            if (self != null) return new[] { self };

            return owner.GetComponentsInChildren<Renderer>(true);
        }
    }
}
