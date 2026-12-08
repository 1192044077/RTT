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
    /// <para>
    /// 收尾责任：终态（Succeeded / Failed）由本指令在返回前自行 <c>Stop()</c>；
    /// <see cref="Cancel"/> 只在被替换 / 组件禁用等主动中断时被调用。
    /// </para>
    /// </summary>
    public sealed class MoveCommand : ICommand
    {
        // 判定"路径不可达"前的宽限：SetDestination 之后头几帧 pathStatus 可能还是上一轮的陈旧值，
        // 立刻判失败会把正常指令误杀。0.2s 足够 agent 算完一条短路径。
        private const float PathFailGraceSeconds = 0.2f;

        private readonly HeroMotor _motor;
        private readonly Vector3 _destination;
        private readonly bool _sprint;

        private float _elapsed;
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

        /// <summary>移动不是技能，返回 <see cref="SkillType.None"/>（表现层据此弹落点标记）。</summary>
        public SkillType Skill => SkillType.None;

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
            _elapsed += deltaTime;

            if (_motor.HasArrived(_destination))
            {
                if (!_arrivedPublished)
                {
                    _arrivedPublished = true;
                    EventBus.Publish(new HeroArrivedEvent(_motor.Id, _motor.transform.position));
                }

                // 成功也是终态：由本指令自己收尾，执行器不会再调 Cancel。
                _motor.Stop();
                return CommandStatus.Succeeded;
            }

            // 目标落在 NavMesh 孤岛 / 不可达区域：路径只会是 Partial 或 Invalid，agent 停在原地。
            // 必须显式失败，否则指令会永远停在 Running，执行器一直占着槽位。
            if (_elapsed >= PathFailGraceSeconds && _motor.IsPathUnreachable())
            {
                _motor.Stop();
                return CommandStatus.Failed;
            }

            return CommandStatus.Running;
        }

        public void Cancel()
        {
            // 仅在"被替换 / 组件禁用 / 玩家取消"时调用；终态已由 Tick 自行 Stop，这里保持幂等。
            if (_motor == null) return;
            _motor.Stop();
        }
    }
}
