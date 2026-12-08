using RTT.Core;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// "某技能能接受哪些瞄准目标"的单一来源。
    /// <para>
    /// 从 <see cref="SkillTargetingController"/> 里抽出来的原因有两个：
    /// 1. 那个组件已经接近 250 行软红线，技能越多 switch 越长；
    /// 2. 规则是纯函数，放在这里可以被瞄准态（准星是否亮）与将来的影子模式预演共用，
    ///    不必为了判断"能不能打"去拿一个 MonoBehaviour 实例。
    /// </para>
    /// <para>
    /// 注意这里只判断"目标类型是否合法"，不做距离 / 冷却 / 视线校验：
    /// 那些属于指令层的 <c>CanExecute</c>，需要目标实体引用才能算。
    /// </para>
    /// </summary>
    internal static class SkillTargetRules
    {
        /// <param name="skill">正在瞄准的技能。</param>
        /// <param name="kind">准星下的目标类型。</param>
        /// <param name="isCarryingCorpse">施法者是否正在扛尸体（决定藏尸键是"拾取"还是"放下"）。</param>
        public static bool Accepts(SkillType skill, SkillTargetKind kind, bool isCarryingCorpse)
        {
            // 无目标对所有技能都不合法，先挡掉，后面各分支就不必重复判断。
            if (kind == SkillTargetKind.None) return false;

            switch (skill)
            {
                case SkillType.Assassinate:
                case SkillType.RangedKill:
                    // 两者都只对人类目标有意义，落点／尸体点在地上不该亮准星。
                    return kind == SkillTargetKind.Enemy;

                case SkillType.ThrowStone:
                    // 只认地面：石子要的是"一块能扔到的地"，点中守卫/尸体不算落点。
                    return kind == SkillTargetKind.Ground;

                case SkillType.CarryCorpse:
                    // 携带中同一个键变成"放下"，只认草丛与地面；空手只认尸体。
                    return isCarryingCorpse
                        ? kind == SkillTargetKind.Bush || kind == SkillTargetKind.Ground
                        : kind == SkillTargetKind.Corpse;

                default:
                    return true;
            }
        }
    }
}
