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

        // 判定"路径不可达"前的宽限：SetDestination 之后头几帧 pathStatus 可能还是上一轮的陈旧值，
        // 立刻判失败会把正常指令误杀。0.2s 足够 agent 算完一条短路径（与 MoveCommand 同一口径）。
        private const float PathFailGraceSeconds = 0.2f;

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
        private float _pathGraceElapsed;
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

        public SkillType Skill => SkillType.Assassinate;

        public CommandPreviewData Preview
        {
            get
            {
                // 目标对象被销毁后访问 Position 会抛 MissingReferenceException：
                // 接口引用不为 null 不代表 Unity 对象还活着，这里退化成"停在原地"。
                Vector3 targetPosition = IsAlive(_target) ? _target.Position : _motor.transform.position;
                return new CommandPreviewData(_motor.transform.position, targetPosition);
            }
        }

        public bool CanExecute()
        {
            return _motor != null && _motor.enabled && _motor.IsReadyToMove
                && _config != null && IsAlive(_target) && !_target.IsDead
                && (_cooldowns == null || _cooldowns.IsReady(SkillType.Assassinate));
        }

        public void Execute()
        {
            // 冷却不在这里起算：移到前摇结束、真正 Kill 的那一瞬间（见 Tick）。
            // 否则"接近途中被玩家取消"或"路径不可达"都会白扣 4 秒冷却。
            _phase = Phase.Approach;
            _windupElapsed = 0f;
            _pathGraceElapsed = 0f;
            Repath();
        }

        public CommandStatus Tick(float deltaTime)
        {
            // 目标在途死亡或已被销毁（典型：另一名英雄先手秒了同一名守卫）：
            // 立刻以 Failed 收尾，不补刀、不空挥。此时冷却还没起算，不需要退还。
            if (!IsAlive(_target) || _target.IsDead)
            {
                _motor.Stop();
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
                if (!IsAlive(_target) || _target.IsDead)
                {
                    _motor.Stop();
                    return CommandStatus.Failed;
                }

                // 结算瞬间才起冷却：到这里这一刀必然落下，冷却才应该被消耗。
                _cooldowns?.TryBeginCooldown(SkillType.Assassinate);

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

            _pathGraceElapsed += deltaTime;
            if (_pathGraceElapsed >= PathFailGraceSeconds && _motor.IsPathUnreachable())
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

        private void Repath()
        {
            _repathTimer = RepathInterval;

            // 只有目的地真的变了才重新给寻路宽限。若每次重设 destination 都复位，
            // "目标站着不动 + 路径不可达"会每 0.2s 把宽限顶回去，指令永远停在 Running。
            if (FlatSqrDistance(_target.Position, _lastDestination) > RepathDistance * RepathDistance)
            {
                _pathGraceElapsed = 0f;
            }

            _lastDestination = _target.Position;
            _motor.MoveTo(_lastDestination, false);
        }

        /// <summary>
        /// 接口引用的存活判定：C# 侧不为 null 不代表 Unity 对象没被销毁（Destroy 后引用仍在）。
        /// 直接读 <c>_target.Position</c> 会抛 MissingReferenceException。
        /// </summary>
        private static bool IsAlive<T>(T obj) where T : class
        {
            if (obj == null) return false;
            return !(obj is UnityEngine.Object unityObject) || unityObject != null;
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
