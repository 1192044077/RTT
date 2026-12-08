using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 影子模式开关。表现层据此加减战术滤镜、切换顶部提示，并可读 <see cref="TimeScale"/> 做慢动作过渡。
    /// <para>
    /// 时间缩放由逻辑层在进出影子模式时写入 <c>Time.timeScale</c>，事件只是把结果广播出去，
    /// 表现层不要再自己改时间，否则两处写同一份全局状态会互相覆盖。
    /// </para>
    /// </summary>
    public readonly struct ShadowModeToggledEvent
    {
        /// <summary>开启为 true，关闭为 false。</summary>
        public readonly bool Enabled;

        /// <summary>本次生效的时间缩放；关闭时一定是 1。</summary>
        public readonly float TimeScale;

        public ShadowModeToggledEvent(bool enabled, float timeScale)
        {
            Enabled = enabled;
            TimeScale = timeScale;
        }
    }

    /// <summary>
    /// 某个英雄的待命指令被排入影子队列（或覆盖了旧的那条）。
    /// 表现层据此在目标处生成幽灵残影与虚线路径。
    /// </summary>
    public readonly struct ShadowCommandQueuedEvent
    {
        public readonly HeroId Hero;

        /// <summary>排队的技能类型；移动指令为 <see cref="SkillType.None"/>。</summary>
        public readonly SkillType Skill;

        /// <summary>下达瞬间的目标世界坐标；对单位目标指令只是一份快照，执行时以引用为准重新取位。</summary>
        public readonly Vector3 TargetPosition;

        /// <summary>目标守卫 ID；非单位目标时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int TargetGuardId;

        /// <summary>本次是否覆盖了该英雄原有的待命指令（每英雄上限 1 条）。</summary>
        public readonly bool ReplacesExisting;

        public ShadowCommandQueuedEvent(
            HeroId hero,
            SkillType skill,
            Vector3 targetPosition,
            int targetGuardId,
            bool replacesExisting)
        {
            Hero = hero;
            Skill = skill;
            TargetPosition = targetPosition;
            TargetGuardId = targetGuardId;
            ReplacesExisting = replacesExisting;
        }

        /// <summary>是否针对具体单位（守卫）。</summary>
        public bool HasUnitTarget => TargetGuardId != GuardIds.None;
    }

    /// <summary>
    /// 待命指令被清空：玩家取消、同步执行完毕、或强制退出影子模式。
    /// 表现层据此销毁对应幽灵残影与连线。
    /// </summary>
    public readonly struct ShadowCommandClearedEvent
    {
        /// <summary>被清空指令的英雄；<see cref="AllCleared"/> 为 true 时该值无意义，请整队清理。</summary>
        public readonly HeroId Hero;

        /// <summary>是否为整队清空（同步执行 / 被发现后强制退出）。</summary>
        public readonly bool AllCleared;

        public ShadowCommandClearedEvent(HeroId hero, bool allCleared)
        {
            Hero = hero;
            AllCleared = allCleared;
        }
    }
}
