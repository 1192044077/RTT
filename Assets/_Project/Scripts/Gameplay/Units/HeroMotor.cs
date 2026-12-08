using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 英雄移动组件：封装 <see cref="NavMeshAgent"/>，负责目标点、速度、转向、到达判定与姿态。
    /// 只执行"移动"这一件事，不关心是谁下的指令。
    /// <para>
    /// 姿态状态目前由本组件持有，变化时广播 <see cref="StanceChangedEvent"/>；
    /// Task 7 接入 C 键时只需调用 <see cref="SetStance"/>，不必改动本组件。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class HeroMotor : MonoBehaviour
    {
        // 到达判定容差：位置 5cm / 速度 0.1m/s，属于实现细节而非可调玩法参数。
        private const float ArrivePositionEpsilon = 0.05f;
        private const float ArriveVelocityEpsilon = 0.01f;

        [SerializeField]
        [Tooltip("所属英雄，留空时在 Awake 中从同物体获取。")]
        private HeroUnit _hero;

        private NavMeshAgent _agent;
        private StanceType _stance = StanceType.Standing;
        private float _speedMultiplier = 1f;
        private bool _warnedOffNavMesh;

        /// <summary>所属英雄。</summary>
        public HeroUnit Hero => _hero;

        /// <summary>英雄标识。（刻意不叫 HeroId，避免与枚举类型同名造成遮蔽。）</summary>
        public HeroId Id => _hero.Id;

        /// <summary>当前姿态。</summary>
        public StanceType Stance => _stance;

        /// <summary>当前是否处于冲刺状态。</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>是否持有一条有效路径（含正在寻路中）。</summary>
        public bool IsMoving => _agent.hasPath && !_agent.isStopped;

        /// <summary>agent 是否已就位、可以接收移动指令（存在、启用、且在 NavMesh 上）。</summary>
        public bool IsReadyToMove => IsAgentOnNavMesh();

        /// <summary>agent 当前的路径终点。</summary>
        public Vector3 Destination => _agent.destination;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();

            if (_hero == null) _hero = GetComponent<HeroUnit>();

            if (_hero == null || _hero.Config == null)
            {
                Debug.LogError("[HeroMotor] 缺少 HeroUnit 或 HeroConfigSO，组件已禁用。", this);
                enabled = false;
                return;
            }

            _agent.speed = _hero.Config.WalkSpeed;
            _agent.angularSpeed = _hero.Config.TurnAngularSpeed;
        }

        /// <summary>移动到目标点。sprint 为 true 时会自动解除蹲伏。</summary>
        public void MoveTo(Vector3 destination, bool sprint)
        {
            if (!enabled) return;

            if (!IsAgentOnNavMesh())
            {
                LogOffNavMeshOnce();
                return;
            }

            IsSprinting = sprint;

            // 冲刺必须解除蹲伏：这一条是规格里的硬性要求，且要先于速度计算。
            if (sprint && _stance != StanceType.Standing)
            {
                SetStance(StanceType.Standing);
            }

            _agent.isStopped = false;
            _agent.speed = ResolveSpeed();

            // 只调 SetDestination，不先 ResetPath：换目标时由 agent 自己重算路径，避免停下来再起步的顿挫。
            _agent.SetDestination(destination);

            if (sprint) EmitSprintNoise();
        }

        /// <summary>停止移动并清除路径。幂等。</summary>
        public void Stop()
        {
            IsSprinting = false;

            // 退出 Play 时 NavMesh 会先于组件 OnDisable 被回收，此时调用 ResetPath / isStopped
            // 会报 "Stop can only be called on an active agent that has been placed on a NavMesh"。
            // 这种时序属于正常收尾，静默跳过即可。
            if (!IsAgentOnNavMesh()) return;

            if (_agent.hasPath) _agent.ResetPath();
            _agent.isStopped = true;
        }

        /// <summary>agent 是否可安全接收 NavMesh 指令（存在、启用、且已放置在 NavMesh 上）。</summary>
        private bool IsAgentOnNavMesh()
        {
            return _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;
        }

        /// <summary>英雄不在 NavMesh 上属于配置问题（位置没贴到烘焙面），运行期只提示一次。</summary>
        private void LogOffNavMeshOnce()
        {
            if (_warnedOffNavMesh) return;

            _warnedOffNavMesh = true;
            Debug.LogWarning($"[HeroMotor] {name} 的 NavMeshAgent 不在 NavMesh 上，移动指令被忽略。请把英雄放到烘焙好的蓝色区域内。", this);
        }

        /// <summary>
        /// 设置移速倍率（携带尸体时由 <see cref="HeroCarryState"/> 下调，放下后恢复 1）。
        /// 立即作用于当前路径，不需要等下一次 MoveTo。
        /// </summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Max(0f, multiplier);

            if (_agent != null && _agent.hasPath) _agent.speed = ResolveSpeed();
        }

        /// <summary>切换姿态。变化时广播 <see cref="StanceChangedEvent"/>。</summary>
        public void SetStance(StanceType stance)
        {
            if (_stance == stance) return;

            // 冲刺必然站立：玩家在冲刺中主动蹲伏，视为意图优先，直接终止本次冲刺。
            if (stance == StanceType.Crouching && IsSprinting)
            {
                IsSprinting = false;
            }

            StanceType previous = _stance;
            _stance = stance;

            if (_agent != null && _agent.hasPath) _agent.speed = ResolveSpeed();

            EventBus.Publish(new StanceChangedEvent(_hero.Id, previous, stance));
        }

        /// <summary>是否已抵达目标点：路径算完、XZ 距离够近、且已基本停稳。</summary>
        public bool HasArrived(Vector3 destination)
        {
            if (_agent.pathPending) return false;

            // 容差必须把 stoppingDistance 算进去：agent 本来就会停在离目标 stoppingDistance 处，
            // 只用固定小容差会导致"永远判定不到达"，指令永不结束。
            float arriveDistance = _agent.stoppingDistance + ArrivePositionEpsilon;
            Vector3 offset = transform.position - destination;

            // 只比较 XZ：胶囊体枢轴偏差与斜坡起伏都会带来 Y 差，但它不代表"没走到"。
            if (offset.x * offset.x + offset.z * offset.z > arriveDistance * arriveDistance) return false;

            // 高度差单独用胶囊高度做宽松容差：跨台阶、上下坡时 Y 差通常在半身高以内。
            if (Mathf.Abs(offset.y) > Mathf.Max(_agent.height, 1f)) return false;

            if (_agent.hasPath && _agent.remainingDistance > _agent.stoppingDistance + ArrivePositionEpsilon)
            {
                return false;
            }

            return _agent.velocity.sqrMagnitude <= ArriveVelocityEpsilon;
        }

        /// <summary>
        /// 路径算完但只到得了部分（PathPartial）或完全无效（PathInvalid），且 agent 已经停稳
        /// ——目标点落在 NavMesh 孤岛或不可达区域。
        /// <para>
        /// 供 <see cref="RTT.Gameplay.Commands.MoveCommand"/> 及时以 Failed 收尾，
        /// 避免右键点到孤立区域后指令永远停在 Running。
        /// </para>
        /// <para>
        /// 必须先排除 isStopped：我们主动 <see cref="Stop"/> 之后 agent 本来就静止、路径也不完整，
        /// 那种情况不能算"不可达"。pathPending 同样要排除，否则会在寻路尚未算完时误判。
        /// </para>
        /// </summary>
        public bool IsPathUnreachable()
        {
            if (!IsAgentOnNavMesh()) return false;
            if (_agent.pathPending || _agent.isStopped) return false;
            if (_agent.pathStatus == NavMeshPathStatus.PathComplete) return false;

            return _agent.velocity.sqrMagnitude <= ArriveVelocityEpsilon;
        }

        private float ResolveSpeed()
        {
            HeroConfigSO config = _hero.Config;

            float baseSpeed = IsSprinting
                ? config.SprintSpeed
                : (_stance == StanceType.Crouching ? config.CrouchSpeed : config.WalkSpeed);

            return baseSpeed * _speedMultiplier;
        }

        /// <summary>
        /// 冲刺脚步噪音广播点。半径来自 <see cref="HeroConfigSO.SprintNoiseRadius"/>，
        /// 由听觉传感器（AI/Perception/HearingSensor）消费。
        /// 只在冲刺起步时发一次，不是每帧——换目移动不重复发声。
        /// </summary>
        private void EmitSprintNoise()
        {
            EventBus.Publish(new SoundEmittedEvent(
                transform.position,
                _hero.Config.SprintNoiseRadius,
                SoundType.Footstep));
        }

        private void OnDrawGizmosSelected()
        {
            HeroConfigSO config = _hero != null ? _hero.Config : null;
            if (config == null) return;

            // 冲刺噪音半径（黄色地面圆）：Phase 2 听觉系统的可视参照。
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            DrawGroundCircle(transform.position, config.SprintNoiseRadius, 32);

            // 当前路径终点（橙色）。
            if (Application.isPlaying && _agent != null && _agent.hasPath)
            {
                Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
                Gizmos.DrawLine(transform.position, _agent.destination);
            }
        }

        /// <summary>无分配地绘制贴地圆圈（不构造顶点数组）。</summary>
        private static void DrawGroundCircle(Vector3 center, float radius, int segments)
        {
            if (radius <= 0f || segments < 3) return;

            Vector3 previous = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 current = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, current);
                previous = current;
            }
        }
    }
}
