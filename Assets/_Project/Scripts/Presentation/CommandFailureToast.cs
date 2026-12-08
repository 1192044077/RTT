using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 指令失败提示：屏幕中下方一行短文字，1.4 秒后淡出。
    /// <para>
    /// 订阅 <see cref="CommandFailedEvent"/>，把枚举翻成玩家能读的话（"冷却中""视线受阻"）。
    /// 放在屏幕中下方而不是英雄头顶：俯视角下多英雄同时失败时头顶提示会重叠，镜头拉远后字也看不清。
    /// </para>
    /// <para>
    /// 文案只在事件发生时拼一次（每秒最多几次），淡出只改 <see cref="TextMesh.color"/> 的 alpha，
    /// 运行中不产生分配。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommandFailureToast : MonoBehaviour
    {
        private const float HudDepth = 0.5f;
        private const float ToastSeconds = 1.4f;
        private const float FadeSeconds = 0.35f;
        private const float HeightRatio = -0.55f;

        [Header("引用")]
        [SerializeField]
        [Tooltip("挂载提示文字的相机，留空时用 Camera.main。")]
        private Camera _camera;

        [Header("外观")]
        [SerializeField]
        [Tooltip("提示文字颜色。")]
        private Color _color = new Color(1f, 0.6f, 0.45f, 0.98f);

        [SerializeField]
        [Tooltip("提示文字的行高占屏幕高度的比例。0.05 ≈ 1080p 下 54px；觉得大调到 0.04。")]
        private float _textHeightRatio = 0.05f;

        private Transform _root;
        private TextMesh _text;
        private EventSubscription<CommandFailedEvent> _failedSubscription;

        private float _remaining;
        private float _appliedHalfHeight = -1f;
        private float _appliedAspect = -1f;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;

            if (_camera == null)
            {
                Debug.LogError("[CommandFailureToast] 场景里没有 MainCamera，组件已禁用。", this);
                enabled = false;
                return;
            }

            var rootObject = new GameObject("CommandToast");
            _root = rootObject.transform;
            _root.SetParent(_camera.transform, false);

            _text = HudGfx.CreateText("Toast", _root, _color);
            _text.gameObject.SetActive(false);

            ApplyLayout(force: true);
        }

        private void OnEnable()
        {
            _failedSubscription = EventBus.Subscribe<CommandFailedEvent>(OnCommandFailed);
        }

        private void OnDisable()
        {
            _failedSubscription.Dispose();

            _remaining = 0f;
            if (_text != null) _text.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            ApplyLayout(force: false);

            if (_remaining <= 0f) return;

            // 用非缩放时间：影子模式把 timeScale 压到 0.5，用 deltaTime 会让提示淡出慢一倍。
            _remaining -= Time.unscaledDeltaTime;

            if (_remaining <= 0f)
            {
                _text.gameObject.SetActive(false);
                return;
            }

            Color color = _color;
            color.a *= Mathf.Clamp01(_remaining / FadeSeconds);
            _text.color = color;
        }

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

            if (_text == null) return;

            _text.transform.localPosition = new Vector3(0f, halfHeight * HeightRatio, HudDepth * 0.98f);
            _text.transform.localScale = Vector3.one * HudGfx.TextScaleForScreenHeight(_camera, HudDepth, _textHeightRatio);
        }

        private void OnCommandFailed(CommandFailedEvent evt)
        {
            if (_text == null) return;

            _text.text = $"{DescribeHero(evt.Hero)} · {DescribeSkill(evt.Skill)}：{DescribeReason(evt.Reason)}";
            _text.color = _color;
            _text.gameObject.SetActive(true);

            _remaining = ToastSeconds;
        }

        private void OnDestroy()
        {
            _failedSubscription.Dispose();

            if (_root != null) Destroy(_root.gameObject);
        }

        private static string DescribeHero(HeroId hero) => hero == HeroId.Crow ? "鸦" : "刃";

        private static string DescribeSkill(SkillType skill)
        {
            switch (skill)
            {
                case SkillType.Assassinate: return "暗杀";
                case SkillType.CarryCorpse: return "藏尸";
                case SkillType.ThrowStone: return "投石";
                case SkillType.RangedKill: return "飞刀";
                default: return "移动";
            }
        }

        private static string DescribeReason(CommandFailReason reason)
        {
            switch (reason)
            {
                case CommandFailReason.NoTarget: return "没有目标";
                case CommandFailReason.InvalidTarget: return "目标不合法";
                case CommandFailReason.TargetDead: return "目标已死亡";
                case CommandFailReason.OutOfRange: return "超出射程";
                case CommandFailReason.OnCooldown: return "冷却中";
                case CommandFailReason.LineOfSightBlocked: return "视线受阻";
                case CommandFailReason.PathNotFound: return "无法抵达";
                case CommandFailReason.HeroUnavailable: return "英雄不可用";
                case CommandFailReason.StaleCommand: return "目标已失效";
                default: return "指令失败";
            }
        }
    }
}
