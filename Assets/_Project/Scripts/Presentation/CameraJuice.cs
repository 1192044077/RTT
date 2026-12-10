using DG.Tweening;
using DG.Tweening.Core;
using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 相机「手感」层：击杀顿挫（长焦急推 + 回弹）、镜头微震（噪声 roll / 位移）、警戒 / 受伤轻抖。
    /// <para>
    /// 挂 CameraRig、Main Camera 或任意空物体都行：开场逐级找一次 Camera（本物体 → 子级 → Camera.main
    /// → 场景任意相机），之后只读写它的 localPosition / localRotation，不改相机配置。Rig 每帧 Update 写基础值，
    /// 本组件在 LateUpdate 叠偏移，天然分层不打架。
    /// </para>
    /// <para>
    /// 补间一律 <c>SetUpdate(true)</c>：结算 timeScale=0、影子模式 0.35，用缩放时间会让顿挫「冻住」。
    /// LateUpdate 内只做浮点运算，不分配内存。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraJuice : MonoBehaviour
    {
        [SerializeField, Tooltip("调参表。留空则用默认值。")]
        private CameraJuiceSettings _settings = new CameraJuiceSettings();

        [SerializeField, Tooltip("要驱动的相机。留空时按「本物体 → 子级 → Camera.main → 场景内任意相机」逐级查找一次。")]
        private Camera _cameraOverride;

        private Transform _cameraTransform;
        private Camera _camera;
        private Quaternion _restRotation;
        private Vector3 _fallbackBasePosition;
        private float _baseFieldOfView;

        /// <summary>子相机有父节点时，Rig 每帧都会重写 localPosition，偏移直接叠加即可。</summary>
        private bool _parentOverwritesPosition;

        // 三个 0~1 的驱动量，由 DOTween 包裹；LateUpdate 只读不写。
        private float _shakeAmplitude;
        private float _punch;
        private float _fovAmount;

        // 当前这一次冲击的强度引用（每条事件可给不同档位）。
        private float _shakeAngleRef;
        private float _shakeDistanceRef;
        private float _punchDistanceRef;
        private float _fovKickRef;
        private Tween _shakeTween;
        private Tween _punchTween;
        private Tween _fovTween;
        private DOGetter<float> _getShake;
        private DOGetter<float> _getPunch;
        private DOGetter<float> _getFov;
        private DOSetter<float> _setShake;
        private DOSetter<float> _setPunch;
        private DOSetter<float> _setFov;

        private EventSubscription<GuardKilledEvent> _killSub;
        private EventSubscription<HeroKilledEvent> _deathSub;
        private EventSubscription<HeroDamagedEvent> _damagedSub;
        private EventSubscription<GuardStateChangedEvent> _guardStateSub;
        private EventSubscription<LevelEndedEvent> _levelEndedSub;

        private void Awake()
        {
            if (_settings == null) _settings = new CameraJuiceSettings();
            _settings.Sanitize();

            // 缓存委托：每次冲击复用同一份，避免为每条击杀新建 lambda。
            _getShake = () => _shakeAmplitude;
            _getPunch = () => _punch;
            _getFov = () => _fovAmount;
            _setShake = v => _shakeAmplitude = v;
            _setPunch = v => _punch = v;
            _setFov = v => _fovAmount = v;
        }

        private void Start()
        {
            ResolveCamera();
        }

        private void OnEnable()
        {
            _killSub = EventBus.Subscribe<GuardKilledEvent>(OnGuardKilled);
            _deathSub = EventBus.Subscribe<HeroKilledEvent>(OnHeroKilled);
            _damagedSub = EventBus.Subscribe<HeroDamagedEvent>(OnHeroDamaged);
            _guardStateSub = EventBus.Subscribe<GuardStateChangedEvent>(OnGuardStateChanged);
            _levelEndedSub = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _killSub.Dispose();
            _deathSub.Dispose();
            _damagedSub.Dispose();
            _guardStateSub.Dispose();
            _levelEndedSub.Dispose();
        }

        private void OnDestroy()
        {
            _shakeTween?.Kill();
            _punchTween?.Kill();
            _fovTween?.Kill();

            // 别把中间态留在相机上：重载关卡时不该带着上一局的抖动。
            if (_cameraTransform != null)
            {
                _cameraTransform.localRotation = _restRotation;
                if (!_parentOverwritesPosition) _cameraTransform.localPosition = _fallbackBasePosition;
            }

            if (_camera != null) _camera.fieldOfView = _baseFieldOfView;
        }

        private void ResolveCamera()
        {
            if (_cameraTransform != null) return;

            Camera cam = _cameraOverride;
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null) cam = GetComponentInChildren<Camera>(true);
            // 挂到独立的空物体（如 PresentationJuice）上时上面三级都会落空，这里再兜两级：
            // 先取带 MainCamera 标签的主相机，最后才在场景里找任意相机。
            if (cam == null) cam = Camera.main;
            if (cam == null) cam = FindObjectOfType<Camera>();

            if (cam == null)
            {
                Debug.LogError("[CameraJuice] 场景中没有任何 Camera，镜头反馈已禁用。", this);
                enabled = false;
                return;
            }

            if (_cameraOverride == null) _cameraOverride = cam;

            _camera = cam;
            _cameraTransform = cam.transform;
            _restRotation = _cameraTransform.localRotation;
            _fallbackBasePosition = _cameraTransform.localPosition;
            _baseFieldOfView = cam.fieldOfView;

            // 有父节点 = CameraRig 每帧写 localPosition，此时用叠加；无父节点才需要自己记基准值。
            _parentOverwritesPosition = _cameraTransform.parent != null;
        }

        private void LateUpdate()
        {
            if (_cameraTransform == null) return;

            Vector3 offset = Vector3.zero;
            Quaternion shakeRotation = Quaternion.identity;

            if (_shakeAmplitude > 0.0001f)
            {
                float t = Time.unscaledTime * _settings.NoiseFrequency;

                // 三条互不相关的 Perlin 采样：连续抖动看着像镜头被撞，而不是 Random 的电子抖。
                float nx = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f;
                float ny = (Mathf.PerlinNoise(0.71f, t) - 0.5f) * 2f;
                float rollNoise = (Mathf.PerlinNoise(t * 0.83f, t * 1.17f) - 0.5f) * 2f;

                float amp = _shakeAmplitude;
                offset = new Vector3(nx, ny, 0f) * (_shakeDistanceRef * amp);
                shakeRotation = Quaternion.Euler(ny * _shakeAngleRef * amp, 0f, rollNoise * _shakeAngleRef * amp);
            }

            // 推近 = 沿本地 -Z 缩短距离；俯视 RTS 里这就是「怼近」的直觉表达。
            offset.z -= _punch * _punchDistanceRef;

            // Rig 的 Update 已把 localPosition 重写回 (0,0,-distance)，叠加不会跨帧累积。
            if (_parentOverwritesPosition) _cameraTransform.localPosition += offset;
            else _cameraTransform.localPosition = _fallbackBasePosition + offset;

            _cameraTransform.localRotation = _restRotation * shakeRotation;

            if (_camera != null) _camera.fieldOfView = _baseFieldOfView - _fovKickRef * _fovAmount;
        }

        private void OnGuardKilled(GuardKilledEvent evt)
        {
            PlayImpact(_settings.PunchDistance, _settings.KillShakeAngle,
                _settings.KillShakeDistance, _settings.KillShakeDuration, _settings.FovKick);
        }

        private void OnHeroKilled(HeroKilledEvent evt)
        {
            // 阵亡比击杀更「重」：更深的推近 + 更大的抖动，一局只会遇到一次。
            PlayImpact(_settings.PunchDistance * 1.4f, _settings.DeathShakeAngle,
                _settings.KillShakeDistance * 1.6f, _settings.DeathShakeDuration, _settings.FovKick * 1.5f);
        }

        private void OnHeroDamaged(HeroDamagedEvent evt)
        {
            // 受伤只抖不怼：推近留给击杀，否则"掉血"和"打死人"的手感会混淆。
            PlayImpact(0f, _settings.HurtShakeAngle, _settings.KillShakeDistance * 0.35f,
                _settings.HurtShakeDuration, 0f);
        }

        private void OnGuardStateChanged(GuardStateChangedEvent evt)        {
            if (evt.Current != GuardStateType.Alert || evt.Previous == GuardStateType.Alert) return;

            // 只抖不推近：警戒是「警告」不是「打击」，加焦距会让玩家误判成击杀。
            PlayImpact(0f, _settings.AlertShakeAngle, _settings.KillShakeDistance * 0.5f,
                _settings.AlertShakeDuration, 0f);
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            // 结算给一次很轻的顿挫，把视线钉在弹窗上，别抢结算面板的戏。
            PlayImpact(_settings.PunchDistance * 0.6f, _settings.KillShakeAngle * 0.5f,
                _settings.KillShakeDistance * 0.5f, _settings.KillShakeDuration, 0f);
        }

        /// <summary>触发一次冲击。<paramref name="punchDistance"/> 为 0 时只抖动不推近。</summary>
        private void PlayImpact(float punchDistance, float shakeAngle, float shakeDistance,
            float shakeDuration, float fovKick)
        {
            _punchDistanceRef = punchDistance;
            _shakeAngleRef = shakeAngle;
            _shakeDistanceRef = shakeDistance;
            _fovKickRef = fovKick;

            _punchTween?.Kill();
            if (punchDistance > 0.0001f)
            {
                // 快进慢出：0.06s 推到底、0.2s 弹回来，这是「顿挫」的关键比例。
                _punchTween = DOTween.Sequence()
                    .Append(DOTween.To(_getPunch, _setPunch, 1f, _settings.PunchInDuration).SetEase(Ease.OutQuad))
                    .Append(DOTween.To(_getPunch, _setPunch, 0f, _settings.PunchOutDuration).SetEase(Ease.InQuad))
                    .SetUpdate(true);
            }

            _shakeTween?.Kill();
            _shakeAmplitude = 1f;
            _shakeTween = DOTween.To(_getShake, _setShake, 0f, shakeDuration).SetEase(Ease.OutQuad).SetUpdate(true);

            _fovTween?.Kill();
            if (fovKick > 0.0001f)
            {
                _fovTween = DOTween.Sequence()
                    .Append(DOTween.To(_getFov, _setFov, 1f, _settings.PunchInDuration).SetEase(Ease.OutQuad))
                    .Append(DOTween.To(_getFov, _setFov, 0f, _settings.PunchOutDuration * 1.5f).SetEase(Ease.InQuad))
                    .SetUpdate(true);
            }
        }
    }
}
