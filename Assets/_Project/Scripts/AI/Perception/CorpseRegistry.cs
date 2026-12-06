using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 尸体名册。结构与 <c>StealthTargetRegistry</c> 一致：定长数组 + 计数，
    /// 遍历零分配、零查找，不用 <c>FindObjectsOfType</c>。
    /// <para>
    /// 尸体只在死亡后注册（<c>CorpseInteractable.EnableCorpse</c>），
    /// 所以活着时的守卫不会出现在这张表里。
    /// </para>
    /// </summary>
    public static class CorpseRegistry
    {
        /// <summary>最大注册数量。超出时拒绝并报错，避免静默丢失导致"看不见尸体"却查不出原因。</summary>
        public const int Capacity = 8;

        private static readonly ICorpseTarget[] Targets = new ICorpseTarget[Capacity];
        private static int _count;
        private static bool _overflowWarned;

        public static int Count => _count;

        public static ICorpseTarget Get(int index) => Targets[index];

        public static void Register(ICorpseTarget target)
        {
            if (target == null) return;

            for (int i = 0; i < _count; i++)
            {
                if (ReferenceEquals(Targets[i], target)) return;
            }

            if (_count >= Capacity)
            {
                if (_overflowWarned) return;

                _overflowWarned = true;
                Debug.LogError($"[CorpseRegistry] 已注册尸体达到上限 {Capacity}，后续尸体将被忽略。请上调 Capacity。");
                return;
            }

            Targets[_count++] = target;
        }

        public static void Unregister(ICorpseTarget target)
        {
            if (target == null) return;

            for (int i = 0; i < _count; i++)
            {
                if (!ReferenceEquals(Targets[i], target)) continue;

                for (int j = i; j < _count - 1; j++)
                {
                    Targets[j] = Targets[j + 1];
                }

                Targets[--_count] = null;
                return;
            }
        }

        public static void Clear()
        {
            for (int i = 0; i < _count; i++) Targets[i] = null;
            _count = 0;
            _overflowWarned = false;
        }

        /// <summary>进入 Play 时清空残留：关闭 Domain Reload 时静态数组会跨 Play 存活。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Clear();
        }
    }
}
