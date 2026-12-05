using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 英雄本体的白盒反馈：蹲伏时纵压缩放 + 变色，草丛隐身时切半透明。
    /// 全部状态来自事件（<see cref="StanceChangedEvent"/> / <see cref="HeroStealthChangedEvent"/>），
    /// 不轮询 <see cref="HeroMotor"/> 的任何运行时状态。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroBodyFeedback : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("被缩放的视觉节点，留空时使用渲染器所在节点。")]
        private Transform _visualTransform;

        [Header("蹲伏")]
        [SerializeField]
        [Min(0.1f)]
        [Tooltip("蹲伏时纵向缩放比例。")]
        private float _crouchScaleY = 0.6f;

        [SerializeField]
        [Tooltip("蹲伏时的着色，与站立色做插值。")]
        private Color _crouchTint = new Color(0.72f, 0.55f, 0.38f, 1f);

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("姿态过渡速度，越大越干脆。")]
        private float _crouchSpeed = 12f;

        [Header("隐身")]
        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("隐身时的最终透明度。")]
        private float _hiddenAlpha = 0.45f;

        [SerializeField]
        [Min(0.1f)]
        [Tooltip("透明度过渡速度。")]
        private float _alphaSpeed = 10f;

        private EventSubscription<StanceChangedEvent> _stanceSubscription;
        private EventSubscription<HeroStealthChangedEvent> _stealthSubscription;

        private MeshRenderer _renderer;
        private Material _material;
        private Color _baseColor = Color.white;

        private float _targetCrouch;
        private float _crouchBlend;
        private float _targetAlpha = 1f;
        private float _alpha = 1f;

        // 用于跳过"状态已稳定"的帧，避免每帧都写材质与 Transform。
        private float _appliedCrouch = -1f;
        private float _appliedAlpha = -1f;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_hero == null) _hero = GetComponentInParent<HeroUnit>();

            // 先找同物体，再找子级（含未激活）：英雄的渲染节点可能被拆到子物体下。
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>(true);

            if (_hero == null || _renderer == null)
            {
                string missing = _hero == null ? "HeroUnit" : string.Empty;
                if (_renderer == null) missing += (missing.Length > 0 ? " 与 " : string.Empty) + "MeshRenderer";

                Debug.LogError(
                    $"[HeroBodyFeedback] {name} 上找不到 {missing}，组件已禁用。\n" +
                    "本组件必须挂在英雄本体（带 HeroUnit 的那个物体）上，挂在场景空物体上是无效的。", this);
                enabled = false;
                return;
            }

            // 必须用实例化材质：改 sharedMaterial 会把另一个英雄一起改掉。
            _material = _renderer.material;
            _baseColor = WhiteBoxVisuals.GetColor(_material);

            if (_visualTransform == null) _visualTransform = _renderer.transform;
        }

        private void OnEnable()
        {
            _stanceSubscription = EventBus.Subscribe<StanceChangedEvent>(OnStanceChanged);
            _stealthSubscription = EventBus.Subscribe<HeroStealthChangedEvent>(OnStealthChanged);
        }

        private void OnDisable()
        {
            _stanceSubscription.Dispose();
            _stealthSubscription.Dispose();

            RestoreVisual();
        }

        /// <summary>即使组件从未被禁用过，也保证订阅被完整解除。</summary>
        private void OnDestroy()
        {
            _stanceSubscription.Dispose();
            _stealthSubscription.Dispose();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            // 指数插值：与帧率无关，比 Lerp(current, target, k * dt) 更稳定。
            _crouchBlend = Mathf.Lerp(_crouchBlend, _targetCrouch, 1f - Mathf.Exp(-_crouchSpeed * deltaTime));
            _alpha = Mathf.Lerp(_alpha, _targetAlpha, 1f - Mathf.Exp(-_alphaSpeed * deltaTime));

            if (Mathf.Abs(_crouchBlend - _appliedCrouch) <= 0.001f
                && Mathf.Abs(_alpha - _appliedAlpha) <= 0.001f)
            {
                return;
            }

            ApplyVisual();
        }

        private void OnStanceChanged(StanceChangedEvent evt)
        {
            if (evt.Hero != _hero.Id) return;

            _targetCrouch = evt.IsCrouching ? 1f : 0f;
        }

        private void OnStealthChanged(HeroStealthChangedEvent evt)
        {
            if (evt.Hero != _hero.Id) return;

            _targetAlpha = evt.IsHidden ? _hiddenAlpha : 1f;

            // 透明模式只在状态边沿切换一次，不是每帧改材质关键字。
            WhiteBoxVisuals.SetTransparent(_material, evt.IsHidden);
        }

        private void ApplyVisual()
        {
            _appliedCrouch = _crouchBlend;
            _appliedAlpha = _alpha;

            Vector3 scale = _visualTransform.localScale;
            scale.y = Mathf.Lerp(1f, _crouchScaleY, _crouchBlend);
            _visualTransform.localScale = scale;

            Color color = Color.Lerp(_baseColor, _crouchTint, _crouchBlend);
            color.a = _alpha;
            WhiteBoxVisuals.SetColor(_material, color);
        }

        /// <summary>被禁用或销毁时还原视觉，避免留下"压缩且半透明"的残影。</summary>
        private void RestoreVisual()
        {
            if (_material == null) return;

            WhiteBoxVisuals.SetTransparent(_material, false);

            Color color = _baseColor;
            color.a = 1f;
            WhiteBoxVisuals.SetColor(_material, color);

            if (_visualTransform != null)
            {
                Vector3 scale = _visualTransform.localScale;
                scale.y = 1f;
                _visualTransform.localScale = scale;
            }

            _targetCrouch = 0f;
            _crouchBlend = 0f;
            _targetAlpha = 1f;
            _alpha = 1f;
            _appliedCrouch = -1f;
            _appliedAlpha = -1f;
        }
    }
}
