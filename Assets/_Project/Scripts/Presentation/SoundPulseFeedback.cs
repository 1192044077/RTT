using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 声音传播的地面可视化：订阅 <see cref="SoundEmittedEvent"/>，在声源处扩散一圈圆环并淡出。
    /// <para>
    /// 表现层只读事件，不参与"谁能听见"的判定——那是 <c>HearingSensor</c> 的职责。
    /// 所以这里的半径与颜色纯属视觉反馈，画多少不影响玩法结果。
    /// </para>
    /// <para>
    /// 用固定大小的对象池（4 个 <see cref="LineRenderer"/>）：发声频率很低，
    /// 池化后运行中不 new 任何对象，也不会每声都分配材质。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundPulseFeedback : MonoBehaviour
    {
        private const int PoolSize = 4;
        private const int Segments = 24;
        private const float Duration = 0.8f;
        private const float Thickness = 0.06f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("圆环离地高度（米），避免与地面 Z-Fighting。")]
        private float _groundOffset = 0.04f;

        private Pulse[] _pulses;
        private int _nextIndex;
        private Material _sharedMaterial;
        private EventSubscription<SoundEmittedEvent> _subscription;

        private sealed class Pulse
        {
            public LineRenderer Line;
            public Vector3 Position;
            public float Radius;
            public float Elapsed;
            public float PeakAlpha;
            public bool Active;
        }

        private void Awake()
        {
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader == null)
            {
                Debug.LogError("[SoundPulseFeedback] 找不到 Sprites/Default Shader，声波特效已禁用。", this);
                enabled = false;
                return;
            }

            _sharedMaterial = new Material(spriteShader);
            _pulses = new Pulse[PoolSize];

            for (int i = 0; i < PoolSize; i++)
            {
                _pulses[i] = CreatePulse(i);
            }
        }

        private void OnEnable()
        {
            _subscription = EventBus.Subscribe<SoundEmittedEvent>(OnSoundEmitted);
        }

        private void OnDisable()
        {
            _subscription.Dispose();
        }

        private void OnDestroy()
        {
            _subscription.Dispose();

            if (_sharedMaterial != null) Destroy(_sharedMaterial);
        }

        private Pulse CreatePulse(int index)
        {
            var pulseObject = new GameObject($"SoundPulse_{index}");
            pulseObject.transform.SetParent(transform, false);

            var line = pulseObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = Segments;
            line.startWidth = Thickness;
            line.endWidth = Thickness;
            line.material = _sharedMaterial;
            line.numCapVertices = 0;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;

            return new Pulse { Line = line };
        }

        private void OnSoundEmitted(SoundEmittedEvent evt)
        {
            if (_pulses == null) return;

            Pulse pulse = _pulses[_nextIndex];
            _nextIndex = (_nextIndex + 1) % _pulses.Length;

            pulse.Position = new Vector3(evt.Position.x, evt.Position.y + _groundOffset, evt.Position.z);
            pulse.Radius = Mathf.Max(0.2f, evt.Radius);
            pulse.Elapsed = 0f;
            pulse.Active = true;
            pulse.Line.enabled = true;

            Color color = ColorFor(evt.Type);
            pulse.PeakAlpha = color.a;
            pulse.Line.startColor = color;
            pulse.Line.endColor = color;
        }

        private void Update()
        {
            // Awake 找不到 Shader 时池子没建起来；OnEnable 却仍可能订阅到事件，
            // 这里与 OnSoundEmitted 一起判空，避免每帧 / 每次投石抛 NRE。
            if (_pulses == null) return;

            float deltaTime = Time.deltaTime;

            for (int i = 0; i < _pulses.Length; i++)
            {
                Pulse pulse = _pulses[i];
                if (!pulse.Active) continue;

                pulse.Elapsed += deltaTime;

                float progress = pulse.Elapsed / Duration;
                if (progress >= 1f)
                {
                    pulse.Active = false;
                    pulse.Line.enabled = false;
                    continue;
                }

                // 半径线性扩散、透明度同步淡出：扩散越远越淡，接近真实声波的视觉印象。
                float radius = pulse.Radius * progress;
                float alpha = pulse.PeakAlpha * (1f - progress);

                WriteCircle(pulse, radius, alpha);
            }
        }

        private static void WriteCircle(Pulse pulse, float radius, float alpha)
        {
            Vector3 center = pulse.Position;

            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                Vector3 point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

                pulse.Line.SetPosition(i, point);
            }

            Color color = pulse.Line.startColor;
            color.a = alpha;
            pulse.Line.startColor = color;
            pulse.Line.endColor = color;
        }

        /// <summary>按声音类型区分颜色，一眼看出响的是什么。</summary>
        private static Color ColorFor(SoundType type)
        {
            switch (type)
            {
                case SoundType.Footstep:
                    return new Color(0.6f, 0.9f, 1f, 0.8f);

                case SoundType.StoneThrow:
                    return new Color(1f, 0.85f, 0.3f, 0.9f);

                case SoundType.Gunshot:
                    return new Color(1f, 0.35f, 0.3f, 0.9f);

                default:
                    return new Color(1f, 1f, 1f, 0.8f);
            }
        }
    }
}
