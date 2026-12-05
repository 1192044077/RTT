using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>指令通过前置校验、开始执行（对应 CommandStatus.Running 的起点）。</summary>
    public readonly struct CommandStartedEvent
    {
        public readonly HeroId Hero;

        /// <summary>指令的目标位置；对单位目标指令而言是下达瞬间的位置快照。</summary>
        public readonly Vector3 TargetPosition;

        public CommandStartedEvent(HeroId hero, Vector3 targetPosition)
        {
            Hero = hero;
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
}
