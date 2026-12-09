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

    /// <summary>
    /// 主动技能类型。与 <see cref="HeroId"/> 组合即可唯一确定一份 <c>SkillConfigSO</c>。
    /// <para>
    /// 刻意保留 <see cref="None"/>：<c>CommandFailedEvent</c> 也要能描述移动这类非技能指令的失败，
    /// 若默认值落在 Assassinate 上，玩家点地面失败一次就会被提示成"暗杀失败"。
    /// </para>
    /// </summary>
    public enum SkillType : byte
    {
        /// <summary>非技能指令（移动等），仅用于事件中的"无技能"语义。</summary>
        None = 0,

        /// <summary>刃：近战静音暗杀，需靠近至交互半径。</summary>
        Assassinate = 1,

        /// <summary>刃：拖拽尸体，靠近草丛时藏尸。</summary>
        CarryCorpse = 2,

        /// <summary>鸦：在射程内指定落点投石，制造半径声响引诱守卫。</summary>
        ThrowStone = 3,

        /// <summary>鸦：中距离飞刀 / 吹箭击杀，需无遮挡直线视野。</summary>
        RangedKill = 4,
    }

    /// <summary>
    /// 指令下达或执行失败的原因。表现层据此弹提示文案，
    /// 逻辑层只负责给出原因、不关心怎么显示。
    /// </summary>
    public enum CommandFailReason : byte
    {
        /// <summary>未失败 / 未提供原因。</summary>
        None = 0,

        /// <summary>指针下没有可交互目标（没点中守卫、尸体或地面）。</summary>
        NoTarget = 1,

        /// <summary>目标类型与本技能不匹配（例如对活人用藏尸）。</summary>
        InvalidTarget = 2,

        /// <summary>目标已死亡 / 已被藏匿，不能再作为技能目标。</summary>
        TargetDead = 3,

        /// <summary>超出施法射程，且无法通过寻路靠近。</summary>
        OutOfRange = 4,

        /// <summary>技能仍在冷却中。</summary>
        OnCooldown = 5,

        /// <summary>技能要求直线视野，但射线被 Obstacle 阻挡且调整位置后仍无解。</summary>
        LineOfSightBlocked = 6,

        /// <summary>寻路失败，或射线没有落到可行走地面。</summary>
        PathNotFound = 7,

        /// <summary>英雄已阵亡或缺少必要的技能组件。</summary>
        HeroUnavailable = 8,

        /// <summary>
        /// 影子模式同步执行时该指令已失效（目标已死亡、离开射程或被遮挡），因此没有下发。
        /// 与 <see cref="TargetDead"/> 区分开：失效也可能是"走远了"，提示文案不一样。
        /// </summary>
        StaleCommand = 9,
    }

    /// <summary>
    /// 关卡目标阶段（规格 §5：阶段 1 消灭红衣目标 → 阶段 2 双人撤离）。
    /// <para>
    /// 刻意保留 <see cref="Finished"/>：阶段值本身就是"已结算"的唯一真值，
    /// 上层不必再额外维护一个 bool，避免两处状态写歪了互相打架。
    /// </para>
    /// </summary>
    public enum LevelObjectiveStage : byte
    {
        /// <summary>阶段 1：消灭红衣暗杀目标（撤离区尚未开启）。</summary>
        EliminateTarget = 0,

        /// <summary>阶段 2：目标已清除，双英雄需全部进入撤离区。</summary>
        ReachExtraction = 1,

        /// <summary>已结算（胜利或失败），不再接受阶段推进。</summary>
        Finished = 2,
    }

    /// <summary>关卡结算结果。UI 据此选择胜利 / 失败面板。</summary>
    public enum LevelResultType : byte
    {
        /// <summary>未结算 / 未提供结果。</summary>
        None = 0,

        /// <summary>胜利：目标已死且双英雄均已撤离。</summary>
        Victory = 1,

        /// <summary>失败：任意一名英雄被守卫击杀。</summary>
        Defeat = 2,
    }

    /// <summary>
    /// 技能枚举的固定数量。冷却表按 <c>(int)SkillType</c> 直接索引定长数组，
    /// 避免 Dictionary 查找与 GC；新增技能时同步加枚举值并把 Count 加一。
    /// </summary>
    public static class SkillTypes
    {
        /// <summary>枚举值个数（含 <see cref="SkillType.None"/>，其槽位不使用）。</summary>
        public const int Count = 5;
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
