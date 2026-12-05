using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 移动到目标点。冲刺由构造参数决定，双击判定在 <see cref="MoveCommandIssuer"/> 中完成。
    /// <para>
    /// 事件分工：生命周期事件（Started / Finished）由 <see cref="CommandExecutor"/> 广播；
    /// 本指令只负责"业务语义"事件——抵达时发 <see cref="HeroArrivedEvent"/>。
    /// </para>
    /// </summary>
    public sealed class MoveCommand : ICommand
    {
        private readonly HeroMotor _motor;
        private readonly Vector3 _destination;
        private readonly bool _sprint;

        private bool _arrivedPublished;

        public MoveCommand(HeroMotor motor, Vector3 destination, bool sprint)
        {
            _motor = motor;
            _destination = destination;
            _sprint = sprint;
        }

        /// <summary>目标点。</summary>
        public Vector3 Destination => _destination;

        /// <summary>是否冲刺移动。</summary>
        public bool IsSprint => _sprint;

        public HeroId Hero => _motor.Id;

        public CommandPreviewData Preview => new CommandPreviewData(_motor.transform.position, _destination);

        /// <summary>移动组件可用且 agent 已落在 NavMesh 上；目标点的有效性已在下达前由 Issuer 校验。</summary>
        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove;
        }

        public void Execute()
        {
            _motor.MoveTo(_destination, _sprint);
        }

        public CommandStatus Tick(float deltaTime)
        {
            if (!_motor.HasArrived(_destination)) return CommandStatus.Running;

            if (!_arrivedPublished)
            {
                _arrivedPublished = true;
                EventBus.Publish(new HeroArrivedEvent(_motor.Id, _motor.transform.position));
            }

            return CommandStatus.Succeeded;
        }

        public void Cancel()
        {
            // 幂等：执行器在成功、失败、被替换三条路径都会调用。
            if (_motor == null) return;
            _motor.Stop();
        }
    }
}
