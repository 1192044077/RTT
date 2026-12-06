using UnityEngine;

namespace RTT.Core.Perception
{
    /// <summary>
    /// 可被感知的目标准册。英雄在 OnEnable 时注册、OnDisable 时注销，感知组件遍历本表。
    /// <para>
    /// 为什么不用 <c>FindObjectsOfType</c>：那属于每次查询都扫全场景的昂贵调用，
    /// 且不能在 Update 里用。这里用定长数组 + 计数，遍历零分配、零查找。
    /// </para>
    /// <para>
    /// 容量按"同场景可被观测的目标数量"估算（本 Demo 只有 2 个英雄），
    /// 溢出会报一次错而不是静默丢弃——静默丢弃会让守卫"看不见人"却查不出原因。
    /// </para>
    /// </summary>
    public static class StealthTargetRegistry
    {
        /// <summary>最大注册目标数。超出时注册被拒绝并报错。</summary>
        public const int Capacity = 8;

        private static readonly IStealthTarget[] Targets = new IStealthTarget[Capacity];
        private static int _count;
        private static bool _overflowWarned;

        /// <summary>当前已注册目标数量。</summary>
        public static int Count => _count;

        /// <summary>按索引取目标；索引越界属于调用方 bug，直接抛出。</summary>
        public static IStealthTarget Get(int index) => Targets[index];

        /// <summary>注册目标。重复注册与 null 均被忽略。</summary>
        public static void Register(IStealthTarget target)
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
                Debug.LogError($"[StealthTargetRegistry] 已注册目标达到上限 {Capacity}，后续目标将被忽略。请上调 Capacity 或检查是否有残留注册。");
                return;
            }

            Targets[_count++] = target;
        }

        /// <summary>注销目标。未注册时静默忽略。</summary>
        public static void Unregister(IStealthTarget target)
        {
            if (target == null) return;

            for (int i = 0; i < _count; i++)
            {
                if (!ReferenceEquals(Targets[i], target)) continue;

                // 保持数组紧凑（数量极小，搬移成本可忽略），避免遍历时跳过空洞。
                for (int j = i; j < _count - 1; j++)
                {
                    Targets[j] = Targets[j + 1];
                }

                Targets[--_count] = null;
                return;
            }
        }

        /// <summary>清空名册（关卡重载 / 退出关卡时使用）。</summary>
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
