using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 拾取尸体：走向目标尸体，进入交互半径后交给 <see cref="HeroCarryState"/> 进入搬运态。
    /// <para>
    /// 只管"走过去 + 扛起来"。扛着走、放下由 <see cref="DropCorpseCommand"/> 与
    /// <see cref="HeroCarryState"/> 负责，这样搬运期间玩家仍可正常下达移动指令。
    /// </para>
    /// </summary>
    public sealed class CarryCorpseCommand : ICommand
    {
        private const float PathFailGraceSeconds = 0.2f;

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly SkillConfigSO _config;
        private readonly ICarryableCorpse _corpse;
        private readonly HeroCarryState _carryState;
        private readonly HeroId _hero;

        private float _elapsed;

        public CarryCorpseCommand(
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            ICarryableCorpse corpse,
            HeroCarryState carryState,
            HeroId hero)
        {
            _motor = motor;
            _cooldowns = cooldowns;
            _config = config;
            _corpse = corpse;
            _carryState = carryState;
            _hero = hero;
        }

        public HeroId Hero => _hero;

        public CommandPreviewData Preview => new CommandPreviewData(_motor.transform.position, _corpse.Position);

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _corpse != null && _config != null
                && _carryState != null && !_carryState.IsCarrying;
        }

        public void Execute()
        {
            _cooldowns?.TryBeginCooldown(SkillType.CarryCorpse);

            _elapsed = 0f;
            _motor.MoveTo(_corpse.Position, false);
        }

        public CommandStatus Tick(float deltaTime)
        {
            _elapsed += deltaTime;

            // 已经被别的路径扛起来了（理论上不会发生，防御性处理）。
            if (_carryState.IsCarrying)
            {
                _motor.Stop();
                return CommandStatus.Succeeded;
            }

            if (FlatDistance(_motor.transform.position, _corpse.Position) <= _config.CastRange)
            {
                _motor.Stop();
                _carryState.BeginCarry(_corpse, _config);
                return CommandStatus.Succeeded;
            }

            if (_elapsed >= PathFailGraceSeconds && _motor.IsPathUnreachable())
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            return CommandStatus.Running;
        }

        public void Cancel()
        {
            if (_motor == null) return;
            _motor.Stop();
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
