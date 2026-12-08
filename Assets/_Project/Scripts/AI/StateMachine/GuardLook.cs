using RTT.Core;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 守卫"看向哪里"的启发式，供 <see cref="SuspiciousState"/> 在赶路时使用。
    /// <para>
    /// 解决的具体问题：调查点常在墙后（石子扔过去、声音绕过来）。若每帧都
    /// <c>FaceTowards(调查点)</c>，守卫会一路侧着身子贴墙走、死死盯着墙后那一点，
    /// 看起来像穿墙透视。改成三条规则：
    /// 1. 看不见落点（被 <see cref="GameLayers.OccluderMask"/> 挡住）→ 看前进方向；
    /// 2. 看得见但落点在侧后方（夹角 &gt; 75°）→ 仍看前进方向，避免"螃蟹步"；
    /// 3. 看得见且大致在正前方 → 盯住落点，这是"听到动静转头看过去"该有的反应。
    /// </para>
    /// <para>
    /// 单独成文件而不是塞回状态机：<see cref="SuspiciousState"/> 已接近 250 行软红线，
    /// 而这段逻辑与状态流转无关，纯粹是朝向表现。
    /// </para>
    /// </summary>
    internal static class GuardLook
    {
        // 视线起点高度（胸口）。从脚底起算的连线会被台阶与矮掩体误判成遮挡。
        private const float EyeHeight = 1.2f;

        // 方向退化阈值：距离 2cm / 速度 0.2m/s 以下认为"没有方向"。
        private const float MinDirectionSqrDistance = 4e-4f;
        private const float MinSpeedSqrForLook = 0.04f;

        // 落点偏离前进方向超过这个角度就不看它，免得绕家具时侧身横着走。
        private const float MaxLookAwayDegrees = 75f;

        /// <summary>
        /// 赶路途中该看哪里：优先看调查点，被墙挡住或偏得太偏就看前进方向。
        /// </summary>
        public static void FaceInvestigatePoint(GuardController owner, Vector3 point)
        {
            if (!CanSee(owner, point) || !IsMostlyAhead(owner, point))
            {
                FaceMovement(owner);
                return;
            }

            owner.FaceTowards(point);
        }

        /// <summary>
        /// 朝向路径上的下一个拐角。<see cref="NavMeshAgent.steeringTarget"/> 指向拐角而不是终点，
        /// 所以绕墙时守卫是"顺着路走、到墙角自然转头"，与真实巡逻一致。
        /// </summary>
        public static void FaceMovement(GuardController owner)
        {
            NavMeshAgent agent = owner.Agent;
            if (agent == null) return;

            Vector3 position = owner.transform.position;
            Vector3 ahead = agent.steeringTarget;

            // 路径还没算完、或拐角就在脚下：退化为当前期望速度方向。
            // 速度为 0 时 FaceTowards 因方向退化直接返回，保持原朝向，不会乱转。
            if (agent.pathPending || (ahead - position).sqrMagnitude < MinDirectionSqrDistance)
            {
                ahead = position + agent.desiredVelocity;
            }

            owner.FaceTowards(ahead);
        }

        /// <summary>守卫眼睛到该点是否没有 Obstacle 遮挡（与视觉系统同一套遮挡口径）。</summary>
        private static bool CanSee(GuardController owner, Vector3 point)
        {
            Vector3 eye = owner.transform.position + Vector3.up * EyeHeight;
            return !Physics.Linecast(eye, point, GameLayers.OccluderMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>该点是否大致在前进方向上（夹角 ≤ 75°）。</summary>
        private static bool IsMostlyAhead(GuardController owner, Vector3 point)
        {
            NavMeshAgent agent = owner.Agent;
            Vector3 moveDirection = agent != null ? agent.desiredVelocity : Vector3.zero;
            moveDirection.y = 0f;

            // 还没起步：没有"前进方向"可言，看落点是自然的。
            if (moveDirection.sqrMagnitude < MinSpeedSqrForLook) return true;

            Vector3 toPoint = point - owner.transform.position;
            toPoint.y = 0f;

            if (toPoint.sqrMagnitude < MinDirectionSqrDistance) return true;

            return Vector3.Angle(moveDirection, toPoint) <= MaxLookAwayDegrees;
        }
    }
}
