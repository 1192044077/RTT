using RTT.Data;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 角色动画驱动基类：把"逻辑层的速度 / 姿态 / 事件"翻译成动画图的权重与播放速度。
    /// <para>
    /// 三条自保规则：①<b>不碰逻辑</b>——只读 <c>HorizontalSpeed</c>，绝不改 agent 与朝向真值；
    /// ②<b>不碰状态机</b>——没有 AnimatorController，也就没地方写 StateMachineBehaviour；
    /// ③<b>不每帧分配</b>——权重数组与 Playable 句柄都在 Build 时建好。
    /// </para>
    /// <para>子类只实现 <see cref="HorizontalSpeed"/> 与（可选）<see cref="BaseSlot"/> / <see cref="IsSprinting"/>，
    /// 再在 <see cref="OnDriverAwake"/> 里订阅事件即可。</para>
    /// </summary>
    public abstract class CharacterAnimationDriver : MonoBehaviour
    {
        // 位移小于这个值就当"没动"：NavMeshAgent 停下后速度会有一小段残余抖动。
        private const float MinMoveSpeed = 0.08f;
        private const float MinSpeedScale = 0.55f;
        private const float MaxSpeedScale = 1.9f;

        [Header("素材")]
        [SerializeField]
        protected CharacterAnimationSetSO _set;

        [SerializeField, Tooltip("角色模型根节点（挂 Animator 的那一层）。留空时用本物体。")]
        protected Transform _visual;

        [SerializeField, Tooltip("模型的朝向校正（度）。模型背对移动方向时填 180。")]
        private float _visualYawOffset;

        [Header("视觉根同步")]
        [SerializeField]
        [Tooltip("模型脚底与逻辑根的高度差。模型陷进地面就填正数，悬空就填负数。")]
        private float _groundOffset;

        [SerializeField, Tooltip("视觉位置跟随逻辑根所需的平滑时间（秒）。0 表示硬跟随。")]
        private float _followSmoothTime = 0.05f;

        [SerializeField]
        [Tooltip("视觉朝向追上逻辑朝向的速度（度/秒）。")]
        private float _yawDegreesPerSecond = 720f;

        [Header("混合")]
        [SerializeField]
        [Tooltip("动画权重每秒推进量。12 ≈ 0.08 秒完成一次动作切换。")]
        private float _weightFadeSpeed = 12f;

        private readonly CharacterVisualSync _visualSync = new CharacterVisualSync();

        private Animator _animator;

        private AnimationPlayableSet.Slot _oneShotSlot;
        private float _oneShotRate = 1f;
        private bool _oneShotActive;
        private bool _dead;

        /// <summary>动画图。建立失败时 <see cref="AnimationPlayableSet.IsValid"/> 为 false。</summary>
        protected AnimationPlayableSet Playables { get; private set; }

        /// <summary>本驱动的动画配置资产。</summary>
        protected CharacterAnimationSetSO Set => _set;

        /// <summary>是否已经进入死亡状态（此后不再接受任何动作请求）。</summary>
        public bool IsDead => _dead;

        /// <summary>逻辑层的实际水平速度（m/s），由子类从 NavMeshAgent 读。</summary>
        protected abstract float HorizontalSpeed { get; }

        /// <summary>静止时占主导的槽位；默认待机。</summary>
        protected virtual AnimationPlayableSet.Slot BaseSlot => AnimationPlayableSet.Slot.Idle;

        /// <summary>是否处于冲刺。</summary>
        protected virtual bool IsSprinting => false;

        // 刻意不让子类覆写 Awake：多渠道订阅必须在动画图建好之后，统一收在 OnDriverAwake。
        private void Awake()
        {
            BuildPlayables();
            OnDriverAwake();
        }

        /// <summary>子类初始化钩子（取组件、订阅事件）。此时 <see cref="Playables"/> 已就绪。</summary>
        protected virtual void OnDriverAwake() { }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            TickAnimation(deltaTime);

            _visualSync.Apply(
                transform, _visual, _groundOffset, _followSmoothTime,
                _visualYawOffset, _yawDegreesPerSecond, deltaTime);
        }

        private void OnDestroy()
        {
            // 子类不能自己写 OnDestroy（会盖掉这里），统一走 OnDriverDestroy 钩子。
            OnDriverDestroy();
            Playables?.Dispose();
        }

        /// <summary>子类销毁钩子（退订事件）。基类随后会销毁动画图。</summary>
        protected virtual void OnDriverDestroy() { }

        /// <summary>播放一次技能动作（播放完自动回到移动状态）。</summary>
        protected void TriggerOneShot(AnimationPlayableSet.Slot slot, float rate = 1f)
        {
            if (_dead || Playables == null || !Playables.IsValid) return;
            if (!Playables.HasClip(slot)) return;

            _oneShotSlot = slot;
            _oneShotRate = Mathf.Max(0.05f, rate);
            _oneShotActive = true;
            Playables.Restart(slot);
        }

        /// <summary>播放倒地并定格在最后一帧；之后不再接受任何动作。</summary>
        protected void TriggerDeath()
        {
            if (_dead) return;

            _dead = true;
            _oneShotActive = false;

            if (Playables == null || !Playables.IsValid) return;

            Playables.Restart(AnimationPlayableSet.Slot.Die);
            Playables.SetTarget(AnimationPlayableSet.Slot.Die, 1f);
            Playables.Apply(0.0001f, 100f);
        }

        private void BuildPlayables()
        {
            Playables = new AnimationPlayableSet();

            Transform root = _visual != null ? _visual : transform;

            // 记下模型自身的轴向修正（有些 FBX 根节点带 -90° X 的 Z-up→Y-up 转换），
            // 之后只叠加 Y 轴朝向，不能把整段旋转覆盖掉，否则模型会躺倒。
            _visualSync.Begin(root);

            _animator = root.GetComponent<Animator>();
            if (_animator == null) _animator = root.gameObject.AddComponent<Animator>();

            // 位移由 NavMeshAgent 负责，动画绝不能自带根位移，否则会和寻路打架（表现就是角色飘走）。
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            if (!Playables.Build(_animator, _set))
            {
                Debug.LogWarning(
                    $"[{GetType().Name}] {name} 的动画配置缺失或未绑定（需要 idle 与 die 至少两个片段），动画已停用。", this);
            }
        }

        private void TickAnimation(float deltaTime)
        {
            if (Playables == null || !Playables.IsValid) return;

            Playables.ClearTargets();

            // 循环动作每帧手动推进（导入的 take 默认不循环，交给图播会停在最后一帧）。
            Playables.AdvanceLooping(deltaTime);

            if (_dead)
            {
                // 死亡：推进到片尾后 Advance 会把时间钉在最后一帧，形成"倒地不起"的定格。
                Playables.SetTarget(AnimationPlayableSet.Slot.Die, 1f);
                Playables.Advance(AnimationPlayableSet.Slot.Die, deltaTime, 1f);
                Playables.Apply(deltaTime, _weightFadeSpeed);
                return;
            }

            if (_oneShotActive)
            {
                Playables.SetTarget(_oneShotSlot, 1f);

                if (!Playables.Advance(_oneShotSlot, deltaTime, _oneShotRate))
                {
                    Playables.Apply(deltaTime, _weightFadeSpeed);
                    return;
                }

                _oneShotActive = false;
            }

            ApplyLocomotion();
            Playables.Apply(deltaTime, _weightFadeSpeed);
        }

        /// <summary>移动状态混合：静止用 <see cref="BaseSlot"/>，移动用 Walk / Sprint，按速度比例交叉淡入。</summary>
        protected virtual void ApplyLocomotion()
        {
            if (Playables == null || _set == null) return;

            float speed = HorizontalSpeed;
            AnimationPlayableSet.Slot moveSlot = IsSprinting
                ? AnimationPlayableSet.Slot.Sprint
                : AnimationPlayableSet.Slot.Walk;

            ApplyBlend(speed, BaseSlot, moveSlot);
        }

        /// <summary>
        /// 在两个槽位之间按"当前速度 / 步幅速度"做交叉淡入，并给移动槽设播放速度。
        /// <paramref name="baseSlot"/> 与 <paramref name="moveSlot"/> 相同表示"一个动作扛下所有"（蹲伏 / 扛尸）。
        /// </summary>
        protected void ApplyBlend(float speed, AnimationPlayableSet.Slot baseSlot, AnimationPlayableSet.Slot moveSlot)
        {
            float stride = StrideOf(moveSlot);

            if (baseSlot == moveSlot)
            {
                Playables.SetTarget(baseSlot, 1f);
                Playables.SetSpeed(baseSlot, SpeedScale(speed, stride));
                return;
            }

            // 走起来 60% 步幅就算"完全在走"，避免起步时两个动作各占一半显得发飘。
            float blend = stride <= 0f ? 0f : Mathf.Clamp01(speed / (stride * 0.6f));

            Playables.SetTarget(baseSlot, 1f - blend);
            Playables.SetTarget(moveSlot, blend);
            Playables.SetSpeed(baseSlot, 1f);
            Playables.SetSpeed(moveSlot, SpeedScale(speed, stride));
        }

        /// <summary>槽位对应的步幅速度（来自配置资产）。</summary>
        protected float StrideOf(AnimationPlayableSet.Slot slot)
        {
            if (_set == null) return 0f;

            switch (slot)
            {
                case AnimationPlayableSet.Slot.Walk: return _set.WalkStrideSpeed;
                case AnimationPlayableSet.Slot.Sprint: return _set.SprintStrideSpeed;
                case AnimationPlayableSet.Slot.Crouch: return _set.CrouchStrideSpeed;
                case AnimationPlayableSet.Slot.Carry: return _set.WalkStrideSpeed;
                default: return 0f;
            }
        }

        /// <summary>播放速度倍数 = 实际速度 / 步幅速度，夹在 0.55~1.9 之间防止极端值把动作抽帧。</summary>
        protected static float SpeedScale(float speed, float stride)
        {
            if (stride <= 0.01f || speed <= MinMoveSpeed) return 1f;
            return Mathf.Clamp(speed / stride, MinSpeedScale, MaxSpeedScale);
        }
    }
}
