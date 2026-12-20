using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Level;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>屏外目标方向按相机投影计算，米数取当前英雄到目标的地面直线距离。</summary>
    [DisallowMultipleComponent]
    public sealed class OffscreenObjectiveIndicator : MonoBehaviour
    {
        private Camera _viewCamera;
        private HeroSelectionManager _selection;
        private LevelFlowController _flow;
        private LevelTargetMarker _target;
        private ExtractionZone _exit;
        private Canvas _canvas;
        private RectTransform _screen;
        private RectTransform _badge;
        private RectTransform _arrow;
        private Image _upper;
        private Image _lower;
        private Text _label;
        private LevelObjectiveStage _stage;
        private int _meters = -1;
        private bool _ended;
        private EventSubscription<ObjectiveUpdatedEvent> _objective;
        private EventSubscription<LevelEndedEvent> _end;

        private void Awake()
        {
            _viewCamera = Camera.main;
            _selection = FindObjectOfType<HeroSelectionManager>();
            _flow = FindObjectOfType<LevelFlowController>();
            _target = FindObjectOfType<LevelTargetMarker>();
            _exit = FindObjectOfType<ExtractionZone>();

            _canvas = UiKit.CreateCanvas("ObjectiveIndicator", 15);
            _canvas.enabled = false;
            _screen = (RectTransform)_canvas.transform;
            var panel = UiKit.CreateImage("Badge", _screen, new Color32(12, 17, 26, 238), UiSprites.Rounded, true);
            _badge = panel.rectTransform;
            _badge.sizeDelta = new Vector2(158, 44);
            _label = UiKit.CreateText("Distance", _badge, "", 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(_label.rectTransform);
            _arrow = UiKit.CreateImage("Arrow", _badge, panel.color, UiSprites.Rounded, true).rectTransform;
            _arrow.sizeDelta = new Vector2(38, 38);
            _upper = Stroke(1);
            _lower = Stroke(-1);
        }

        private Image Stroke(int side)
        {
            var line = UiKit.CreateImage("Stroke", _arrow, Color.white, null, false);
            line.rectTransform.sizeDelta = new Vector2(20, 7);
            line.rectTransform.anchoredPosition = new Vector2(1, side * 6);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, -side * 40);
            return line;
        }

        private void OnEnable()
        {
            _objective = EventBus.Subscribe<ObjectiveUpdatedEvent>(OnObjective);
            _end = EventBus.Subscribe<LevelEndedEvent>(OnEnded);
            _ended = _flow == null || _flow.HasEnded;
            if (!_ended) SetStage(_flow.Stage);
        }

        private void OnDisable()
        {
            _objective.Dispose();
            _end.Dispose();
            if (_canvas != null) _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        private void OnObjective(ObjectiveUpdatedEvent evt) => SetStage(evt.Stage);

        private void SetStage(LevelObjectiveStage stage)
        {
            _stage = stage;
            _meters = -1;
            Color tint = stage == LevelObjectiveStage.EliminateTarget
                ? new Color32(255, 92, 109, 255) : new Color32(89, 246, 169, 255);
            _upper.color = _lower.color = _label.color = tint;
        }

        private void OnEnded(LevelEndedEvent evt)
        {
            _ended = true;
            _canvas.enabled = false;
        }

        private void LateUpdate()
        {
            if (_canvas == null) return;
            var hero = _selection != null ? _selection.CurrentHero : null;
            Transform goal = null;
            if (_stage == LevelObjectiveStage.EliminateTarget && _target != null && !_target.IsDead)
                goal = _target.transform;
            else if (_stage == LevelObjectiveStage.ReachExtraction && _exit != null)
                goal = _exit.transform;

            if (_ended || _viewCamera == null || hero == null || goal == null || !goal.gameObject.activeInHierarchy)
            {
                _canvas.enabled = false;
                return;
            }

            Vector3 point = _viewCamera.WorldToViewportPoint(goal.position);
            if (point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1)
            {
                _canvas.enabled = false;
                return;
            }

            Vector2 size = _screen.rect.size;
            Vector2 direction = new Vector2((point.x - 0.5f) * size.x, (point.y - 0.5f) * size.y);
            if (point.z < 0) direction = -direction;
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.down;
            Place(direction.normalized, size);
            _canvas.enabled = true;

            Vector3 delta = goal.position - hero.transform.position;
            delta.y = 0;
            int meters = Mathf.RoundToInt(delta.magnitude);
            if (meters == _meters) return;
            _meters = meters;
            _label.text = _stage == LevelObjectiveStage.EliminateTarget ? $"目标 {meters}m" : $"撤离点 {meters}m";
        }

        private void Place(Vector2 direction, Vector2 size)
        {
            Vector2 half = _badge.sizeDelta * 0.5f;
            Vector2 limit = Vector2.Max(Vector2.one, size * 0.5f - half - Vector2.one * 76);
            Vector2 abs = new Vector2(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            float horizontal = abs.x / limit.x;
            float vertical = abs.y / limit.y;
            Vector2 pos = direction / Mathf.Max(horizontal, vertical);

            // 避开右上任务栏和左下英雄卡片，箭头仍指向实际投影方向。
            if (pos.x > limit.x - 540 && pos.y > limit.y - 140)
            {
                if (horizontal > vertical) pos.y = limit.y - 140;
                else pos.x = limit.x - 540;
            }
            if (pos.x < -limit.x + 720 && pos.y < -limit.y + 205)
            {
                if (horizontal > vertical) pos.y = -limit.y + 205;
                else pos.x = -limit.x + 720;
            }
            _badge.anchoredPosition = pos;
            float edge = 1f / Mathf.Max(abs.x / half.x, abs.y / half.y);
            _arrow.anchoredPosition = direction * (edge + 22);
            _arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }
}
