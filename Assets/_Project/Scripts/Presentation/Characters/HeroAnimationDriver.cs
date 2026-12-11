using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Presentation
{
    /// <summary>
    /// 英雄动画驱动：移动混合（站立/蹲伏/冲刺）、扛尸姿态、技能一次性动作、倒地。
    /// <para>
    /// 技能动作刻意挂 <see cref="CommandFinishedEvent"/> 而不是 <see cref="CommandStartedEvent"/>：
    /// 指令是"先走到目标再结算"的，下达瞬间播挥刀会出现"人还在跑就在砍"。
    /// 技能类型由 CommandStarted 记住、CommandFinished 兑现，因此不需要改 Core 事件签名。
    /// </para>
    /// <para>
    /// 扛尸与蹲伏是<b>状态</b>（每帧读组件真值），不是一次性动作，所以走 <see cref="BaseSlot"/> 而不是 TriggerOneShot。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroAnimationDriver : CharacterAnimationDriver
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("英雄标识组件，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("移动组件（提供姿态与冲刺），留空时从同物体获取。")]
        private HeroMotor _motor;

        [SerializeField]
        [Tooltip("搬运组件（扛尸姿态），留空时从同物体获取。")]
        private HeroCarryState _carry;

        [Header("蹲伏 / 搬运 步态")]
        [SerializeField]
        [Tooltip("蹲行步态。素材里的 crouch 是纯静态姿势（没有蹲行循环），完全靠它移动就是姿势滑行，" +
                 "所以靠这里的「叠入走路权重 + 程序化起伏」补出落脚感。")]
        private GaitBob _crouchGait = new GaitBob(0.38f, 0.03f, 2.2f);

        [SerializeField]
        [Tooltip("扛尸步态。holding-both 同样是静态姿势，扛着人时步伐更重，起伏与侧倾可以略大。")]
        private GaitBob _carryGait = new GaitBob(0.42f, 0.045f, 3f);

        private NavMeshAgent _agent;
        private HeroId _id;
        private SkillType _pendingSkill = SkillType.None;

        private EventSubscription<CommandStartedEvent> _startedSubscription;
        private EventSubscription<CommandFinishedEvent> _finishedSubscription;
        private EventSubscription<CommandFailedEvent> _failedSubscription;
        private EventSubscription<HeroKilledEvent> _killedSubscription;

        protected override float HorizontalSpeed
        {
            get
            {
                if (_agent == null) return 0f;

                // 用 agent 的真实速度而非"指令目标是否存在"：被墙挡住时速度趋近 0，动画也该停下。
                Vector3 velocity = _agent.velocity;
                return new Vector2(velocity.x, velocity.z).magnitude;
            }
        }

        protected override bool IsSprinting => _motor != null && _motor.IsSprinting;

        protected override AnimationPlayableSet.Slot BaseSlot
        {
            get
            {
                if (IsCarrying) return AnimationPlayableSet.Slot.Carry;
                if (IsCrouching) return AnimationPlayableSet.Slot.Crouch;
                return AnimationPlayableSet.Slot.Idle;
            }
        }

        private bool IsCarrying => _carry != null && _carry.IsCarrying;

        private bool IsCrouching => _motor != null && _motor.Stance == StanceType.Crouching;

        protected override void OnDriverAwake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_motor == null) _motor = GetComponent<HeroMotor>();
            if (_carry == null) _carry = GetComponent<HeroCarryState>();

            _agent = GetComponent<NavMeshAgent>();

            if (_hero != null)
            {
                _id = _hero.Id;
            }
            else
            {
                Debug.LogWarning($"[HeroAnimationDriver] {name} 缺少 HeroUnit，事件将无法归属到具体英雄。", this);
            }
        }

        private void OnEnable()
        {
            _startedSubscription = EventBus.Subscribe<CommandStartedEvent>(OnCommandStarted);
            _finishedSubscription = EventBus.Subscribe<CommandFinishedEvent>(OnCommandFinished);
            _failedSubscription = EventBus.Subscribe<CommandFailedEvent>(OnCommandFailed);
            _killedSubscription = EventBus.Subscribe<HeroKilledEvent>(OnHeroKilled);
        }

        private void OnDisable()
        {
            DisposeSubscriptions();
        }

        protected override void OnDriverDestroy()
        {
            DisposeSubscriptions();
        }

        private void DisposeSubscriptions()
        {
            // Dispose 幂等：OnDisable 与 OnDestroy 两条路都退一次，不会留悬挂订阅。
            _startedSubscription.Dispose();
            _finishedSubscription.Dispose();
            _failedSubscription.Dispose();
            _killedSubscription.Dispose();
        }

        /// <summary>
        /// 蹲伏 / 扛尸用「静态姿势 + 少量走路」的混合：素材里没有蹲行与扛行的循环，
        /// 纯静态姿势移动就是滑行，所以按 <see cref="GaitBob.WalkBlend"/> 把走路片段叠一点进去让腿动起来，
        /// 再由 <see cref="ApplyVisualOffset"/> 补落脚起伏。
        /// </summary>
        protected override void ApplyLocomotion()
        {
            if (Playables == null || Set == null) return;

            if (IsCarrying)
            {
                ApplyBlend(HorizontalSpeed, AnimationPlayableSet.Slot.Carry, AnimationPlayableSet.Slot.Walk, _carryGait.WalkBlend);
                return;
            }

            if (IsCrouching)
            {
                ApplyBlend(HorizontalSpeed, AnimationPlayableSet.Slot.Crouch, AnimationPlayableSet.Slot.Walk, _crouchGait.WalkBlend);
                return;
            }

            base.ApplyLocomotion();
        }

        /// <summary>蹲行 / 扛尸的程序化步态起伏（只改视觉根，逻辑根与 NavMeshAgent 不受影响）。</summary>
        protected override void ApplyVisualOffset(float deltaTime)
        {
            GaitBob gait = IsCarrying ? _carryGait : IsCrouching ? _crouchGait : null;
            if (gait == null) return;

            float cycleLength = Playables != null ? Playables.Length(AnimationPlayableSet.Slot.Walk) : 0f;

            gait.Evaluate(
                deltaTime, HorizontalSpeed, StrideOf(AnimationPlayableSet.Slot.Walk), cycleLength,
                out float bob, out float roll);

            if (bob > 0.0005f) OffsetVisualPosition(new Vector3(0f, bob, 0f));
            if (Mathf.Abs(roll) > 0.05f) OffsetVisualRoll(roll);
        }

        private void OnCommandStarted(CommandStartedEvent evt)
        {
            if (evt.Hero != _id) return;
            _pendingSkill = evt.Skill;
        }

        private void OnCommandFinished(CommandFinishedEvent evt)
        {
            if (evt.Hero != _id) return;

            SkillType skill = _pendingSkill;
            _pendingSkill = SkillType.None;

            if (!evt.IsSucceeded) return;

            PlaySkill(skill);
        }

        private void OnCommandFailed(CommandFailedEvent evt)
        {
            // 失败 / 未下达的指令不该留下"待播"的技能，否则下一次随便结束个移动指令就会挥刀。
            if (evt.Hero == _id) _pendingSkill = SkillType.None;
        }

        private void OnHeroKilled(HeroKilledEvent evt)
        {
            if (evt.Hero != _id) return;
            TriggerDeath();
        }

        private void PlaySkill(SkillType skill)
        {
            switch (skill)
            {
                case SkillType.Assassinate:
                    TriggerOneShot(AnimationPlayableSet.Slot.Attack);
                    break;

                case SkillType.ThrowStone:
                    TriggerOneShot(AnimationPlayableSet.Slot.Throw);
                    break;

                case SkillType.RangedKill:
                    TriggerOneShot(AnimationPlayableSet.Slot.Ranged);
                    break;

                // CarryCorpse / DropCorpse 是状态变化，由 IsCarrying 每帧驱动，不播一次性动作。
            }
        }
    }
}
