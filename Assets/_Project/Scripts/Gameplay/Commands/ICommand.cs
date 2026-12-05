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
    ///    返回 Succeeded / Failed / Cancelled 表示终态，执行器随后会调用一次 <see cref="Cancel"/>。
    ///    不得返回 Idle（会被视为"未结束"）。
    /// 4. <see cref="Cancel"/> 的语义是「终止并统一清理」，成功、失败、被替换都会走到这里，
    ///    因此**必须幂等**，且不得假设自己是被中断的一方。
    /// </para>
    /// </summary>
    public interface ICommand
    {
        /// <summary>执行者标识。</summary>
        HeroId Hero { get; }

        /// <summary>预览数据：残影位置与连线端点。</summary>
        CommandPreviewData Preview { get; }

        /// <summary>校验冷却、距离、目标存活、遮挡等前置条件；无副作用。</summary>
        bool CanExecute();

        /// <summary>开始执行（寻路、前摇、结算）。</summary>
        void Execute();

        /// <summary>推进一帧，返回当前状态。</summary>
        CommandStatus Tick(float deltaTime);

        /// <summary>终止并清理（幂等）：停止寻路、复位动画状态、清空临时引用。</summary>
        void Cancel();
    }
}
