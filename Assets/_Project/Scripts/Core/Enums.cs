using UnityEngine;

namespace RTT.Core
{
    /// <summary>
    /// 可控英雄标识。
    /// 刻意不设 None：任一时刻必有当前操控英雄，因此可直接用作数组/列表索引。
    /// </summary>
    public enum HeroId : byte
    {
        /// <summary>刃：近战刺客，擅长静音暗杀与拖拽尸体。</summary>
        Blade = 0,

        /// <summary>鸦：远程干扰，擅长投石引诱与远程飞刀。</summary>
        Crow = 1,
    }

    /// <summary>英雄姿态。</summary>
    public enum StanceType : byte
    {
        /// <summary>站立：移速快，实线区与虚线区都会被守卫发现。</summary>
        Standing = 0,

        /// <summary>蹲伏：移速约 60%，静音移动，虚线区不会被发现。</summary>
        Crouching = 1,
    }

    /// <summary>指令生命周期状态。</summary>
    public enum CommandStatus : byte
    {
        /// <summary>已创建，尚未开始执行。</summary>
        Idle = 0,

        /// <summary>执行中（等待寻路、前摇或结算）。</summary>
        Running = 1,

        /// <summary>正常完成。</summary>
        Succeeded = 2,

        /// <summary>执行失败（前置条件不满足、目标已死亡、超时等）。</summary>
        Failed = 3,

        /// <summary>被玩家或系统主动中断，且未完成。</summary>
        Cancelled = 4,
    }

    /// <summary>
    /// 守卫 AI 状态。规格严格限定为这 4 态，不额外扩展：
    /// 站岗与巡逻同属 Patrol，区别只在是否有路点列表。
    /// </summary>
    public enum GuardStateType : byte
    {
        /// <summary>巡逻 / 站岗：按路点循环，或在配置朝向处驻守。</summary>
        Patrol = 0,

        /// <summary>怀疑 / 调查：听到声音或发现未藏匿的尸体，前往调查点。</summary>
        Suspicious = 1,

        /// <summary>警戒 / 击杀：已锁定英雄，前摇结束后开火。</summary>
        Alert = 2,

        /// <summary>死亡：停止 AI 与寻路，转为可交互尸体。</summary>
        Dead = 3,
    }

    /// <summary>声音事件类型（对应规格 2.2 的脚步 / 石子 / 枪声）。</summary>
    public enum SoundType : byte
    {
        /// <summary>脚步：英雄冲刺时产生。</summary>
        Footstep = 0,

        /// <summary>石子：鸦投掷的落点声，用于引诱。</summary>
        StoneThrow = 1,

        /// <summary>枪声：守卫开火。</summary>
        Gunshot = 2,
    }

    /// <summary>枚举辅助。</summary>
    public static class CoreEnumExtensions
    {
        /// <summary>指令是否已结束（成功 / 失败 / 取消）。</summary>
        public static bool IsFinished(this CommandStatus status)
        {
            return status == CommandStatus.Succeeded
                || status == CommandStatus.Failed
                || status == CommandStatus.Cancelled;
        }
    }

    /// <summary>英雄相关的固定数量常量，避免业务代码散落魔法数字 2。</summary>
    public static class HeroIds
    {
        /// <summary>英雄总数，可直接用于构建定长数组。</summary>
        public const int Count = 2;
    }

    /// <summary>
    /// 守卫相关的固定常量。
    /// 守卫数量由关卡决定、不是固定值，因此标识用 <see cref="int"/> 而非枚举，
    /// 由 GuardIdentity 在 Awake 时分配唯一 ID；这里只提供"无 ID"的哨兵值。
    /// </summary>
    public static class GuardIds
    {
        /// <summary>无效 / 未分配 ID。用于事件中"没有击杀者"等语义。</summary>
        public const int None = -1;
    }

    /// <summary>
    /// 警戒值量程与换算。0–100 与"满值即 Alert"是规格固定规则，不属于可调玩法参数，
    /// 因此不放进 ScriptableObject；SO 只存增长 / 衰减速率。
    /// </summary>
    public static class GuardAwareness
    {
        /// <summary>警戒值上限；达到即进入 Alert。</summary>
        public const float Max = 100f;

        /// <summary>把 0–100 的警戒值换算成 0–1，供表现层填涨条与配色。</summary>
        public static float Normalize(float awareness) => Mathf.Clamp01(awareness / Max);
    }
}
