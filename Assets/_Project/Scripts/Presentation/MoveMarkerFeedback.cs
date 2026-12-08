using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 移动指令落点反馈：订阅 <see cref="CommandStartedEvent"/>，在目标点短暂显示一个标记后淡出。
    /// 标记对象只创建一次并复用，点击本身不产生任何内存分配。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MoveMarkerFeedback : MonoBehaviour
    {
        [Header("标记")]
        [SerializeField]
        [Min(0.1f)]
        [Tooltip("标记直径（米）。")]
        private float _diameter = 0.8f;

        [SerializeField]
        [Min(0.001f)]
        [Tooltip("标记厚度（米）。")]
        private float _thickness = 0.02f;

        [SerializeField]
        [Min(0.05f)]
        [Tooltip("标记存在时长（秒）。")]
        private float _duration = 0.6f;

        [SerializeField]
        [Tooltip("离地高度偏移，避免与地面 Z-Fighting。")]
        private float _groundOffset = 0.02f;

        [SerializeField]
        [Tooltip("标记颜色（含透明度）。")]
        private Color _color = new Color(1f, 0.72f, 0.2f, 0.9f);

        private EventSubscription<CommandStartedEvent> _commandSubscription;
        private GameObject _marker;
        private Transform _markerTransform;
        private Material _material;
        private float _remaining;

        private void Awake()
        {
            _material = WhiteBoxVisuals.CreateTransparentMaterial(_color);
            if (_material == null) return;

            _marker = WhiteBoxVisuals.CreateDisc("MoveMarker", _diameter, _thickness, _material);
            _markerTransform = _marker.transform;
            _marker.SetActive(false);
        }

        private void OnEnable()
        {
            _commandSubscription = EventBus.Subscribe<CommandStartedEvent>(OnCommandStarted);
        }

        private void OnDisable()
        {
            _commandSubscription.Dispose();
        }

        /// <summary>即使组件从未被禁用过，也保证订阅被完整解除；同时回收运行时创建的标记与材质。</summary>
        private void OnDestroy()
        {
            _commandSubscription.Dispose();

            // 标记是 CreatePrimitive 出来的、材质是 new Material，都不归场景管理，必须自己收。
            if (_marker != null) Destroy(_marker);
            if (_material != null) Destroy(_material);
        }

        private void Update()
        {
            if (_remaining <= 0f) return;

            _remaining -= Time.deltaTime;

            if (_remaining <= 0f)
            {
                _marker.SetActive(false);
                return;
            }

            // 线性淡出：剩余时间越少越透明。
            Color color = _color;
            color.a *= _remaining / _duration;
            WhiteBoxVisuals.SetColor(_material, color);
        }

        private void OnCommandStarted(CommandStartedEvent evt)
        {
            if (_marker == null) return;

            // 只响应移动指令：技能的目标点是"打谁 / 扔哪"，在守卫脚下弹一个黄色移动圆盘
            // 会让人误以为英雄要走过去，而且会和瞄准预览、幽灵残影叠在一起。
            if (evt.Skill != SkillType.None) return;

            _markerTransform.position = evt.TargetPosition + Vector3.up * _groundOffset;
            _remaining = _duration;

            WhiteBoxVisuals.SetColor(_material, _color);
            _marker.SetActive(true);
        }
    }
}
