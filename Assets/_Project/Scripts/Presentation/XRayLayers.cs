using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// X-Ray 剪影用的两个渲染层。
    /// <para>
    /// 与 <see cref="RTT.Core.GameLayers"/> 的物理层平行、互不干扰：
    /// 这两个层只用于 RenderObjects Feature 的 Layer Mask 筛选，<b>不参与任何射线 / Overlap 查询</b>。
    /// 角色根节点仍在 Hero / Enemy 层（点击选中、视野检测不变），只有模型子树会被菜单改到这两个层。
    /// </para>
    /// </summary>
    public static class XRayLayers
    {
        public const string HeroName = "XRayHero";
        public const string GuardName = "XRayGuard";

        /// <summary>菜单写入 TagManager 时优先占用的槽位（11、12 目前为空）。</summary>
        public const int HeroSlot = 11;
        public const int GuardSlot = 12;

        /// <summary>层索引；未配置时为 -1。</summary>
        public static readonly int Hero;
        public static readonly int Guard;

        public static readonly int HeroMask;
        public static readonly int GuardMask;

        static XRayLayers()
        {
            Hero = LayerMask.NameToLayer(HeroName);
            Guard = LayerMask.NameToLayer(GuardName);

            HeroMask = Hero < 0 ? 0 : 1 << Hero;
            GuardMask = Guard < 0 ? 0 : 1 << Guard;
        }

        /// <summary>两个层是否都已在 TagManager 中定义。</summary>
        public static bool IsConfigured => Hero >= 0 && Guard >= 0;
    }
}
