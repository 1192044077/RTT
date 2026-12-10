using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 英雄生命值（Phase 4：上限 2 点，守卫一枪扣 1 点）。
    /// <para>
    /// 伤害来源走事件而不是接口调用：AI 只广播 <see cref="GuardFiredEvent"/>，
    /// 本组件按 <see cref="HeroId"/> 认领自己那份，AI 因此不需要认识任何生命值实现。
    /// </para>
    /// <para>
    /// 受伤后有 0.8s 无敌帧：两名守卫同帧各开一枪时不会把满血英雄直接秒掉，
    /// 也给玩家留出撤退窗口。计时用 <c>Time.time</c>（游戏时间），与玩法节奏一致。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroUnit))]
    public sealed class HeroHealth : MonoBehaviour
    {
        private const float InvulnerableSeconds = 0.8f;

        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        private int _max;
        private int _current;
        private float _invulnerableUntil;
        private EventSubscription<GuardFiredEvent> _firedSubscription;

        /// <summary>所属英雄。</summary>
        public HeroId Id => _hero != null ? _hero.Id : default;

        /// <summary>当前生命值；0 表示已阵亡。</summary>
        public int Current => _current;

        /// <summary>生命值上限。</summary>
        public int Max => _max;

        /// <summary>是否已阵亡。阵亡后不再接受伤害。</summary>
        public bool IsDead => _current <= 0;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();

            if (_hero == null || _hero.Config == null)
            {
                Debug.LogError("[HeroHealth] 未绑定 HeroUnit / HeroConfigSO，生命值系统已禁用。", this);
                enabled = false;
                return;
            }

            _max = _hero.Config.MaxHealth;
            _current = _max;
        }

        private void OnEnable()
        {
            _firedSubscription = EventBus.Subscribe<GuardFiredEvent>(OnGuardFired);
        }

        private void OnDisable()
        {
            _firedSubscription.Dispose();
        }

        private void OnGuardFired(GuardFiredEvent evt)
        {
            if (evt.Victim != Id) return;
            ApplyDamage(1, evt.GuardId);
        }

        /// <summary>
        /// 扣血。返回 true 表示本次伤害致死。
        /// </summary>
        /// <param name="amount">伤害点数。</param>
        /// <param name="attackerGuardId">凶手守卫 ID，无明确来源时传 <see cref="GuardIds.None"/>。</param>
        public bool ApplyDamage(int amount, int attackerGuardId)
        {
            if (IsDead || amount <= 0) return false;

            // 无敌帧内静默吞掉：不广播受伤，避免 HUD 与音效在 0.8s 内连刷两次。
            if (Time.time < _invulnerableUntil) return false;

            _current = Mathf.Max(0, _current - amount);
            _invulnerableUntil = Time.time + InvulnerableSeconds;

            EventBus.Publish(new HeroDamagedEvent(Id, transform.position, _current, _max, attackerGuardId));

            if (_current > 0) return false;

            EventBus.Publish(new HeroKilledEvent(Id, transform.position, attackerGuardId));
            return true;
        }
    }
}
