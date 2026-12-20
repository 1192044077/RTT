using System.Collections.Generic;
using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// 左下角英雄与技能栏：两张英雄卡（选中高亮 / 姿态 / Q、E 技能槽与实时冷却）。
    /// <para>
    /// 纯事件驱动 + 少量只读轮询的分工：切人、姿态、冷却事件负责"立刻响应"，
    /// 每帧只向 <see cref="HeroSkillCooldowns"/> 要一次剩余秒数，保证冷却条与逻辑层零延迟对齐
    /// （事件是节流的，只发开始 / 结束两个时刻，光靠事件画不出中途进度）。
    /// </para>
    /// <para>
    /// 卡片不是 MonoBehaviour，而是 <see cref="HeroCardView"/> 这样的普通对象：
    /// 2 张卡 × 十来个控件如果都挂脚本，场景里会多出一堆只有空壳的组件，也更容易漏引用。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroSkillHud : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("英雄名单来源，留空时在 Awake 中从场景查找一次。")]
        private HeroSelectionManager _heroSelection;

        [Header("配色")]
        [SerializeField] private Color _cardColor = new Color(0.07f, 0.08f, 0.11f, 0.88f);
        [SerializeField] private Color _cardActiveColor = new Color(0.13f, 0.17f, 0.24f, 0.95f);
        [SerializeField] private Color _accentColor = new Color(0.45f, 0.85f, 1f, 1f);
        [SerializeField] private Color _textColor = new Color(0.92f, 0.94f, 0.97f, 1f);

        private Canvas _canvas;
        private UiSkillIcons _icons;
        private EventSubscription<SkillTargetingChangedEvent> _targetingSubscription;
        private HeroCardView[] _cards;
        private HeroSkillCooldowns[] _cooldowns;

        private EventSubscription<HeroSwitchedEvent> _switchedSubscription;
        private EventSubscription<StanceChangedEvent> _stanceSubscription;
        private EventSubscription<SkillCooldownUpdatedEvent> _cooldownSubscription;
        private EventSubscription<HeroDamagedEvent> _damagedSubscription;
        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            if (_heroSelection == null) _heroSelection = FindObjectOfType<HeroSelectionManager>();

            if (_heroSelection == null)
            {
                Debug.LogError("[HeroSkillHud] 未找到 HeroSelectionManager，HUD 已禁用。", this);
                enabled = false;
                return;
            }

            Build();
        }

        private void OnEnable()
        {
            _targetingSubscription = EventBus.Subscribe<SkillTargetingChangedEvent>(OnTargeting);
            _switchedSubscription = EventBus.Subscribe<HeroSwitchedEvent>(OnHeroSwitched);
            _stanceSubscription = EventBus.Subscribe<StanceChangedEvent>(OnStanceChanged);
            _cooldownSubscription = EventBus.Subscribe<SkillCooldownUpdatedEvent>(OnCooldownUpdated);
            _damagedSubscription = EventBus.Subscribe<HeroDamagedEvent>(OnHeroDamaged);
            _endedSubscription = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _targetingSubscription.Dispose();
            if (_cards != null)
                foreach (var card in _cards) card?.SetTargeting(SkillType.None);
            _switchedSubscription.Dispose();
            _stanceSubscription.Dispose();
            _cooldownSubscription.Dispose();
            _damagedSubscription.Dispose();
            _endedSubscription.Dispose();
        }

        private void Start()
        {
            // 兜底：若初始的 HeroSwitchedEvent 在订阅前就发完了（组件被运行时启用等情况），这里补一次。
            ApplySelection(_heroSelection.HasSelection ? _heroSelection.CurrentHeroId : default);
        }

        private void Update()
        {
            // Build() 失败（缺 HeroSelectionManager、UiKit 建 Canvas 异常等）时两张表都是空的，
            // 这里必须提前退出，否则每帧 NullReferenceException。
            if (_cards == null || _cooldowns == null) return;

            for (int i = 0; i < _cards.Length && i < _cooldowns.Length; i++)
            {
                if (_cards[i] == null) continue;
                _cards[i].Pulse(_accentColor);
                _cards[i].RefreshCooldowns(_cooldowns[i]);
            }
        }

        private void Build()
        {
            _canvas = UiKit.CreateCanvas("HeroSkillHud", 10);
            _icons = new UiSkillIcons();

            RectTransform container = UiKit.CreateNode("Cards", _canvas.transform);
            UiKit.Place(container, Vector2.zero, new Vector2(24f, 24f), new Vector2(640f, 152f));

            IReadOnlyList<HeroUnit> heroes = _heroSelection.Heroes;
            _cards = new HeroCardView[HeroIds.Count];
            _cooldowns = new HeroSkillCooldowns[HeroIds.Count];

            for (int i = 0; i < heroes.Count; i++)
            {
                HeroUnit hero = heroes[i];
                if (hero == null) continue;

                int index = (int)hero.Id;
                if (index < 0 || index >= _cards.Length) continue;

                var card = new HeroCardView(container, hero, _icons, _cardColor, _cardActiveColor, _textColor);
                UiKit.Place(card.Rect, Vector2.zero, new Vector2(index * 320f, 0f), new Vector2(304f, 152f));

                _cards[index] = card;

                // 组件引用在 Awake 里取一次即可（不在 Update 热路径里 GetComponent）。
                _cooldowns[index] = hero.GetComponent<HeroSkillCooldowns>();

                HeroMotor motor = hero.GetComponent<HeroMotor>();
                card.SetStance(motor != null ? motor.Stance : StanceType.Standing);
            }
        }

        private void ApplySelection(HeroId current)
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] != null) _cards[i].SetSelected(i == (int)current, _accentColor);
            }
        }

        private void OnHeroSwitched(HeroSwitchedEvent evt)
        {
            foreach (var card in _cards) card?.SetTargeting(SkillType.None);
            ApplySelection(evt.Current);
        }

        private void OnTargeting(SkillTargetingChangedEvent evt)
        {
            int index = (int)evt.Hero;
            if (_cards == null || index < 0 || index >= _cards.Length) return;
            _cards[index]?.SetTargeting(evt.IsTargeting ? evt.Skill : SkillType.None);
        }

        private void OnStanceChanged(StanceChangedEvent evt)
        {
            int index = (int)evt.Hero;
            if (index < 0 || index >= _cards.Length || _cards[index] == null) return;
            _cards[index].SetStance(evt.Current);
        }

        private void OnCooldownUpdated(SkillCooldownUpdatedEvent evt)
        {
            int index = (int)evt.Hero;
            if (index < 0 || index >= _cards.Length || _cards[index] == null) return;
            _cards[index].NotifyCooldown(evt.Skill, evt.Remaining, evt.Duration);
        }

        private void OnHeroDamaged(HeroDamagedEvent evt)
        {
            int index = (int)evt.Hero;
            if (index < 0 || index >= _cards.Length || _cards[index] == null) return;
            _cards[index].SetHealth(evt.Current, evt.Max);
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            foreach (var card in _cards) card?.SetTargeting(SkillType.None);
            // 结算后世界已冻结，HUD 留着只会跟弹窗抢视线。
            if (_canvas != null) _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            _targetingSubscription.Dispose();
            _icons?.Dispose();
            // OnDisable 已退订，这里再退一次作双保险（Dispose 幂等）：关组件与销毁组件两条路都不会留悬挂订阅。
            _switchedSubscription.Dispose();
            _stanceSubscription.Dispose();
            _cooldownSubscription.Dispose();
            _damagedSubscription.Dispose();
            _endedSubscription.Dispose();

            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
