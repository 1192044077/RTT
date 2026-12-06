using RTT.Core;
using UnityEngine;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 死亡状态：一个空转壳，真正的死在 <see cref="GuardController.ApplyDeath"/> 里一次性做完
    /// （停用寻路与传感器、切层、倒地、登记尸体、广播击杀事件）。
    /// <para>
    /// 为什么不把清理写在 Tick 里：死亡只发生一次，放进每帧路径会让"一次性"的语义变模糊，
    /// 也容易在重入时重复广播事件。
    /// </para>
    /// </summary>
    public sealed class DeadState : IGuardState
    {
        public void Enter(GuardController owner)
        {
            owner.ApplyDeath();
        }

        public GuardStateType Tick(GuardController owner, float deltaTime)
        {
            // 死后永远停留在 Dead，不再接受任何状态流转。
            return GuardStateType.Dead;
        }

        public void Exit(GuardController owner)
        {
            // 尸体不可复活：不需要恢复任何东西。
        }
    }
}
