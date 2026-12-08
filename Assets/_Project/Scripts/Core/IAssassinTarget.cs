using UnityEngine;

namespace RTT.Core
{
    /// <summary>
    /// 可被近战暗杀的目标（守卫）。
    /// <para>
    /// 为什么在 <see cref="IEnemyTarget"/> 之上再拆一层：暗杀指令需要"知道位置 + 能杀死它"，
    /// 而飞刀 / 投石只需要"知道是谁、还活着吗"。把 Kill 塞进 IEnemyTarget 会让所有目标实现
    /// 都被迫提供击杀能力；接口越小，将来加假人 / 诱饵越轻。
    /// </para>
    /// </summary>
    public interface IAssassinTarget : IEnemyTarget
    {
        /// <summary>当前世界坐标。守卫会巡逻移动，指令每帧重新读取，不能缓存。</summary>
        Vector3 Position { get; }

        /// <summary>执行击杀。实现方负责转尸体、广播事件等收尾，调用方不要重复做。</summary>
        void Kill(HeroId killer);
    }
}
