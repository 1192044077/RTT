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
}
