using RTT.Core;
using RTT.Data;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 疑心调查状态：听到动静后离开巡逻路线去看一眼，左右张望一阵没发现异常就回巡逻。
    /// <para>
    /// 流程：<b>移动</b>（走向声源点）→ <b>张望</b>（到达后以当时朝向为中心正弦左右摆）→ 回 Patrol。
    /// 途中如果又听见新的声音，直接换成新声源重新出发，不会先把旧点走完。
    /// </para>
    /// <para>
    /// 张望中心取"到达调查点那一刻的朝向"，而不是固定初始朝向：守卫是顺着来路走过来的，
    /// 面朝来路继续看最自然；摆幅与总时长来自 <see cref="GuardPerceptionConfigSO"/>。
    /// </para>
    /// <para>
    /// 升级优先：本状态每帧先检查警戒值，一旦满值立刻交给 Alert，不等张望计时走完。
    /// </para>
    /// </summary>
    public sealed class SuspiciousState : IGuardState
    {
        // 一次完整左右摆动（左→右→左）的周期。摆速峰值 = 摆幅 × 2π / 周期，
        // 默认 60° 时约 188°/s，低于默认 240°/s 的转向上限，所以身体能跟上、不会被"追着转"。
        private const float LookSweepPeriodSeconds = 2f;

        // 配置缺失时的兜底值（正常情况走 GuardPerceptionConfigSO）。
        private const float FallbackLookSeconds = 3.5f;
        private const float FallbackLookSweepDegrees = 60f;

        private enum Phase
        {
            Moving,
            Looking,
        }

        private Phase _phase;
        private Vector3 _investigatePoint;
        private float _lookCenterYaw;
        private float _lookElapsed;
        private bool _hasPoint;

        // 看到英雄就地停步盯着；目标丢失后再继续去调查点。
        private bool _watchingTarget;
        private bool _resumeMoving;

        public void Enter(GuardController owner)
        {
            _phase = Phase.Moving;
            _lookElapsed = 0f;
            _hasPoint = false;
            _watchingTarget = false;
            _resumeMoving = false;

            if (TryTakeSound(owner, out Vector3 point))
            {
                SetInvestigatePoint(owner, point);
                return;
            }

            // 没有任何线索（例如被别的状态推进来）：停一下，下一帧 Tick 会直接返回 Patrol。
            owner.Stop();
        }

        public GuardStateType Tick(GuardController owner, float deltaTime)
        {
            // 警戒满值优先升级，调查动作随时可被打断。
            if (owner.CanEscalateToAlert) return GuardStateType.Alert;

            if (!_hasPoint) return GuardStateType.Patrol;

            // 途中看到英雄：就地停步盯着（朝向由 Controller 的 FaceVisibleTarget 覆盖）。
            // 目标丢失后继续走向调查点，张望计时也照原样接着走。
            if (IsWatchingTarget(owner))
            {
                SuspendForTarget(owner);
                return GuardStateType.Suspicious;
            }

            if (_watchingTarget)
            {
                ResumeFromTarget(owner);
                return GuardStateType.Suspicious;
            }

            // 途中又听到声音：换成新声源，重新出发（旧调查点作废）。
            if (TryTakeSound(owner, out Vector3 freshPoint))
            {
                SetInvestigatePoint(owner, freshPoint);
                return GuardStateType.Suspicious;
            }

            if (_phase == Phase.Moving) return TickMoving(owner);

            return TickLooking(owner, deltaTime);
        }

        public void Exit(GuardController owner)
        {
            owner.Stop();
        }

        private GuardStateType TickMoving(GuardController owner)
        {
            owner.FaceTowards(_investigatePoint);

            // 到达，或该点根本走不到（孤岛 / 围栏外），或被别的守卫顶住：都就地转入张望，
            // 别让守卫永远走不完这一段（卡死时既不张望也不回巡逻）。
            if (!owner.HasArrived(_investigatePoint) && !owner.IsPathUnreachable() && !owner.IsStalled)
            {
                return GuardStateType.Suspicious;
            }

            owner.Stop();

            _phase = Phase.Looking;
            _lookElapsed = 0f;
            _lookCenterYaw = Mathf.Repeat(owner.transform.eulerAngles.y, 360f);
            owner.FaceYaw(_lookCenterYaw);

            return GuardStateType.Suspicious;
        }

        private GuardStateType TickLooking(GuardController owner, float deltaTime)
        {
            GuardPerceptionConfigSO config = owner.Perception;

            float lookSeconds = config != null ? config.InvestigateLookSeconds : FallbackLookSeconds;
            float sweepDegrees = config != null ? config.InvestigateLookSweepDegrees : FallbackLookSweepDegrees;

            _lookElapsed += deltaTime;

            float sweep = Mathf.Sin(_lookElapsed * Mathf.PI * 2f / LookSweepPeriodSeconds) * sweepDegrees;
            owner.FaceYaw(_lookCenterYaw + sweep);

            if (_lookElapsed >= lookSeconds) return GuardStateType.Patrol;

            return GuardStateType.Suspicious;
        }

        /// <summary>是否有可见目标（英雄）。</summary>
        private static bool IsWatchingTarget(GuardController owner)
        {
            return owner.Vision != null && owner.Vision.HasVisibleTarget;
        }

        /// <summary>停步盯人。只有确实还在赶路时才 Stop，与"到达后张望"阶段互不干扰。</summary>
        private void SuspendForTarget(GuardController owner)
        {
            if (_watchingTarget) return;

            _watchingTarget = true;
            _resumeMoving = owner.Agent != null && owner.Agent.hasPath;

            if (_resumeMoving) owner.Stop();
        }

        /// <summary>目标丢失：暂停前若在赶路就重新走向调查点，否则继续张望。</summary>
        private void ResumeFromTarget(GuardController owner)
        {
            _watchingTarget = false;

            if (!_resumeMoving) return;

            _resumeMoving = false;

            owner.MoveTo(_investigatePoint);
            owner.FaceTowards(_investigatePoint);
        }

        private void SetInvestigatePoint(GuardController owner, Vector3 point)
        {
            _investigatePoint = Scatter(owner, point);
            _hasPoint = true;
            _phase = Phase.Moving;
            _lookElapsed = 0f;

            owner.MoveTo(_investigatePoint);
            owner.FaceTowards(_investigatePoint);
        }

        /// <summary>
        /// 同一个声源常被附近多个守卫同时听见。按 GuardId 用黄金角在声源周围错开站位，
        /// 避免两个 agent 瞄准完全同一个坐标互相顶死；偏移点若落在墙里 / NavMesh 外就退回声源。
        /// </summary>
        private static Vector3 Scatter(GuardController owner, Vector3 point)
        {
            int guardId = owner.GuardId;

            // 没有视觉传感器的守卫没有编号，不做偏移（宁可挤一点也不站到奇怪的位置）。
            if (guardId < 0) return point;

            float angle = guardId * 137.5f * Mathf.Deg2Rad;
            float radius = 0.7f + 0.25f * (guardId % 3);
            Vector3 candidate = point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) return point;

            // 采样点跑出 3m 说明声源附近其实没有落脚处，直接放弃偏移。
            Vector3 offset = hit.position - point;
            if (offset.x * offset.x + offset.z * offset.z > 9f) return point;

            return hit.position;
        }

        private static bool TryTakeSound(GuardController owner, out Vector3 point)
        {
            point = default;

            if (owner.Hearing == null) return false;

            return owner.Hearing.TryConsumeHeardSound(out point, out _);
        }
    }
}
