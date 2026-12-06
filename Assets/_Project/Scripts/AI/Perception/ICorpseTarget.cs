using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 可被守卫发现的尸体。
    /// <para>
    /// 为什么和 <c>IStealthTarget</c> 分开：英雄的可见性有 5 条规则（距离、夹角、草丛隐身、蹲伏、遮挡），
    /// 尸体只有 3 条（距离、夹角、遮挡）外加"没被藏起来"。共用一个接口会让可见性判定里充满
    /// "这是尸体还是英雄"的分支，两套规则互相污染。
    /// </para>
    /// </summary>
    public interface ICorpseTarget
    {
        /// <summary>
        /// 感知采样点。贴着尸体的位置（不是站立时的头部），因为尸体是躺在地上的。
        /// </summary>
        Vector3 Position { get; }

        /// <summary>是否已被藏进草丛。为 true 时守卫完全无视。</summary>
        bool IsHidden { get; }

        /// <summary>
        /// 是否已被某个守卫发现并前往查看。
        /// <para>
        /// 没有这个标记，守卫会在"走到尸体旁张望 → 回巡逻 → 尸体仍在视野里 → 再去"之间无限往返。
        /// 一次性语义：任意守卫查看过后，后续守卫也不再因它触发调查。
        /// </para>
        /// </summary>
        bool IsInvestigated { get; }

        /// <summary>标记为已被发现。由发现方在请求调查前调用。</summary>
        void MarkInvestigated();
    }
}
