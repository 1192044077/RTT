using System;

namespace RTT.Core.Events
{
    /// <summary>
    /// 订阅句柄。用 <see cref="Dispose"/> 代替手动 <see cref="EventBus.Unsubscribe{T}"/>，
    /// 避免忘记退订导致事件总线长期持有已销毁对象。
    /// <para>
    /// 推荐用法（MonoBehaviour）：
    /// <code>
    /// private EventSubscription&lt;StanceChangedEvent&gt; _stanceSub;   // 注意：不要加 readonly
    ///
    /// private void OnEnable()  => _stanceSub = EventBus.Subscribe&lt;StanceChangedEvent&gt;(OnStanceChanged);
    /// private void OnDisable() => _stanceSub.Dispose();
    /// </code>
    /// </para>
    /// <para>
    /// 约束与保证：
    /// 1. 结构体实现，不产生堆分配；但正因如此不要声明成 readonly 字段（Dispose 需要写回 _active）。
    /// 2. 重复订阅被拒绝时返回的句柄处于 inactive 状态，Dispose 不会误删已存在的那条订阅。
    /// 3. 即使句柄被意外复制，Dispose 也只是按委托相等移除自己的 handler，不会误删他人订阅。
    /// 4. Dispose 幂等，可安全重复调用。
    /// </para>
    /// </summary>
    public struct EventSubscription<T> : IDisposable where T : struct
    {
        private Action<T> _handler;
        private bool _active;

        internal EventSubscription(Action<T> handler, bool active)
        {
            _handler = handler;
            _active = active;
        }

        /// <summary>订阅当前是否有效（已成功订阅且尚未 Dispose）。</summary>
        public bool IsActive => _active;

        /// <summary>解除订阅。未生效或已解除时静默返回。</summary>
        public void Dispose()
        {
            if (!_active) return;

            _active = false;
            EventChannel<T>.Remove(_handler);
        }
    }
}
