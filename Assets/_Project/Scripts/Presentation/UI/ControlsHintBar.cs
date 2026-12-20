using RTT.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ControlsHintBar : MonoBehaviour
    {
        private const string First = "<b>1/2</b> 切人  ·  右键移动 / 双击冲刺  ·  <b>C</b> 蹲伏  ·  <b>Q/E</b> 技能";
        private const string Second = "<b>Shift</b> 影子模式  ·  <b>Enter</b> 同步  ·  <b>R</b> 重开  ·  <b>H</b> 隐藏提示  ·  <b>Esc</b> 暂停";
        private Canvas _canvas;
        private RectTransform _screen;
        private RectTransform _panel;
        private Text _text;
        private float _width;
        private bool _collapsed;
        private bool _ended;
        private bool _paused;
        private EventSubscription<ToggleHelpEvent> _help;
        private EventSubscription<PauseToggledEvent> _pause;
        private EventSubscription<LevelEndedEvent> _end;

        private void Awake()
        {
            _canvas = UiKit.CreateCanvas("ControlsHintBar", 14);
            _screen = (RectTransform)_canvas.transform;
            _panel = UiKit.CreateImage("Hints", _screen, new Color32(12, 18, 28, 219),
                UiSprites.Rounded, true).rectTransform;
            _text = UiKit.CreateText("Keys", _panel, "", 21, new Color32(223, 235, 246, 255), TextAnchor.MiddleCenter);
            UiKit.Stretch(_text.rectTransform);
            _text.rectTransform.offsetMin = new Vector2(18, 0);
            _text.rectTransform.offsetMax = new Vector2(-18, 0);
            _text.resizeTextForBestFit = true;
            _text.resizeTextMinSize = 14;
            _text.resizeTextMaxSize = 21;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Truncate;
            Layout();
        }

        private void OnEnable()
        {
            _help = EventBus.Subscribe<ToggleHelpEvent>(OnToggle);
            _pause = EventBus.Subscribe<PauseToggledEvent>(OnPause);
            _end = EventBus.Subscribe<LevelEndedEvent>(OnEnded);
            _canvas.enabled = !_paused && !_ended;
        }

        private void LateUpdate()
        {
            if (_canvas != null && _canvas.enabled && !Mathf.Approximately(_width, _screen.rect.width)) Layout();
        }

        private void Layout()
        {
            _width = _screen.rect.width;
            bool narrow = _width < 1470;
            bool twoRows = _width < 2090;
            float available = narrow ? _width - 48 : _width - 720;
            float width = _collapsed ? 178 : Mathf.Min(available, twoRows ? 910 : 1360);
            float height = _collapsed || !twoRows ? 50 : 80;
            float x = _collapsed ? _width - width / 2 - 24 : Mathf.Max(_width / 2, 680 + width / 2);
            if (narrow && !_collapsed) x = _width / 2;
            UiKit.Place(_panel, new Vector2(0.5f, 0), new Vector2(x - _width / 2, narrow ? 200 : 24),
                new Vector2(width, height));
            _text.text = _collapsed ? "<b>[H]</b> 操作提示" :
                twoRows ? First + "\n" + Second : First + "  ·  " + Second;
        }

        private void OnToggle(ToggleHelpEvent evt)
        {
            _collapsed = !_collapsed;
            Layout();
        }

        private void OnPause(PauseToggledEvent evt)
        {
            _paused = evt.IsPaused;
            _canvas.enabled = !_ended && !_paused;
        }

        private void OnEnded(LevelEndedEvent evt)
        {
            _ended = true;
            _canvas.enabled = false;
        }

        private void OnDisable()
        {
            _help.Dispose();
            _pause.Dispose();
            _end.Dispose();
            if (_canvas != null) _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            OnDisable();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
