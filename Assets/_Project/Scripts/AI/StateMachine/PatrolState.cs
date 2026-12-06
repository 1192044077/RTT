using RTT.AI.Perception;
using RTT.Core;
using UnityEngine;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 巡逻 / 站岗状态。同一个状态覆盖两种形态，区别只在路点数量：
    /// <list type="bullet">
    /// <item>0 个：原地站岗，保持"开场观察方向"（<see cref="GuardController.InitialYaw"/>）；</item>
    /// <item>1 个：在该点驻守，同样保持开场观察方向。
    ///       这两种情况在调查结束后都会先走回原位再转向，不会留在声源处。</item>
    /// <item>2 个及以上：沿路点<b>往返</b>巡逻（0 → 1 → … → n-1 → n-2 → … → 0），
    ///       到端点原路折返，而不是首尾直连，因此不会出现"从终点横穿回起点"的抄近路。</item>
    /// </list>
    /// <para>
    /// 到达一个路点后的节奏分三段：<b>停留</b>（保持走到该点时的朝向，不转身）→
    /// <b>转身</b>（转向 <see cref="GuardWaypoint.LookEuler"/>，未配置则转向下一站方向，转到位才出发）
    /// → <b>行进</b>。这样刚停下的瞬间不会突兀地甩头，转身动作也更干净。
    /// </para>
    /// <para>
    /// 开局等待：进入本状态时若守卫已站在路点 0 上，先按该点的 <see cref="GuardWaypoint.WaitSeconds"/>
    /// 停留再出发——这就是"初始点等待时间"。若守卫不在起点上，则先走过去，到位后同样按该时长停留。
    /// </para>
    /// <para>
    /// 升级优先：本状态每帧先检查警戒值，满值立刻转 Alert，不等停留 / 转身动作走完。
    /// 从调查或警戒退回时，会挑离当前位置最近的路点续巡逻，而不是绕回 0 号点。
    /// </para>
    /// <para>
    /// 关于站岗朝向：每次进入本状态（包括从警戒/调查退回 Patrol）都会把目标朝向重置为
    /// InitialYaw，而旋转是由 Controller 按角速度平滑插值的，所以视觉上是"转回去"而不是瞬切。
    /// </para>
    /// </summary>
    public sealed class PatrolState : IGuardState
    {
        // 转身阶段的"已到位"角容差与超时保护：后者防止转向速度被配成 0 时永久卡在转身分支。
        private const float TurnDoneToleranceDegrees = 5f;
        private const float TurnTimeoutSeconds = 2f;

        private int _index;          // 当前所在 / 正在前往的路点
        private int _pendingNext;    // 停留结束后要去的路点：到达时就按折返方向算好
        private int _direction = 1;  // +1 向索引增大的方向走，-1 原路返回
        private float _waitRemaining;
        private float _pendingLookYaw;  // 出发前要转到的朝向
        private float _turnElapsed;
        private bool _isWaiting;
        private bool _isTurning;

        // 看到英雄就地停步盯着；目标丢失后再恢复原动作。
        private bool _watchingTarget;
        private bool _resumeMoving;

        public void Enter(GuardController owner)
        {
            // 从离当前位置最近的路点续巡逻：开局时就是路点 0（初始等待照旧），
            // 从调查 / 警戒退回时则直接接上原路线，不必先走回起点。
            _index = FindNearestWaypoint(owner);
            _pendingNext = 0;
            _direction = 1;
            _isWaiting = false;
            _isTurning = false;
            _waitRemaining = 0f;
            _turnElapsed = 0f;
            _watchingTarget = false;
            _resumeMoving = false;

            int count = owner.WaypointCount;

            // 站岗 / 单点驻守：回到自己的位置，再保持开场观察方向。
            // 调查（Suspicious）会把它带到声源处，退出时必须走回来，否则会一直站在调查点。
            if (count <= 1)
            {
                Vector3 home = HomePosition(owner);

                if (owner.HasArrived(home))
                {
                    owner.Stop();
                    owner.FaceYaw(owner.InitialYaw);
                    return;
                }

                owner.MoveTo(home);
                owner.FaceTowards(home);
                return;
            }

            GuardWaypoint start = owner.GetWaypoint(_index);
            int startIndex = _index;
            _pendingNext = AdvanceIndex(owner);

            if (owner.HasArrived(start.Position))
            {
                // 已经站在该路点上：直接进入停留，期间保持当前朝向不变。
                owner.Stop();
                _isWaiting = true;
                _waitRemaining = start.WaitSeconds;
                return;
            }

            // 不在该路点上（例如刚从警戒状态退回）：先走过去，到位后再按该点时长停留。
            BeginMoveTo(owner, startIndex);
        }

        public GuardStateType Tick(GuardController owner, float deltaTime)
        {
            // 任意存活状态都先看这一条：警戒满值当场升级为 Alert，不再等当前动作走完。
            if (owner.CanEscalateToAlert) return GuardStateType.Alert;

            // 看到英雄：就地停步盯着（朝向由 Controller 的 FaceVisibleTarget 覆盖成"以他为中心"）。
            // 目标一丢失就恢复原动作，巡逻与盯人互不留残状态。
            if (IsWatchingTarget(owner))
            {
                SuspendForTarget(owner);
                return GuardStateType.Patrol;
            }

            if (_watchingTarget)
            {
                ResumeFromTarget(owner);
                return GuardStateType.Patrol;
            }

            // 看见尸体：优先于听觉线索。尸体是"证据"，比一声来路不明的动静更该先去确认。
            // 标记为已发现，避免查完回来又触发一次、在尸体与路线之间无限往返。
            if (owner.Vision != null && owner.Vision.HasVisibleCorpse)
            {
                ICorpseTarget corpse = owner.Vision.VisibleCorpse;

                corpse.MarkInvestigated();
                owner.RequestInvestigation(corpse.Position);

                return GuardStateType.Suspicious;
            }

            // 听到动静：去现场看看。线索由 Suspicious.Enter 消费，这里只做"该切了"的判定。
            if (owner.Hearing != null && owner.Hearing.HasHeardSound) return GuardStateType.Suspicious;

            int count = owner.WaypointCount;

            if (count <= 1)
            {
                Vector3 home = HomePosition(owner);

                // 还在往回走的路上：朝行进方向，别提前把头拧回初始朝向（会变成倒着走）。
                if (!owner.HasArrived(home) && !owner.IsStalled && !owner.IsPathUnreachable())
                {
                    owner.FaceTowards(home);
                    return GuardStateType.Patrol;
                }

                owner.Stop();
                owner.FaceYaw(owner.InitialYaw);
                return GuardStateType.Patrol;
            }

            GuardWaypoint waypoint = owner.GetWaypoint(_index);

            // ① 停留：朝向保持抵达时的状态，什么都不改，只倒计时。
            if (_isWaiting)
            {
                _waitRemaining -= deltaTime;
                if (_waitRemaining > 0f) return GuardStateType.Patrol;

                _isWaiting = false;
                StartTurning(owner, waypoint);
                return GuardStateType.Patrol;
            }

            // ② 转身：停留结束后才把身体转向该点配置的朝向，转到位（或超时）才出发。
            // 看到英雄的情况已在 Tick 开头被暂停分支接管，走不到这里。
            if (_isTurning)
            {
                owner.FaceYaw(_pendingLookYaw);
                _turnElapsed += deltaTime;

                if (_turnElapsed < TurnTimeoutSeconds
                    && !owner.IsFacingYaw(_pendingLookYaw, TurnDoneToleranceDegrees))
                {
                    return GuardStateType.Patrol;
                }

                _isTurning = false;
                BeginMoveTo(owner, _pendingNext);
                return GuardStateType.Patrol;
            }

            // ③ 行进：持续朝向目标点，转弯看起来才自然（agent 的自动旋转已关闭）。
            owner.FaceTowards(waypoint.Position);

            if (owner.HasArrived(waypoint.Position) || owner.IsStalled)
            {
                owner.Stop();

                // 先按当前方向算出下一站：走到首尾端点时，这一步会翻转 _direction。
                _pendingNext = AdvanceIndex(owner);

                _isWaiting = true;
                _waitRemaining = waypoint.WaitSeconds;
                return GuardStateType.Patrol;
            }

            if (owner.IsPathUnreachable())
            {
                // 路点落在孤岛 / 围栏外：跳过它，避免永久停在原地。
                BeginMoveTo(owner, AdvanceIndex(owner));
            }

            return GuardStateType.Patrol;
        }

        public void Exit(GuardController owner)
        {
            _isWaiting = false;
            _isTurning = false;
            owner.Stop();
        }

        /// <summary>是否有可见目标（英雄）。没有视觉传感器的守卫永远不会盯人。</summary>
        private static bool IsWatchingTarget(GuardController owner)
        {
            return owner.Vision != null && owner.Vision.HasVisibleTarget;
        }

        /// <summary>
        /// 停步盯人。只在确实还有路径要追时才 Stop，停留 / 转身 / 站岗这些本来静止的阶段不受影响；
        /// 记下"当时在移动"是为了目标丢失后知道要不要重新出发。
        /// </summary>
        private void SuspendForTarget(GuardController owner)
        {
            if (_watchingTarget) return;

            _watchingTarget = true;
            _resumeMoving = owner.Agent != null && owner.Agent.hasPath;

            if (_resumeMoving) owner.Stop();
        }

        /// <summary>目标丢失：若暂停前正在移动，就按当前进度重新出发；原本静止的继续原流程。</summary>
        private void ResumeFromTarget(GuardController owner)
        {
            _watchingTarget = false;

            if (!_resumeMoving) return;

            _resumeMoving = false;

            // 站岗（0/1 个路点）要回原位，巡逻则回到当前目标路点。
            if (owner.WaypointCount <= 1)
            {
                Vector3 home = HomePosition(owner);
                owner.MoveTo(home);
                owner.FaceTowards(home);
                return;
            }

            BeginMoveTo(owner, _index);
        }

        private void BeginMoveTo(GuardController owner, int index)
        {
            _index = index;

            GuardWaypoint waypoint = owner.GetWaypoint(index);
            owner.MoveTo(waypoint.Position);
            owner.FaceTowards(waypoint.Position);
        }

        private void StartTurning(GuardController owner, in GuardWaypoint waypoint)
        {
            _pendingLookYaw = ResolveLookYaw(owner, waypoint, _pendingNext);
            _turnElapsed = 0f;
            _isTurning = true;
            owner.FaceYaw(_pendingLookYaw);
        }

        /// <summary>
        /// 站岗守卫的归位点：配了 1 个路点时它就是驻守点；完全没配路点则回进入 Play 时的站位。
        /// </summary>
        private static Vector3 HomePosition(GuardController owner)
        {
            return owner.WaypointCount == 1 ? owner.GetWaypoint(0).Position : owner.InitialPosition;
        }

        /// <summary>
        /// 取离守卫最近的路点索引（只比 XZ）。路点数量很少，线性扫描足够。
        /// 用它当"续巡逻的入口"，从调查 / 警戒退回时才不会舍近求远走回 0 号点。
        /// </summary>
        private static int FindNearestWaypoint(GuardController owner)
        {
            int count = owner.WaypointCount;
            if (count <= 1) return 0;

            Vector3 position = owner.transform.position;
            int best = 0;
            float bestSqrDistance = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = owner.GetWaypoint(i).Position - position;
                float sqrDistance = offset.x * offset.x + offset.z * offset.z;

                if (sqrDistance >= bestSqrDistance) continue;

                bestSqrDistance = sqrDistance;
                best = i;
            }

            return best;
        }

        /// <summary>
        /// 按当前方向推进一格；到首尾端点时翻转方向（原路返回），并把索引夹回有效范围。
        /// <para>
        /// 只返回目标索引、不修改 <see cref="_index"/>（由 <see cref="BeginMoveTo"/> 负责写入），
        /// 这样"到达时先算下一站 → 停留结束后按折返方向转身"能拿到正确方向，不会在端点朝错边。
        /// </para>
        /// </summary>
        private int AdvanceIndex(GuardController owner)
        {
            int count = owner.WaypointCount;
            if (count <= 1) return 0;

            int next = _index + _direction;

            if (next >= count)
            {
                _direction = -1;
                return count - 2;
            }

            if (next < 0)
            {
                _direction = 1;
                return 1;
            }

            return next;
        }

        /// <summary>
        /// 出发前要转到的朝向：配置了 LookEuler 就用它；否则朝向下一个路点
        /// （往返巡逻时"下一个"就是折返方向）；下一个点与当前点重合时回退到开场观察方向。
        /// </summary>
        private float ResolveLookYaw(GuardController owner, in GuardWaypoint waypoint, int nextIndex)
        {
            if (waypoint.LookEuler.sqrMagnitude > 1e-4f)
            {
                return Mathf.Repeat(waypoint.LookEuler.y, 360f);
            }

            if (owner.WaypointCount <= 1 || nextIndex == _index) return owner.InitialYaw;

            Vector3 nextPosition = owner.GetWaypoint(nextIndex).Position;
            Vector3 direction = nextPosition - waypoint.Position;
            direction.y = 0f;

            if (direction.sqrMagnitude < 1e-4f) return owner.InitialYaw;

            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }
    }
}
