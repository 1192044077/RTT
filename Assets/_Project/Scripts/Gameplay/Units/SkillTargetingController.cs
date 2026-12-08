using System;
using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Inputs;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 技能瞄准状态机，挂在英雄身上。只管"选目标"这件事：
    /// 按 Q / E 进入对应技能的瞄准态 → 每帧算出鼠标下的合法目标 → 左键确认 / 右键或 Esc 取消。
    /// <para>
    /// 不做什么：不创建指令、不执行技能、不管动画。确认目标后通过 <see cref="TargetConfirmed"/>
    /// 把 <see cref="SkillTargetContext"/> 交给指令层（Task 3 接入），避免这里长出 if/switch 技能大杂烩。
    /// </para>
    /// <para>
    /// 执行顺序设为 -50：必须晚于 <see cref="PlayerInput"/>（-100，输入采样）且早于
    /// <see cref="RTT.Gameplay.Commands.MoveCommandIssuer"/>（默认 0），这样右键"取消瞄准"
    /// 才会先于"下达移动"发生，移动方也就能看到本帧指针已被消费。
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class SkillTargetingController : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        [SerializeField]
        [Tooltip("选择器，用于判断自己是不是当前操控的英雄。")]
        private HeroSelectionManager _selection;

        [SerializeField]
        [Tooltip("技能冷却表，留空时在 Awake 中从同物体获取。")]
        private HeroSkillCooldowns _cooldowns;

        [Header("瞄准射线")]
        [SerializeField]
        [Min(1f)]
        [Tooltip("瞄准射线的最大长度，米。俯视角下鼠标常指向很远的地面，给足即可。")]
        private float _rayLength = 200f;

        private readonly SkillTargetResolver _resolver = new SkillTargetResolver();

        private HeroUnit _hero;
        private SkillType _activeSkill;
        private SkillTargetContext _currentTarget;
        private EventSubscription<HeroSwitchedEvent> _heroSwitchedSub;

        /// <summary>是否正在瞄准。</summary>
        public bool IsTargeting => _activeSkill != SkillType.None;

        /// <summary>正在瞄准的技能；未瞄准时为 <see cref="SkillType.None"/>。</summary>
        public SkillType ActiveSkill => _activeSkill;

        /// <summary>当前准星下的目标，每帧刷新。</summary>
        public SkillTargetContext CurrentTarget => _currentTarget;

        /// <summary>
        /// 玩家确认目标。Task 3 的技能指令在此接住并生成 ICommand。
        /// 目前没有订阅者，确认只会起冷却并打印日志。
        /// </summary>
        public event Action<SkillTargetContext> TargetConfirmed;

        private void Awake()
        {
            _hero = GetComponent<HeroUnit>();
            if (_input == null) _input = FindObjectOfType<PlayerInput>();
            if (_selection == null) _selection = FindObjectOfType<HeroSelectionManager>();
            if (_cooldowns == null) _cooldowns = GetComponent<HeroSkillCooldowns>();

            // 层掩码只能在 Awake 及之后解析（构造期调 NameToLayer 会抛 UnityException），
            // 必须先于下面的 HasValidMask 自检。
            _resolver.Initialize();

            string missing = null;
            if (_hero == null || _hero.Config == null) missing = "HeroUnit / HeroConfigSO";
            else if (_input == null) missing = "PlayerInput";
            else if (_selection == null) missing = "HeroSelectionManager";
            else if (_cooldowns == null) missing = "HeroSkillCooldowns";
            else if (!_resolver.HasValidMask) missing = "Ground / Enemy / Corpse / Bush 层配置";

            if (missing != null)
            {
                Debug.LogError($"[SkillTargeting] {name} 缺少 {missing}，组件已禁用。", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            _heroSwitchedSub = EventBus.Subscribe<HeroSwitchedEvent>(OnHeroSwitched);
        }

        private void OnDisable()
        {
            _heroSwitchedSub.Dispose();
            if (IsTargeting) StopTargeting(false, "组件禁用");
        }

        private void Update()
        {
            // 只有当前操控的英雄才能进入 / 维持瞄准态。
            if (_selection.CurrentHero != _hero)
            {
                if (IsTargeting) StopTargeting(false, "非当前操控英雄");
                return;
            }

            if (!IsTargeting)
            {
                HandleSkillKey();
                return;
            }

            UpdateHoverTarget();
            HandleCancelOrConfirm();
        }

        private void HandleSkillKey()
        {
            int slot = _input.SkillSlotPressed;
            if (slot < 0) return;

            if (!TryGetSlotSkill(slot, out SkillType skill))
            {
                PublishFailed(SkillType.None, CommandFailReason.HeroUnavailable);
                Debug.LogWarning($"[SkillTargeting] {_hero.Id} 没有配置第 {slot + 1} 个技能，请检查 HeroConfigSO 的技能列表。");
                return;
            }

            if (!_cooldowns.IsReady(skill))
            {
                PublishFailed(skill, CommandFailReason.OnCooldown);
                Debug.Log($"[SkillTargeting] {_hero.Id} 的 {skill} 仍在冷却（剩余 {_cooldowns.GetRemaining(skill):F1}s），无法进入瞄准。");
                return;
            }

            EnterTargeting(skill);
        }

        /// <summary>槽位 → 技能。映射来自英雄配置的技能列表顺序，代码里不写死"Q 就是暗杀"。</summary>
        private bool TryGetSlotSkill(int slot, out SkillType skill)
        {
            skill = SkillType.None;

            var skills = _hero.Config.Skills;
            if (slot < 0 || slot >= skills.Count) return false;

            SkillConfigSO config = skills[slot];
            if (config == null || !config.IsConfigured) return false;

            skill = config.Skill;
            return true;
        }

        private void EnterTargeting(SkillType skill)
        {
            // 已在瞄准别的技能：先规规矩矩退一次（会广播 false），表现层不必猜"是不是同一个"。
            if (IsTargeting) StopTargeting(false, "切换技能");

            _activeSkill = skill;
            _currentTarget = default;
            _resolver.Reset();
            SkillTargetingState.Enter();

            UpdateHoverTarget();
            EventBus.Publish(new SkillTargetingChangedEvent(_hero.Id, skill, true));
            Debug.Log($"[SkillTargeting] {_hero.Id} 进入 {skill} 瞄准态（左键确认 / 右键或 Esc 取消）。");
        }

        private void HandleCancelOrConfirm()
        {
            if (_input.CancelPressed || _input.SecondaryPressed)
            {
                StopTargeting(true, "玩家取消");
                return;
            }

            if (!_input.PrimaryPressed) return;

            if (!_currentTarget.IsValid)
            {
                PublishFailed(_activeSkill, CommandFailReason.NoTarget);
                return;
            }

            ConfirmTarget();
        }

        private void ConfirmTarget()
        {
            SkillType skill = _activeSkill;
            SkillTargetContext context = _currentTarget;

            // 确认即视为释放：本阶段还没有指令接管，"进入冷却"只能发生在这里，
            // 否则"冷却中按 Q 无法进入瞄准"这条验收根本没法复现。
            // Task 3 指令接管后，冷却起点搬进指令的 Execute，本行移除。
            _cooldowns.TryBeginCooldown(skill);

            StopTargeting(true, "确认目标");
            TargetConfirmed?.Invoke(context);

            Debug.Log($"[SkillTargeting] {_hero.Id} 确认 {skill} → {context.Kind}（{context.Position}）");
        }

        private void UpdateHoverTarget()
        {
            if (!_input.HasPointerRay ||
                !_resolver.TryResolve(_input.PointerRay, _rayLength, _hero.Id, _activeSkill, out SkillTargetContext target))
            {
                _currentTarget = default;
                return;
            }

            _currentTarget = target;
        }

        private void StopTargeting(bool consumePointer, string reason = null)
        {
            if (!IsTargeting) return;

            SkillType skill = _activeSkill;
            _activeSkill = SkillType.None;
            _currentTarget = default;
            _resolver.Reset();

            if (consumePointer) SkillTargetingState.ConsumePointerThisFrame();
            else SkillTargetingState.Exit();

            EventBus.Publish(new SkillTargetingChangedEvent(_hero.Id, skill, false));

            // SkillTargetingChangedEvent 尚无订阅者（表现层在后续任务接入），
            // 这里显式落一条日志，便于在 Console 里确认退出时机与原因。
            if (string.IsNullOrEmpty(reason))
                Debug.Log($"[SkillTargeting] {_hero.Id} 退出 {skill} 瞄准态。");
            else
                Debug.Log($"[SkillTargeting] {_hero.Id} 退出 {skill} 瞄准态（{reason}）。");
        }

        private void OnHeroSwitched(HeroSwitchedEvent evt)
        {
            if (evt.Current == _hero.Id || !IsTargeting) return;

            // 切换英雄造成的退出不消费鼠标键：玩家是按了 1 / 2 或点了另一个英雄，
            // 不该顺手把这一帧的右键 / 左键也吃掉。
            StopTargeting(false, "切换英雄");
        }

        private void PublishFailed(SkillType skill, CommandFailReason reason)
        {
            EventBus.Publish(new CommandFailedEvent(
                _hero.Id, skill, reason, _currentTarget.Position, _currentTarget.TargetGuardId));
        }

        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !IsTargeting || _cooldowns == null) return;

            SkillConfigSO config = _cooldowns.GetConfig(_activeSkill);
            if (config != null)
            {
                // 射程圈（青）：直接和 SO 里的 CastRange 对上，方便现场调参。
                Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.6f);
                Gizmos.DrawWireSphere(transform.position, config.CastRange);
            }

            if (!_currentTarget.IsValid) return;

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(_currentTarget.Position, 0.35f);
            Gizmos.DrawLine(transform.position, _currentTarget.Position);
        }
    }
}
