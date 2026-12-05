using System;
using System.Collections.Generic;
using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 单一事件类型的静态订阅通道。
    /// 泛型静态字段由 JIT 按 T 各持一份，因此发布路径没有字典查找、没有接口分发、没有装箱。
    /// 仅允许主线程访问。
    /// </summary>
    /// <typeparam name="T">事件载荷类型，必须是结构体以避免堆分配。</typeparam>
    internal static class EventChannel<T> where T : struct
    {
        // 多播委托本身不可变：发布时先取局部引用再遍历，
        // 遍历过程中有人订阅/退订只会替换字段，不影响本次调用（天然可重入）。
        private static Action<T> _handlers;

        // 订阅数组快照：仅在订阅/退订（低频）时重建，发布热路径只做数组遍历，永不分配。
        // 由于是"订阅时"重建而非"发布时"惰性重建，Update 中的 Publish 不会被订阅动作带入 GC。
        private static Delegate[] _snapshot = Array.Empty<Delegate>();

        private static int _handlerCount;

        internal static int HandlerCount => _handlerCount;

        static EventChannel()
        {
            // 注册清理入口，供域重载（关闭 Domain Reload）后统一清空悬挂订阅。
            EventChannelRegistry.Register(Clear);
        }

        /// <summary>注册订阅；返回 false 表示被拒绝（handler 为空或重复订阅）。</summary>
        internal static bool Add(Action<T> handler)
        {
            if (handler == null)
            {
                Debug.LogWarning($"[EventBus] 订阅 {typeof(T).Name} 失败：handler 为 null。");
                return false;
            }

            if (Contains(handler))
            {
                Debug.LogWarning($"[EventBus] {typeof(T).Name} 已被重复订阅：{Describe(handler)}");
                return false;
            }

            _handlers += handler;
            _handlerCount++;
            RebuildSnapshot();
            return true;
        }

        internal static void Remove(Action<T> handler)
        {
            if (handler == null || _handlers == null) return;

            Delegate next = Delegate.Remove(_handlers, handler);
            if (ReferenceEquals(next, _handlers)) return; // 未订阅过：静默忽略，避免 OnDestroy 重复退订刷错误

            _handlers = next as Action<T>;
            if (_handlerCount > 0) _handlerCount--;
            RebuildSnapshot();
        }

        internal static void Raise(T evt)
        {
            if (_handlers == null) return;

            // 先取局部引用：即使循环内有人增删订阅（重建快照），本次遍历仍基于发布起始的订阅集合。
            Delegate[] snapshot = _snapshot;
            for (int i = 0; i < snapshot.Length; i++)
            {
                Action<T> handler = (Action<T>)snapshot[i];

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                // 开发期失效订阅检测：宿主对象已销毁但没 Dispose 句柄。
                // 报错并就地清除（不静默跳过——静默跳过会掩盖 bug 且对泄漏毫无帮助）。
                if (handler.Target is UnityEngine.Object owner && owner == null)
                {
                    Debug.LogError(
                        $"[EventBus] {typeof(T).Name} 检测到失效订阅：{Describe(handler)} 的宿主对象已销毁但未 Dispose 句柄。" +
                        "已自动清除该订阅。请在 OnDisable / OnDestroy 中调用 subscription.Dispose()。");
                    Remove(handler);
                    continue;
                }
#endif
                handler(evt);
            }
        }

        internal static void Clear()
        {
            _handlers = null;
            _handlerCount = 0;
            _snapshot = Array.Empty<Delegate>();
        }

        private static void RebuildSnapshot()
        {
            _snapshot = _handlers == null ? Array.Empty<Delegate>() : _handlers.GetInvocationList();
        }

        private static bool Contains(Action<T> handler)
        {
            if (_handlers == null) return false;

            Delegate[] list = _handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                // 必须走 Delegate.Equals 的"值比较"（target + method）。
                // 写成 list[i] == handler 时，因左侧静态类型是 System.Delegate（类而非委托类型），
                // 编译器会退化为 object 的引用比较，导致同方法的新委托实例被判定为不同，重复订阅漏检（CS0252）。
                if (list[i].Equals(handler)) return true;
            }
            return false;
        }

        private static string Describe(Action<T> handler)
        {
            Delegate d = handler;
            return d.Target == null ? d.Method.Name : $"{d.Target.GetType().Name}.{d.Method.Name}";
        }
    }

    /// <summary>
    /// 所有已使用的通道的清理注册表。
    /// 泛型静态状态无法被统一枚举，因此每个通道在首次使用时登记一个清理委托。
    /// </summary>
    internal static class EventChannelRegistry
    {
        private static readonly List<Action> Resetters = new List<Action>(16);

        internal static void Register(Action resetter)
        {
            if (resetter == null) return;
            if (Resetters.Contains(resetter)) return;
            Resetters.Add(resetter);
        }

        internal static void ResetAll()
        {
            for (int i = 0; i < Resetters.Count; i++)
            {
                Resetters[i]?.Invoke();
            }
        }
    }
}
