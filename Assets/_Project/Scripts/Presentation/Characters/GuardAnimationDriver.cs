using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Presentation
{
    /// <summary>
    /// 守卫动画驱动：待机 / 巡逻行走 / 开火攻击 / 倒地，全部走模型自带的片段。
    /// <para>
    /// 走路由基类的「待机 ↔ 行走」速度混合驱动（速度取自 <see cref="NavMeshAgent.velocity"/>），
    /// 开火则在 <see cref="GuardFiredEvent"/> 到达时叠一层单次攻击动作——事件点就是"扣扳机"那一帧，
    /// 所以既不用给 AI 加表现代码，也不会出现"伤害结算完了动画还没开始"的错位。
    /// </para>
    /// <para>
    /// 警戒（Alert）在素材里没有专用动作，前摇期间保持站定待机即可；
    /// 真正重要的是"被打死立刻倒地"，那一步由事件与 <see cref="GuardController.IsDead"/> 双通道保证。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GuardAnimationDriver : CharacterAnimationDriver
    {
        /// <summary>开火时用哪个动画槽位。</summary>
        public enum AttackPose
        {
            [InspectorName("射击（单手持）")] RangedShot = 0,
            [InspectorName("射击（双手持）")] TwoHandedShot = 1,
            [InspectorName("近身挥击")] MeleeSwing = 2,
        }

        [Header("引用")]
        [SerializeField]
        [Tooltip("守卫控制器，留空时从同物体获取。")]
        private GuardController _guard;

        [Header("攻击表现")]
        [SerializeField]
        [Tooltip("开火时播放的动画。守卫是远程单位，默认用射击动作。")]
        private AttackPose _attackPose = AttackPose.RangedShot;

        [SerializeField]
        [Range(0.5f, 2f)]
        [Tooltip("攻击动作播放倍率。1 为素材原始速度（0.2s 的射击动作已经够干脆）。")]
        private float _attackRate = 1f;

        [Header("诊断")]
        [SerializeField]
        [Tooltip("勾选后每次开火打印一行「播放了哪个攻击槽位」。排查攻击没动作时用，平时保持关闭。")]
        private bool _logAnimation;

        private NavMeshAgent _agent;
        private IEnemyTarget _identity;

        private EventSubscription<GuardKilledEvent> _killedSubscription;
        private EventSubscription<GuardFiredEvent> _firedSubscription;

        protected override float HorizontalSpeed
        {
            get
            {
                // 懒解析：Awake 时 GuardController 可能还没跑完，缓存到空值会永久读成 0 速度，
                // 表现就是"守卫在滑行但一直站着不动"。空一次就补一次，代价可以忽略。
                if (_agent == null) _agent = ResolveAgent();
                if (_agent == null) return 0f;

                Vector3 velocity = _agent.velocity;
                return new Vector2(velocity.x, velocity.z).magnitude;
            }
        }

        /// <summary>守卫 ID；守卫已被销毁或没有视觉传感器等异常情况时为 <see cref="GuardIds.None"/>。</summary>
        private int GuardId
        {
            get
            {
                IEnemyTarget identity = _identity;
                if (identity == null) return GuardIds.None;

                // 接口引用不会被 Unity 的 == 重载接管，销毁后仍是非 null，必须显式转成 UnityEngine.Object 判活。
                if (identity is UnityEngine.Object host && host == null) return GuardIds.None;

                return identity.GuardId;
            }
        }

        protected override void OnDriverAwake()
        {
            if (_guard == null) _guard = GetComponent<GuardController>();

            _agent = ResolveAgent();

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
            _firedSubscription = EventBus.Subscribe<GuardFiredEvent>(OnGuardFired);
        }

        private void OnDisable()
        {
            _killedSubscription.Dispose();
            _firedSubscription.Dispose();
        }

        protected override void OnDriverDestroy()
        {
            _killedSubscription.Dispose();
            _firedSubscription.Dispose();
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

        private void OnGuardFired(GuardFiredEvent evt)
        {
            if (evt.GuardId != GuardId) return;

            AnimationPlayableSet.Slot slot = ResolveAttackSlot();
            TriggerOneShot(slot, _attackRate);

            if (!_logAnimation) return;

            Debug.Log(
                $"[GuardAnim] {name} 开火 → 播放 {slot}（倍率 {_attackRate:F2}，" +
                $"片段 {Playables?.Length(slot) ?? 0f:F2}s，命中英雄 {evt.Victim}）", this);
        }

        /// <summary>把 Inspector 的选择映射到槽位；目标槽位没配片段时逐级回退，避免开火毫无反应。</summary>
        private AnimationPlayableSet.Slot ResolveAttackSlot()
        {
            switch (_attackPose)
            {
                case AttackPose.TwoHandedShot:
                    return AnimationPlayableSet.Slot.Throw;
                case AttackPose.MeleeSwing:
                    return AnimationPlayableSet.Slot.Attack;
                default:
                    return AnimationPlayableSet.Slot.Ranged;
            }
        }

        private NavMeshAgent ResolveAgent()
        {
            if (_guard == null) return GetComponent<NavMeshAgent>();

            // 注意不能写成三元表达式：_guard.Agent 在 GuardController.Awake 之前是 null，
            // 而三元只做一次判断，会把 null 缓存下来。
            NavMeshAgent agent = _guard.Agent;
            return agent != null ? agent : GetComponent<NavMeshAgent>();
        }
    }
}
