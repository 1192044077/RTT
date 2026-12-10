using RTT.Core;
using RTT.Core.Events;
using RTT.Core.Perception;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 英雄的草丛隐身状态。
    /// <para>
    /// 判定链：Trigger 重叠计数 → <see cref="IsInBush"/>；再叠加姿态 → <see cref="IsHidden"/>。
    /// 唯一真值来源是 <see cref="HeroMotor.Stance"/>，本组件不另存姿态，避免两份状态漂移。
    /// </para>
    /// <para>
    /// 状态真实变化时广播 <see cref="HeroStealthChangedEvent"/>；销毁期静默复位，不投事件。
    /// </para>
    /// <para>
    /// 同时充当感知层的观察目标（<see cref="IStealthTarget"/>）：存活期间自动注册到
    /// <see cref="StealthTargetRegistry"/>，AI 不必认识 HeroUnit，也不必每帧 Find。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroUnit), typeof(HeroMotor), typeof(Rigidbody))]
    public sealed class HeroStealthState : MonoBehaviour, IStealthTarget
    {
        // 视线采样高度（米，相对脚底）：取胸口而非脚底，否则"蹲在半身掩体后"会被误判为完全暴露。
        private const float FocusHeight = 1f;
        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("移动组件（姿态来源），留空时从同物体获取。")]
        private HeroMotor _motor;

        private Rigidbody _body;
        private EventSubscription<StanceChangedEvent> _stanceSubscription;

        // 重叠计数而非 bool：两片草丛相邻时 Enter(B)→Exit(A) 的顺序若用 bool 会被误判成"离开"。
        private int _bushOverlapCount;
        private bool _isInBush;
        private bool _isHidden;

        /// <summary>是否处于草丛区域（与姿态无关）。</summary>
        public bool IsInBush => _isInBush;

        /// <summary>是否真正隐身：位于草丛内且蹲伏。</summary>
        public bool IsHidden => _isHidden;

        /// <summary>英雄标识。</summary>
        public HeroId Id => _hero != null ? _hero.Id : default;

        /// <summary>视线采样点：胸口高度。感知层用它做遮挡与夹角判定。</summary>
        public Vector3 FocusPosition => transform.position + Vector3.up * FocusHeight;

        /// <summary>是否蹲伏。姿态真值在 <see cref="HeroMotor"/>，这里只做转发。</summary>
        public bool IsCrouching => _motor != null && _motor.Stance == StanceType.Crouching;

        private void Awake()
        {
            // Trigger 事件要求参与碰撞的两方至少有一个 Rigidbody。
            // 自动补齐并强制 kinematic + 关重力：默认 Rigidbody 会把英雄往下拽，且与 NavMeshAgent 冲突。
            _body = GetComponent<Rigidbody>();
            _body.isKinematic = true;
            _body.useGravity = false;

            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_motor == null) _motor = GetComponent<HeroMotor>();

            if (_hero == null || _motor == null)
            {
                Debug.LogError("[HeroStealthState] 缺少 HeroUnit 或 HeroMotor，组件已禁用。", this);
                enabled = false;
                return;
            }

            if (GetComponentInChildren<Collider>() == null)
            {
                Debug.LogError("[HeroStealthState] 英雄身上没有 Collider，草丛 Trigger 永远不会触发。", this);
            }
        }

        private void OnEnable()
        {
            _stanceSubscription = EventBus.Subscribe<StanceChangedEvent>(OnStanceChanged);
            StealthTargetRegistry.Register(this);
        }

        private void OnDisable()
        {
            StealthTargetRegistry.Unregister(this);
            _stanceSubscription.Dispose();

            // 销毁期静默复位：不广播事件，避免投给同样正在销毁的监听者。
            _bushOverlapCount = 0;
            _isInBush = false;
            _isHidden = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer != GameLayers.Bush) return;

            _bushOverlapCount++;
            RefreshState();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.gameObject.layer != GameLayers.Bush) return;

            _bushOverlapCount = Mathf.Max(0, _bushOverlapCount - 1);
            RefreshState();
        }

        private void OnStanceChanged(StanceChangedEvent evt)
        {
            if (evt.Hero != _hero.Id) return;

            RefreshState();
        }

        /// <summary>唯一的状态计算出口：只有真实变化才广播。</summary>
        private void RefreshState()
        {
            bool inBush = _bushOverlapCount > 0;
            bool hidden = inBush && _motor.Stance == StanceType.Crouching;

            if (inBush == _isInBush && hidden == _isHidden) return;

            _isInBush = inBush;
            _isHidden = hidden;

            EventBus.Publish(new HeroStealthChangedEvent(_hero.Id, inBush, hidden));

            // 状态切换频率极低（进出草丛 / 按 C），不属于日志刷屏。
            GameLog.Verbose($"[Stealth] {_hero.Id}  IsInBush={inBush}  IsHidden={hidden}  （姿态 {_motor.Stance}）");
        }
    }
}
