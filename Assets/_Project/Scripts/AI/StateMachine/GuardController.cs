using RTT.AI.Perception;
using RTT.Core;
using RTT.Core.Events;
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
    public sealed class GuardController : MonoBehaviour, IAssassinTarget
    {
        // 到达判定的速度阈值（米/秒）与方向退化阈值，属实现细节，不作为玩法参数暴露。
        private const float ArriveVelocityEpsilon = 0.01f;
        private const float DirectionSqrEpsilon = 1e-4f;

        // 停滞判定：持续这么久没有靠近目标，就认为被别的 agent 顶住了。
        // 平方距离缩小 4%（约等于距离缩短 2%）视作"确实在靠近"，用来重置计时。
        private const float StallSeconds = 0.8f;
        private const float StallProgressRatio = 0.96f;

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
        private CorpseInteractable _corpse;
        private GuardStateMachine _machine;

        // 死亡时要把所有碰撞体所在物体一起切到 Corpse 层：换模后碰撞体常挂在子物体上，
        // 只切根节点会让射线仍然打在 Enemy 层，拖拽尸体 / 尸体检测都失效。
        private Collider[] _colliders;

        // 尸体发现等"不是由声音触发"的调查请求，由状态通过 Controller 传给 Suspicious。
        private Vector3 _investigateRequestPoint;
        private bool _hasInvestigateRequest;

        private HeroId _killer;
        private bool _isDead;
        private float _targetYaw;
        private float _alertCooldownUntil;
        private bool _warnedOffNavMesh;

        // 停滞监视：当前目标点 + "已经多久没有更靠近它了"。
        private Vector3 _moveDestination;
        private float _stallTimer;
        private float _stallReferenceSqrDistance;

        /// <summary>NavMesh 移动组件。</summary>
        public NavMeshAgent Agent => _agent;

        /// <summary>视觉传感器（可能为空：纯听觉哨兵）。</summary>
        public VisionSensor Vision => _vision;

        /// <summary>听觉传感器（可能为空）。</summary>
        public HearingSensor Hearing => _hearing;

        /// <summary>移动 / 转向配置。</summary>
        public GuardConfigSO Config => _config;

        /// <summary>感知与战斗配置：优先取视觉传感器的，其次听觉传感器。都缺失时为 null。</summary>
        public GuardPerceptionConfigSO Perception =>
            _vision != null ? _vision.Config : (_hearing != null ? _hearing.Config : null);

        /// <summary>当前警戒值（0–100）。没有视觉传感器时为 0。</summary>
        public float Awareness => _vision != null ? _vision.Awareness : 0f;

        /// <summary>
        /// 是否满足"警戒满值 → Alert"。冷却期内一律为 false：
        /// 开火后、以及从 Alert 退出后的短暂窗口内，避免与 Patrol 反复互踢。
        /// </summary>
        public bool CanEscalateToAlert => Time.time >= _alertCooldownUntil && Awareness >= GuardAwareness.Max;

        /// <summary>是否已死亡。死后不再接受任何指令、也不再更新朝向。</summary>
        public bool IsDead => _isDead;

        /// <summary>进入 Play 时的观察朝向（世界 Y 角）。站岗守卫回到 Patrol 时会转回这个方向。</summary>
        public float InitialYaw { get; private set; }

        /// <summary>进入 Play 时的站位。站岗守卫调查完要走回这里，而不是留在声源处。</summary>
        public Vector3 InitialPosition { get; private set; }

        /// <summary>路点数量；0 表示站岗。</summary>
        public int WaypointCount => _waypoints != null ? _waypoints.Length : 0;

        /// <summary>当前状态，供表现层 / 调试查询。</summary>
        public GuardStateType CurrentState => _machine != null ? _machine.CurrentType : GuardStateType.Patrol;

        /// <summary>守卫编号；没有视觉传感器时返回 <see cref="GuardIds.None"/>。</summary>
        public int GuardId => _vision != null ? _vision.GuardId : GuardIds.None;

        /// <summary>当前世界坐标（暗杀指令每帧读取，用于动态追踪巡逻中的守卫）。</summary>
        public Vector3 Position => transform.position;

        /// <summary>agent 是否就绪（存在、启用、且已落在 NavMesh 上）。</summary>
        public bool IsReadyToMove => _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

        /// <summary>按索引取路点；调用前请确认 <see cref="WaypointCount"/> 足够。</summary>
        public GuardWaypoint GetWaypoint(int index) => _waypoints[index];

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _vision = GetComponent<VisionSensor>();
            _hearing = GetComponent<HearingSensor>();
            _corpse = GetComponent<CorpseInteractable>();

            // 含未激活子物体：VisualCone 之类的表现层子节点可能被关掉，但换模后的碰撞体不能漏。
            _colliders = GetComponentsInChildren<Collider>(true);

            if (_config == null)
            {
                Debug.LogError($"[GuardController] {name} 未绑定 GuardConfigSO，组件已禁用。", this);
                enabled = false;
                return;
            }

            _agent.speed = _config.MoveSpeed;
            _agent.updateRotation = false;

            // 避让优先级错开：两个守卫抢同一个点时，优先级相同容易来回互推，错开后低优先级方会先让路。
            // 用实例 ID 而非 GuardId，避免依赖 VisionSensor.Awake 与本组件 Awake 的调用顺序。
            _agent.avoidancePriority = 30 + Mathf.Abs(GetInstanceID()) % 41;

            InitialYaw = Mathf.Repeat(transform.eulerAngles.y, 360f);
            InitialPosition = transform.position;
            _targetYaw = InitialYaw;

            _machine = new GuardStateMachine(this);

            // 新增状态时只在这里加一行；状态机与 Controller 都不需要 switch。
            _machine.Register(GuardStateType.Patrol, new PatrolState());
            _machine.Register(GuardStateType.Suspicious, new SuspiciousState());
            _machine.Register(GuardStateType.Alert, new AlertState());
            _machine.Register(GuardStateType.Dead, new DeadState());

            if (!IsReadyToMove)
            {
                Debug.LogWarning($"[GuardController] {name} 的 NavMeshAgent 不在 NavMesh 上，守卫将无法移动。请把它放到烘焙好的区域内。", this);
            }
        }

        private void OnEnable()
        {
            if (_machine == null || _config == null || _isDead) return;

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
            if (_machine == null || _isDead) return;

            _machine.Tick(Time.deltaTime);

            FaceVisibleTarget();
            UpdateStallWatch();
            ApplyTurning(Time.deltaTime);
        }

        /// <summary>
        /// 看到英雄就把视野锥对过去，让目标落在扇形中心，免得他稍微一挪就滑出视野、警戒值断断续续。
        /// <para>
        /// 放在状态 Tick 之后是有意的：这里覆盖状态刚设的朝向（巡逻方向、停留朝向、张望摆动都让位），
        /// 目标一旦丢失——跑出虚线区、被掩体挡住、蹲进草丛——下一帧就不再覆盖，
        /// 状态自己会把朝向设回去。所以"看到才转、看不见就恢复"不需要状态里各写一遍。
        /// </para>
        /// </summary>
        private void FaceVisibleTarget()
        {
            if (_vision == null || !_vision.HasVisibleTarget) return;

            FaceTowards(_vision.VisibleTarget.FocusPosition);
        }

        /// <summary>
        /// 停滞监视：记录"到当前目标点的距离是否还在缩短"。
        /// 被另一个守卫抢点顶住、或卡在墙角时，位置与速度都不满足到达条件，
        /// 靠这个计时把状态放行，避免永久停在移动阶段。
        /// </summary>
        private void UpdateStallWatch()
        {
            if (!IsReadyToMove || _agent.pathPending || _agent.isStopped || !_agent.hasPath)
            {
                _stallTimer = 0f;
                return;
            }

            Vector3 offset = transform.position - _moveDestination;
            float sqrDistance = offset.x * offset.x + offset.z * offset.z;

            if (_stallTimer <= 0f)
            {
                _stallReferenceSqrDistance = sqrDistance;
                _stallTimer = Time.deltaTime;
                return;
            }

            _stallTimer += Time.deltaTime;

            // 确实在靠近（距离缩短约 2% 以上）就重新计时；否则累加，到阈值即判定停滞。
            if (sqrDistance < _stallReferenceSqrDistance * StallProgressRatio)
            {
                _stallReferenceSqrDistance = sqrDistance;
                _stallTimer = 0f;
            }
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

        /// <summary>
        /// 在一段时间内禁止升到 Alert。用于开火后与退出警戒后的冷却：
        /// Phase 2 尚无英雄死亡流程，不加冷却会让守卫对着同一个英雄反复开火。
        /// </summary>
        public void SuppressAlert(float seconds)
        {
            _alertCooldownUntil = Time.time + Mathf.Max(0f, seconds);
        }

        /// <summary>请求去某个点调查（尸体这类非声音来源）。由状态发起，Suspicious.Enter 消费一次。</summary>
        public void RequestInvestigation(Vector3 point)
        {
            _investigateRequestPoint = point;
            _hasInvestigateRequest = true;
        }

        /// <summary>取走调查请求；没有请求时返回 false，out 参数为 default。</summary>
        public bool TryConsumeInvestigateRequest(out Vector3 point)
        {
            point = _investigateRequestPoint;

            if (!_hasInvestigateRequest) return false;

            _hasInvestigateRequest = false;
            return true;
        }

        /// <summary>击杀该守卫。killer 为凶手英雄；调试 / 环境击杀可传 default。</summary>
        public void Kill(HeroId killer)
        {
            if (_isDead || _machine == null) return;

            _killer = killer;
            _machine.ForceTransition(GuardStateType.Dead);
        }

        /// <summary>
        /// 死亡的一次性收尾：停步、停用寻路与传感器、切到尸体层、倒地、登记尸体、广播击杀事件。
        /// 只由 <see cref="DeadState.Enter"/> 调用，保证"死"这件事只做一遍。
        /// </summary>
        internal void ApplyDeath()
        {
            if (_isDead) return;
            _isDead = true;

            Stop();

            // 停掉"看"与"听"：传感器禁用后不再采样，也不再接收声音事件。
            if (_agent != null) _agent.enabled = false;
            if (_vision != null) _vision.enabled = false;
            if (_hearing != null) _hearing.enabled = false;

            // 根节点与所有碰撞体所在物体一起切层：白盒阶段碰撞体就在根节点，
            // 换模后可能拆到子物体（躯干 / 四肢各一个），只改根节点会留下仍在 Enemy 层的碰撞体。
            if (GameLayers.Corpse >= 0)
            {
                gameObject.layer = GameLayers.Corpse;

                if (_colliders != null)
                {
                    for (int i = 0; i < _colliders.Length; i++)
                    {
                        Collider collider = _colliders[i];
                        if (collider != null) collider.gameObject.layer = GameLayers.Corpse;
                    }
                }
            }

            // 白盒表现：绕本地 X 轴倒下 90°，保留当前朝向。等美术资源到位再换倒地动画。
            transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f);

            if (_corpse != null) _corpse.EnableCorpse();

            EventBus.Publish(new GuardKilledEvent(GuardId, transform.position, _killer));

            GameLog.Verbose($"[Guard] 守卫 #{GuardId} 被击杀，已转为尸体（位置 {transform.position}）。");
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

            _moveDestination = destination;
            _stallTimer = 0f;

            _agent.isStopped = false;
            _agent.SetDestination(destination);
            return true;
        }

        /// <summary>停止移动并清路径。幂等，任何状态退出时都可以调用。</summary>
        public void Stop()
        {
            _stallTimer = 0f;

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

        /// <summary>
        /// 盯着目标却持续"没有更靠近"——典型情况是另一个守卫抢同一个点把人顶住了。
        /// 此时位置差一点、速度也不归零，<see cref="HasArrived"/> 永远不成立；
        /// 状态据此把它当作已到达继续往下走，就不会僵在移动阶段。
        /// </summary>
        public bool IsStalled => _stallTimer >= StallSeconds;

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
