using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 技能瞄准预览（每英雄一个）：射程圈、投石落点的声波半径圈、目标标记与视线判定色。
    /// <para>
    /// 数据来源分两段：进入 / 退出瞄准订阅 <see cref="SkillTargetingChangedEvent"/>（事件管开关），
    /// 瞄准中的落点每帧读 <see cref="SkillTargetingController.CurrentTarget"/>（只读公开属性）。
    /// 为什么不给"落点变化"加事件：那是鼠标一动就变的高频数据，为此在 Core 里加一个每帧广播的事件
    /// 会污染事件契约；读一个只读属性更轻，而且 <see cref="SkillTargetingController"/> 本来每帧就在算它。
    /// </para>
    /// <para>
    /// 视线判定在表现层复算：用与指令同一份 <see cref="SkillConfigSO.AimHeight"/> 与
    /// <see cref="GameLayers.OccluderMask"/> 连线，只决定"标记染绿还是染红"，不参与任何判定结果。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillAimPreviewRenderer : MonoBehaviour
    {
        private const int RangeSegments = 72;
        private const int NoiseSegments = 56;
        private const float GroundOffset = 0.06f;
        private const float MarkDiameter = 0.75f;
        private const float DashLength = 0.35f;

        // 配置缺失时的兜底视线高度（与 SkillConfigSO 默认值一致）。
        private const float DefaultAimHeight = 1.1f;

        [Header("引用")]
        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("技能瞄准控制器，留空时从同物体获取。")]
        private SkillTargetingController _controller;

        [Header("颜色")]
        [SerializeField]
        [Tooltip("射程圈颜色。")]
        private Color _rangeColor = new Color(0.25f, 0.9f, 1f, 0.5f);

        [SerializeField]
        [Tooltip("落点声波半径圈颜色（仅投石这类有声响的技能显示）。")]
        private Color _noiseColor = new Color(1f, 0.62f, 0.2f, 0.7f);

        [SerializeField]
        [Tooltip("视线通畅时的目标标记颜色。")]
        private Color _clearColor = new Color(0.35f, 1f, 0.45f, 0.95f);

        [SerializeField]
        [Tooltip("视线被 Obstacle 遮挡时的目标标记颜色。")]
        private Color _blockedColor = new Color(1f, 0.3f, 0.25f, 0.95f);

        [SerializeField]
        [Tooltip("不要求视线的技能（投石 / 近战）用的中性颜色。")]
        private Color _neutralColor = new Color(0.9f, 0.95f, 1f, 0.85f);

        private LineRenderer _rangeLine;
        private LineRenderer _noiseLine;
        private LineRenderer _aimLine;
        private GameObject _mark;

        private Material _rangeMaterial;
        private Material _noiseMaterial;
        private Material _aimMaterial;
        private Material _markMaterial;

        private EventSubscription<SkillTargetingChangedEvent> _targetingSubscription;
        private Color _appliedAimColor;
        private bool _visible;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_controller == null) _controller = GetComponent<SkillTargetingController>();

            if (_hero == null || _controller == null)
            {
                Debug.LogError($"[SkillAimPreview] {name} 缺少 HeroUnit 或 SkillTargetingController，组件已禁用。", this);
                enabled = false;
                return;
            }

            _rangeMaterial = PresentationLines.CreateLineMaterial(_rangeColor, false);
            _noiseMaterial = PresentationLines.CreateLineMaterial(_noiseColor, false);
            _aimMaterial = PresentationLines.CreateLineMaterial(_neutralColor, true);
            _markMaterial = WhiteBoxVisuals.CreateTransparentMaterial(_neutralColor);

            _rangeLine = PresentationLines.CreateLine("AimRange", transform, 0.06f, _rangeMaterial, RangeSegments, true);
            _noiseLine = PresentationLines.CreateLine("AimNoise", transform, 0.05f, _noiseMaterial, NoiseSegments, true);
            _aimLine = PresentationLines.CreateLine("AimLine", transform, 0.04f, _aimMaterial, 2, false);
            _mark = WhiteBoxVisuals.CreateDisc("AimMark", MarkDiameter, 0.03f, _markMaterial);

            Hide();
        }

        private void OnEnable()
        {
            _targetingSubscription = EventBus.Subscribe<SkillTargetingChangedEvent>(OnTargetingChanged);
        }

        private void OnDisable()
        {
            _targetingSubscription.Dispose();
            Hide();
        }

        /// <summary>运行时创建的线 / 圆盘 / 材质都不归场景管理，必须自己回收。</summary>
        private void OnDestroy()
        {
            _targetingSubscription.Dispose();

            DestroyLine(_rangeLine);
            DestroyLine(_noiseLine);
            DestroyLine(_aimLine);
            if (_mark != null) Destroy(_mark);

            if (_rangeMaterial != null) Destroy(_rangeMaterial);
            if (_noiseMaterial != null) Destroy(_noiseMaterial);
            if (_aimMaterial != null) Destroy(_aimMaterial);
            if (_markMaterial != null) Destroy(_markMaterial);
        }

        /// <summary>
        /// 放在 LateUpdate：射程圈与虚线要贴着英雄、守卫本帧的最终坐标。
        /// <see cref="SkillTargetingController"/> 的执行顺序是 -50（Update），
        /// LateUpdate 读到的是它本帧算完的最终目标，不会慢一帧。
        /// </summary>
        private void LateUpdate()
        {
            if (_controller == null || !_controller.IsTargeting)
            {
                Hide();
                return;
            }

            if (!TryGetConfig(_controller.ActiveSkill, out SkillConfigSO config))
            {
                Hide();
                return;
            }

            Show();

            Vector3 heroPosition = transform.position;
            PresentationLines.SetCircle(_rangeLine, heroPosition, config.CastRange, GroundOffset);

            SkillTargetContext target = _controller.CurrentTarget;
            bool hasTarget = target.IsValid;

            _noiseLine.gameObject.SetActive(hasTarget && config.NoiseRadius > 0f);
            _aimLine.gameObject.SetActive(hasTarget);
            _mark.SetActive(hasTarget);

            if (!hasTarget) return;

            float aimHeight = config.AimHeight > 0f ? config.AimHeight : DefaultAimHeight;
            Color aimColor = ResolveAimColor(config, heroPosition, target.Position, aimHeight);

            if (config.NoiseRadius > 0f)
            {
                PresentationLines.SetCircle(_noiseLine, target.Position, config.NoiseRadius, GroundOffset);
            }

            // 虚线从胸口连到目标胸口：脚底连脚底会被台阶与矮掩体误判成遮挡（与指令层同一口径）。
            PresentationLines.SetDashedSegment(
                _aimLine,
                heroPosition + Vector3.up * aimHeight,
                target.Position + Vector3.up * aimHeight,
                DashLength);

            _mark.transform.position = target.Position + Vector3.up * GroundOffset;
            ApplyAimColor(aimColor);
        }

        /// <summary>目标标记与瞄准虚线的颜色：要求视线时按"通 / 挡"染色，否则用中性色。</summary>
        private Color ResolveAimColor(SkillConfigSO config, Vector3 heroPosition, Vector3 targetPosition, float aimHeight)
        {
            if (!config.RequiresLineOfSight) return _neutralColor;

            // 先判射程再判遮挡：指令层（SkillCommandFactory.TryCreateRangedKill）就是先 OutOfRange
            // 后 LineOfSightBlocked。顺序反过来会出现"射程外但视线通畅 → 标记绿"，
            // 点下去却报"超出射程"，玩家会以为判定坏了。
            float dx = heroPosition.x - targetPosition.x;
            float dz = heroPosition.z - targetPosition.z;
            if (Mathf.Sqrt(dx * dx + dz * dz) > config.CastRange) return _blockedColor;

            bool clear = !Physics.Linecast(
                heroPosition + Vector3.up * aimHeight,
                targetPosition + Vector3.up * aimHeight,
                GameLayers.OccluderMask,
                QueryTriggerInteraction.Ignore);

            return clear ? _clearColor : _blockedColor;
        }

        private void ApplyAimColor(Color color)
        {
            // 只在颜色真的变了才写材质：每帧写材质属性会打断 URP 的批处理。
            if (Mathf.Abs(color.r - _appliedAimColor.r) < 0.004f
                && Mathf.Abs(color.g - _appliedAimColor.g) < 0.004f
                && Mathf.Abs(color.b - _appliedAimColor.b) < 0.004f)
            {
                return;
            }

            _appliedAimColor = color;
            WhiteBoxVisuals.SetColor(_aimMaterial, color);
            WhiteBoxVisuals.SetColor(_markMaterial, color);
        }

        private bool TryGetConfig(SkillType skill, out SkillConfigSO config)
        {
            config = null;
            if (_hero == null || _hero.Config == null) return false;

            return _hero.Config.TryGetSkill(skill, out config);
        }

        private void OnTargetingChanged(SkillTargetingChangedEvent evt)
        {
            if (evt.Hero != _hero.Id) return;

            // 退出瞄准立刻隐藏；进入时等下一帧 Update 拿到落点再显示，避免闪一下原点。
            if (!evt.IsTargeting) Hide();
        }

        private void Show()
        {
            if (_visible) return;

            _visible = true;
            _rangeLine.gameObject.SetActive(true);
        }

        private void Hide()
        {
            if (!_visible && _rangeLine != null && !_rangeLine.gameObject.activeSelf) return;

            _visible = false;

            if (_rangeLine != null) _rangeLine.gameObject.SetActive(false);
            if (_noiseLine != null) _noiseLine.gameObject.SetActive(false);
            if (_aimLine != null) _aimLine.gameObject.SetActive(false);
            if (_mark != null) _mark.SetActive(false);
        }

        private static void DestroyLine(LineRenderer line)
        {
            if (line != null) Destroy(line.gameObject);
        }
    }
}
