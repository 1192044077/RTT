using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>当前操控英雄发生切换（左键选择 / 快捷键 1、2 / Tab 轮切）。</summary>
    public readonly struct HeroSwitchedEvent
    {
        /// <summary>切换前的英雄。</summary>
        public readonly HeroId Previous;

        /// <summary>切换后的英雄（当前操控对象）。</summary>
        public readonly HeroId Current;

        public HeroSwitchedEvent(HeroId previous, HeroId current)
        {
            Previous = previous;
            Current = current;
        }
    }

    /// <summary>英雄姿态切换（站立 / 蹲伏）。</summary>
    public readonly struct StanceChangedEvent
    {
        public readonly HeroId Hero;
        public readonly StanceType Previous;
        public readonly StanceType Current;

        public StanceChangedEvent(HeroId hero, StanceType previous, StanceType current)
        {
            Hero = hero;
            Previous = previous;
            Current = current;
        }

        /// <summary>切换后是否处于蹲伏，避免监听方重复写出比较逻辑。</summary>
        public bool IsCrouching => Current == StanceType.Crouching;
    }

    /// <summary>英雄抵达移动目标点（NavMeshAgent 停止或进入到达阈值）。</summary>
    public readonly struct HeroArrivedEvent
    {
        public readonly HeroId Hero;

        /// <summary>抵达时的世界坐标。</summary>
        public readonly Vector3 Position;

        public HeroArrivedEvent(HeroId hero, Vector3 position)
        {
            Hero = hero;
            Position = position;
        }
    }

    /// <summary>
    /// 隐身相关状态变化：进入/离开草丛，或"是否处于草丛隐藏态"发生变化。
    /// 表现层据此切换视觉效果，Phase 2 的视觉传感器据此做可见性判定。
    /// </summary>
    public readonly struct HeroStealthChangedEvent
    {
        public readonly HeroId Hero;

        /// <summary>是否处于草丛区域内（与姿态无关）。</summary>
        public readonly bool IsInBush;

        /// <summary>是否真正隐身：位于草丛内且处于蹲伏。</summary>
        public readonly bool IsHidden;

        public HeroStealthChangedEvent(HeroId hero, bool isInBush, bool isHidden)
        {
            Hero = hero;
            IsInBush = isInBush;
            IsHidden = isHidden;
        }
    }

    /// <summary>
    /// 英雄受伤但未死亡。HUD 生命值、受伤音效与镜头反馈都据此刷新。
    /// <para>
    /// 刻意与 <see cref="HeroKilledEvent"/> 分开：受伤是可恢复的（Phase 4 只有 2 点血，
    /// 挨一枪掉 1 点），表现层需要区分「掉血」与「阵亡」两套反馈。
    /// </para>
    /// </summary>
    public readonly struct HeroDamagedEvent
    {
        public readonly HeroId Hero;

        /// <summary>受伤瞬间的位置，用于受伤音效与镜头抖动锚点。</summary>
        public readonly Vector3 Position;

        /// <summary>扣除后的剩余生命值。</summary>
        public readonly int Current;

        /// <summary>生命值上限。</summary>
        public readonly int Max;

        /// <summary>开枪的守卫 ID；无明确凶手时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int AttackerGuardId;

        public HeroDamagedEvent(HeroId hero, Vector3 position, int current, int max, int attackerGuardId)
        {
            Hero = hero;
            Position = position;
            Current = current;
            Max = max;
            AttackerGuardId = attackerGuardId;
        }
    }

    /// <summary>
    /// 英雄被守卫击杀。关卡失败的触发点，同时也用于中断未完成的指令与影子队列。
    /// </summary>
    public readonly struct HeroKilledEvent
    {
        public readonly HeroId Hero;

        /// <summary>死亡位置。</summary>
        public readonly Vector3 Position;

        /// <summary>开枪的守卫 ID；无明确凶手时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int KillerGuardId;

        public HeroKilledEvent(HeroId hero, Vector3 position, int killerGuardId)
        {
            Hero = hero;
            Position = position;
            KillerGuardId = killerGuardId;
        }
    }
}
