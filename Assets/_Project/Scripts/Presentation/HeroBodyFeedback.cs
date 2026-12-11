using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 英雄本体的白盒反馈：蹲伏时纵向压缩 + 变色，草丛隐身时切半透明。
    /// 全部状态来自事件（<see cref="StanceChangedEvent"/> / <see cref="HeroStealthChangedEvent"/>），
    /// 不轮询 <see cref="HeroMotor"/> 的任何运行时状态。
    /// <para>
    /// <b>换成低模后蹲伏姿态由模型自带的 crouch 动画表达</b>，此时本组件不再压扁视觉节点
    /// （压扁会得到"矮胖人形"，而且和 <see cref="CharacterAnimationDriver"/> 的视觉根同步抢 Transform），
    /// 也不再做蹲伏染色、<b>不再做隐身半透明</b>（改由 X-Ray 剪影表现）。
    /// 压缩 / 变色 / 淡出只在没接动画驱动（纯白盒）时生效，作为旧场景的兜底。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroBodyFeedback : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("被缩放的视觉节点，留空时使用第一个渲染器所在节点。")]
        private Transform _visualTransform;

        [Header("蹲伏（仅在未接模型动画时生效）")]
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

        private HeroBodyMaterials _materials;

        // 模型接管姿态后既不再压缩，也不再染色。
        private bool _poseFromModel;

        private float _targetCrouch;
        private float _crouchBlend;
        private float _targetAlpha = 1f;
        private float _alpha = 1f;

        // 材质当前是否处于透明模式。显形时用它避免每帧重复切关键字。
        private bool _isTransparent;

        // 用于跳过"状态已稳定"的帧，避免每帧都写材质与 Transform。
        private float _appliedCrouch = -1f;
        private float _appliedAlpha = -1f;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_hero == null) _hero = GetComponentInParent<HeroUnit>();

            _materials = HeroBodyMaterials.Create(this);

            if (_hero == null || !_materials.IsValid)
            {
                string missing = _hero == null ? "HeroUnit" : string.Empty;
                if (!_materials.IsValid) missing += (missing.Length > 0 ? " 与 " : string.Empty) + "Renderer";

                Debug.LogError(
                    $"[HeroBodyFeedback] {name} 上找不到 {missing}，组件已禁用。\n" +
                    "本组件必须挂在英雄本体（带 HeroUnit 的那个物体）上，挂在场景空物体上是无效的。", this);
                enabled = false;
                return;
            }

            if (_visualTransform == null) _visualTransform = _materials.FirstTransform;

            // 有模型动画驱动时，蹲伏交给 crouch 片段，本组件只保留隐身透明度。
            _poseFromModel = GetComponentInChildren<HeroAnimationDriver>(true) != null;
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

        /// <summary>即使组件从未被禁用过，也保证订阅被完整解除，并回收运行时实例化的材质。</summary>
        private void OnDestroy()
        {
            _stanceSubscription.Dispose();
            _stealthSubscription.Dispose();

            _materials?.Destroy();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;

            // 指数插值：与帧率无关，比 Lerp(current, target, k * dt) 更稳定。
            _crouchBlend = Mathf.Lerp(_crouchBlend, _targetCrouch, 1f - Mathf.Exp(-_crouchSpeed * deltaTime));
            _alpha = Mathf.Lerp(_alpha, _targetAlpha, 1f - Mathf.Exp(-_alphaSpeed * deltaTime));

            // 显形淡入完全结束后才切回 Opaque：提前切会让半透明像素被当成不透明绘制，
            // 淡入过程直接不可见（也正是"离开草丛时透明度突变"的原因）。
            if (_isTransparent && _targetAlpha >= 0.999f && _alpha >= 0.999f)
            {
                _isTransparent = false;
                _materials.SetTransparent(false);

                // 强制再写一次颜色：alpha 必须真正落到材质上，否则残留在 0.999 附近。
                _appliedAlpha = -1f;
            }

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

            _targetCrouch = evt.IsCrouching && !_poseFromModel ? 1f : 0f;
        }

        private void OnStealthChanged(HeroStealthChangedEvent evt)
        {
            if (evt.Hero != _hero.Id) return;

            // 接了模型动画后，隐身表现交给 X-Ray 剪影：这里绝不能再把材质切成半透明。
            // 切透明会把材质推到 Transparent 队列，而 X-RaySilhouetteFeature 是按 RenderQueueRange 过滤角色的，
            // 一旦离开 Opaque 队列，剪影就整个消失——患者症状正是「蹲在草里只看得到武器，看不到自己的剪影」。
            _targetAlpha = evt.IsHidden && !_poseFromModel ? _hiddenAlpha : 1f;

            if (!evt.IsHidden || _poseFromModel) return; // 显形不急：等 Update 里的淡入结束再切回 Opaque

            if (_isTransparent) return;

            _isTransparent = true;
            _materials.SetTransparent(true);
        }

        private void ApplyVisual()
        {
            // Awake 因缺 HeroUnit / Renderer 提前退出时 _materials 可能为空（或被 Destroy 过），
            // 这里直接跳过：否则每帧都会在材质上抛 NRE，把 Console 刷满。
            if (_materials == null || !_materials.IsValid) return;

            _appliedCrouch = _crouchBlend;
            _appliedAlpha = _alpha;

            _materials.Apply(_crouchTint, _crouchBlend, _alpha, !_poseFromModel);

            if (_poseFromModel || _visualTransform == null) return;

            Vector3 scale = _visualTransform.localScale;
            scale.y = Mathf.Lerp(1f, _crouchScaleY, _crouchBlend);
            _visualTransform.localScale = scale;
        }

        /// <summary>被禁用或销毁时还原视觉，避免留下"压缩且半透明"的残影。</summary>
        private void RestoreVisual()
        {
            _isTransparent = false;
            _materials?.Restore();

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
