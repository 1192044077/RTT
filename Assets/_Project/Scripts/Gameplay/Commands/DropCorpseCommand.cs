using RTT.Core;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 放下尸体：扛着尸体走向落点，抵达后交给 <see cref="HeroCarryState"/> 放下。
    /// <para>
    /// 落点落在 <c>Bush</c> 层时标记为已藏入草丛（守卫完全无视）；落在普通地面则只是放下，
    /// 尸体仍留在尸体名册里，会被巡逻守卫发现。
    /// </para>
    /// </summary>
    public sealed class DropCorpseCommand : ICommand
    {
        private const float PathFailGraceSeconds = 0.2f;

        private readonly HeroMotor _motor;
        private readonly HeroSkillCooldowns _cooldowns;
        private readonly HeroCarryState _carryState;
        private readonly Vector3 _dropPoint;
        private readonly bool _hideInBush;
        private readonly HeroId _hero;

        private float _elapsed;

        public DropCorpseCommand(
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            HeroCarryState carryState,
            Vector3 dropPoint,
            bool hideInBush,
            HeroId hero)
        {
            _motor = motor;
            _cooldowns = cooldowns;
            _carryState = carryState;
            _dropPoint = dropPoint;
            _hideInBush = hideInBush;
            _hero = hero;
        }

        public HeroId Hero => _hero;

        public CommandPreviewData Preview => new CommandPreviewData(_motor.transform.position, _dropPoint);

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _carryState != null && _carryState.IsCarrying;
        }

        public void Execute()
        {
            _cooldowns?.TryBeginCooldown(SkillType.CarryCorpse);

            _elapsed = 0f;
            _motor.MoveTo(_dropPoint, false);
        }

        public CommandStatus Tick(float deltaTime)
        {
            _elapsed += deltaTime;

            // 搬运状态被外部清掉（例如按 C 自动放下），这条指令就没有意义了。
            if (!_carryState.IsCarrying)
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            if (_motor.HasArrived(_dropPoint))
            {
                _motor.Stop();
                _carryState.DropAt(_dropPoint, _hideInBush);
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
            // 只停步，不放下：被移动指令替换时尸体应该继续扛着。
            if (_motor == null) return;
            _motor.Stop();
        }
    }
}
