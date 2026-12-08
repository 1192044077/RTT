using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Inputs;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 右键下达移动指令的唯一入口。
    /// <para>
    /// 职责仅限"翻译"：把一次右键点击翻译成一条 <see cref="MoveCommand"/>，
    /// 交给当前选中英雄的 <see cref="CommandExecutor"/>。具体怎么走由指令与移动组件负责。
    /// </para>
    /// <para>
    /// 双击判定：两次右键间隔在时间窗内、落点足够近，且**作用于同一个英雄**，则本次为冲刺。
    /// 时间使用 unscaledTime，避免慢动作时手感被拖慢。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MoveCommandIssuer : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        [SerializeField]
        [Tooltip("选择器，用于取当前操控英雄，留空时在 Awake 中从场景查找一次。")]
        private HeroSelectionManager _selection;

        [Header("寻路吸附")]
        [SerializeField]
        [Min(0.1f)]
        [Tooltip("把点击点吸附到 NavMesh 的搜索半径（米）。调大可以容忍点击落在可走面边缘的缝隙里。")]
        private float _destinationSampleRadius = 0.5f;

        /// <summary>英雄与它的移动组件 / 执行器的绑定，Awake 时建立一次，避免在 Update 中 GetComponent。</summary>
        private struct Binding
        {
            public HeroUnit Hero;
            public HeroMotor Motor;
            public CommandExecutor Executor;
        }

        private Binding[] _bindings;
        private float _lastClickTime = float.NegativeInfinity;
        private Vector3 _lastClickPosition;

        // 上一次点击归属的英雄：没有它，切换角色后第一次右键会被上一次点击"带"成冲刺。
        private HeroId _lastClickHero;

        // 一次性告警开关：这几种失败在正常情况下每帧都会发生，不设标记会刷屏。
        private bool _warnedNoGroundHit;
        private bool _warnedNoNavMesh;
        private bool _warnedNoHero;

        private void Awake()
        {
            if (_input == null) _input = FindObjectOfType<PlayerInput>();
            if (_selection == null) _selection = FindObjectOfType<HeroSelectionManager>();

            if (_input == null || _selection == null)
            {
                Debug.LogError("[MoveCommandIssuer] 缺少 PlayerInput 或 HeroSelectionManager，组件已禁用。", this);
                enabled = false;
                return;
            }

            BuildBindings();
            ValidateBindings();
        }

        private void BuildBindings()
        {
            int count = _selection.Heroes.Count;
            _bindings = new Binding[count];

            for (int i = 0; i < count; i++)
            {
                HeroUnit hero = _selection.Heroes[i];
                _bindings[i] = new Binding
                {
                    Hero = hero,
                    Motor = hero != null ? hero.GetComponent<HeroMotor>() : null,
                    Executor = hero != null ? hero.GetComponent<CommandExecutor>() : null,
                };
            }
        }

        /// <summary>Awake 时把"英雄缺组件"这类致命配置问题一次性暴露出来，避免右键静默失效。</summary>
        private void ValidateBindings()
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                Binding binding = _bindings[i];

                if (binding.Hero == null)
                {
                    Debug.LogError($"[MoveCommandIssuer] 绑定[{i}] 的英雄为空。", this);
                    continue;
                }

                if (binding.Motor == null)
                {
                    Debug.LogError($"[MoveCommandIssuer] {binding.Hero.name} 缺少 HeroMotor，无法接收移动指令。", binding.Hero);
                }

                if (binding.Executor == null)
                {
                    Debug.LogError($"[MoveCommandIssuer] {binding.Hero.name} 缺少 CommandExecutor，无法接收指令。", binding.Hero);
                }
            }
        }

        private void Update()
        {
            // 瞄准态下右键是"取消瞄准"；指针刚被技能消费掉的那一帧也不能再下发移动，
            // 否则取消瞄准会顺手把英雄派出去。
            if (SkillTargetingState.IsActive || SkillTargetingState.IsPointerConsumedThisFrame) return;

            if (!_input.SecondaryPressed || !_input.HasPointerRay) return;

            // 只认 Ground 层：右键点到墙体或空气不产生指令。
            if (!Physics.Raycast(
                    _input.PointerRay,
                    out RaycastHit hit,
                    float.PositiveInfinity,
                    GameLayers.GroundClickMask,
                    QueryTriggerInteraction.Ignore))
            {
                LogWarningOnce(ref _warnedNoGroundHit,
                    "[MoveCommandIssuer] 右键射线没有命中任何 Ground 层碰撞体。请确认地面在 Ground 层且带 Collider（Plane 的 MeshCollider 被删掉就会这样）。");
                return;
            }

            int index = IndexOf(_selection.CurrentHero);
            if (index < 0)
            {
                LogWarningOnce(ref _warnedNoHero, "[MoveCommandIssuer] 当前没有选中英雄，无法下达移动指令。");
                return;
            }

            Binding binding = _bindings[index];
            if (binding.Executor == null || binding.Motor == null || binding.Hero.Config == null) return;

            // 把点击点吸附到 NavMesh，避免指令落在缝隙里。
            if (!NavMesh.SamplePosition(hit.point, out NavMeshHit navHit, _destinationSampleRadius, NavMesh.AllAreas))
            {
                LogWarningOnce(ref _warnedNoNavMesh,
                    $"[MoveCommandIssuer] 点击点 ({hit.point.x:F2}, {hit.point.z:F2}) 周围 {_destinationSampleRadius:F1}m 内没有 NavMesh。\n" +
                    "常见原因：① 尚未烘焙；② 草丛/障碍物的网格被烘焙成了不可走面，该处出现 NavMesh 空洞。\n" +
                    "排查：Scene 视图打开 NavMesh 显示（Navigation 面板或 NavMeshSurface 的 Show NavMesh），看该处是否为空洞。\n" +
                    "修复：给草丛物体加 NavMeshModifier 并勾选 Ignore From Build，然后重新 Bake。");
                return;
            }

            HeroConfigSO config = binding.Hero.Config;
            float now = Time.unscaledTime;
            float distanceSquared = (navHit.position - _lastClickPosition).sqrMagnitude;

            bool isDoubleClick = _lastClickHero == binding.Motor.Id
                                 && now - _lastClickTime <= config.DoubleClickWindow
                                 && distanceSquared <= config.DoubleClickMaxDistance * config.DoubleClickMaxDistance;

            _lastClickTime = now;
            _lastClickPosition = navHit.position;
            _lastClickHero = binding.Motor.Id;

            // 影子模式下这条指令只会入槽（英雄原地待命），按 Enter 才真正下发。
            ShadowModeManager.Submit(
                binding.Motor.Id,
                SkillType.None,
                GuardIds.None,
                new MoveCommand(binding.Motor, navHit.position, isDoubleClick),
                binding.Executor);
        }

        private int IndexOf(HeroUnit hero)
        {
            if (hero == null) return -1;

            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i].Hero == hero) return i;
            }
            return -1;
        }

        private static void LogWarningOnce(ref bool flag, string message)
        {
            if (flag) return;

            flag = true;
            Debug.LogWarning(message);
        }
    }
}
