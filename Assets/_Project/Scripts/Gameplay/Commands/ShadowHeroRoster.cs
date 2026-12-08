using RTT.Core;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 影子模式需要的英雄绑定表：英雄 → 移动组件 / 指令执行器。
    /// <para>
    /// 单独成类而不是留在 <see cref="ShadowModeManager"/> 里：建表、查找、调试绘制是"数据 + 查询"，
    /// 与开关 / 时间缩放 / 同步编排无关。分出来后管理器不必再为每英雄的 Gizmos 和 GetComponent 负责，
    /// 两个文件都能守住 250 行软红线。
    /// </para>
    /// <para>
    /// 绑定只在 Start 建立一次，运行期零 <c>GetComponent</c>（与 <see cref="MoveCommandIssuer"/> 同一套做法）。
    /// </para>
    /// </summary>
    public sealed class ShadowHeroRoster
    {
        /// <summary>一名英雄及其影子模式所需的组件。</summary>
        public struct Entry
        {
            public HeroUnit Hero;
            public HeroMotor Motor;
            public CommandExecutor Executor;

            public bool IsValid => Hero != null;
        }

        private Entry[] _entries;

        /// <summary>已绑定的英雄数量。</summary>
        public int Count => _entries != null ? _entries.Length : 0;

        /// <summary>
        /// 按场景登记的英雄建表，并把"缺执行器 / 缺移动组件"这类致命配置问题一次性报出来
        /// —— 缺执行器会导致同步执行静默丢指令，缺移动组件则无法让英雄原地待命。
        /// </summary>
        public void Build(HeroSelectionManager selection)
        {
            if (selection == null)
            {
                _entries = null;
                return;
            }

            var heroes = selection.Heroes;
            _entries = new Entry[heroes.Count];

            for (int i = 0; i < heroes.Count; i++)
            {
                HeroUnit hero = heroes[i];

                _entries[i] = new Entry
                {
                    Hero = hero,
                    Motor = hero != null ? hero.GetComponent<HeroMotor>() : null,
                    Executor = hero != null ? hero.GetComponent<CommandExecutor>() : null,
                };

                if (hero == null) continue;

                if (_entries[i].Executor == null)
                {
                    Debug.LogError($"[ShadowMode] {hero.name} 缺少 CommandExecutor，影子指令无法同步执行。", hero);
                }

                if (_entries[i].Motor == null)
                {
                    Debug.LogError($"[ShadowMode] {hero.name} 缺少 HeroMotor，入槽时无法让英雄原地待命。", hero);
                }
            }
        }

        /// <summary>按标识取绑定；没有该英雄时返回一个 <see cref="Entry.IsValid"/> 为 false 的空项。</summary>
        public Entry Find(HeroId hero)
        {
            if (_entries == null) return default;

            for (int i = 0; i < _entries.Length; i++)
            {
                HeroUnit candidate = _entries[i].Hero;
                if (candidate != null && candidate.Id == hero) return _entries[i];
            }

            return default;
        }

        /// <summary>
        /// 绘制待命指令的目标连线（青）。Phase 3 尚无表现层残影，先在 Scene 视图里核对"剧本"是否排对。
        /// </summary>
        public void DrawQueuedLinks(ShadowCommandQueue queue)
        {
            if (_entries == null || queue == null) return;

            for (int i = 0; i < _entries.Length; i++)
            {
                HeroUnit hero = _entries[i].Hero;
                if (hero == null) continue;
                if (!queue.TryPeek(hero.Id, out ShadowCommandQueue.Entry entry)) continue;

                // 用指令的 Preview 而不是入槽快照：单位目标指令每帧都重新读目标当前位置
                // （SYSTEM_SPEC 4.3-1 的"移动目标追踪"），所以这条连线会跟着守卫走。
                // 它就是"追踪的是引用、不是规划时的旧坐标"的可视化证明。
                CommandPreviewData preview = entry.Command.Preview;
                Vector3 targetPosition = preview.HasTarget ? preview.TargetPosition : entry.TargetPosition;

                Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.9f);
                Gizmos.DrawLine(hero.transform.position, targetPosition);
                Gizmos.DrawWireSphere(targetPosition, 0.3f);
            }
        }
    }
}
