using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 指令执行器，挂在英雄身上。只面向 <see cref="ICommand"/> 编程，不认识任何具体指令类型。
    /// <para>
    /// 实时模式语义：新指令通过校验后，先终止在途指令（广播 Cancelled），再执行新指令。
    /// 校验未通过时不打断在途指令，避免无效操作让英雄原地罚站。
    /// </para>
    /// <para>
    /// 终止语义：Tick 返回 Succeeded / Failed 时，收尾由指令自己在返回前完成，执行器不再调 Cancel；
    /// 只有"主动中断"（被替换、组件禁用、玩家取消）才会调用 <see cref="ICommand.Cancel"/>。
    /// 这样接口就不会同时承载"正常收尾"与"打断清理"两种含义，Phase 3 的技能指令不必猜自己为何被调。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommandExecutor : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("所属英雄，留空时在 Awake 中从同物体获取。")]
        private HeroUnit _hero;

        private ICommand _current;
        private CommandStatus _status = CommandStatus.Idle;

        /// <summary>在途指令；无指令时为 null。仅供调试与表现层查询，不要用它直接驱动执行。</summary>
        public ICommand CurrentCommand => _current;

        /// <summary>是否存在在途指令。</summary>
        public bool HasCommand => _current != null;

        /// <summary>最近一次指令状态。</summary>
        public CommandStatus Status => _status;

        /// <summary>所属英雄。</summary>
        public HeroUnit Hero => _hero;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();

            if (_hero == null)
            {
                Debug.LogError("[CommandExecutor] 未找到 HeroUnit，执行器已禁用。", this);
                enabled = false;
            }
        }

        /// <summary>
        /// 下达指令。通过校验后立即替换在途指令；未通过校验则保持现状并返回 false。
        /// </summary>
        public bool TryIssue(ICommand command)
        {
            if (command == null || _hero == null) return false;

            // 先校验：无效指令不应打断正在执行的动作。
            if (!command.CanExecute()) return false;

            // 终止在途指令（若有），会广播一条 Cancelled 的 Finished 事件。
            CancelCurrentCommand();

            _current = command;
            _status = CommandStatus.Running;

            command.Execute();
            EventBus.Publish(new CommandStartedEvent(_hero.Id, command.Skill, command.Preview.TargetPosition));

            return true;
        }

        /// <summary>主动取消在途指令（例如玩家按 ESC）。无在途指令时不做任何事。</summary>
        public void CancelCurrentCommand()
        {
            FinishCommand(CommandStatus.Cancelled);
        }

        private void Update()
        {
            if (_current == null) return;

            ICommand ticking = _current;
            CommandStatus status = ticking.Tick(Time.deltaTime);

            // Tick 内部可能换掉了指令（指令自己续接下一段行为）：此时不能再清理这条已不属于执行器的指令。
            if (!ReferenceEquals(_current, ticking)) return;

            if (!status.IsFinished())
            {
                _status = CommandStatus.Running;
                return;
            }

            FinishCommand(status);
        }

        private void OnDisable()
        {
            if (_current == null) return;

            // 场景卸载 / 组件禁用时静默终止：不广播事件，避免在销毁过程中把事件投给同样正在销毁的监听者。
            ICommand running = _current;
            _current = null;
            _status = CommandStatus.Cancelled;
            running.Cancel();
        }

        /// <summary>
        /// 唯一的终止出口：先置空再处理（防止清理回调里重入下达新指令造成字段被覆盖），
        /// 最后广播成对的 Finished 事件。
        /// <para>
        /// 只有 Cancelled 才调用 <see cref="ICommand.Cancel"/>；Succeeded / Failed 的收尾
        /// 已由指令在 Tick 里完成，此处重复调用会让"打断"与"完成"两种语义混在一起。
        /// </para>
        /// </summary>
        private void FinishCommand(CommandStatus status)
        {
            ICommand finished = _current;
            if (finished == null) return;

            _current = null;
            _status = status;

            if (status == CommandStatus.Cancelled) finished.Cancel();

            EventBus.Publish(new CommandFinishedEvent(_hero.Id, status, transform.position));
        }

        private void OnDrawGizmosSelected()
        {
            if (_current == null) return;

            CommandPreviewData preview = _current.Preview;
            if (!preview.HasTarget) return;

            // 指令目标连线：橙线 + 落点圆圈，便于在 Scene 视图核对指令指向。
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
            Gizmos.DrawLine(preview.ExecutorPosition, preview.TargetPosition);
            Gizmos.DrawWireSphere(preview.TargetPosition, 0.3f);
        }
    }
}
