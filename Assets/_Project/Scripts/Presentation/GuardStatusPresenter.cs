using RTT.AI.Perception;
using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Core.Events;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 守卫头顶的世界空间状态标识：起疑时黄色 <c>?</c>、警戒时红色 <c>!</c>，并附带警戒进度条。
    /// <para>
    /// 显示条件是"已起疑"而非状态枚举：巡逻守卫看到英雄会停在 Patrol 盯人、警戒照样上涨，
    /// 这时也必须是问号，否则玩家在警戒涨满前的整段窗口里看不到任何反馈。
    /// 唯一例外是 Dead——尸体不显示任何标识。
    /// </para>
    /// <para>
    /// 完全事件驱动：只订阅 <see cref="GuardStateChangedEvent"/> 与 <see cref="GuardAwarenessChangedEvent"/>，
    /// 不反向调用状态机。整个组件禁用后 AI 照常运行。
    /// </para>
    /// <para>
    /// 不使用 UGUI：<see cref="TextMesh"/> + <see cref="LineRenderer"/> 就够，省掉 Canvas、字体资产与 UGUI 依赖。
    /// 字符串只在状态切换时写一次，进度条只改端点坐标，运行中零分配。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GuardStatusPresenter : MonoBehaviour
    {
        private const float HeadHeight = 2.2f;
        private const float MarkHeight = 0.3f;
        private const float BarWidth = 0.9f;
        private const float BarThickness = 0.06f;
        private const float BarBelowMark = 0.05f;

        // 与 VisionSensor 的广播阈值一致：低于这个变化量不值得重建一次 UI。
        private const float AwarenessSyncEpsilon = 0.5f;

        // 警戒值超过这个量就算"已起疑"。巡逻守卫看到英雄时会停在 Patrol 状态盯着（不切 Suspicious），
        // 此时警戒值已经在上涨，头顶必须给出问号，否则玩家在整整一秒多钟里得不到任何反馈。
        private const float AwarenessVisibleThreshold = 0.5f;

        [Header("外观")]
        [SerializeField]
        [Tooltip("怀疑（Suspicious）时的标识颜色。")]
        private Color _suspiciousColor = new Color(1f, 0.82f, 0.15f);

        [SerializeField]
        [Tooltip("警戒（Alert）时的标识颜色。")]
        private Color _alertColor = new Color(1f, 0.28f, 0.2f);

        [SerializeField]
        [Tooltip("进度条底槽颜色（半透明黑）。")]
        private Color _barTrackColor = new Color(0f, 0f, 0f, 0.55f);

        [Header("调试")]
        [SerializeField]
        [Tooltip("每次刷新头顶标识时打印一行（状态 / 警戒值 / 显隐）。用于排查「该出现的符号没出现」。")]
        private bool _logStateChanges;

        // 主相机缓存：Camera.main 内部是 tag 查找，放进 LateUpdate 违反热路径红线。
        // 主相机是场景常驻物体，Awake 时取一次即可；运行期动态创建相机的话需要再赋值。
        private Camera _viewCamera;

        private Entry[] _entries;
        private Material _sharedMaterial;
        private EventSubscription<GuardStateChangedEvent> _stateSubscription;
        private EventSubscription<GuardAwarenessChangedEvent> _awarenessSubscription;

        private sealed class Entry
        {
            public GuardController Guard;
            public VisionSensor Sensor;
            public Transform Anchor;
            public TextMesh Mark;
            public LineRenderer Track;
            public LineRenderer Fill;
            public GuardStateType State;
            public float Awareness;
        }

        private void Awake()
        {
            _viewCamera = Camera.main;

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader == null)
            {
                Debug.LogError("[GuardStatusPresenter] 找不到 Sprites/Default Shader，头顶标识已禁用。", this);
                enabled = false;
                return;
            }

            // 所有 LineRenderer 共用一个材质，颜色由各自的 startColor/endColor 决定。
            _sharedMaterial = new Material(spriteShader);

            VisionSensor[] sensors = FindObjectsOfType<VisionSensor>();
            _entries = new Entry[sensors.Length];

            for (int i = 0; i < sensors.Length; i++)
            {
                _entries[i] = CreateEntry(sensors[i]);
            }
        }

        private void OnEnable()
        {
            _stateSubscription = EventBus.Subscribe<GuardStateChangedEvent>(OnStateChanged);
            _awarenessSubscription = EventBus.Subscribe<GuardAwarenessChangedEvent>(OnAwarenessChanged);
        }

        private void OnDisable()
        {
            _stateSubscription.Dispose();
            _awarenessSubscription.Dispose();
        }

        private void LateUpdate()
        {
            if (_entries == null) return;

            Quaternion rotation = _viewCamera != null ? _viewCamera.transform.rotation : Quaternion.identity;

            for (int i = 0; i < _entries.Length; i++)
            {
                Entry entry = _entries[i];
                if (entry == null) continue;

                // 兜底同步：事件可能因为 Awake 顺序、GuardId 尚未分配等原因漏掉一次，
                // 这里每帧读一次权威值，只在真的变了才重建 UI。事件仍是主驱动，这里只防漏。
                SyncEntry(entry);

                Transform anchor = entry.Anchor;

                // 传感器在 Awake 之后才被销毁 / 从未建出来时 Anchor 是空的，跳过而不是每帧抛 NRE。
                if (anchor == null) continue;
                if (!anchor.gameObject.activeSelf) continue;

                // 世界朝向对齐相机：文字与进度条始终正对玩家，不受守卫转身影响。
                if (_viewCamera != null) anchor.rotation = rotation;
            }
        }

        private void SyncEntry(Entry entry)
        {
            GuardStateType state = entry.Guard != null ? entry.Guard.CurrentState : entry.State;
            float awareness = entry.Sensor != null ? entry.Sensor.Awareness : entry.Awareness;

            if (state == entry.State && Mathf.Abs(awareness - entry.Awareness) < AwarenessSyncEpsilon) return;

            entry.State = state;
            entry.Awareness = awareness;
            Refresh(entry);
        }

        private void OnDestroy()
        {
            _stateSubscription.Dispose();
            _awarenessSubscription.Dispose();

            if (_entries != null)
            {
                for (int i = 0; i < _entries.Length; i++)
                {
                    if (_entries[i]?.Anchor != null) Destroy(_entries[i].Anchor.gameObject);
                }
            }

            if (_sharedMaterial != null) Destroy(_sharedMaterial);
        }

        private Entry CreateEntry(VisionSensor sensor)
        {
            GuardController guard = sensor.GetComponent<GuardController>();

            var entry = new Entry
            {
                Guard = guard,
                Sensor = sensor,
                State = guard != null ? guard.CurrentState : GuardStateType.Patrol,
                Awareness = sensor.Awareness,
            };

            var anchorObject = new GameObject($"GuardStatus_{sensor.GuardId}");
            anchorObject.transform.SetParent(sensor.transform, false);
            anchorObject.transform.localPosition = Vector3.up * HeadHeight;
            entry.Anchor = anchorObject.transform;

            entry.Mark = CreateMark(entry.Anchor);
            entry.Track = CreateBar(entry.Anchor, "BarTrack", Vector3.down * BarBelowMark);
            entry.Fill = CreateBar(entry.Anchor, "BarFill", Vector3.down * BarBelowMark);

            Refresh(entry);
            return entry;
        }

        private static TextMesh CreateMark(Transform parent)
        {
            var markObject = new GameObject("Mark");
            markObject.transform.SetParent(parent, false);
            markObject.transform.localPosition = Vector3.up * MarkHeight;

            var mark = markObject.AddComponent<TextMesh>();
            mark.text = string.Empty;
            mark.anchor = TextAnchor.MiddleCenter;
            mark.alignment = TextAlignment.Center;
            mark.fontSize = 64;
            mark.characterSize = 0.14f;
            mark.color = Color.white;

            // 2022 起内建 Arial 已移除，必须取 LegacyRuntime，否则 TextMesh 不显示任何东西。
            mark.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            return mark;
        }

        private LineRenderer CreateBar(Transform parent, string name, Vector3 localOffset)
        {
            var barObject = new GameObject(name);
            barObject.transform.SetParent(parent, false);
            barObject.transform.localPosition = localOffset;

            var line = barObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.startWidth = BarThickness;
            line.endWidth = BarThickness;
            line.material = _sharedMaterial;
            line.numCapVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;

            return line;
        }

        private void OnStateChanged(GuardStateChangedEvent evt)
        {
            Entry entry = Find(evt.GuardId);
            if (entry == null) return;

            entry.State = evt.Current;
            Refresh(entry);
        }

        private void OnAwarenessChanged(GuardAwarenessChangedEvent evt)
        {
            Entry entry = Find(evt.GuardId);
            if (entry == null) return;

            // 只跳过尸体：巡逻中盯人时警戒一样在涨，必须跟着刷新问号与进度条。
            if (entry.State == GuardStateType.Dead) return;

            entry.Awareness = evt.Current;
            Refresh(entry);
        }

        private Entry Find(int guardId)
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Sensor != null && _entries[i].Sensor.GuardId == guardId) return _entries[i];
            }

            return null;
        }

        /// <summary>把状态与警戒值落到头顶物件上。只在状态变化或警戒变化时调用，不是每帧。</summary>
        private void Refresh(Entry entry)
        {
            // 符号代表"守卫是否已起疑"，而不是"状态枚举"：
            // 巡逻中盯着英雄、调查声音、发现尸体时，警戒值都在涨或已被抬到下限，一律显示问号。
            bool dead = entry.State == GuardStateType.Dead;
            bool alert = entry.State == GuardStateType.Alert;
            bool suspicious = entry.State == GuardStateType.Suspicious
                              || entry.Awareness > AwarenessVisibleThreshold;

            bool visible = !dead && (alert || suspicious);

            entry.Anchor.gameObject.SetActive(visible);

            if (_logStateChanges)
            {
                Debug.Log(
                    $"[GuardStatus] #{entry.Sensor.GuardId} 状态={entry.State} 警戒={entry.Awareness:F1} 显示={visible}");
            }

            if (!visible) return;

            entry.Mark.text = alert ? "!" : "?";
            entry.Mark.color = alert ? _alertColor : _suspiciousColor;

            float half = BarWidth * 0.5f;
            float normalized = GuardAwareness.Normalize(entry.Awareness);

            entry.Track.startColor = _barTrackColor;
            entry.Track.endColor = _barTrackColor;
            entry.Track.SetPosition(0, new Vector3(-half, 0f, 0f));
            entry.Track.SetPosition(1, new Vector3(half, 0f, 0f));

            Color fillColor = alert ? _alertColor : _suspiciousColor;
            fillColor.a = 0.9f;

            entry.Fill.startColor = fillColor;
            entry.Fill.endColor = fillColor;
            entry.Fill.SetPosition(0, new Vector3(-half, 0f, 0f));

            // 至少留一小段：警戒刚过阈值时宽度接近 0，两点重合的 LineRenderer 会被剔掉，
            // 看起来像"只有底槽、没有填充"，会让人误判成进度条坏了。
            float fillWidth = Mathf.Max(BarWidth * normalized, BarThickness);
            entry.Fill.SetPosition(1, new Vector3(-half + fillWidth, 0f, 0f));
        }
    }
}
