using RTT.AI.Perception;
using RTT.Core;
using RTT.Data;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 守卫的装配点：统一持有 <see cref="NavMeshAgent"/>、<see cref="VisionSensor"/>、
    /// <see cref="HearingSensor"/> 与配置，并向状态暴露"移动 / 转向 / 到点判定"这类原语。
    /// <para>
    /// 刻意不在这里写任何"当警戒值满时切到 Alert"之类的判断——那是各状态 Tick 的职责。
    /// Controller 只做三件事：装配、把时间片转给状态机、把朝向插值真正写进 Transform。
    /// </para>
    /// <para>
    /// 朝向策略：`agent.updateRotation = false`，旋转完全由本类按配置角速度平滑执行，
    /// 避免 NavMeshAgent 与状态机同时控制旋转导致抖动。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class GuardController : MonoBehaviour
    {
        // 到达判定的速度阈值（米/秒）与方向退化阈值，属实现细节，不作为玩法参数暴露。
        private const float ArriveVelocityEpsilon = 0.01f;
        private const float DirectionSqrEpsilon = 1e-4f;

        [Header("配置")]
        [SerializeField]
        [Tooltip("移动 / 转向 / 到达判定参数，必填。")]
        private GuardConfigSO _config;

        [Header("巡逻路点")]
        [SerializeField]
        [Tooltip("0 或 1 个 = 站岗：原地不动并保持初始观察方向。\n2 个及以上 = 往返巡逻（0 → 1 → … → n-1 → n-2 → … → 0），第 0 个点是起点。")]
        private GuardWaypoint[] _waypoints = new GuardWaypoint[0];

        private NavMeshAgent _agent;
        private VisionSensor _vision;
        private HearingSensor _hearing;
        private GuardStateMachine _machine;

        private float _targetYaw;
        private bool _warnedOffNavMesh;

        /// <summary>NavMesh 移动组件。</summary>
        public NavMeshAgent Agent => _agent;

        /// <summary>视觉传感器（可能为空：纯听觉哨兵）。</summary>
        public VisionSensor Vision => _vision;

        /// <summary>听觉传感器（可能为空）。</summary>
        public HearingSensor Hearing => _hearing;

        /// <summary>移动 / 转向配置。</summary>
        public GuardConfigSO Config => _config;

        /// <summary>进入 Play 时的观察朝向（世界 Y 角）。站岗守卫回到 Patrol 时会转回这个方向。</summary>
        public float InitialYaw { get; private set; }

        /// <summary>路点数量；0 表示站岗。</summary>
        public int WaypointCount => _waypoints != null ? _waypoints.Length : 0;

        /// <summary>当前状态，供表现层 / 调试查询。</summary>
        public GuardStateType CurrentState => _machine != null ? _machine.CurrentType : GuardStateType.Patrol;

        /// <summary>守卫编号；没有视觉传感器时返回 <see cref="GuardIds.None"/>。</summary>
        public int GuardId => _vision != null ? _vision.GuardId : GuardIds.None;

        /// <summary>agent 是否就绪（存在、启用、且已落在 NavMesh 上）。</summary>
        public bool IsReadyToMove => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

        /// <summary>按索引取路点；调用前请确认 <see cref="WaypointCount"/> 足够。</summary>
        public GuardWaypoint GetWaypoint(int index) => _waypoints[index];

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _vision = GetComponent<VisionSensor>();
            _hearing = GetComponent<HearingSensor>();

            if (_config == null)
            {
                Debug.LogError($"[GuardController] {name} 未绑定 GuardConfigSO，组件已禁用。", this);
                enabled = false;
                return;
            }

            _agent.speed = _config.MoveSpeed;
            _agent.updateRotation = false;

            InitialYaw = Mathf.Repeat(transform.eulerAngles.y, 360f);
            _targetYaw = InitialYaw;

            _machine = new GuardStateMachine(this);

            // 新增状态时只在这里加一行；状态机与 Controller 都不需要 switch。
            _machine.Register(GuardStateType.Patrol, new PatrolState());

            if (!IsReadyToMove)
            {
                Debug.LogWarning($"[GuardController] {name} 的 NavMeshAgent 不在 NavMesh 上，守卫将无法移动。请把它放到烘焙好的区域内。", this);
            }
        }

        private void OnEnable()
        {
            if (_machine == null || _config == null) return;

            _machine.Enter(GuardStateType.Patrol);
        }

        private void OnDisable()
        {
            if (_machine == null) return;

            _machine.Exit();
            Stop();
        }

        private void Update()
        {
            if (_machine == null) return;

            _machine.Tick(Time.deltaTime);
            ApplyTurning(Time.deltaTime);
        }

        /// <summary>把目标朝向写进 Transform（度/秒平滑），状态只需设置目标。</summary>
        private void ApplyTurning(float deltaTime)
        {
            float currentYaw = Mathf.Repeat(transform.eulerAngles.y, 360f);
            float nextYaw = Mathf.MoveTowardsAngle(currentYaw, _targetYaw, _config.TurnSpeedDegrees * deltaTime);

            if (Mathf.Approximately(currentYaw, nextYaw)) return;

            transform.rotation = Quaternion.Euler(0f, nextYaw, 0f);
        }

        /// <summary>设置目标朝向（世界 Y 角）。真正的旋转发生在 Update 末尾。</summary>
        public void FaceYaw(float yawDegrees)
        {
            _targetYaw = Mathf.Repeat(yawDegrees, 360f);
        }

        /// <summary>朝世界某点转身（只取 XZ 方向）。</summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            Vector3 direction = worldPoint - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude < DirectionSqrEpsilon) return;

            FaceYaw(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// 当前朝向是否已对准给定的世界 Y 角（差值在容差内）。
        /// 供状态判断"转身是否做完"，不写 Transform，只读。
        /// </summary>
        public bool IsFacingYaw(float yawDegrees, float toleranceDegrees)
        {
            float currentYaw = Mathf.Repeat(transform.eulerAngles.y, 360f);
            return Mathf.Abs(Mathf.DeltaAngle(currentYaw, yawDegrees)) <= toleranceDegrees;
        }

        /// <summary>开始走向目标点。agent 不可用时返回 false。</summary>
        public bool MoveTo(Vector3 destination)
        {
            if (!IsReadyToMove)
            {
                LogOffNavMeshOnce();
                return false;
            }

            _agent.isStopped = false;
            _agent.SetDestination(destination);
            return true;
        }

        /// <summary>停止移动并清路径。幂等，任何状态退出时都可以调用。</summary>
        public void Stop()
        {
            // 退出 Play 时 NavMesh 会先于组件被回收，此时操作 agent 会报错，静默跳过。
            if (!IsReadyToMove) return;

            if (_agent.hasPath) _agent.ResetPath();
            _agent.isStopped = true;
        }

        /// <summary>是否已抵达：XZ 距离进入 stoppingDistance + 容差，且已基本停稳。</summary>
        public bool HasArrived(Vector3 destination)
        {
            if (!IsReadyToMove || _agent.pathPending) return false;

            float tolerance = _agent.stoppingDistance + _config.ArriveTolerance;
            Vector3 offset = transform.position - destination;

            if (offset.x * offset.x + offset.z * offset.z > tolerance * tolerance) return false;
            if (_agent.hasPath && _agent.remainingDistance > tolerance) return false;

            return _agent.velocity.sqrMagnitude <= ArriveVelocityEpsilon;
        }

        /// <summary>路径只到得了部分 / 无效且已停稳 —— 路点落在孤岛或不可达区域。</summary>
        public bool IsPathUnreachable()
        {
            if (!IsReadyToMove || _agent.pathPending || _agent.isStopped) return false;
            if (_agent.pathStatus == NavMeshPathStatus.PathComplete) return false;

            return _agent.velocity.sqrMagnitude <= ArriveVelocityEpsilon;
        }

        private void LogOffNavMeshOnce()
        {
            if (_warnedOffNavMesh) return;

            _warnedOffNavMesh = true;
            Debug.LogWarning($"[GuardController] {name} 不在 NavMesh 上，移动请求被忽略。", this);
        }

        private void OnDrawGizmosSelected()
        {
            int count = WaypointCount;

            // 站岗：一条朝向箭头，直观看出"开场观察方向"。
            if (count == 0)
            {
                float yaw = Application.isPlaying ? InitialYaw : Mathf.Repeat(transform.eulerAngles.y, 360f);
                Vector3 origin = transform.position + Vector3.up * 0.1f;

                Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
                Gizmos.DrawWireSphere(origin, 0.15f);
                Gizmos.DrawLine(origin, origin + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2f);
                return;
            }

            // 巡逻：路点球 + 往返折线（首尾不闭合）+ 各点配置的出发朝向。
            // 起点用绿色大球标出，方便确认守卫是不是就摆在出发点。
            Color pathColor = new Color(1f, 0.85f, 0.2f, 0.9f);
            Color startColor = new Color(0.3f, 1f, 0.4f, 0.95f);
            Color lookColor = new Color(0.4f, 0.8f, 1f, 0.9f);

            for (int i = 0; i < count; i++)
            {
                GuardWaypoint waypoint = _waypoints[i];
                Vector3 position = waypoint.Position + Vector3.up * 0.1f;

                Gizmos.color = i == 0 ? startColor : pathColor;
                Gizmos.DrawWireSphere(position, i == 0 ? 0.28f : 0.2f);

                // 往返巡逻：只连相邻点；把 n-1 连回 0 会画出实际不存在的"捷径"。
                if (i < count - 1)
                {
                    Gizmos.color = pathColor;
                    Gizmos.DrawLine(position, _waypoints[i + 1].Position + Vector3.up * 0.1f);
                }

                if (waypoint.LookEuler.sqrMagnitude <= DirectionSqrEpsilon) continue;

                Gizmos.color = lookColor;
                Gizmos.DrawLine(position, position + Quaternion.Euler(0f, waypoint.LookEuler.y, 0f) * Vector3.forward * 1.2f);
            }
        }
    }
}
