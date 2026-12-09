using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 世界空间的目标指引标记：红衣守卫头顶的红色菱形 + 一条垂落到底座的引线。
    /// <para>
    /// 只认 <see cref="ObjectiveUpdatedEvent"/>：阶段 1 显示、阶段 2（目标已清除）自动隐藏。
    /// 不订阅 <c>GuardKilledEvent</c> 去比 ID——那需要拿到守卫 ID 并与关卡目标做二次匹配，
    /// 而阶段推进本身已经精确表达了"目标死了"这件事，少一条判定就少一处可能写错的地方。
    /// </para>
    /// <para>
    /// 朝向在 <c>LateUpdate</c> 里跟相机对齐（billboard），因此俯视角旋转时标记始终正对屏幕。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveWorldMarker : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("红衣目标守卫的 Transform（拖守卫根节点，不要拖子网格）。")]
        private Transform _target;

        [SerializeField]
        [Tooltip("朝向用的相机，留空时用 Camera.main。")]
        private Camera _camera;

        [Header("外观")]
        [SerializeField] private Color _color = new Color(1f, 0.28f, 0.26f, 0.95f);
        [SerializeField] private float _height = 2.3f;
        [SerializeField] private float _markerSize = 0.42f;

        private GameObject _diamond;
        private Material _diamondMaterial;
        private LineRenderer _stem;
        private Material _stemMaterial;
        private bool _visible = true;

        private EventSubscription<ObjectiveUpdatedEvent> _objectiveSubscription;
        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;

            if (_target == null)
            {
                Debug.LogWarning("[ObjectiveWorldMarker] 未指定目标 Transform，头顶标记不会显示。", this);
            }

            Build();
        }

        private void OnEnable()
        {
            _objectiveSubscription = EventBus.Subscribe<ObjectiveUpdatedEvent>(OnObjectiveUpdated);
            _endedSubscription = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _objectiveSubscription.Dispose();
            _endedSubscription.Dispose();
        }

        private void Build()
        {
            _diamondMaterial = WhiteBoxVisuals.CreateTransparentMaterial(_color);
            _diamond = HudGfx.CreateQuad("Diamond", transform, _diamondMaterial, 1f);
            _diamond.transform.localPosition = Vector3.zero;
            _diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _diamond.transform.localScale = Vector3.one * _markerSize;

            _stemMaterial = PresentationLines.CreateLineMaterial(_color, dashed: false);
            _stem = PresentationLines.CreateLine("Stem", transform, 0.05f, _stemMaterial, 2, loop: false);

            SetVisible(false);
        }

        private void LateUpdate()
        {
            if (!_visible || _target == null || _camera == null)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);

            Vector3 basePosition = _target.position;
            transform.position = basePosition + Vector3.up * _height;
            transform.rotation = _camera.transform.rotation;

            // 轻微呼吸：静止的标记容易被误认为场景装饰物，动一下才像"UI 意图"。
            float pulse = 1f + 0.10f * Mathf.Sin(Time.unscaledTime * 4.2f);
            _diamond.transform.localScale = Vector3.one * (_markerSize * pulse);

            _stem.SetPosition(0, basePosition + Vector3.up * 0.2f);
            _stem.SetPosition(1, transform.position + Vector3.down * _markerSize * 0.5f);
        }

        private void OnObjectiveUpdated(ObjectiveUpdatedEvent evt)
        {
            _visible = evt.Stage == LevelObjectiveStage.EliminateTarget;
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            _visible = false;
        }

        private void SetVisible(bool visible)
        {
            if (_diamond != null && _diamond.activeSelf != visible) _diamond.SetActive(visible);
            if (_stem != null && _stem.enabled != visible) _stem.enabled = visible;
        }

        private void OnDestroy()
        {
            _objectiveSubscription.Dispose();
            _endedSubscription.Dispose();

            if (_diamond != null) Destroy(_diamond);
            if (_diamondMaterial != null) Destroy(_diamondMaterial);
            if (_stem != null) Destroy(_stem.gameObject);
            if (_stemMaterial != null) Destroy(_stemMaterial);
        }
    }
}
