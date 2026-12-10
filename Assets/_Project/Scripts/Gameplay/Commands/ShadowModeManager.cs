using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Inputs;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 影子模式：让玩家先"排好剧本"再一键同步执行。
    /// <para>
    /// 职责边界：开关（Shift）、时间缩放、待命队列、同步执行（Enter）、取消（Esc）。
    /// 它不创建任何指令——指令仍由 <see cref="MoveCommandIssuer"/> 与
    /// <see cref="RTT.Gameplay.Units.SkillTargetingController"/> 产出，只是把"交给执行器"这一步换成
    /// <see cref="Submit"/>：未开启时原样下发，开启时入槽待命。这样以后新增第三种指令来源也不必再改模式判断。
    /// </para>
    /// <para>
    /// 时间缩放：进入时写 <c>Time.timeScale</c>（来自 <see cref="ShadowModeConfigSO"/>），退出恢复 1。
    /// 只有本类写这份全局状态，表现层只读事件里的值，避免两处互相覆盖。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShadowModeManager : MonoBehaviour
    {
        [Header("配置")]
        [SerializeField]
        [Tooltip("影子模式参数（时间缩放）。必填。")]
        private ShadowModeConfigSO _config;

        [Header("引用")]
        [SerializeField]
        [Tooltip("选择器，用于取当前操控英雄（Esc 取消用）。留空时在 Awake 中从场景查找一次。")]
        private HeroSelectionManager _selection;

        [SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        private readonly ShadowCommandQueue _queue = new ShadowCommandQueue();
        private readonly ShadowHeroRoster _roster = new ShadowHeroRoster();

        private EventSubscription<GuardStateChangedEvent> _guardStateSub;

        private bool _isActive;

        /// <summary>当前场景的影子模式管理器；没有挂载时为 null（此时 <see cref="Submit"/> 退化为直接下发）。</summary>
        public static ShadowModeManager Instance { get; private set; }

        /// <summary>影子模式是否开启。</summary>
        public bool IsActive => _isActive;

        /// <summary>已排队的英雄数量，供 UI / 调试查询。</summary>
        public int QueuedCount => _queue.Count;

        private void Awake()
        {
            Instance = this;

            if (_input == null) _input = FindObjectOfType<PlayerInput>();
            if (_selection == null) _selection = FindObjectOfType<HeroSelectionManager>();

            string missing = null;
            if (_config == null) missing = "ShadowModeConfigSO";
            else if (_input == null) missing = "PlayerInput";
            else if (_selection == null) missing = "HeroSelectionManager";

            if (missing != null)
            {
                Debug.LogError($"[ShadowMode] 缺少 {missing}，组件已禁用（指令将直接下发，影子模式不可用）。", this);
                enabled = false;
            }
        }

        private void Start()
        {
            _roster.Build(_selection);
        }

        private void OnEnable()
        {
            // 规划期被发现的"安全阀"（SYSTEM_SPEC 4.3-4）。用事件而不是每帧轮询守卫：
            // Alert 是一次性的状态跃迁，事件驱动天然只在那一刻触发一次。
            _guardStateSub = EventBus.Subscribe<GuardStateChangedEvent>(OnGuardStateChanged);
        }

        private void OnDisable()
        {
            _guardStateSub.Dispose();

            // 组件被禁用 / 场景卸载时静默收尾：恢复时间缩放、丢弃待命指令。
            // 这里刻意不广播事件——销毁过程中把事件投给同样在销毁的监听者会引发连锁报错。
            _queue.ClearAll();
            _isActive = false;
            Time.timeScale = 1f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_input == null) return;

            HandleToggle();
            HandleSync();
            HandleCancel();
        }

        /// <summary>
        /// 指令下达的唯一收口点：影子模式关闭时原样交给执行器，开启时入槽待命。
        /// 两个下达点（右键移动、技能确认）都只调这里，不再各自判断模式。
        /// </summary>
        /// <returns>true 表示已受理（已下发或已入槽）。</returns>
        public static bool Submit(
            HeroId hero,
            SkillType skill,
            int targetGuardId,
            ICommand command,
            CommandExecutor executor)
        {
            ShadowModeManager manager = Instance;

            if (manager == null || !manager._isActive)
            {
                return executor != null && executor.TryIssue(command);
            }

            return manager.TryQueue(hero, skill, targetGuardId, command);
        }

        private void HandleToggle()
        {
            if (!_input.ToggleShadowPressed) return;

            SetActive(!_isActive);
        }

        private void HandleSync()
        {
            if (!_input.ConfirmPressed) return;

            // 瞄准态里的确认是左键；Enter 半途同步会让玩家在"还没确认目标"时就把整队派出去。
            if (SkillTargetingState.IsActive) return;

            if (!_isActive) return;

            SyncExecute();
        }

        private void HandleCancel()
        {
            if (!_input.CancelPressed) return;

            // Esc 优先给瞄准态：那一帧指针已被技能消费，不能再顺手清掉待命指令。
            if (SkillTargetingState.IsActive || SkillTargetingState.IsPointerConsumedThisFrame) return;

            if (_selection == null || !_selection.HasSelection) return;

            HeroId hero = _selection.CurrentHeroId;
            if (!_queue.Clear(hero)) return;

            EventBus.Publish(new ShadowCommandClearedEvent(hero, false));
            GameLog.Verbose($"[ShadowMode] 已取消 {hero} 的待命指令。");
        }

        /// <summary>
        /// 规划期被发现（SYSTEM_SPEC 4.3-4）：任一守卫进入 <see cref="GuardStateType.Alert"/> 就放弃整场规划。
        /// <para>
        /// 不做"自动执行剩下的指令"——被发现的瞬间玩家的意图已经作废，强行同步只会把两个英雄
        /// 送进守卫视野。所以这里只清场、恢复时间流速，把控制权交还玩家处理危机。
        /// </para>
        /// </summary>
        private void OnGuardStateChanged(GuardStateChangedEvent evt)
        {
            if (!_isActive) return;
            if (evt.Current != GuardStateType.Alert) return;

            Debug.LogWarning($"[ShadowMode] 守卫 #{evt.GuardId} 进入 Alert：影子模式强制退出，未执行的待命指令已清空。");

            // 先清队列（广播"整队清空"），再走标准退出路径（恢复 timeScale + 广播开关事件）。
            // 顺序不能反：SetActive 内部的兜底清理会因为队列已空而提前返回，残影就清不掉了。
            ClearAllQueued();
            SetActive(false);
        }

        private void SetActive(bool active)
        {
            if (_isActive == active) return;

            _isActive = active;

            Time.timeScale = active ? _config.TimeScale : 1f;

            // 退出（手动关闭 / 同步完成）都清空队列：残影与连线必须和模式一起消失。
            if (!active) ClearAllQueued();

            EventBus.Publish(new ShadowModeToggledEvent(active, Time.timeScale));

            GameLog.Verbose(active
                ? $"[ShadowMode] 开启（timeScale {Time.timeScale:F2}）：指令将进入待命槽，Enter 同步执行。"
                : "[ShadowMode] 关闭。");
        }

        /// <summary>
        /// 把一条指令放进该英雄的待命槽，并让英雄原地待命。
        /// </summary>
        private bool TryQueue(HeroId hero, SkillType skill, int targetGuardId, ICommand command)
        {
            if (command == null) return false;

            // 入槽前仍过一遍校验：冷却中 / 目标已死的指令不该占住槽位，
            // 否则玩家要等到按 Enter 才发现白规划了一场。
            if (!command.CanExecute())
            {
                Debug.LogWarning($"[ShadowMode] {hero} 的 {skill} 指令未通过校验，未排入待命槽。");
                return false;
            }

            ShadowHeroRoster.Entry binding = _roster.Find(hero);

            // 原地待命：先掐掉在途指令与寻路，再写槽，避免英雄一边走一边被"计划"。
            if (binding.Executor != null) binding.Executor.CancelCurrentCommand();
            if (binding.Motor != null) binding.Motor.Stop();

            Vector3 targetPosition = command.Preview.TargetPosition;
            var entry = new ShadowCommandQueue.Entry(command, skill, targetPosition, targetGuardId);

            if (!_queue.TrySet(hero, entry, out bool replaced)) return false;

            EventBus.Publish(new ShadowCommandQueuedEvent(hero, skill, targetPosition, targetGuardId, replaced));

            GameLog.Verbose(replaced
                ? $"[ShadowMode] {hero} 的待命指令已被 {skill} 覆盖（每名英雄只保留 1 条）。"
                : $"[ShadowMode] {hero} 待命：{skill} → {targetPosition}。");

            return true;
        }

        /// <summary>
        /// 一键同步：把全部待命指令交给 <see cref="ShadowSyncExecutor"/> 在同一帧下发，
        /// 然后清空残影并退出影子模式。
        /// </summary>
        private void SyncExecute()
        {
            if (!_queue.HasAny)
            {
                GameLog.Verbose("[ShadowMode] 没有任何待命指令，Enter 无效。");
                return;
            }

            int issued = ShadowSyncExecutor.ExecuteAll(_queue, _roster);

            // 队列已被逐条取空，这里必须显式广播"整队清空"：
            // 否则 SetActive(false) 内部的 ClearAllQueued 会因为"本来就没有待命指令"提前返回，
            // 表现层的幽灵残影就永远等不到清理事件。
            EventBus.Publish(new ShadowCommandClearedEvent(default, true));

            // SetActive(false) 负责恢复时间缩放、广播开关事件并兜底清空。
            SetActive(false);

            GameLog.Verbose($"[ShadowMode] 同步执行完成（{issued} 条指令已下发）。");
        }

        private void ClearAllQueued()
        {
            if (!_queue.HasAny) return;

            _queue.ClearAll();
            EventBus.Publish(new ShadowCommandClearedEvent(default, true));
        }

        /// <summary>待命指令的目标连线（青），Scene 视图里可直接核对"剧本"是否排对。</summary>
        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) return;

            _roster.DrawQueuedLinks(_queue);
        }
    }
}
