using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 鸦的飞刀 / 吹箭：中距离静默击杀，要求无遮挡直线视野。
    /// <para>
    /// 与暗杀的差别有两处：
    /// 1. 不追击。飞刀的价值是"躲在掩体后偷袭"，超射程直接失败，
    ///    自动接近会把鸦送进守卫视野，反而毁掉这个技能的定位。
    /// 2. 视线每帧复检。前摇期间守卫走到墙后必须失手，否则会出现"隔墙击杀"。
    /// </para>
    /// <para>
    /// 目标持有的是 <see cref="IAssassinTarget"/> 引用而非快照坐标：守卫在同步执行前会移动，
    /// 每帧都要重新取位重算距离与视线。
    /// </para>
    /// </summary>
    public sealed class RangedKillCommand : ICommand
    {
        // 朝向容差：飞刀前摇较长（0.6s），转到 8° 内即可开打，手感上不会觉得"转身卡了一下"。
        private const float FacingTolerance = 8f;

        private enum Phase
        {
            Turn,
            Windup,
        }

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly SkillConfigSO _config;
        private readonly IAssassinTarget _target;
        private readonly HeroId _hero;

        private Phase _phase;
        private float _windupElapsed;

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

        public CommandPreviewData Preview
        {
            get
            {
                Vector3 targetPosition = _target != null ? _target.Position : _motor.transform.position;
                return new CommandPreviewData(_motor.transform.position, targetPosition);
            }
        }

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _config != null && _target != null && !_target.IsDead;
        }

        public void Execute()
        {
            // 冷却起点与暗杀一致：真正开始执行才消耗（飞刀 12s，是最贵的一次机会）。
            _cooldowns?.TryBeginCooldown(SkillType.RangedKill);

            // 站定再瞄准：不停止寻路的话，英雄会一边走一边"施法"，前摇结束的位置和判断时的位置不一致。
            _motor.Stop();

            _phase = Phase.Turn;
            _windupElapsed = 0f;
        }

        public CommandStatus Tick(float deltaTime)
        {
            if (_config == null || _motor == null)
            {
                _motor?.Stop();
                return CommandStatus.Failed;
            }

            if (_target == null || _target.IsDead)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            Vector3 targetPosition = _target.Position;

            // 距离与视线每帧校验（含前摇期间）：前摇中守卫躲进掩体就该失手，不能穿墙结算。
            if (CommandGeometry.FlatDistance(_motor.transform.position, targetPosition) > _config.CastRange)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            if (_config.RequiresLineOfSight && !HasClearShot(targetPosition))
            {
                _motor.Stop();
                return CommandStatus.Failed;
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
    }
}
