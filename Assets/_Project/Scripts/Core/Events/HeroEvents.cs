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
}
