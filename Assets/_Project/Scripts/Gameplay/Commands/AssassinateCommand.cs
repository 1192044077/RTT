using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 近战暗杀：动态追踪目标守卫，进入射程后停步前摇，前摇结束执行击杀。
    /// <para>
    /// 目标持有的是 <see cref="IAssassinTarget"/> 引用而非静态坐标：守卫会巡逻移动，
    /// 必须每帧重新读取位置（规格 3.1：目标在同步执行前可能移动）。
    /// </para>
    /// <para>
    /// 收尾责任：成功 / 失败都在 Tick 返回前自行 Stop；Cancel 只在被替换 / 禁用时调用。
    /// </para>
    /// </summary>
    public sealed class AssassinateCommand : ICommand
    {
        // 重新寻路的节流：守卫移动超过 1m 或每 0.2s 才重设一次目的地，
        // 否则每帧 SetDestination 会让 agent 反复重算路径，走起来一顿一顿。
        private const float RepathInterval = 0.2f;
        private const float RepathDistance = 1f;

        // 前摇期间允许目标跑出的距离倍率；超出就放弃前摇、重新追。
        private const float WindupLeashFactor = 1.5f;

        private enum Phase
        {
            Approach,
            Windup,
        }

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly SkillConfigSO _config;
        private readonly IAssassinTarget _target;
        private readonly HeroId _hero;

        private Phase _phase;
        private float _windupElapsed;
        private float _repathTimer;
        private Vector3 _lastDestination;

        public AssassinateCommand(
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

        public CommandPreviewData Preview => new CommandPreviewData(_motor.transform.position, _target.Position);

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _config != null && _target != null && !_target.IsDead;
        }

        public void Execute()
        {
            // 冷却起点在这里：TryIssue 通过校验、指令真正开始执行才消耗冷却。
            _cooldowns?.TryBeginCooldown(SkillType.Assassinate);

            _phase = Phase.Approach;
            _windupElapsed = 0f;
            Repath();
        }

        public CommandStatus Tick(float deltaTime)
        {
            // 目标在途死亡（典型：另一名英雄先手秒了同一名守卫）：
            // 立刻以 Failed 收尾并退还冷却，不补刀、不空挥。
            if (_target == null || _target.IsDead)
            {
                _motor.Stop();
                RefundCooldown();
                return CommandStatus.Failed;
            }

            float distance = FlatDistance(_motor.transform.position, _target.Position);
            float castRange = _config.CastRange;

            if (_phase == Phase.Windup)
            {
                // 目标跑出 leash：放弃前摇，重新追。
                if (distance > castRange * WindupLeashFactor)
                {
                    _phase = Phase.Approach;
                    _repathTimer = 0f;
                    Repath();
                    return CommandStatus.Running;
                }

                _windupElapsed += deltaTime;
                if (_windupElapsed < _config.WindupSeconds) return CommandStatus.Running;

                // 前摇这 0.25s 里目标可能已经被别的英雄击杀：不能再补一刀，
                // 也不能把这次"没砍到人"算成成功。
                if (_target.IsDead)
                {
                    _motor.Stop();
                    RefundCooldown();
                    return CommandStatus.Failed;
                }

                _target.Kill(_hero);
                _motor.Stop();
                return CommandStatus.Succeeded;
            }

            // Approach：进入射程就停步进入前摇。
            if (distance <= castRange)
            {
                _motor.Stop();
                _phase = Phase.Windup;
                _windupElapsed = 0f;
                return CommandStatus.Running;
            }

            _repathTimer -= deltaTime;
            if (_repathTimer <= 0f
                || FlatSqrDistance(_target.Position, _lastDestination) > RepathDistance * RepathDistance)
            {
                Repath();
            }

            if (_motor.IsPathUnreachable())
            {
                _motor.Stop();
                RefundCooldown();
                return CommandStatus.Failed;
            }

            return CommandStatus.Running;
        }

        /// <summary>
        /// 失败且没造成击杀时退还冷却。
        /// <para>
        /// 终止用 Failed 而不是 <see cref="Cancel"/>：Phase 1 的契约里 Cancel 只表示"被主动中断"
        /// （被新指令替换 / 组件禁用 / 玩家取消），由执行器调用；指令自己在 Tick 里返回 Failed
        /// 才是"这次执行不成立"的正确表达。两者对外都收敛到 CommandFinished(Failed/Cancelled)。
        /// </para>
        /// </summary>
        private void RefundCooldown()
        {
            _cooldowns?.Refund(SkillType.Assassinate);
        }

        public void Cancel()
        {
            if (_motor == null) return;
            _motor.Stop();
        }

        private void Repath()
        {
            _repathTimer = RepathInterval;
            _lastDestination = _target.Position;
            _motor.MoveTo(_lastDestination, false);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
