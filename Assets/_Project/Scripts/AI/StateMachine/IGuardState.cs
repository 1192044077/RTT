using RTT.Core;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 守卫状态契约。每个状态只负责"进入做什么、每帧做什么、离开清理什么"。
    /// <para>
    /// <see cref="Tick"/> 的返回值是"下一帧想进入的状态"：状态只报告意图，
    /// 真正的切换由 <see cref="GuardStateMachine"/> 统一执行。
    /// 这样状态之间不会互相直接调用，避免环状依赖，也让切换点只有一处。
    /// </para>
    /// </summary>
    public interface IGuardState
    {
        /// <summary>进入状态：设置移动目标、朝向、订阅等。每个状态只在这里做一次初始化。</summary>
        void Enter(GuardController owner);

        /// <summary>每帧推进；返回当前想停留或想进入的状态。</summary>
        GuardStateType Tick(GuardController owner, float deltaTime);

        /// <summary>离开状态：停止移动、清理临时状态。必须幂等，且不得假设自己是被中断的一方。</summary>
        void Exit(GuardController owner);
    }
}
