using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>指令通过前置校验、开始执行（对应 CommandStatus.Running 的起点）。</summary>
    public readonly struct CommandStartedEvent
    {
        public readonly HeroId Hero;

        /// <summary>
        /// 指令对应的技能；移动等非技能指令为 <see cref="SkillType.None"/>。
        /// 表现层据此区分"移动落点标记"与"技能释放"——技能不该在目标脚下弹黄色圆盘。
        /// </summary>
        public readonly SkillType Skill;

        /// <summary>指令的目标位置；对单位目标指令而言是下达瞬间的位置快照。</summary>
        public readonly Vector3 TargetPosition;

        public CommandStartedEvent(HeroId hero, SkillType skill, Vector3 targetPosition)
        {
            Hero = hero;
            Skill = skill;
            TargetPosition = targetPosition;
        }
    }

    /// <summary>指令结束（成功 / 失败 / 取消），表现层据此清理目标点标记与预览。</summary>
    public readonly struct CommandFinishedEvent
    {
        public readonly HeroId Hero;

        /// <summary>终态，一定满足 <see cref="CommandStatus"/> 已结束（非 Idle / Running）。</summary>
        public readonly CommandStatus Status;

        /// <summary>指令结束瞬间英雄所在位置。</summary>
        public readonly Vector3 LastPosition;

        public CommandFinishedEvent(HeroId hero, CommandStatus status, Vector3 lastPosition)
        {
            Hero = hero;
            Status = status;
            LastPosition = lastPosition;
        }

        public bool IsSucceeded => Status == CommandStatus.Succeeded;
    }

    /// <summary>
    /// 指令未能下达或执行中途失败。表现层据此弹"冷却中 / 目标已死亡 / 视线被遮挡"等提示。
    /// <para>
    /// 与 <see cref="CommandFinishedEvent"/> 的区别：后者是"已经开始的指令结束了"，
    /// 本事件还包括"压根没开始"的情况（<c>CommandExecutor.TryIssue</c> 校验未通过），
    /// 因此不能只靠 CommandFinishedEvent 来提示失败。
    /// </para>
    /// </summary>
    public readonly struct CommandFailedEvent
    {
        public readonly HeroId Hero;

        /// <summary>失败的技能；移动等非技能指令为 <see cref="SkillType.None"/>。</summary>
        public readonly SkillType Skill;

        /// <summary>失败原因，一定不是 <see cref="CommandFailReason.None"/>。</summary>
        public readonly CommandFailReason Reason;

        /// <summary>失败发生时的目标位置（可能为零向量，例如没点中任何东西）。</summary>
        public readonly Vector3 TargetPosition;

        /// <summary>目标守卫 ID；无单位目标时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int TargetGuardId;

        public CommandFailedEvent(
            HeroId hero,
            SkillType skill,
            CommandFailReason reason,
            Vector3 targetPosition,
            int targetGuardId)
        {
            Hero = hero;
            Skill = skill;
            Reason = reason;
            TargetPosition = targetPosition;
            TargetGuardId = targetGuardId;
        }
    }
}
