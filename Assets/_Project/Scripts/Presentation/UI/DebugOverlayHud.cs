using System.Collections.Generic;
using System.Text;
using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Commands;
using RTT.Gameplay.Inputs;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    [DisallowMultipleComponent]
    public sealed class DebugOverlayHud : MonoBehaviour
    {
        private const float Interval = 0.25f;
        private readonly Dictionary<int, GuardStateType> _states = new Dictionary<int, GuardStateType>();
        private readonly int[] _counts = new int[4];
        private readonly bool[] _hidden = new bool[HeroIds.Count];
        private readonly StanceType[] _stances = new StanceType[HeroIds.Count];
        private readonly Text[] _guards = new Text[4];
        private readonly Text[] _pose = new Text[HeroIds.Count];
        private readonly Text[] _visibility = new Text[HeroIds.Count];
        private readonly Color _accent = new Color32(105, 229, 222, 255);
        private readonly Color _muted = new Color32(169, 189, 211, 255);

        private PlayerInput _input;
        private Canvas _canvas;
        private RectTransform _panel;
        private Font _mono;
        private Text _fps, _milliseconds, _fraction, _scale, _scaleFraction, _queue;
        // uGUI 的 Text 需要 string。预生成整数与小数片段，采样时直接复用。
        private static readonly string[] Numbers = new string[1000];
        private static readonly string[] Hundredths = new string[100];

        static DebugOverlayHud()
        {
            var buffer = new StringBuilder(4);
            for (int i = 0; i < Numbers.Length; i++)
            {
                buffer.Clear();
                if (i >= 100) buffer.Append((char)('0' + i / 100));
                if (i >= 10) buffer.Append((char)('0' + i / 10 % 10));
                buffer.Append((char)('0' + i % 10));
                Numbers[i] = buffer.ToString();
                if (i < 100) Hundredths[i] = buffer.Insert(0, i < 10 ? ".0" : ".").ToString();
            }
        }
        private float _elapsed;
        private int _frames;
        private bool _started;
        private EventSubscription<GuardStateChangedEvent> _state;
        private EventSubscription<GuardKilledEvent> _kill;
        private EventSubscription<StanceChangedEvent> _stance;
        private EventSubscription<HeroStealthChangedEvent> _stealth;

        private void Awake()
        {
            _input = FindObjectOfType<PlayerInput>();
            _canvas = UiKit.CreateCanvas("DebugOverlay", 30);
            _canvas.enabled = false;
            _mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Menlo", "DejaVu Sans Mono" }, 22);
            _panel = UiKit.CreateImage("Diagnostics", _canvas.transform, new Color32(6, 12, 21, 232),
                UiSprites.Rounded, true).rectTransform;
            UiKit.Place(_panel, Vector2.up, new Vector2(24, -24), new Vector2(416, 338));

            Label("RTT  /  DEBUG", 20, 13, _accent);
            Label("[F3]", 335, 13, _muted);
            Label("FPS", 20, 54, _muted);
            _fps = Label("--", 80, 54, Color.white);
            Label("FRAME", 190, 54, _muted);
            _milliseconds = Label("--", 260, 54, Color.white, 48);
            _fraction = Label(".--", 308, 54, Color.white);
            Label("ms", 357, 54, _muted);
            Label("SCALE", 20, 85, _muted);
            _scale = Label("", 90, 85, Color.white, 26);
            _scaleFraction = Label("", 116, 85, Color.white);
            Label("QUEUE", 190, 85, _muted);
            _queue = Label("", 272, 85, Color.white);
            Label("/ 2", 301, 85, _muted);

            Label("GUARDS", 20, 126, _accent);
            _guards[(int)GuardStateType.Patrol] = Counter("Patrol", 20, 158);
            _guards[(int)GuardStateType.Suspicious] = Counter("Suspicious", 210, 158);
            _guards[(int)GuardStateType.Alert] = Counter("Alert", 20, 189);
            _guards[(int)GuardStateType.Dead] = Counter("Dead", 210, 189);

            Label("HEROES", 20, 229, _accent);
            for (int i = 0; i < HeroIds.Count; i++)
            {
                float y = 260 + 31 * i;
                Label(((HeroId)i).ToString(), 20, y, _muted);
                _pose[i] = Label("", 116, y, Color.white);
                _visibility[i] = Label("", 275, y, Color.white);
            }
        }

        private Text Counter(string name, float x, float y)
        {
            Label(name, x, y, _muted);
            return Label("", x + (x < 200 ? 100 : 148), y, Color.white, 34);
        }

        private Text Label(string value, float x, float y, Color color, float rightWidth = 0)
        {
            var label = UiKit.CreateText("Metric", _panel, value, 22, color,
                rightWidth > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            if (_mono != null) label.font = _mono;
            UiKit.Place(label.rectTransform, Vector2.up, new Vector2(x, -y),
                new Vector2(rightWidth > 0 ? rightWidth : 180, 30));
            return label;
        }

        private void OnEnable()
        {
            _state = EventBus.Subscribe<GuardStateChangedEvent>(OnState);
            _kill = EventBus.Subscribe<GuardKilledEvent>(OnKill);
            _stance = EventBus.Subscribe<StanceChangedEvent>(OnStance);
            _stealth = EventBus.Subscribe<HeroStealthChangedEvent>(OnStealth);
            if (_started) Snapshot();
        }

        private void Start()
        {
            _started = true;
            Snapshot();
        }

        private void Snapshot()
        {
            _states.Clear();
            System.Array.Clear(_counts, 0, _counts.Length);
            foreach (var guard in FindObjectsOfType<GuardController>())
                Track(guard.GuardId, guard.CurrentState);
            foreach (var hero in FindObjectsOfType<HeroMotor>())
                _stances[(int)hero.Id] = hero.Stance;
            foreach (var hero in FindObjectsOfType<HeroStealthState>())
                _hidden[(int)hero.Id] = hero.IsHidden;
        }

        private void Track(int id, GuardStateType state)
        {
            if (id == GuardIds.None) return;
            if (_states.TryGetValue(id, out var old))
            {
                if (old == state || old == GuardStateType.Dead) return;
                _counts[(int)old]--;
            }
            _states[id] = state;
            _counts[(int)state]++;
        }

        private void OnState(GuardStateChangedEvent evt) => Track(evt.GuardId, evt.Current);
        private void OnKill(GuardKilledEvent evt) => Track(evt.GuardId, GuardStateType.Dead);
        private void OnStance(StanceChangedEvent evt) => _stances[(int)evt.Hero] = evt.Current;
        private void OnStealth(HeroStealthChangedEvent evt) => _hidden[(int)evt.Hero] = evt.IsHidden;

        private void Update()
        {
            if (_input == null || _canvas == null) return;
            if (_input.ToggleDebugOverlayPressed)
            {
                _canvas.enabled = !_canvas.enabled;
                if (!_canvas.enabled) return;
                _fps.text = _milliseconds.text = "--";
                _fraction.text = ".--";
                _frames = 0;
                _elapsed = 0;
                Refresh();
            }
            if (!_canvas.enabled) return;
            _frames++;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < Interval) return;
            Refresh();
            _frames = 0;
            _elapsed = 0;
        }

        private void Refresh()
        {
            if (_frames > 0)
            {
                _fps.text = Number(Mathf.RoundToInt(_frames / _elapsed));
                Decimal(_milliseconds, _fraction, 1000f * _elapsed / _frames);
            }
            Decimal(_scale, _scaleFraction, Time.timeScale);
            var shadow = ShadowModeManager.Instance;
            // 给影子模式的顶部操作提示留出空间。
            _panel.anchoredPosition = new Vector2(24, shadow != null && shadow.IsActive ? -140 : -24);
            _queue.text = Number(shadow != null ? shadow.QueuedCount : 0);
            for (int i = 0; i < _guards.Length; i++) _guards[i].text = Number(_counts[i]);
            for (int i = 0; i < HeroIds.Count; i++)
            {
                _pose[i].text = _stances[i] == StanceType.Crouching ? "Crouching" : "Standing";
                _visibility[i].text = _hidden[i] ? "Hidden" : "Visible";
                _visibility[i].color = _hidden[i] ? _accent : Color.white;
            }
        }

        private static void Decimal(Text whole, Text fraction, float value)
        {
            int scaled = Mathf.RoundToInt(value * 100);
            whole.text = Number(scaled / 100);
            fraction.text = Hundredths[scaled % 100];
        }

        private static string Number(int value) => value < Numbers.Length ? Numbers[value] : "999+";

        private void OnDisable()
        {
            _state.Dispose();
            _kill.Dispose();
            _stance.Dispose();
            _stealth.Dispose();
            if (_canvas != null) _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            OnDisable();
            if (_canvas != null) Destroy(_canvas.gameObject);
            if (_mono != null) Destroy(_mono);
        }
    }
}
