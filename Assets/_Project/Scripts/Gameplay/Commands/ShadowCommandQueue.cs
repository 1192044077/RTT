using RTT.Core;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 影子模式的待命槽：每名英雄最多 1 条指令，新指令整体覆盖旧的。
    /// <para>
    /// 为什么单独成类而不是塞进 <see cref="ShadowModeManager"/>：这是纯数据结构（定长数组 + 计数），
    /// 没有 MonoBehaviour 依赖、不广播事件，可以脱离场景单独推演。
    /// </para>
    /// <para>
    /// 零 GC：槽位是按 <c>(int)HeroId</c> 索引的定长数组（<see cref="HeroIds.Count"/>），
    /// 覆盖时整体写入值类型 <see cref="Entry"/>，旧指令引用不会残留在任何列表里
    /// —— 这是"覆盖无残留"的结构性保证，而不是靠调用方记得清理。
    /// </para>
    /// </summary>
    public sealed class ShadowCommandQueue
    {
        /// <summary>一条待命指令：指令本体 + 事件需要的最小快照。</summary>
        public readonly struct Entry
        {
            public readonly ICommand Command;

            public readonly SkillType Skill;

            /// <summary>下达瞬间的目标坐标；单位目标执行时以指令内部引用为准重新取位。</summary>
            public readonly Vector3 TargetPosition;

            public readonly int TargetGuardId;

            public Entry(ICommand command, SkillType skill, Vector3 targetPosition, int targetGuardId)
            {
                Command = command;
                Skill = skill;
                TargetPosition = targetPosition;
                TargetGuardId = targetGuardId;
            }

            public bool HasCommand => Command != null;
        }

        private readonly Entry[] _slots = new Entry[HeroIds.Count];

        private int _count;

        /// <summary>已排队的英雄数量（0 – <see cref="HeroIds.Count"/>）。</summary>
        public int Count => _count;

        /// <summary>是否至少有一条待命指令。</summary>
        public bool HasAny => _count > 0;

        /// <summary>
        /// 写入（或覆盖）某英雄的待命槽。
        /// </summary>
        /// <param name="replaced">该英雄原本是否已有待命指令。</param>
        /// <returns>英雄标识越界时返回 false。</returns>
        public bool TrySet(HeroId hero, in Entry entry, out bool replaced)
        {
            replaced = false;

            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return false;

            replaced = _slots[index].HasCommand;
            if (!replaced) _count++;

            _slots[index] = entry;
            return true;
        }

        /// <summary>取出并清空某英雄的待命指令。</summary>
        public bool TryTake(HeroId hero, out Entry entry)
        {
            entry = default;

            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return false;

            entry = _slots[index];
            if (!entry.HasCommand) return false;

            _slots[index] = default;
            _count--;
            return true;
        }

        /// <summary>只读查看，不移除。</summary>
        public bool TryPeek(HeroId hero, out Entry entry)
        {
            entry = default;

            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return false;

            entry = _slots[index];
            return entry.HasCommand;
        }

        /// <summary>取消某英雄的待命指令。返回是否真的清掉了一条。</summary>
        public bool Clear(HeroId hero)
        {
            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return false;
            if (!_slots[index].HasCommand) return false;

            _slots[index] = default;
            _count--;
            return true;
        }

        /// <summary>清空整队（同步执行完毕 / 退出影子模式）。</summary>
        public void ClearAll()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = default;
            }

            _count = 0;
        }
    }
}
