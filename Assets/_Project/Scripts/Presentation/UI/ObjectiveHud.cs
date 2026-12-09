using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// 右上角目标栏：随 <see cref="ObjectiveUpdatedEvent"/> 在"消灭红衣目标 / 双人前往撤离点"之间切换，
    /// 同时显示累计击杀与影子模式状态。
    /// <para>
    /// 初始文案不在这里写死：<c>LevelFlowController</c> 在 Start 会补发一次当前阶段，
    /// 表现层只需要保证订阅早于它（OnEnable 早于任何 Start，EventBus 又是同步投递）。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveHud : MonoBehaviour
    {
        private const float PanelWidth = 448f;
        private const float PanelHeight = 118f;

        [Header("配色")]
        [SerializeField] private Color _panelColor = new Color(0.07f, 0.08f, 0.11f, 0.88f);
        [SerializeField] private Color _accentColor = new Color(0.98f, 0.72f, 0.38f, 1f);
        [SerializeField] private Color _textColor = new Color(0.95f, 0.96f, 0.98f, 1f);
        [SerializeField] private Color _dimColor = new Color(0.66f, 0.72f, 0.78f, 1f);

        private Canvas _canvas;
        private Text _title;
        private Text _subtitle;
        private Text _killText;
        private Text _shadowText;
        private int _killCount;

        private EventSubscription<ObjectiveUpdatedEvent> _objectiveSubscription;
        private EventSubscription<GuardKilledEvent> _killedSubscription;
        private EventSubscription<ShadowModeToggledEvent> _shadowSubscription;
        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            Build();
        }

        private void OnEnable()
        {
            _objectiveSubscription = EventBus.Subscribe<ObjectiveUpdatedEvent>(OnObjectiveUpdated);
            _killedSubscription = EventBus.Subscribe<GuardKilledEvent>(OnGuardKilled);
            _shadowSubscription = EventBus.Subscribe<ShadowModeToggledEvent>(OnShadowToggled);
            _endedSubscription = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _objectiveSubscription.Dispose();
            _killedSubscription.Dispose();
            _shadowSubscription.Dispose();
            _endedSubscription.Dispose();
        }

        private void Build()
        {
            _canvas = UiKit.CreateCanvas("ObjectiveHud", 9);

            Image panel = UiKit.CreateImage("Panel", _canvas.transform, _panelColor, UiSprites.Rounded, sliced: true);
            UiKit.Place(panel.rectTransform, Vector2.one, new Vector2(-24f, -24f), new Vector2(PanelWidth, PanelHeight));
            panel.rectTransform.pivot = Vector2.one;

            _title = UiKit.CreateText("Title", panel.transform, "消灭红衣目标", 26, _textColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(PanelWidth - 40f, 32f));

            _subtitle = UiKit.CreateText(
                "Subtitle", panel.transform, "目标守卫头顶有红色标记", 15, _dimColor, TextAnchor.MiddleLeft);
            UiKit.Place(_subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(20f, -52f), new Vector2(PanelWidth - 40f, 24f));

            _killText = UiKit.CreateText("KillCount", panel.transform, "击杀  0", 15, _accentColor, TextAnchor.MiddleLeft);
            UiKit.Place(_killText.rectTransform, new Vector2(0f, 0f), new Vector2(20f, 16f), new Vector2(160f, 24f));

            _shadowText = UiKit.CreateText(
                "ShadowMode", panel.transform, string.Empty, 15, _accentColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.Place(_shadowText.rectTransform, new Vector2(1f, 0f), new Vector2(-20f, 16f), new Vector2(240f, 24f));
        }

        private void OnObjectiveUpdated(ObjectiveUpdatedEvent evt)
        {
            _killCount = evt.KillCount;
            RefreshKills();

            switch (evt.Stage)
            {
                case LevelObjectiveStage.EliminateTarget:
                    _title.text = "消灭红衣目标";
                    _title.color = _textColor;
                    _subtitle.text = "目标守卫头顶有红色标记";
                    break;

                case LevelObjectiveStage.ReachExtraction:
                    _title.text = "双人前往撤离点";
                    _title.color = _accentColor;
                    _subtitle.text = "撤离区已开启  ·  双人同时站入绿色光圈";
                    break;

                default:
                    _title.text = "任务结束";
                    _subtitle.text = string.Empty;
                    break;
            }
        }

        private void OnGuardKilled(GuardKilledEvent evt)
        {
            _killCount++;
            RefreshKills();
        }

        private void OnShadowToggled(ShadowModeToggledEvent evt)
        {
            _shadowText.text = evt.Enabled ? $"影子模式  {evt.TimeScale:0.00}x" : string.Empty;
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            if (_canvas != null) _canvas.enabled = false;
        }

        private void RefreshKills()
        {
            _killText.text = $"击杀  {_killCount}";
        }

        private void OnDestroy()
        {
            _objectiveSubscription.Dispose();
            _killedSubscription.Dispose();
            _shadowSubscription.Dispose();
            _endedSubscription.Dispose();

            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
