using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Presentation
{
    /// <summary>
    /// 守卫动画驱动：待机 / 巡逻行走 / 倒地。
    /// <para>
    /// 守卫没有蹲伏与技能，所以只用基类的"待机 ↔ 行走"混合；警戒（Alert）在素材里没有专用动作，
    /// 保持站定待机即可——真正重要的是"被打死立刻倒地"，那一步由 <see cref="GuardKilledEvent"/> 与
    /// <see cref="GuardController.IsDead"/> 双通道保证：事件负责同帧响应，轮询负责 ID 没分配上时的兜底。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GuardAnimationDriver : CharacterAnimationDriver
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("守卫控制器，留空时从同物体获取。")]
        private GuardController _guard;

        private NavMeshAgent _agent;
        private IEnemyTarget _identity;

        private EventSubscription<GuardKilledEvent> _killedSubscription;

        protected override float HorizontalSpeed
        {
            get
            {
                if (_agent == null) return 0f;

                Vector3 velocity = _agent.velocity;
                return new Vector2(velocity.x, velocity.z).magnitude;
            }
        }

        /// <summary>守卫 ID；没有视觉传感器等异常情况时为 <see cref="GuardIds.None"/>。</summary>
        private int GuardId => _identity is Object identity && identity != null ? _identity.GuardId : GuardIds.None;

        protected override void OnDriverAwake()
        {
            if (_guard == null) _guard = GetComponent<GuardController>();

            // 直接取 agent：GuardController.Agent 是公开只读属性，但销毁后可能为空，这里缓存一份省得每帧判空。
            _agent = _guard != null ? _guard.Agent : GetComponent<NavMeshAgent>();

            // GuardController 实现 IAssassinTarget（继承 IEnemyTarget），只面向 Core 接口取 ID，不碰 AI 细节。
            _identity = GetComponentInParent<IEnemyTarget>();

            if (_guard == null)
            {
                Debug.LogWarning($"[GuardAnimationDriver] {name} 缺少 GuardController，倒地判定只剩事件通道。", this);
            }
        }

        private void OnEnable()
        {
            _killedSubscription = EventBus.Subscribe<GuardKilledEvent>(OnGuardKilled);
        }

        private void OnDisable()
        {
            _killedSubscription.Dispose();
        }

        protected override void OnDriverDestroy()
        {
            _killedSubscription.Dispose();
        }

        protected override void ApplyLocomotion()
        {
            // 兜底通道：GuardId 没分配上时事件匹配不上，但 IsDead 一定是真的。
            if (_guard != null && _guard.IsDead)
            {
                TriggerDeath();
                return;
            }

            base.ApplyLocomotion();
        }

        private void OnGuardKilled(GuardKilledEvent evt)
        {
            if (evt.GuardId == GuardId) TriggerDeath();
        }
    }
}
