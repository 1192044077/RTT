using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 鸦的飞刀 / 吹箭：中距离静默击杀，要求无遮挡直线视野。
    /// <para>
    /// 与暗杀的差别有三处：
    /// 1. 不主动追击超距目标。飞刀的价值是"躲在掩体后偷袭"，自动接近会把鸦送进守卫视野。
    /// 2. 视线每帧复检。前摇期间守卫走到墙后必须失手，否则会出现"隔墙击杀"。
    /// 3. 视线丢失时**短时重定位**（SYSTEM_SPEC 4.3-3）：在 <see cref="SkillConfigSO.LosRecoveryTimeoutSeconds"/>
    ///    窗口内尝试走到能重新看见目标的位置，超时才失败并广播 <see cref="CommandFailedEvent"/>。
    /// </para>
    /// <para>
    /// 目标持有的是 <see cref="IAssassinTarget"/> 引用而非快照坐标：守卫在同步执行前会移动，
    /// 每帧都要重新取位重算距离与视线（SYSTEM_SPEC 4.3-1）。
    /// </para>
    /// </summary>
    public sealed class RangedKillCommand : ICommand
    {
        // 朝向容差：飞刀前摇较长（0.6s），转到 8° 内即可开打，手感上不会觉得"转身卡了一下"。
        private const float FacingTolerance = 8f;

        // 重定位期间重新搜索射击位的间隔，秒。每帧搜会让 12 条射线 × 12 次采样变成常驻开销。
        private const float RepositionRetryInterval = 0.25f;

        // 新射击位与上一个差不到 0.5m 就不再 SetDestination：反复重设会让 agent 每 0.25s 重算路径、走起来一顿一顿。
        private const float RepositionSpotTolerance = 0.5f;

        private enum Phase
        {
            /// <summary>转向目标。</summary>
            Turn,

            /// <summary>前摇中，结束即结算击杀。</summary>
            Windup,

            /// <summary>视线 / 射程丢失，正在找并走向新的射击位。</summary>
            Reposition,
        }

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly SkillConfigSO _config;
        private readonly IAssassinTarget _target;
        private readonly HeroId _hero;

        private Phase _phase;
        private float _windupElapsed;
        private float _repositionElapsed;
        private float _searchTimer;
        private Vector3 _lastSpot;
        private bool _hasSpot;

        public RangedKillCommand(
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            IAssassinTarget target,
            HeroId hero)
        {
            _motor = motor;
            _cooldowns = cooldowns;
            _config = config;
            _target = target;
            _hero = hero;
        }

        public HeroId Hero => _hero;

        public SkillType Skill => SkillType.RangedKill;

        public CommandPreviewData Preview
        {
            get
            {
                Vector3 targetPosition = IsAlive(_target) ? _target.Position : _motor.transform.position;
                return new CommandPreviewData(_motor.transform.position, targetPosition);
            }
        }

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _config != null && IsAlive(_target) && !_target.IsDead
                && (_cooldowns == null || _cooldowns.IsReady(SkillType.RangedKill));
        }

        public void Execute()
        {
            // 冷却不在这里起算：移到前摇结束、真正击杀的那一瞬间（12s 是最贵的一次机会，
            // 不能因为"站定后目标走出射程"或玩家中途取消就白扣）。
            // 站定再瞄准：不停止寻路的话，英雄会一边走一边"施法"，前摇结束的位置和判断时的位置不一致。
            _motor.Stop();

            _phase = Phase.Turn;
            _windupElapsed = 0f;
            _hasSpot = false;
        }

        public CommandStatus Tick(float deltaTime)
        {
            if (_config == null || _motor == null)
            {
                _motor?.Stop();
                return CommandStatus.Failed;
            }

            // 目标在途死亡或已被销毁（典型：另一名英雄先手秒了同一名守卫）：不空挥、不扣冷却。
            if (!IsAlive(_target) || _target.IsDead)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            Vector3 targetPosition = _target.Position;

            bool inRange = CommandGeometry.FlatDistance(_motor.transform.position, targetPosition) <= _config.CastRange;
            bool hasShot = !_config.RequiresLineOfSight || HasClearShot(targetPosition);

            if (_phase == Phase.Reposition)
            {
                return TickReposition(deltaTime, targetPosition, inRange, hasShot);
            }

            if (!inRange || !hasShot)
            {
                // 配置为 0 = 不做重定位：一丢视线 / 超距立刻失败（Task 4 的旧行为）。
                if (_config.LosRecoveryTimeoutSeconds <= 0f)
                {
                    _motor.Stop();
                    PublishLosFailed(targetPosition);
                    return CommandStatus.Failed;
                }

                _phase = Phase.Reposition;
                _repositionElapsed = 0f;
                _searchTimer = 0f;
                _windupElapsed = 0f;
                _hasSpot = false;
                return CommandStatus.Running;
            }

            if (_phase == Phase.Turn)
            {
                bool facing = CommandGeometry.TurnTowards(
                    _motor.transform,
                    targetPosition,
                    _motor.Hero.Config.TurnAngularSpeed,
                    deltaTime,
                    FacingTolerance);

                if (!facing) return CommandStatus.Running;

                _phase = Phase.Windup;
                _windupElapsed = 0f;
                return CommandStatus.Running;
            }

            _windupElapsed += deltaTime;
            if (_windupElapsed < _config.WindupSeconds) return CommandStatus.Running;

            // 前摇这 0.6s 里目标可能已经被暗杀先手做掉：不补刀、也不把这次算成功（与暗杀同一口径）。
            if (!IsAlive(_target) || _target.IsDead)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            // 结算瞬间才起冷却：到这里这一刀必然落下。
            _cooldowns?.TryBeginCooldown(SkillType.RangedKill);

            _target.Kill(_hero);
            _motor.Stop();
            return CommandStatus.Succeeded;
        }

        public void Cancel()
        {
            if (_motor == null) return;
            _motor.Stop();
        }

        /// <summary>
        /// 重定位：在超时窗口内反复找"能看见目标的位置"并走过去，一旦恢复射程 + 视线就回到瞄准流程。
        /// </summary>
        private CommandStatus TickReposition(float deltaTime, Vector3 targetPosition, bool inRange, bool hasShot)
        {
            _repositionElapsed += deltaTime;

            if (_repositionElapsed >= _config.LosRecoveryTimeoutSeconds)
            {
                _motor.Stop();
                PublishLosFailed(targetPosition);
                return CommandStatus.Failed;
            }

            // 走到位、或目标自己又露头：恢复瞄准，前摇从头计时（之前那段前摇不算数）。
            if (inRange && hasShot)
            {
                _motor.Stop();
                _phase = Phase.Turn;
                _windupElapsed = 0f;
                _hasSpot = false;
                return CommandStatus.Running;
            }

            _searchTimer -= deltaTime;
            if (_searchTimer > 0f) return CommandStatus.Running;

            _searchTimer = RepositionRetryInterval;

            if (!RangedFiringPosition.TryFind(
                    targetPosition,
                    _motor.transform.position,
                    _config.CastRange,
                    _config.AimHeight,
                    out Vector3 spot))
            {
                // 暂时没有任何位置能看见目标（例如目标进了完全封闭的房间）：等下一轮或超时。
                return CommandStatus.Running;
            }

            if (_hasSpot &&
                CommandGeometry.FlatSqrDistance(spot, _lastSpot) <= RepositionSpotTolerance * RepositionSpotTolerance)
            {
                return CommandStatus.Running;
            }

            _lastSpot = spot;
            _hasSpot = true;
            _motor.MoveTo(spot, false);

            return CommandStatus.Running;
        }

        /// <summary>
        /// 视线是否通畅：两端各自抬高 <see cref="SkillConfigSO.AimHeight"/>（胸口高度），
        /// 从脚底连脚底会被台阶和矮掩体误判成遮挡。
        /// </summary>
        private bool HasClearShot(Vector3 targetPosition)
        {
            float aimHeight = _config.AimHeight;

            Vector3 muzzle = CommandGeometry.AimPoint(_motor.transform.position, aimHeight);
            Vector3 aim = CommandGeometry.AimPoint(targetPosition, aimHeight);

            return CommandGeometry.HasClearLine(muzzle, aim);
        }

        /// <summary>
        /// 视线彻底无解（重定位超时）时广播失败原因。
        /// 指令自己返回 Failed 只能让执行器发 CommandFinished，表现层需要"为什么失败"才能弹提示。
        /// </summary>
        private void PublishLosFailed(Vector3 targetPosition)
        {
            EventBus.Publish(new CommandFailedEvent(
                _hero,
                SkillType.RangedKill,
                CommandFailReason.LineOfSightBlocked,
                targetPosition,
                IsAlive(_target) ? _target.GuardId : GuardIds.None));
        }

        /// <summary>接口引用的存活判定：Destroy 之后引用仍在，直接读 Position 会抛 MissingReferenceException。</summary>
        private static bool IsAlive<T>(T obj) where T : class
        {
            if (obj == null) return false;
            return !(obj is UnityEngine.Object unityObject) || unityObject != null;
        }
    }
}
