using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 鸦的投石：把石子扔到指定落点制造声响，引诱守卫前往调查。
    /// <para>
    /// 三段式：<see cref="Phase.Approach"/>（超射程时先走到射程边界内侧）→
    /// <see cref="Phase.Turn"/>（原地转向落点）→ <see cref="Phase.Windup"/>（前摇结束才真正发声）。
    /// 落点固定不动，因此接近点只算一次、不需要像暗杀那样因目标移动反复重寻路。
    /// </para>
    /// <para>
    /// 发声完全复用 Phase 2 听觉系统：这里只 <c>Publish</c> 一条 <see cref="SoundEmittedEvent"/>，
    /// "隔墙听不见"由 <c>HearingSensor</c> 的 NavMesh 路径长度校验负责，本指令不重复实现。
    /// </para>
    /// <para>
    /// 收尾责任：成功 / 失败都在 Tick 返回前自行 Stop；Cancel 只在被替换 / 禁用时调用。
    /// </para>
    /// </summary>
    public sealed class ThrowStoneCommand : ICommand
    {
        // 接近点取射程的 90%：正好卡在边界上时，落点吸附与胶囊半径的误差会让"进入射程"永远差几厘米。
        private const float ApproachRangeFactor = 0.9f;

        // 接近点吸附到 NavMesh 的搜索半径，米。掩体边缘算出来的点可能落在墙内。
        private const float ApproachSnapRadius = 2f;

        // 朝向容差：10° 内视为已面向落点，够用且不会因为 NavMesh 抖动卡住不进入前摇。
        private const float FacingTolerance = 10f;

        // 判定"路径不可达"前的宽限：SetDestination 之后头几帧 pathStatus 可能还是上一轮的陈旧值，
        // 立刻判失败会让"超射程自动接近"在第一步就误杀（与 MoveCommand 同一口径）。
        private const float PathFailGraceSeconds = 0.2f;

        private enum Phase
        {
            Approach,
            Turn,
            Windup,
        }

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly SkillConfigSO _config;
        private readonly Vector3 _landingPoint;
        private readonly HeroId _hero;

        private Phase _phase;
        private Vector3 _approachPoint;
        private float _windupElapsed;
        private float _pathGraceElapsed;

        public ThrowStoneCommand(
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            Vector3 landingPoint,
            HeroId hero)
        {
            _motor = motor;
            _cooldowns = cooldowns;
            _config = config;
            _landingPoint = landingPoint;
            _hero = hero;
        }

        public HeroId Hero => _hero;

        public SkillType Skill => SkillType.ThrowStone;

        public CommandPreviewData Preview => new CommandPreviewData(_motor.transform.position, _landingPoint);

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _config != null && _motor.Hero != null && _motor.Hero.Config != null
                && (_cooldowns == null || _cooldowns.IsReady(SkillType.ThrowStone));
        }

        public void Execute()
        {
            // 冷却不在这里起算：移到前摇结束、石子真正落地的瞬间（见 TickWindup）。
            // 否则"超射程接近失败"或玩家中途取消会白扣冷却。
            _windupElapsed = 0f;
            _pathGraceElapsed = 0f;

            if (IsLandingInRange())
            {
                _motor.Stop();
                _phase = Phase.Turn;
                return;
            }

            _approachPoint = ComputeApproachPoint();
            _motor.MoveTo(_approachPoint, false);
            _phase = Phase.Approach;
        }

        public CommandStatus Tick(float deltaTime)
        {
            if (_config == null)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            switch (_phase)
            {
                case Phase.Approach:
                    return TickApproach(deltaTime);

                case Phase.Turn:
                    return TickTurn(deltaTime);

                case Phase.Windup:
                    return TickWindup(deltaTime);

                default:
                    _motor.Stop();
                    return CommandStatus.Failed;
            }
        }

        public void Cancel()
        {
            if (_motor == null) return;
            _motor.Stop();
        }

        private CommandStatus TickApproach(float deltaTime)
        {
            _pathGraceElapsed += deltaTime;

            if (IsLandingInRange())
            {
                _motor.Stop();
                _phase = Phase.Turn;
                return CommandStatus.Running;
            }

            // 走不到接近点（孤岛 / 死角）或已经站在接近点却仍不够射程，再拖下去只会罚站。
            bool unreachable = _pathGraceElapsed >= PathFailGraceSeconds && _motor.IsPathUnreachable();
            if (unreachable || _motor.HasArrived(_approachPoint))
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            return CommandStatus.Running;
        }

        private CommandStatus TickTurn(float deltaTime)
        {
            // 落点就在脚边时方向退化，TurnTowards 直接返回 true，不会卡在这里。
            bool facing = CommandGeometry.TurnTowards(
                _motor.transform,
                _landingPoint,
                _motor.Hero.Config.TurnAngularSpeed,
                deltaTime,
                FacingTolerance);

            if (!facing) return CommandStatus.Running;

            _phase = Phase.Windup;
            _windupElapsed = 0f;
            return CommandStatus.Running;
        }

        private CommandStatus TickWindup(float deltaTime)
        {
            _windupElapsed += deltaTime;
            if (_windupElapsed < _config.WindupSeconds) return CommandStatus.Running;

            // 结算瞬间才起冷却：石子真的要落地了，这次技能才算用掉。
            _cooldowns?.TryBeginCooldown(SkillType.ThrowStone);

            EmitStoneNoise();
            _motor.Stop();
            return CommandStatus.Succeeded;
        }

        /// <summary>
        /// 在落点发声。半径取配置里的 <see cref="SkillConfigSO.NoiseRadius"/>，
        /// 与硬编码的调试半径不同——调参只改资产，不改代码。
        /// </summary>
        private void EmitStoneNoise()
        {
            if (_config.IsSilent) return;

            EventBus.Publish(new SoundEmittedEvent(_landingPoint, _config.NoiseRadius, SoundType.StoneThrow));

            GameLog.Verbose($"[ThrowStone] {_hero} 石子落点 {_landingPoint}（半径 {_config.NoiseRadius:F1}m）");
        }

        private bool IsLandingInRange()
        {
            return CommandGeometry.FlatDistance(_motor.transform.position, _landingPoint) <= _config.CastRange;
        }

        /// <summary>
        /// 接近点：从落点沿"落点 → 英雄"方向回退到射程内侧，再吸附到 NavMesh。
        /// 吸附失败时退回原始点，让 <see cref="HeroMotor.IsPathUnreachable"/> 去判定失败，
        /// 不在这里静默返回一个"看起来成功"的指令。
        /// </summary>
        private Vector3 ComputeApproachPoint()
        {
            Vector3 heroPosition = _motor.transform.position;
            Vector3 toHero = heroPosition - _landingPoint;
            toHero.y = 0f;

            if (toHero.sqrMagnitude < 0.0001f) return heroPosition;

            Vector3 direction = toHero.normalized;
            Vector3 approach = _landingPoint + direction * (_config.CastRange * ApproachRangeFactor);

            if (NavMesh.SamplePosition(approach, out NavMeshHit hit, ApproachSnapRadius, NavMesh.AllAreas))
            {
                approach = hit.position;
            }

            return approach;
        }
    }
}
