using UnityEngine;

namespace RTT.Core.Perception
{
    /// <summary>
    /// 可被视觉传感器观察的目标（英雄）。
    /// <para>
    /// 为什么放在 Core：架构规定 AI 只能依赖 Core / Data，不能引用 Gameplay 的 HeroUnit。
    /// 由英雄侧实现本接口并注册到 <see cref="StealthTargetRegistry"/>，
    /// 感知层只面向接口，将来加入假人、诱饵或 NPC 也不用改 AI 代码。
    /// </para>
    /// </summary>
    public interface IStealthTarget
    {
        /// <summary>
        /// 目标所属英雄。事件需要身份归因时使用（例如 <c>HeroKilledEvent</c> 要写明是谁被击杀）。
        /// 感知判定本身不依赖它，所以放在接口尾部、只在需要的地方读取。
        /// </summary>
        HeroId Id { get; }

        /// <summary>
        /// 视线检测的采样点（胸口高度，不是脚底）。
        /// 用脚底点会让"半身掩体后"这类情况判定失真，用头顶点又会让掩体显得过矮。
        /// </summary>
        Vector3 FocusPosition { get; }

        /// <summary>是否处于草丛隐身（位于草丛内且蹲伏）。</summary>
        bool IsHidden { get; }

        /// <summary>是否蹲伏：决定虚线区内是否可见。</summary>
        bool IsCrouching { get; }
    }
}
