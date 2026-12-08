using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 影子模式的批量下发：把队列里的待命指令一次性推进各自执行器。
    /// <para>
    /// 为什么单独成类：这是"遍历 + 校验 + 下发"的一段纯粹过程，不含状态、不读写时间缩放，
    /// 与 <see cref="ShadowModeManager"/> 的开关/输入编排解耦。分出来后管理器守得住 250 行软红线，
    /// 这段逻辑也能脱离场景单独推演。
    /// </para>
    /// <para>
    /// 同一帧内遍历所有英雄，因此两条指令的 <c>Execute()</c> 落在同一帧——这就是"同时启动"的实现方式。
    /// 各技能前摇不同（暗杀 0.25s / 飞刀 0.6s），命中时刻天然错开，不做额外对齐。
    /// </para>
    /// </summary>
    internal static class ShadowSyncExecutor
    {
        /// <summary>
        /// 逐英雄取出待命指令并下发。已失效的指令跳过并广播失败原因，不影响其余英雄。
        /// </summary>
        /// <returns>真正下发的指令条数。</returns>
        public static int ExecuteAll(ShadowCommandQueue queue, ShadowHeroRoster roster)
        {
            if (queue == null) return 0;

            int issued = 0;

            // 先取后发：下发过程中指令会立刻改变英雄状态，但绝不能再往队列里写。
            for (int i = 0; i < HeroIds.Count; i++)
            {
                HeroId hero = (HeroId)i;
                if (!queue.TryTake(hero, out ShadowCommandQueue.Entry entry)) continue;
                if (!TryIssue(hero, entry, roster)) continue;

                issued++;
            }

            return issued;
        }

        private static bool TryIssue(HeroId hero, in ShadowCommandQueue.Entry entry, ShadowHeroRoster roster)
        {
            ShadowHeroRoster.Entry binding = roster != null ? roster.Find(hero) : default;

            if (binding.Executor == null)
            {
                Debug.LogError($"[ShadowMode] {hero} 缺少 CommandExecutor，待命指令已丢弃。");
                return false;
            }

            // 同步瞬间再校验：守卫可能已被另一名英雄杀掉，或已走离射程。
            // 失效就跳过而不是硬发——执行器的拒绝只能给出一个 bool，原因必须在这里说清楚。
            if (!entry.Command.CanExecute())
            {
                EventBus.Publish(new CommandFailedEvent(
                    hero, entry.Skill, CommandFailReason.StaleCommand, entry.TargetPosition, entry.TargetGuardId));

                Debug.LogWarning($"[ShadowMode] {hero} 的 {entry.Skill} 在同步时已失效（目标可能已死亡或离开射程），已跳过。");
                return false;
            }

            return binding.Executor.TryIssue(entry.Command);
        }
    }
}
