using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Inputs;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RTT.Gameplay.Level
{
    /// <summary>
    /// 关卡流程与胜负结算的唯一驱动者（规格 §5）。
    /// <para>
    /// 职责只有三件事：推进阶段、判定胜负、广播结算。它不碰 UI、不碰动画、不改任何表现层组件，
    /// 面板与音效由 Presentation 层订阅 <see cref="ObjectiveUpdatedEvent"/> / <see cref="LevelEndedEvent"/> 自己做。
    /// </para>
    /// <para>
    /// 判定链路：
    /// 1. <see cref="GuardKilledEvent"/> 命中红衣目标 → 阶段推进到撤离，开启 <see cref="ExtractionZone"/>；
    /// 2. 撤离阶段下双英雄全部进区 → 胜利；
    /// 3. 任意 <see cref="HeroKilledEvent"/> → 立即失败（不等待动画或面板）。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelFlowController : MonoBehaviour
    {
        [Header("关卡引用")]
        [SerializeField]
        [Tooltip("撤离区，留空时在 Awake 中从场景查找一次。")]
        private ExtractionZone _extractionZone;

        [SerializeField]
        [Tooltip("红衣暗杀目标标记，必填——没有它就无法判定阶段 1 是否完成。")]
        private LevelTargetMarker _target;

        [SerializeField]
        [Tooltip("输入来源（用于结算后的 R 键重载），留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        private EventSubscription<GuardKilledEvent> _guardKilledSub;
        private EventSubscription<HeroKilledEvent> _heroKilledSub;
        private EventSubscription<GuardStateChangedEvent> _guardStateSub;

        private float _startUnscaledTime;
        private LevelObjectiveStage _stage = LevelObjectiveStage.EliminateTarget;
        private int _killCount;
        private bool _wasZeroAlert = true;
        private bool _ended;

        /// <summary>当前阶段。</summary>
        public LevelObjectiveStage Stage => _stage;

        /// <summary>是否已结算（此后不再推进阶段、不再重复广播）。</summary>
        public bool HasEnded => _ended;

        /// <summary>红衣目标的守卫 ID；未标记时为 <see cref="GuardIds.None"/>。</summary>
        public int TargetGuardId => _target != null ? _target.GuardId : GuardIds.None;

        private void Awake()
        {
            if (_extractionZone == null) _extractionZone = FindObjectOfType<ExtractionZone>();
            if (_input == null) _input = FindObjectOfType<PlayerInput>();

            // 防御：上一次结算把时间停在了 0，重载场景时若不复位，新关卡会以静止状态开场。
            Time.timeScale = 1f;

            if (_target == null)
            {
                Debug.LogError("[LevelFlow] 未绑定 LevelTargetMarker，阶段 1 永远无法完成。", this);
            }

            if (_extractionZone == null)
            {
                Debug.LogError("[LevelFlow] 未找到 ExtractionZone，胜利判定不可用。", this);
            }
            else
            {
                _extractionZone.SetArmed(false);
            }
        }

        private void OnEnable()
        {
            _guardKilledSub = EventBus.Subscribe<GuardKilledEvent>(OnGuardKilled);
            _heroKilledSub = EventBus.Subscribe<HeroKilledEvent>(OnHeroKilled);
            _guardStateSub = EventBus.Subscribe<GuardStateChangedEvent>(OnGuardStateChanged);
        }

        private void OnDisable()
        {
            _guardKilledSub.Dispose();
            _heroKilledSub.Dispose();
            _guardStateSub.Dispose();
        }

        private void Start()
        {
            // 自检放在 Start：Awake 阶段不保证 LevelTargetMarker 已经解析完接口（组件间 Awake 顺序无保证）。
            if (_target != null && !_target.IsResolved)
            {
                Debug.LogError("[LevelFlow] 目标标记没有解析到守卫接口，请确认它挂在红衣守卫身上。", this);
            }

            _startUnscaledTime = Time.unscaledTime;

            // 初始阶段广播：表现层在 OnEnable 订阅、早于本组件 Start，没有这条就得不到初始目标文案。
            EventBus.Publish(new ObjectiveUpdatedEvent(_stage, TargetGuardId, _killCount));
            GameLog.Verbose($"[Level] 阶段 1 开始：消灭红衣目标（守卫 #{TargetGuardId}）。");
        }

        private void Update()
        {
            if (_ended)
            {
                // 结算后世界已冻结（timeScale = 0），重载只走 R 键；面板出来后由面板按钮调 RestartLevel。
                if (_input != null && _input.RestartPressed) RestartLevel();
                return;
            }

            if (_stage != LevelObjectiveStage.ReachExtraction) return;
            if (_extractionZone == null || !_extractionZone.AreAllHeroesInside) return;

            EndLevel(LevelResultType.Victory, false, default);
        }

        private void OnGuardKilled(GuardKilledEvent evt)
        {
            if (_ended) return;

            _killCount++;

            if (_stage != LevelObjectiveStage.EliminateTarget) return;

            int targetId = TargetGuardId;
            if (targetId == GuardIds.None || evt.GuardId != targetId) return;

            AdvanceToExtraction();
        }

        private void OnHeroKilled(HeroKilledEvent evt)
        {
            EndLevel(LevelResultType.Defeat, true, evt.Hero);
        }

        private void OnGuardStateChanged(GuardStateChangedEvent evt)
        {
            // "全程零警戒"的口径：整局没有任何守卫进过 Alert。Suspicious 属于正常博弈，不算破功。
            if (evt.Current == GuardStateType.Alert) _wasZeroAlert = false;
        }

        private void AdvanceToExtraction()
        {
            _stage = LevelObjectiveStage.ReachExtraction;

            if (_extractionZone != null) _extractionZone.SetArmed(true);

            EventBus.Publish(new ObjectiveUpdatedEvent(_stage, TargetGuardId, _killCount));
            GameLog.Verbose("[Level] 阶段 2 开始：红衣目标已清除，撤离区开启，双人前往撤离点。");
        }

        private void EndLevel(LevelResultType result, bool hasFallenHero, HeroId fallenHero)
        {
            if (_ended) return;
            _ended = true;
            _stage = LevelObjectiveStage.Finished;

            if (_extractionZone != null) _extractionZone.SetArmed(false);

            float elapsed = Time.unscaledTime - _startUnscaledTime;

            EventBus.Publish(new LevelEndedEvent(
                result, elapsed, _killCount, _wasZeroAlert, hasFallenHero, fallenHero));

            // 冻结世界：结算瞬间画面定住，避免英雄还在跑、守卫还在巡逻。timeScale 会在重载时复位。
            Time.timeScale = 0f;

            string fallenText = hasFallenHero ? $"，阵亡英雄 {fallenHero}" : string.Empty;
            GameLog.Verbose(
                $"[Level] 结算：{result} | 耗时 {elapsed:F1}s | 击杀 {_killCount} | " +
                $"全程零警戒 {(_wasZeroAlert ? "是" : "否")}{fallenText}");
        }

        /// <summary>
        /// 一键重载当前场景（失败面板的"快速重试"、胜利面板的"重玩"都调这里）。
        /// 自身不弹面板、不读输入，纯逻辑入口，UI 何时调用由表现层决定。
        /// </summary>
        public void RestartLevel()
        {
            Time.timeScale = 1f;

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[LevelFlow] 当前场景无效，无法重载。", this);
                return;
            }

            // 未加入 Build Settings 的场景没有 buildIndex，只能按名字加载。
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }
    }
}
