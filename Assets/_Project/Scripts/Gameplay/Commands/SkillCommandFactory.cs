using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 把"技能 + 瞄准结果"翻译成具体指令。集中处理目标类型校验与失败原因，
    /// 避免 <see cref="RTT.Gameplay.Units.SkillTargetingController"/> 里长出 if/switch 技能大杂烩。
    /// <para>
    /// 目标实体通过 <see cref="SkillTargetContext.TargetCollider"/> 反查 Core 接口
    /// （<see cref="IAssassinTarget"/> / <see cref="ICarryableCorpse"/>），
    /// 因此这里不引用任何 AI 层类型。
    /// </para>
    /// </summary>
    public static class SkillCommandFactory
    {
        // 落点吸附到 NavMesh 的搜索半径，米。瞄准射线常落在墙顶 / 台阶斜面上，给 2m 足够兜住。
        private const float LandingSnapRadius = 2f;
        public static bool TryCreate(
            HeroUnit hero,
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            HeroCarryState carryState,
            in SkillTargetContext target,
            out ICommand command,
            out CommandFailReason reason)
        {
            command = null;
            reason = CommandFailReason.None;

            if (hero == null || motor == null || cooldowns == null)
            {
                reason = CommandFailReason.HeroUnavailable;
                return false;
            }

            SkillConfigSO config = cooldowns.GetConfig(target.Skill);
            if (config == null)
            {
                reason = CommandFailReason.HeroUnavailable;
                return false;
            }

            switch (target.Skill)
            {
                case SkillType.Assassinate:
                    return TryCreateAssassinate(hero, motor, cooldowns, config, target, out command, out reason);

                case SkillType.CarryCorpse:
                    return TryCreateCarry(hero, motor, cooldowns, config, carryState, target, out command, out reason);

                case SkillType.ThrowStone:
                    return TryCreateThrowStone(hero, motor, cooldowns, config, target, out command, out reason);

                case SkillType.RangedKill:
                    return TryCreateRangedKill(hero, motor, cooldowns, config, target, out command, out reason);

                default:
                    reason = CommandFailReason.InvalidTarget;
                    return false;
            }
        }

        private static bool TryCreateAssassinate(
            HeroUnit hero,
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            in SkillTargetContext target,
            out ICommand command,
            out CommandFailReason reason)
        {
            command = null;

            if (target.Kind != SkillTargetKind.Enemy)
            {
                reason = CommandFailReason.InvalidTarget;
                return false;
            }

            IAssassinTarget assassin = target.TargetCollider != null
                ? target.TargetCollider.GetComponentInParent<IAssassinTarget>()
                : null;

            if (assassin == null)
            {
                reason = CommandFailReason.NoTarget;
                return false;
            }

            if (assassin.IsDead)
            {
                reason = CommandFailReason.TargetDead;
                return false;
            }

            command = new AssassinateCommand(motor, cooldowns, config, assassin, hero.Id);
            reason = CommandFailReason.None;
            return true;
        }

        private static bool TryCreateCarry(
            HeroUnit hero,
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            HeroCarryState carryState,
            in SkillTargetContext target,
            out ICommand command,
            out CommandFailReason reason)
        {
            command = null;

            // 藏尸链路依赖 HeroCarryState；缺失时明确报配置错误，
            // 而不是创建一个必然 CanExecute=false 的指令，让失败原因在上层被吞掉。
            if (carryState == null)
            {
                reason = CommandFailReason.HeroUnavailable;
                return false;
            }

            // 携带中：同一个技能键变成"放下"，目标必须是草丛或地面。
            if (carryState.IsCarrying)
            {
                if (target.Kind != SkillTargetKind.Bush && target.Kind != SkillTargetKind.Ground)
                {
                    reason = CommandFailReason.InvalidTarget;
                    return false;
                }

                // 落点必须吸附到 NavMesh：草丛与灌木按烘焙规则不是可行走面，
                // 直接拿瞄准射线命中的点去 SetDestination，会出现"尸体悬在半空"或
                // "永远差几厘米到不了、指令卡在 Running"。
                if (!TrySnapToWalkable(target.Position, out Vector3 dropPoint))
                {
                    reason = CommandFailReason.PathNotFound;
                    return false;
                }

                command = new DropCorpseCommand(
                    motor, cooldowns, carryState, dropPoint, target.Kind == SkillTargetKind.Bush, hero.Id);
                reason = CommandFailReason.None;
                return true;
            }

            // 空手：技能键是"拾取"，目标必须是尸体。
            if (target.Kind != SkillTargetKind.Corpse)
            {
                reason = CommandFailReason.InvalidTarget;
                return false;
            }

            ICarryableCorpse corpse = target.TargetCollider != null
                ? target.TargetCollider.GetComponentInParent<ICarryableCorpse>()
                : null;

            if (corpse == null)
            {
                reason = CommandFailReason.NoTarget;
                return false;
            }

            command = new CarryCorpseCommand(motor, cooldowns, config, corpse, carryState, hero.Id);
            reason = CommandFailReason.None;
            return true;
        }

        /// <summary>
        /// 投石：目标类型只能是地面，落点先吸附到可行走面再交给指令。
        /// </summary>
        private static bool TryCreateThrowStone(
            HeroUnit hero,
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            in SkillTargetContext target,
            out ICommand command,
            out CommandFailReason reason)
        {
            command = null;

            if (target.Kind != SkillTargetKind.Ground)
            {
                reason = CommandFailReason.InvalidTarget;
                return false;
            }

            // 必须吸附：瞄准射线可能落在墙顶、草丛边缘或台阶斜面上。声源不在 NavMesh 上时
            // HearingSensor 的 CalculatePath 会直接失败，结果就是"扔了石子但没有任何守卫有反应"，
            // 这种静默失效比当场报 PathNotFound 难查得多。
            if (!TrySnapToWalkable(target.Position, out Vector3 landing))
            {
                reason = CommandFailReason.PathNotFound;
                return false;
            }

            command = new ThrowStoneCommand(motor, cooldowns, config, landing, hero.Id);
            reason = CommandFailReason.None;
            return true;
        }

        /// <summary>
        /// 飞刀：目标必须是活着的守卫，且下达瞬间就要满足射程与直线视线。
        /// <para>
        /// 为什么在工厂里复核距离与视线：<see cref="CommandExecutor.TryIssue"/> 只返回 bool，
        /// 具体失败原因只能在这里产出。否则隔墙点飞刀会被上层统一报成 PathNotFound，
        /// 玩家无法区分"打不着"和"走不过去"。
        /// </para>
        /// </summary>
        private static bool TryCreateRangedKill(
            HeroUnit hero,
            HeroMotor motor,
            HeroSkillCooldowns cooldowns,
            SkillConfigSO config,
            in SkillTargetContext target,
            out ICommand command,
            out CommandFailReason reason)
        {
            command = null;

            if (target.Kind != SkillTargetKind.Enemy)
            {
                reason = CommandFailReason.InvalidTarget;
                return false;
            }

            IAssassinTarget assassin = target.TargetCollider != null
                ? target.TargetCollider.GetComponentInParent<IAssassinTarget>()
                : null;

            if (assassin == null)
            {
                reason = CommandFailReason.NoTarget;
                return false;
            }

            if (assassin.IsDead)
            {
                reason = CommandFailReason.TargetDead;
                return false;
            }

            // 飞刀不自动接近：超射程直接判失败，让玩家自己找位置，而不是把鸦送进守卫视野。
            if (CommandGeometry.FlatDistance(motor.transform.position, assassin.Position) > config.CastRange)
            {
                reason = CommandFailReason.OutOfRange;
                return false;
            }

            if (config.RequiresLineOfSight && !HasClearShot(motor, config, assassin))
            {
                reason = CommandFailReason.LineOfSightBlocked;
                return false;
            }

            command = new RangedKillCommand(motor, cooldowns, config, assassin, hero.Id);
            reason = CommandFailReason.None;
            return true;
        }

        /// <summary>脚底坐标吸附到最近的 NavMesh 点；失败时保留原点并返回 false。</summary>
        private static bool TrySnapToWalkable(Vector3 point, out Vector3 snapped)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, LandingSnapRadius, NavMesh.AllAreas))
            {
                snapped = hit.position;
                return true;
            }

            snapped = point;
            return false;
        }

        /// <summary>与 <see cref="RangedKillCommand"/> 的每帧复检同一套口径：双方各抬 AimHeight 后连线。</summary>
        private static bool HasClearShot(HeroMotor motor, SkillConfigSO config, IAssassinTarget target)
        {
            Vector3 muzzle = CommandGeometry.AimPoint(motor.transform.position, config.AimHeight);
            Vector3 aim = CommandGeometry.AimPoint(target.Position, config.AimHeight);

            return CommandGeometry.HasClearLine(muzzle, aim);
        }
    }
}
