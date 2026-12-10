using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 守卫警戒值变化（0–100，量程见 <see cref="GuardAwareness.Max"/>）。
    /// 建议由感知组件按阈值或变化量节流发布，不要每帧刷屏。
    /// </summary>
    public readonly struct GuardAwarenessChangedEvent
    {
        /// <summary>守卫唯一 ID（由 GuardIdentity 分配）。</summary>
        public readonly int GuardId;

        /// <summary>变化前的警戒值。</summary>
        public readonly float Previous;

        /// <summary>变化后的警戒值。</summary>
        public readonly float Current;

        public GuardAwarenessChangedEvent(int guardId, float previous, float current)
        {
            GuardId = guardId;
            Previous = previous;
            Current = current;
        }

        /// <summary>0–1 归一化值，供表现层直接驱动涨条与绿→黄→红配色，省去每个监听方各写一遍除法。</summary>
        public float Normalized => GuardAwareness.Normalize(Current);
    }

    /// <summary>守卫 HFSM 状态切换。表现层据此切换头顶问号 / 感叹号与视野锥颜色。</summary>
    public readonly struct GuardStateChangedEvent
    {
        /// <summary>守卫唯一 ID（由 GuardIdentity 分配）。</summary>
        public readonly int GuardId;

        public readonly GuardStateType Previous;

        public readonly GuardStateType Current;

        public GuardStateChangedEvent(int guardId, GuardStateType previous, GuardStateType current)
        {
            GuardId = guardId;
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>
    /// 守卫开火命中。AI 只负责「扣扳机」，掉血与死亡判定归 Gameplay 的 <c>HeroHealth</c>：
    /// 这样 AI 不必认识生命值实现，将来加陷阱 / 环境伤害也能复用同一条链路。
    /// </summary>
    public readonly struct GuardFiredEvent
    {
        /// <summary>开枪的守卫 ID。</summary>
        public readonly int GuardId;

        /// <summary>被命中的英雄。</summary>
        public readonly HeroId Victim;

        /// <summary>命中瞬间英雄的位置。</summary>
        public readonly Vector3 Position;

        public GuardFiredEvent(int guardId, HeroId victim, Vector3 position)
        {
            GuardId = guardId;
            Victim = victim;
            Position = position;
        }
    }

    /// <summary>守卫被击杀。用于关卡结算的击杀计数，以及尸体对象的接管。</summary>
    public readonly struct GuardKilledEvent
    {
        /// <summary>守卫唯一 ID（由 GuardIdentity 分配）。</summary>
        public readonly int GuardId;

        /// <summary>死亡位置，尸体与暗杀反馈的落点。</summary>
        public readonly Vector3 Position;

        /// <summary>击杀者；无人认领时为 <see cref="GuardIds.None"/>（例如环境击杀）。</summary>
        public readonly HeroId Killer;

        public GuardKilledEvent(int guardId, Vector3 position, HeroId killer)
        {
            GuardId = guardId;
            Position = position;
            Killer = killer;
        }
    }
}
