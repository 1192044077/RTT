using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Level;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// 胜负结算面板：收到 <see cref="LevelEndedEvent"/> 后弹窗，展示耗时 / 击杀数 / 零警戒徽章，
    /// 并提供"快速重试"按钮（直接调 <see cref="LevelFlowController.RestartLevel"/>）。
    /// <para>
    /// 关键点：结算时逻辑层会把 <c>Time.timeScale</c> 置 0，所以这里所有补间都必须走 DOTween 的
    /// <c>SetUpdate(true)</c>（见 <see cref="HudTween"/>），否则面板会永远停在 alpha = 0 的初始态。
    /// uGUI 的按钮点击由 EventSystem 独立驱动，不受 timeScale 影响，因此冻结世界后仍能点击。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettlementPanel : MonoBehaviour
    {
        private const float CardWidth = 760f;
        private const float CardHeight = 430f;

        [Header("引用")]
        [SerializeField]
        [Tooltip("关卡流程控制器，留空时在 Awake 中从场景查找一次。")]
        private LevelFlowController _flow;

        [Header("配色")]
        [SerializeField] private Color _backdropColor = new Color(0.02f, 0.03f, 0.05f, 0.72f);
        [SerializeField] private Color _cardColor = new Color(0.09f, 0.11f, 0.15f, 0.98f);
        [SerializeField] private Color _titleVictoryColor = new Color(0.55f, 0.92f, 0.62f, 1f);
        [SerializeField] private Color _titleDefeatColor = new Color(0.96f, 0.45f, 0.42f, 1f);
        [SerializeField] private Color _textColor = new Color(0.92f, 0.94f, 0.97f, 1f);
        [SerializeField] private Color _dimColor = new Color(0.64f, 0.70f, 0.76f, 1f);

        private Canvas _canvas;
        private CanvasGroup _rootGroup;
        private CanvasGroup _statsGroup;
        private RectTransform _card;
        private Text _title;
        private Text _subtitle;
        private Text _timeValue;
        private Text _killValue;
        private Text _alertValue;
        private Button _retryButton;

        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            if (_flow == null) _flow = FindObjectOfType<LevelFlowController>();

            if (_flow == null)
            {
                Debug.LogWarning("[SettlementPanel] 未找到 LevelFlowController，重试按钮将不可用。", this);
            }

            Build();
        }

        private void OnEnable()
        {
            _endedSubscription = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _endedSubscription.Dispose();
        }

        private void Build()
        {
            _canvas = UiKit.CreateCanvas("SettlementPanel", 50);
            UiKit.EnsureEventSystem();

            _rootGroup = _canvas.gameObject.AddComponent<CanvasGroup>();
            _rootGroup.alpha = 0f;
            _rootGroup.blocksRaycasts = false;

            // 全屏遮罩：吃掉底下所有点击，避免结算后还能点地面 / 技能。
            Image backdrop = UiKit.CreateImage("Backdrop", _canvas.transform, _backdropColor, sprite: null, sliced: false);
            UiKit.Stretch(backdrop.rectTransform);
            backdrop.raycastTarget = true;

            Image card = UiKit.CreateImage("Card", _canvas.transform, _cardColor, UiSprites.Rounded, sliced: true);
            UiKit.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, CardHeight));
            _card = card.rectTransform;

            _title = UiKit.CreateText("Title", card.transform, "任务成功", 46, _textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(CardWidth - 80f, 56f));

            _subtitle = UiKit.CreateText("Subtitle", card.transform, string.Empty, 17, _dimColor, TextAnchor.MiddleCenter);
            UiKit.Place(_subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(CardWidth - 80f, 26f));

            // 统计区单独一个 CanvasGroup：弹窗落位后再淡入，层次比"一起弹出来"清楚。
            RectTransform stats = UiKit.CreateNode("Stats", card.transform);
            UiKit.Place(stats, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(CardWidth - 200f, 130f));
            _statsGroup = stats.gameObject.AddComponent<CanvasGroup>();

            _timeValue = BuildRow(stats, 0, "通关耗时");
            _killValue = BuildRow(stats, 1, "击杀守卫");
            _alertValue = BuildRow(stats, 2, "全程警戒");

            _retryButton = UiKit.CreateButton(
                "Retry", card.transform, "快速重试   ( R )", 22,
                new Color(0.20f, 0.42f, 0.58f, 1f), _textColor);
            UiKit.Place(_retryButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(300f, 58f));
            _retryButton.onClick.AddListener(OnRetryClicked);

            // 初始不可见也不可交互：Canvas 关掉后连射线都不会发。
            _canvas.enabled = false;
        }

        private Text BuildRow(Transform parent, int index, string label)
        {
            const float rowHeight = 36f;
            float y = -index * rowHeight;

            Text labelText = UiKit.CreateText(
                label, parent, label, 19, _dimColor, TextAnchor.MiddleLeft);
            UiKit.Place(labelText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, y), new Vector2(220f, rowHeight));

            Text valueText = UiKit.CreateText(
                label + "Value", parent, "--", 22, _textColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.Place(valueText.rectTransform, new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(300f, rowHeight));

            return valueText;
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            ApplyContent(evt);
            Show();
        }

        private void ApplyContent(LevelEndedEvent evt)
        {
            _title.text = evt.IsVictory ? "任务成功" : "任务失败";
            _title.color = evt.IsVictory ? _titleVictoryColor : _titleDefeatColor;

            if (evt.IsVictory)
            {
                _subtitle.text = "双人成功撤离  ·  行动结束";
            }
            else if (evt.HasFallenHero)
            {
                _subtitle.text = $"{HeroDisplayName(evt.FallenHero)} 阵亡  ·  行动失败";
            }
            else
            {
                _subtitle.text = "行动失败";
            }

            _timeValue.text = FormatElapsed(evt.ElapsedSeconds);
            _killValue.text = $"{evt.KillCount}";

            _alertValue.text = evt.WasZeroAlert ? "全程零警戒" : "曾触发警戒";
            _alertValue.color = evt.WasZeroAlert
                ? new Color(0.55f, 0.92f, 0.62f, 1f)
                : new Color(0.98f, 0.72f, 0.38f, 1f);
        }

        private void Show()
        {
            if (_canvas == null) return;

            _canvas.enabled = true;
            _rootGroup.blocksRaycasts = true;
            _rootGroup.alpha = 0f;

            HudTween.Fade(_rootGroup, 1f, HudTween.FadeDuration);
            HudTween.Pop(_card, 0.88f, HudTween.PopDuration);
            HudTween.FadeAfter(_statsGroup, 1f, 0.18f, 0.10f);
        }

        private void OnRetryClicked()
        {
            if (_flow == null)
            {
                Debug.LogError("[SettlementPanel] 缺少 LevelFlowController，无法重载关卡。", this);
                return;
            }

            // 按钮只负责把"玩家的意图"转成一次场景重载，具体怎么做由逻辑层决定。
            _flow.RestartLevel();
        }

        private void OnDestroy()
        {
            _endedSubscription.Dispose();

            if (_retryButton != null) _retryButton.onClick.RemoveListener(OnRetryClicked);

            HudTween.Kill(_rootGroup);
            HudTween.Kill(_card);
            HudTween.Kill(_statsGroup);

            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private static string FormatElapsed(float seconds)
        {
            if (seconds < 0f) seconds = 0f;

            int totalSeconds = Mathf.FloorToInt(seconds);
            int minutes = totalSeconds / 60;
            float rest = seconds - minutes * 60;

            return minutes > 0 ? $"{minutes}:{rest:00.0}" : $"{rest:0.0} 秒";
        }

        private static string HeroDisplayName(HeroId hero)
        {
            switch (hero)
            {
                case HeroId.Blade: return "刃";
                case HeroId.Crow: return "鸦";
                default: return hero.ToString();
            }
        }
    }
}
