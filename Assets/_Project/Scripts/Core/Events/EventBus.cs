using System;
using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 轻量级同步事件总线。
    /// <para>
    /// 设计要点：
    /// 1. 每种事件类型对应一个独立的静态通道，发布时零字典查找、零接口分发、零装箱、零 GC。
    /// 2. 泛型约束 <c>where T : struct</c> 强制事件为结构体，从 API 层面杜绝装箱与堆分配。
    /// 3. 发布为同步调用，且遍历期间增删订阅者安全（委托不可变）。
    /// 4. 全局单总线、仅主线程访问——与 Unity 单线程模型一致，不提供跨线程保证。
    /// </para>
    /// <para>
    /// 推荐用法：<see cref="Subscribe{T}"/> 返回 <see cref="EventSubscription{T}"/> 句柄，
    /// 在 OnDisable / OnDestroy 里 Dispose。句柄是结构体、零分配，比手动退订更难漏。
    /// <code>
    /// private EventSubscription&lt;NoiseEvent&gt; _noiseSub;   // 不要加 readonly
    ///
    /// private void OnEnable()  => _noiseSub = EventBus.Subscribe&lt;NoiseEvent&gt;(OnNoise);
    /// private void OnDisable() => _noiseSub.Dispose();
    /// </code>
    /// </para>
    /// <para>
    /// 防泄漏网：
    /// - 编译期/运行期：句柄 Dispose 与 <see cref="Unsubscribe{T}"/> 双通道退订，均幂等。
    /// - 订阅期：重复订阅被拒绝并警告，避免无意识叠加。
    /// - 启动期：进入 Play 自动清空静态残留订阅（关闭 Domain Reload 时尤为重要）。
    /// - 开发期：Editor / Development Build 下发布会检测"宿主已销毁但未退订"并报错清除；
    ///   Release 构建该分支被完全剔除，发布热路径保持零额外开销（不做静默跳过，避免掩盖 bug）。
    /// </para>
    /// </summary>
    public static class EventBus
    {
        /// <summary>
        /// 订阅事件并返回订阅句柄。句柄为结构体，无堆分配。
        /// 若订阅被拒绝（handler 为空或重复订阅），返回的句柄处于 inactive 状态，Dispose 不会误删已有订阅。
        /// </summary>
        public static EventSubscription<T> Subscribe<T>(Action<T> handler) where T : struct
        {
            return EventChannel<T>.Add(handler)
                ? new EventSubscription<T>(handler, true)
                : default;
        }

        /// <summary>手动退订。未订阅时静默忽略，可安全重复调用。推荐改用句柄 Dispose。</summary>
        public static void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            EventChannel<T>.Remove(handler);
        }

        /// <summary>同步广播事件。无订阅者时直接返回。</summary>
        public static void Publish<T>(in T evt) where T : struct
        {
            EventChannel<T>.Raise(evt);
        }

        /// <summary>当前订阅者数量，仅用于调试与断言。</summary>
        public static int GetSubscriberCount<T>() where T : struct
        {
            return EventChannel<T>.HandlerCount;
        }

        /// <summary>清空所有类型的所有订阅者（关卡重载、退出关卡时使用）。</summary>
        public static void ClearAll()
        {
            EventChannelRegistry.ResetAll();
        }

        /// <summary>
        /// 进入 Play 时清空悬挂订阅：若关闭了 Domain Reload，静态字段会跨 Play 存活，
        /// 上一次运行残留的订阅会指向已销毁对象。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            EventChannelRegistry.ResetAll();
        }
    }
}
