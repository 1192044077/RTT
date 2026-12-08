using RTT.Core.Events;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 影子模式的屏幕层反馈：蓝色战术滤镜（暗角）+ 顶部状态条。
    /// <para>
    /// 刻意不用 UGUI：项目里其余表现层组件都走 <see cref="TextMesh"/> + 运行时图元，
    /// 引入 Canvas 会多出字体资产与 UGUI 程序集依赖。滤镜是一张挂在相机子物体下的 Quad，
    /// 贴图运行时生成（中心透明、四周蓝），尺寸在 <c>LateUpdate</c> 里按 FOV / 宽高比重算，
    /// 所以改分辨率或拉 FOV 都不会穿帮。
    /// </para>
    /// <para>
    /// 只订阅 <see cref="ShadowModeToggledEvent"/>：时间缩放取事件里的权威值（逻辑层已经写进
    /// <c>Time.timeScale</c>），表现层只负责显示，不再自己改全局状态。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShadowHud : MonoBehaviour
    {
        // 滤镜离相机的距离：必须大于近裁剪面（默认 0.3），否则会被裁掉。
        private const float HudDepth = 0.5f;
        private const int VignetteSize = 128;
        private const float VignetteInnerRadius = 0.55f;
        private const float AlphaSpeed = 8f;
        private const float StatusHeightRatio = 0.86f;

        [Header("引用")]
        [SerializeField]
        [Tooltip("挂载滤镜与文字的相机，留空时用 Camera.main。")]
        private Camera _camera;

        [Header("战术滤镜")]
        [SerializeField]
        [Tooltip("暗角颜色（alpha 为最强时的强度）。")]
        private Color _tintColor = new Color(0.32f, 0.58f, 1f, 0.55f);

        [Header("状态条")]
        [SerializeField]
        [Tooltip("状态条文字颜色。")]
        private Color _statusColor = new Color(0.78f, 0.92f, 1f, 0.95f);

        [SerializeField]
        [Tooltip("状态条文字的行高占屏幕高度的比例。0.04 ≈ 1080p 下 43px；觉得小可调到 0.05，觉得大调到 0.03。")]
        private float _textHeightRatio = 0.04f;

        private Transform _root;
        private GameObject _vignette;
        private Material _vignetteMaterial;
        private Texture2D _vignetteTexture;

        private GameObject _statusRoot;
        private GameObject _statusBackground;
        private TextMesh _statusText;
        private Material _statusMaterial;

        private EventSubscription<ShadowModeToggledEvent> _toggledSubscription;

        private float _vignetteAlpha;
        private float _appliedVignetteAlpha = -1f;
        private bool _vignetteTarget;
        private float _appliedHalfHeight = -1f;
        private float _appliedAspect = -1f;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;

            if (_camera == null)
            {
                Debug.LogError("[ShadowHud] 场景里没有 MainCamera，组件已禁用。", this);
                enabled = false;
                return;
            }

            Build();
            ApplyLayout(force: true);
        }

        private void OnEnable()
        {
            _toggledSubscription = EventBus.Subscribe<ShadowModeToggledEvent>(OnModeToggled);
        }

        private void OnDisable()
        {
            _toggledSubscription.Dispose();

            _vignetteTarget = false;
            _vignetteAlpha = 0f;
            // 置为无效值：下次启用时第一帧必定重写一次材质，不会残留上一次的强度。
            _appliedVignetteAlpha = -1f;
            SetVignetteVisible(false);
            if (_statusRoot != null) _statusRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            ApplyLayout(force: false);

            // 屏幕层动画一律用非缩放时间：影子模式 timeScale 0.5 时暗角淡入不该慢一倍。
            UpdateVignette(Time.unscaledDeltaTime);
        }

        private void Build()
        {
            var rootObject = new GameObject("ShadowHud");
            _root = rootObject.transform;
            _root.SetParent(_camera.transform, false);

            _vignetteTexture = HudGfx.CreateVignetteTexture(VignetteSize, VignetteInnerRadius);
            _vignetteMaterial = WhiteBoxVisuals.CreateTransparentMaterial(Color.white);

            if (_vignetteMaterial != null && _vignetteTexture != null)
            {
                if (_vignetteMaterial.HasProperty("_BaseMap")) _vignetteMaterial.SetTexture("_BaseMap", _vignetteTexture);
                if (_vignetteMaterial.HasProperty("_MainTex")) _vignetteMaterial.SetTexture("_MainTex", _vignetteTexture);
            }

            _vignette = HudGfx.CreateQuad("Vignette", _root, _vignetteMaterial, HudDepth);
            WhiteBoxVisuals.SetColor(_vignetteMaterial, new Color(_tintColor.r, _tintColor.g, _tintColor.b, 0f));

            _statusRoot = new GameObject("ShadowStatus");
            _statusRoot.transform.SetParent(_root, false);

            _statusMaterial = WhiteBoxVisuals.CreateTransparentMaterial(new Color(0.05f, 0.12f, 0.25f, 0.55f));
            _statusBackground = HudGfx.CreateQuad("StatusBg", _statusRoot.transform, _statusMaterial, 0f);

            _statusText = HudGfx.CreateText("StatusText", _statusRoot.transform, _statusColor);

            // 文字比底板再靠近相机一点点，避免同深度下的 z-fighting 闪烁。
            _statusText.transform.localPosition = new Vector3(0f, 0f, -0.002f);

            SetVignetteVisible(false);
            _statusRoot.SetActive(false);
        }

        /// <summary>按当前 FOV 与宽高比重算屏幕尺寸；只在真的变了才写 Transform。</summary>
        private void ApplyLayout(bool force)
        {
            float halfHeight = HudGfx.HalfHeight(_camera, HudDepth);
            float aspect = _camera.aspect;

            if (!force
                && Mathf.Abs(halfHeight - _appliedHalfHeight) < 0.0005f
                && Mathf.Abs(aspect - _appliedAspect) < 0.0005f)
            {
                return;
            }

            _appliedHalfHeight = halfHeight;
            _appliedAspect = aspect;

            float halfWidth = halfHeight * aspect;

            if (_vignette != null)
            {
                _vignette.transform.localPosition = new Vector3(0f, 0f, HudDepth);
                _vignette.transform.localScale = new Vector3(halfWidth * 2f, halfHeight * 2f, 1f);
            }

            if (_statusRoot != null)
            {
                _statusRoot.transform.localPosition = new Vector3(0f, halfHeight * StatusHeightRatio, HudDepth * 0.98f);
            }

            if (_statusBackground != null)
            {
                // 底板高度按文字行高的 1.7 倍走，字号改小时底板会跟着收，不会剩一大片空蓝色。
                float barHeight = HudGfx.TextScaleForScreenHeight(_camera, HudDepth, _textHeightRatio) * HudGfx.TextUnitHeight * 1.7f;
                _statusBackground.transform.localScale = new Vector3(halfWidth * 1.3f, barHeight, 1f);
            }

            if (_statusText != null)
            {
                _statusText.transform.localScale = Vector3.one * HudGfx.TextScaleForScreenHeight(_camera, HudDepth, _textHeightRatio);
            }
        }

        private void UpdateVignette(float deltaTime)
        {
            float target = _vignetteTarget ? 1f : 0f;
            _vignetteAlpha = Mathf.MoveTowards(_vignetteAlpha, target, AlphaSpeed * deltaTime);

            bool visible = _vignetteAlpha > 0.002f;
            SetVignetteVisible(visible);

            // 只在 alpha 真的变了才写材质：稳态（全亮或全暗）每帧写 _BaseColor 会打断 URP 批处理。
            if (!visible || Mathf.Abs(_vignetteAlpha - _appliedVignetteAlpha) < 0.004f) return;

            _appliedVignetteAlpha = _vignetteAlpha;
            WhiteBoxVisuals.SetColor(_vignetteMaterial,
                new Color(_tintColor.r, _tintColor.g, _tintColor.b, _tintColor.a * _vignetteAlpha));
        }

        private void OnModeToggled(ShadowModeToggledEvent evt)
        {
            _vignetteTarget = evt.Enabled;

            if (_statusRoot == null) return;

            _statusRoot.SetActive(evt.Enabled);
            if (!evt.Enabled) return;

            _statusText.text = $"影子模式   ·   {evt.TimeScale:0.00}x   ·   Enter 同步执行   ·   Esc 取消待命";
        }

        private void SetVignetteVisible(bool visible)
        {
            if (_vignette != null && _vignette.activeSelf != visible) _vignette.SetActive(visible);
        }

        private void OnDestroy()
        {
            _toggledSubscription.Dispose();

            if (_root != null) Destroy(_root.gameObject);
            if (_vignetteMaterial != null) Destroy(_vignetteMaterial);
            if (_vignetteTexture != null) Destroy(_vignetteTexture);
            if (_statusMaterial != null) Destroy(_statusMaterial);
        }
    }
}
