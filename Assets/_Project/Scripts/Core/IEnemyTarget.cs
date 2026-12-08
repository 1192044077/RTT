namespace RTT.Core
{
    /// <summary>
    /// 敌方单位的技能目标契约（守卫）。
    /// <para>
    /// 为什么放在 Core：<c>RTT.Gameplay</c> 的 asmdef 只引用 Core / Data，按架构红线不能引用
    /// <c>RTT.AI</c> 的 GuardController。技能瞄准需要"目标是谁、还活着吗"，
    /// 由 AI 侧实现本接口、Gameplay 侧只面向接口，双方都不越层。
    /// </para>
    /// <para>
    /// 刻意只保留这两项：瞄准点、碰撞体由射线命中结果提供，
    /// 接口越小，将来加假人 / 诱饵实现起来越轻。
    /// </para>
    /// </summary>
    public interface IEnemyTarget
    {
        /// <summary>守卫唯一 ID；无传感器等异常情况下可能为 <see cref="GuardIds.None"/>。</summary>
        int GuardId { get; }

        /// <summary>是否已死亡。死亡后不应再作为暗杀 / 飞刀的目标。</summary>
        bool IsDead { get; }
    }
}
