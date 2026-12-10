using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 守卫听觉传感器：订阅 <see cref="SoundEmittedEvent"/>，用 NavMesh 路径长度判断声音是否被墙阻隔。
    /// <para>
    /// 判定链（对应 SYSTEM_SPEC 2.2）：
    /// 1. XZ 直线距离超过传播半径 → 直接忽略（粗筛，绝大多数远处声音在这里就被丢掉）；
    /// 2. <c>NavMesh.CalculatePath</c> 失败 / 路径未完整到达 → 视为被墙阻隔；
    /// 3. 路径总长 &gt; 传播半径 × 倍率（默认 1.3）→ 绕路太远，视为被墙阻隔；
    /// 4. 通过 → 记录声源坐标 / 类型 / 时间，等状态机来取。
    /// </para>
    /// <para>
    /// 为什么用路径长度而不是直线：同一堵墙两侧直线 5m、绕行 15m，直线判定会"隔墙吸人"。
    /// 路径长度天然把墙体厚度与绕行成本算进去。
    /// </para>
    /// <para>
    /// 本组件没有 Update：完全事件驱动，闲时零开销。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HearingSensor : MonoBehaviour
    {
        [Header("配置")]
        [SerializeField]
        [Tooltip("听觉参数来源（路径倍率）。留空时从同物体 VisionSensor 的配置回退。")]
        private GuardPerceptionConfigSO _config;

        [SerializeField]
        [Tooltip("配置回退来源，留空时从同物体查找。")]
        private VisionSensor _visionSensor;

        [Header("调试")]
        [SerializeField]
        [Tooltip("在 Console 打印每次声音的判定结果（听见 / 太远 / 路径无效 / 绕路）。仅供排查，正式演示请关闭。")]
        private bool _logHeardSounds;

        private EventSubscription<SoundEmittedEvent> _subscription;

        // 复用的路径对象：CalculatePath 会填充它，避免每次声音都 new 一个 NavMeshPath。
        private NavMeshPath _path;

        // 角点缓冲：GetCornersNonAlloc 直接写进来，避免 path.corners 每次拷贝一份数组。
        // 32 个角点对本 Demo 的走廊式关卡绰绰有余（粗筛已限制声源在半径内）；
        // 万一超出，路径长度只会被低估（更容易听见），不会越界——下面的 Min 是硬性防线。
        private readonly Vector3[] _pathCorners = new Vector3[32];

        private bool _hasHeard;
        private Vector3 _lastHeardPosition;
        private SoundType _lastHeardType;
        private float _lastHeardTime;

        /// <summary>是否有一条尚未被状态机消费的听觉线索。</summary>
        public bool HasHeardSound => _hasHeard;

        /// <summary>最近一次听见的声源坐标。</summary>
        public Vector3 LastHeardPosition => _lastHeardPosition;

        /// <summary>最近一次听见的声音类型。</summary>
        public SoundType LastHeardType => _lastHeardType;

        /// <summary>最近一次听见的时间（Time.time）。</summary>
        public float LastHeardTime => _lastHeardTime;

        /// <summary>实际使用的配置。</summary>
        public GuardPerceptionConfigSO Config => _config;

        private void Awake()
        {
            if (_visionSensor == null) _visionSensor = GetComponent<VisionSensor>();
            if (_config == null && _visionSensor != null) _config = _visionSensor.Config;

            if (_config == null)
            {
                Debug.LogError(
                    $"[HearingSensor] {name} 未绑定 GuardPerceptionConfigSO，同物体上也没有可回退的 VisionSensor，组件已禁用。", this);
                enabled = false;
                return;
            }

            _path = new NavMeshPath();
        }

        private void OnEnable()
        {
            _subscription = EventBus.Subscribe<SoundEmittedEvent>(OnSoundEmitted);
        }

        private void OnDisable()
        {
            _subscription.Dispose();
        }

        /// <summary>即使组件从未被禁用过，也保证订阅被完整解除。</summary>
        private void OnDestroy()
        {
            _subscription.Dispose();
        }

        /// <summary>
        /// 取走一条听觉线索。状态机切到 Suspicious 时调用一次，取完即清标志，避免反复触发。
        /// </summary>
        public bool TryConsumeHeardSound(out Vector3 position, out SoundType type)
        {
            if (!_hasHeard)
            {
                position = default;
                type = default;
                return false;
            }

            _hasHeard = false;
            position = _lastHeardPosition;
            type = _lastHeardType;
            return true;
        }

        private void OnSoundEmitted(SoundEmittedEvent evt)
        {
            // 1) 直线距离粗筛（只看 XZ：声音在地面传播，守卫与声源的高差无意义）。
            Vector3 offset = evt.Position - transform.position;
            offset.y = 0f;
            float straightDistance = offset.magnitude;

            if (straightDistance > evt.Radius)
            {
                LogReject(evt, $"直线 {straightDistance:F1}m > 半径 {evt.Radius:F1}m");
                return;
            }

            // 2) 路径校验。走廊式关卡里这是唯一能区分"墙那边"与"墙这边"的手段。
            if (!NavMesh.CalculatePath(transform.position, evt.Position, NavMesh.AllAreas, _path))
            {
                LogReject(evt, "NavMesh 算路失败（守卫或声源不在 NavMesh 上）");
                return;
            }

            if (_path.status != NavMeshPathStatus.PathComplete)
            {
                LogReject(evt, $"路径不完整（{_path.status}），声源不可达");
                return;
            }

            float pathLength = MeasurePathLength(_path);
            float permittedLength = evt.Radius * _config.HearingPathLengthMultiplier;

            if (pathLength > permittedLength)
            {
                LogReject(evt, $"绕路 {pathLength:F1}m > 允许 {permittedLength:F1}m（{evt.Radius:F1} × {_config.HearingPathLengthMultiplier:F2}）");
                return;
            }

            _hasHeard = true;
            _lastHeardPosition = evt.Position;
            _lastHeardType = evt.Type;
            _lastHeardTime = Time.time;

            if (_logHeardSounds)
            {
                GameLog.Verbose($"[HearingSensor] {name} 听见 {evt.Type}：直线 {straightDistance:F1}m / 路径 {pathLength:F1}m → {evt.Position}");
            }
        }

        /// <summary>
        /// 路径总长。用 <c>GetCornersNonAlloc</c> 写入预分配缓冲，不再访问 <c>path.corners</c>（那个属性每次都会拷贝数组）。
        /// <para>
        /// 返回值是"路径角点总数"而非写入数量，角点超过缓冲长度时会大于数组长度，
        /// 因此必须用 <see cref="Mathf.Min"/> 夹一次上界，否则遍历会越界。
        /// </para>
        /// </summary>
        private float MeasurePathLength(NavMeshPath path)
        {
            int cornerCount = path.GetCornersNonAlloc(_pathCorners);
            int usable = Mathf.Min(cornerCount, _pathCorners.Length);

            float length = 0f;

            for (int i = 1; i < usable; i++)
            {
                length += Vector3.Distance(_pathCorners[i - 1], _pathCorners[i]);
            }

            return length;
        }

        private void LogReject(SoundEmittedEvent evt, string reason)
        {
            if (!_logHeardSounds) return;

            GameLog.Verbose($"[HearingSensor] {name} 忽略 {evt.Type}：{reason}");
        }

        private void OnDrawGizmosSelected()
        {
            if (!_hasHeard) return;

            // 最近一次听见的声源（黄点 + 连线），便于在 Scene 视图核对调查点是否合理。
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(_lastHeardPosition, 0.35f);
            Gizmos.DrawLine(transform.position, _lastHeardPosition);
        }
    }
}
