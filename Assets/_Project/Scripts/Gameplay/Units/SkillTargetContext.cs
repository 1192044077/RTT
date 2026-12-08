using RTT.Core;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 技能瞄准可以落在什么上。顺序即优先级依据（见 <c>SkillTargetingController.PriorityOf</c> 的注释）。
    /// </summary>
    public enum SkillTargetKind : byte
    {
        /// <summary>没有命中任何合法目标。</summary>
        None = 0,

        /// <summary>地面点：投石落点等。</summary>
        Ground = 1,

        /// <summary>守卫：暗杀 / 飞刀的目标。</summary>
        Enemy = 2,

        /// <summary>尸体：藏尸 / 拖拽的目标。</summary>
        Corpse = 3,

        /// <summary>草丛：藏尸的落点。</summary>
        Bush = 4,
    }

    /// <summary>
    /// 一次瞄准的产物：确认目标后交给指令层的数据快照。
    /// <para>
    /// 结构体 + 只读字段：瞄准期间每帧重建也不产生堆分配。
    /// 携带 <see cref="TargetCollider"/> 是为了让指令能追踪"同一个实体"，
    /// 而不是记住一个会过期的坐标。
    /// </para>
    /// </summary>
    public readonly struct SkillTargetContext
    {
        public readonly HeroId Hero;

        public readonly SkillType Skill;

        public readonly SkillTargetKind Kind;

        /// <summary>命中点世界坐标；对单位目标是碰撞体上的命中点，执行时会重新取位。</summary>
        public readonly Vector3 Position;

        /// <summary>目标守卫 ID；非 Enemy 目标时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int TargetGuardId;

        /// <summary>命中的碰撞体；地面点也可能有（用于取法线 / 落点），无命中时为 null。</summary>
        public readonly Collider TargetCollider;

        public SkillTargetContext(
            HeroId hero,
            SkillType skill,
            SkillTargetKind kind,
            Vector3 position,
            int targetGuardId,
            Collider targetCollider)
        {
            Hero = hero;
            Skill = skill;
            Kind = kind;
            Position = position;
            TargetGuardId = targetGuardId;
            TargetCollider = targetCollider;
        }

        /// <summary>是否真的命中了一个合法目标。</summary>
        public bool IsValid => Kind != SkillTargetKind.None;

        /// <summary>是否针对具体单位（目前只有守卫）。</summary>
        public bool HasUnitTarget => TargetGuardId != GuardIds.None;
    }

    /// <summary>
    /// 瞄准态的全局占用标记。
    /// <para>
    /// 为什么需要它：瞄准时左键是"确认目标"、右键是"取消"，但左键同时被选人系统监听、
    /// 右键同时被移动指令监听。让这两个系统各自去组件里查"当前英雄有没有在瞄准"，
    /// 既多一次查组件，又会在"取消那一帧"漏判（取消已经把状态清掉，右键随后被当成移动）。
    /// 所以用两件事描述：
    /// 1. <see cref="IsActive"/>：现在是否有人处于瞄准态；
    /// 2. <see cref="IsPointerConsumedThisFrame"/>：这一帧的鼠标键已经被技能吃掉了。
    /// 后者按 <c>Time.frameCount</c> 自过期，不需要谁来手动复位。
    /// </para>
    /// </summary>
    public static class SkillTargetingState
    {
        /// <summary>当前是否有英雄处于瞄准态。</summary>
        public static bool IsActive { get; private set; }

        private static int _pointerConsumedFrame = -1;

        /// <summary>本帧的鼠标键是否已被瞄准态消费（确认 / 取消）。</summary>
        public static bool IsPointerConsumedThisFrame => _pointerConsumedFrame == Time.frameCount;

        /// <summary>进入瞄准态。</summary>
        public static void Enter()
        {
            IsActive = true;
        }

        /// <summary>退出瞄准态但不动鼠标键（例如切换英雄被动退出）。</summary>
        public static void Exit()
        {
            IsActive = false;
        }

        /// <summary>退出瞄准态，并声明本帧的鼠标键归技能所有。</summary>
        public static void ConsumePointerThisFrame()
        {
            IsActive = false;
            _pointerConsumedFrame = Time.frameCount;
        }

        /// <summary>进入 Play 时复位：关闭 Domain Reload 时静态字段会跨 Play 存活。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            IsActive = false;
            _pointerConsumedFrame = -1;
        }
    }
}
