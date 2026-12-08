using RTT.Core;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 所有玩家动作（移动、暗杀、投石、飞刀、藏尸）的统一抽象。
    /// 实时模式与影子模式共用同一套实现，<see cref="CommandExecutor"/> 只面向本接口编程。
    /// <para>
    /// 生命周期契约（实现方必须遵守）：
    /// 1. <see cref="CanExecute"/> 只做校验，不得产生副作用。
    /// 2. <see cref="Execute"/> 由执行器在通过校验后调用一次。
    /// 3. <see cref="Tick"/> 每帧调用，返回 <see cref="CommandStatus.Running"/> 表示未结束；
    ///    返回 Succeeded / Failed 前**必须由实现方自行完成收尾**（停止寻路、复位状态），
    ///    执行器不会替它调用 <see cref="Cancel"/>。不得返回 Idle（会被视为"未结束"）。
    /// 4. <see cref="Cancel"/> 只表示「被主动中断」：被新指令替换、组件禁用、玩家取消。
    ///    正常终态不会走到这里，因此实现方不必在 Cancel 里做"成功后的善后"。
    ///    仍需幂等：组件禁用与场景卸载可能连续触发。
    /// </para>
    /// </summary>
    public interface ICommand
    {
        /// <summary>执行者标识。</summary>
        HeroId Hero { get; }

        /// <summary>
        /// 本指令对应的技能；移动等非技能指令返回 <see cref="SkillType.None"/>。
        /// <para>
        /// 用途有二：执行器广播 <c>CommandStartedEvent</c> 时带上它（表现层区分移动与技能），
        /// 以及"同一技能正在执行中"的重复下达拦截（冷却已移到结算瞬间，光靠冷却挡不住连点）。
        /// </para>
        /// </summary>
        SkillType Skill { get; }

        /// <summary>预览数据：残影位置与连线端点。</summary>
        CommandPreviewData Preview { get; }

        /// <summary>校验冷却、距离、目标存活、遮挡等前置条件；无副作用。</summary>
        bool CanExecute();

        /// <summary>开始执行（寻路、前摇、结算）。</summary>
        void Execute();

        /// <summary>推进一帧，返回当前状态。</summary>
        CommandStatus Tick(float deltaTime);

        /// <summary>
        /// 被主动中断时调用（幂等）：停止寻路、复位动画状态、清空临时引用。
        /// 正常走到 Succeeded / Failed 时不会调用，收尾请在 <see cref="Tick"/> 返回终态前自行完成。
        /// </summary>
        void Cancel();
    }
}
