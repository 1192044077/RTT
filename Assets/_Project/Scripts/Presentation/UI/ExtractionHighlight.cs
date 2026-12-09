using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Level;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 撤离区地面光圈：阶段 2 时在撤离区范围内亮起一圈呼吸中的绿色贴地圆环。
    /// <para>
    /// 几何直接从 <see cref="ExtractionZone"/> 的 BoxCollider 换算（中心 + 长边一半），
    /// 所以在 Scene 里拖动撤离区的框，光圈会自动跟着变——不需要再手工维护一套半径参数。
    /// </para>
    /// <para>
    /// 亮灭由 <see cref="ObjectiveUpdatedEvent"/> 驱动，与 <see cref="ExtractionZone.SetArmed"/> 的开启时机一致；
    /// 表现层不参与"能不能撤离"的判定，只负责把状态画出来。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExtractionHighlight : MonoBehaviour
    {
        private const int RingSegments = 72;

        [Header("引用")]
        [SerializeField]
        [Tooltip("撤离区组件，留空时在 Awake 中从场景查找一次。")]
        private ExtractionZone _zone;

        [Header("外观")]
        [SerializeField] private Color _color = new Color(0.32f, 1f, 0.46f, 0.9f);
        [SerializeField] private float _width = 0.12f;
        [SerializeField] private float _heightOffset = 0.05f;

        private LineRenderer _ring;
        private Material _ringMaterial;
        private Vector3 _center;
        private float _radius;
        private bool _armed;

        private EventSubscription<ObjectiveUpdatedEvent> _objectiveSubscription;
        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            if (_zone == null) _zone = FindObjectOfType<ExtractionZone>();

            if (_zone == null)
            {
                Debug.LogError("[ExtractionHighlight] 未找到 ExtractionZone，光圈已禁用。", this);
                enabled = false;
                return;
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

        private void Update()
        {
            if (!_armed || _ring == null) return;

            float breathe = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 2.6f);
            PresentationLines.SetCircle(_ring, _center, _radius * breathe, _heightOffset);

            // 单条线改材质颜色代价很低，但用 unscaled 时间呼吸保证慢动作 / 冻结时视觉不卡住。
            float alpha = _color.a * (0.72f + 0.28f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 1.7f)));
            WhiteBoxVisuals.SetColor(_ringMaterial, new Color(_color.r, _color.g, _color.b, alpha));
        }

        private void Build()
        {
            var box = _zone.GetComponent<BoxCollider>();
            if (box != null)
            {
                _center = box.transform.TransformPoint(box.center);
                Vector3 scale = box.transform.lossyScale;
                float sizeX = box.size.x * Mathf.Abs(scale.x);
                float sizeZ = box.size.z * Mathf.Abs(scale.z);
                // 取长边的一半再收 2%：光圈正好压在框内侧，不会在边缘溢出去。
                _radius = Mathf.Max(sizeX, sizeZ) * 0.5f * 0.98f;
            }
            else
            {
                _center = _zone.transform.position;
                _radius = 1.5f;
            }

            _ringMaterial = PresentationLines.CreateLineMaterial(_color, dashed: false);
            _ring = PresentationLines.CreateLine("ExtractionRing", transform, _width, _ringMaterial, RingSegments, loop: true);
            PresentationLines.SetCircle(_ring, _center, _radius, _heightOffset);

            SetArmed(false);
        }

        private void OnObjectiveUpdated(ObjectiveUpdatedEvent evt)
        {
            SetArmed(evt.Stage == LevelObjectiveStage.ReachExtraction);
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            SetArmed(false);
        }

        private void SetArmed(bool armed)
        {
            _armed = armed;
            if (_ring != null && _ring.enabled != armed) _ring.enabled = armed;
        }

        private void OnDestroy()
        {
            _objectiveSubscription.Dispose();
            _endedSubscription.Dispose();

            if (_ring != null) Destroy(_ring.gameObject);
            if (_ringMaterial != null) Destroy(_ringMaterial);
        }
    }
}
