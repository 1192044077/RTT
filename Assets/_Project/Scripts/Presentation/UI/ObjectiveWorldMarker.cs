using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Level;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 任务目标脚下的红色呼吸光圈：目标未清除前一直亮着，阶段推进或关卡结算时自动熄灭。
    /// <para>
    /// 定位锚点取「CapsuleCollider 所在节点」而不是 <see cref="_target"/> 本身。
    /// 胶囊一定挂在守卫根节点上，所以无论引用被拖到根、<c>VisionCone</c> 还是模型子节点，
    /// 光圈都会落回同一个脚底——不会因为层级拖错而飘到半空。
    /// </para>
    /// <para>
    /// 原来那根"头顶菱形 + 引线"已移除：它们会让目标看起来被吊在空中，
    /// 而这里要的只是一个干净的地面光圈。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectiveWorldMarker : MonoBehaviour
    {
        private const int RingSegments = 64;

        [Header("引用")]
        [SerializeField]
        [Tooltip("红衣目标守卫的任意节点都可以。留空时自动查找 LevelTargetMarker。")]
        private Transform _target;

        [Header("脚下光圈")]
        [SerializeField] private Color _ringColor = new Color(1f, 0.14f, 0.24f, 0.95f);
        [SerializeField, Min(0.1f)] private float _ringRadius = 1.05f;
        [SerializeField, Min(0.01f)] private float _ringWidth = 0.17f;
        [SerializeField] private float _groundOffset = 0.05f;

        private LineRenderer _ring;
        private Material _ringMaterial;
        private Transform _anchor;
        private float _footDrop;
        private bool _visible;

        private EventSubscription<ObjectiveUpdatedEvent> _objectiveSubscription;
        private EventSubscription<LevelEndedEvent> _endedSubscription;

        private void Awake()
        {
            ResolveAnchor();

            _ringMaterial = PresentationLines.CreateLineMaterial(_ringColor, dashed: false);
            // useWorldSpace = true：parent 传 null，光圈只由世界坐标驱动。
            _ring = PresentationLines.CreateLine("TargetRing", null, _ringWidth, _ringMaterial, RingSegments, loop: true);

            SetVisible(false);
        }

        private void OnEnable()
        {
            _objectiveSubscription = EventBus.Subscribe<ObjectiveUpdatedEvent>(OnObjectiveUpdated);
            _endedSubscription = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            SetVisible(false);
            _objectiveSubscription.Dispose();
            _endedSubscription.Dispose();
        }

        /// <summary>
        /// 解析光圈锚点。胶囊挂在守卫根节点上，所以用「自身 + 向上查找」两段：
        /// target 是根时命中自身，target 是子节点时命中父级，两种情况都落回守卫根。
        /// </summary>
        private void ResolveAnchor()
        {
            Transform target = _target;
            if (target == null)
            {
                var marker = FindObjectOfType<LevelTargetMarker>();
                if (marker != null) target = marker.transform;
            }

            if (target == null)
            {
                Debug.LogWarning("[ObjectiveWorldMarker] 未指定目标，且场景中找不到 LevelTargetMarker，光圈不会显示。", this);
                return;
            }

            CapsuleCollider capsule = target.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = target.GetComponentInParent<CapsuleCollider>(true);

            _anchor = capsule != null ? capsule.transform : target;
            _footDrop = capsule != null ? FootDropOf(capsule) : 1f;
        }

        /// <summary>从胶囊求"节点 → 脚底"的竖直距离；守卫根一般在胶囊中心，所以通常等于高度的一半。</summary>
        private static float FootDropOf(CapsuleCollider capsule)
        {
            float scaleY = Mathf.Abs(capsule.transform.lossyScale.y);
            if (scaleY < 0.0001f) scaleY = 1f;
            return Mathf.Max(0f, (capsule.height * 0.5f - capsule.center.y) * scaleY);
        }

        private void LateUpdate()
        {
            if (!_visible || _anchor == null)
            {
                SetVisible(false);
                return;
            }

            SetVisible(true);

            // 呼吸缩放 + 明灭都用 unscaled 时间：影子模式慢放或结算冻结时依然看得见。
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 2.8f);

            Vector3 foot = _anchor.position;
            foot.y -= _footDrop;
            PresentationLines.SetCircle(_ring, foot, _ringRadius * pulse, _groundOffset);

            float alpha = _ringColor.a * (0.62f + 0.38f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 1.9f)));
            WhiteBoxVisuals.SetColor(_ringMaterial, new Color(_ringColor.r, _ringColor.g, _ringColor.b, alpha));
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
            if (_ring != null && _ring.enabled != visible) _ring.enabled = visible;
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
