using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 守卫状态机。按 <see cref="GuardStateType"/> 的枚举值做数组索引存放状态实例，
    /// 切换就是一次索引查表，**不存在 switch-case**；新增状态只需在 Controller 里注册一行。
    /// <para>
    /// 职责边界：本类不关心"什么时候该切"（那由各状态的 Tick 返回值决定），
    /// 只负责执行切换、保证 Exit → Enter 顺序、并在切换后广播 <see cref="GuardStateChangedEvent"/>。
    /// </para>
    /// </summary>
    public sealed class GuardStateMachine
    {
        // 槽位数量由枚举最大值决定：GuardStateType.Dead = 3 → 4 个槽。
        private const int Capacity = (int)GuardStateType.Dead + 1;

        private readonly GuardController _owner;
        private readonly IGuardState[] _states = new IGuardState[Capacity];

        private IGuardState _current;
        private GuardStateType _currentType;
        private bool _active;

        public GuardStateMachine(GuardController owner)
        {
            _owner = owner;
        }

        /// <summary>当前状态类型。</summary>
        public GuardStateType CurrentType => _currentType;

        /// <summary>状态机是否已启动（Awake 后、OnEnable 前为 false）。</summary>
        public bool IsActive => _active;

        /// <summary>注册某个状态类型的实现。重复注册会被忽略。</summary>
        public void Register(GuardStateType type, IGuardState state)
        {
            if (state == null) return;

            if (_states[(int)type] != null)
            {
                Debug.LogWarning($"[GuardStateMachine] 状态 {type} 已注册，重复注册被忽略。", _owner);
                return;
            }

            _states[(int)type] = state;
        }

        /// <summary>启动状态机并进入初始状态（首次进入不广播切换事件，避免"从 X 切到 X"的噪声）。</summary>
        public void Enter(GuardStateType initialType)
        {
            _active = true;
            TransitionTo(initialType, publishEvent: false);
        }

        /// <summary>停止状态机并退出当前状态（组件禁用 / 销毁时调用）。幂等。</summary>
        public void Exit()
        {
            if (!_active) return;

            _current?.Exit(_owner);
            _current = null;
            _active = false;
        }

        /// <summary>
        /// 外部强制切换。死亡这类"不是状态自己返回"的流转走这里，
        /// 但仍复用同一条 Exit → Enter 路径与事件广播，行为与其他切换一致。
        /// </summary>
        public void ForceTransition(GuardStateType nextType)
        {
            if (!_active || nextType == _currentType) return;

            TransitionTo(nextType, publishEvent: true);
        }

        /// <summary>每帧推进当前状态；状态返回不同类型时才执行切换。</summary>
        public void Tick(float deltaTime)
        {
            if (!_active || _current == null) return;

            GuardStateType next = _current.Tick(_owner, deltaTime);
            if (next == _currentType) return;

            TransitionTo(next, publishEvent: true);
        }

        private void TransitionTo(GuardStateType nextType, bool publishEvent)
        {
            IGuardState nextState = _states[(int)nextType];

            if (nextState == null)
            {
                // 未注册的状态属于配置缺失：只报错不崩溃，保持原状态继续跑。
                Debug.LogError($"[GuardStateMachine] 状态 {nextType} 未注册，切换被忽略。请在 GuardController 里补注册。", _owner);
                return;
            }

            GuardStateType previousType = _currentType;

            _current?.Exit(_owner);

            _current = nextState;
            _currentType = nextType;
            _current.Enter(_owner);

            if (!publishEvent) return;

            EventBus.Publish(new GuardStateChangedEvent(_owner.GuardId, previousType, nextType));
        }
    }
}
