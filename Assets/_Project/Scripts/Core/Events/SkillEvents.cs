using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 技能冷却状态变化。技能开始冷却与冷却结束时各发一次，中途做 UI 读条只需读 <see cref="Normalized"/>。
    /// <para>
    /// 建议只在"开始冷却"和"冷却结束"两个时刻发布，不要每帧刷屏——冷却条自己按 Duration 插值即可。
    /// </para>
    /// </summary>
    public readonly struct SkillCooldownUpdatedEvent
    {
        public readonly HeroId Hero;

        public readonly SkillType Skill;

        /// <summary>剩余冷却，秒；0 表示已就绪。</summary>
        public readonly float Remaining;

        /// <summary>该技能的总冷却时长，秒（来自 SkillConfigSO）。为 0 表示无冷却技能。</summary>
        public readonly float Duration;

        public SkillCooldownUpdatedEvent(HeroId hero, SkillType skill, float remaining, float duration)
        {
            Hero = hero;
            Skill = skill;
            Remaining = remaining;
            Duration = duration;
        }

        /// <summary>0–1 的剩余比例，直接用于填充 UI 遮罩；无冷却技能恒为 0。</summary>
        public float Normalized => Duration <= 0f ? 0f : Mathf.Clamp01(Remaining / Duration);

        /// <summary>是否已就绪。</summary>
        public bool IsReady => Remaining <= 0f;
    }

    /// <summary>
    /// 技能进入 / 退出选目标状态（按下技能键开始瞄准，ESC 或落地后结束）。
    /// 表现层据此切换射程指示圈、准星与鼠标样式。
    /// </summary>
    public readonly struct SkillTargetingChangedEvent
    {
        public readonly HeroId Hero;

        public readonly SkillType Skill;

        /// <summary>true = 开始选目标，false = 结束选目标。</summary>
        public readonly bool IsTargeting;

        public SkillTargetingChangedEvent(HeroId hero, SkillType skill, bool isTargeting)
        {
            Hero = hero;
            Skill = skill;
            IsTargeting = isTargeting;
        }
    }
}
