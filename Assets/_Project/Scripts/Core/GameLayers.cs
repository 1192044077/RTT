using System.Text;
using UnityEngine;

namespace RTT.Core
{
    /// <summary>
    /// 集中管理项目使用的 6 个 Physics Layer。
    /// 名称 → 索引 → LayerMask 在静态构造时解析一次并缓存，
    /// 业务代码禁止再出现硬编码字符串（"Obstacle"）或层号（6）。
    /// 仅允许主线程访问（Unity 单线程模型）。
    /// </summary>
    public static class GameLayers
    {
        // ---------------------------------------------------------------------
        // Layer 名称常量（与 Project Settings > Tags and Layers 中的拼写严格一致）
        // ---------------------------------------------------------------------
        public const string GroundName = "Ground";
        public const string ObstacleName = "Obstacle";
        public const string BushName = "Bush";
        public const string HeroName = "Hero";
        public const string EnemyName = "Enemy";
        public const string CorpseName = "Corpse";

        // ---------------------------------------------------------------------
        // Layer 索引（-1 表示该层未在 TagManager 中定义）
        // ---------------------------------------------------------------------
        /// <summary>地面：NavMesh 寻路与鼠标点击检测。</summary>
        public static readonly int Ground;
        /// <summary>障碍：墙体/掩体，遮挡视觉射线并参与听觉路径校验。</summary>
        public static readonly int Obstacle;
        /// <summary>草丛：可隐藏蹲伏角色与被藏匿的尸体。</summary>
        public static readonly int Bush;
        /// <summary>可控英雄。</summary>
        public static readonly int Hero;
        /// <summary>守卫等敌方单位。</summary>
        public static readonly int Enemy;
        /// <summary>尸体：可拖拽/藏匿的交互目标。</summary>
        public static readonly int Corpse;

        // ---------------------------------------------------------------------
        // 预缓存 LayerMask（bit 值，可直接传给 Physics / RaycastNonAlloc 的 layerMask 参数）
        // ---------------------------------------------------------------------
        public static readonly int GroundMask;
        public static readonly int ObstacleMask;
        public static readonly int BushMask;
        public static readonly int HeroMask;
        public static readonly int EnemyMask;
        public static readonly int CorpseMask;

        /// <summary>所有可移动单位：Hero | Enemy。</summary>
        public static readonly int UnitMask;
        /// <summary>硬遮挡掩码：只有 Obstacle（墙 / 木箱）。飞刀视线、准星预览、暗杀校验、守卫视野都用它。</summary>
        public static readonly int OccluderMask;
        /// <summary>右键点击地面时的检测掩码。</summary>
        public static readonly int GroundClickMask;

        /// <summary>TagManager 中缺失的层数量；0 表示配置完整。</summary>
        public static readonly int MissingLayerCount;

        /// <summary>层配置是否完整。</summary>
        public static bool IsComplete => MissingLayerCount == 0;

        private static readonly string[] AllLayerNames =
        {
            GroundName, ObstacleName, BushName, HeroName, EnemyName, CorpseName,
        };

        static GameLayers()
        {
            Ground = LayerMask.NameToLayer(GroundName);
            Obstacle = LayerMask.NameToLayer(ObstacleName);
            Bush = LayerMask.NameToLayer(BushName);
            Hero = LayerMask.NameToLayer(HeroName);
            Enemy = LayerMask.NameToLayer(EnemyName);
            Corpse = LayerMask.NameToLayer(CorpseName);

            GroundMask = ToMask(Ground);
            ObstacleMask = ToMask(Obstacle);
            BushMask = ToMask(Bush);
            HeroMask = ToMask(Hero);
            EnemyMask = ToMask(Enemy);
            CorpseMask = ToMask(Corpse);

            UnitMask = HeroMask | EnemyMask;
            OccluderMask = ObstacleMask;
            GroundClickMask = GroundMask;

            int missing = 0;
            if (Ground < 0) missing++;
            if (Obstacle < 0) missing++;
            if (Bush < 0) missing++;
            if (Hero < 0) missing++;
            if (Enemy < 0) missing++;
            if (Corpse < 0) missing++;
            MissingLayerCount = missing;
        }

        /// <summary>索引转掩码；索引无效时返回 0（而不是产生 1 &lt;&lt; -1 的未定义位移）。</summary>
        private static int ToMask(int layerIndex) => layerIndex < 0 ? 0 : 1 << layerIndex;

        /// <summary>进入 Play 时自检一次，层缺失立即暴露而不是让射线静默失效。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ValidateOnPlay()
        {
            if (MissingLayerCount == 0) return;

            var builder = new StringBuilder(128);
            builder.Append("GameLayers: TagManager 缺少以下 Physics Layer —— ");
            int written = 0;
            for (int i = 0; i < AllLayerNames.Length; i++)
            {
                if (LayerMask.NameToLayer(AllLayerNames[i]) >= 0) continue;
                if (written++ > 0) builder.Append(" / ");
                builder.Append(AllLayerNames[i]);
            }
            builder.Append("。请到 Project Settings > Tags and Layers 补齐，否则射线与掩码查询会静默失效。");
            Debug.LogError(builder.ToString());
        }
    }
}
