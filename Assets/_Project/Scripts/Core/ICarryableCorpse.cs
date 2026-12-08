using UnityEngine;

namespace RTT.Core
{
    /// <summary>
    /// 可被英雄搬运的尸体。
    /// <para>
    /// 为什么放 Core：Gameplay 的藏尸指令需要"取位置、标记隐藏、开关碰撞"，
    /// 但按架构红线不能引用 AI 层的 <c>CorpseInteractable</c>；由 AI 侧实现本接口即可。
    /// </para>
    /// <para>
    /// 刻意不暴露"是否在尸体名册里"：搬运期间尸体**仍留在名册中**（守卫能发现被扛着的尸体），
    /// 是否可见由 <see cref="IsHidden"/> 与守卫的感知规则决定，而不是靠注销名册来"隐身"。
    /// </para>
    /// </summary>
    public interface ICarryableCorpse
    {
        /// <summary>感知采样点（尸体贴地高度）。</summary>
        Vector3 Position { get; }

        /// <summary>是否已被藏进草丛；为 true 时守卫完全无视。</summary>
        bool IsHidden { get; }

        /// <summary>尸体根节点的 Transform，供搬运时跟随英雄锚点。</summary>
        Transform Transform { get; }

        /// <summary>标记 / 取消"藏进草丛"。</summary>
        void MarkHidden(bool hidden = true);

        /// <summary>
        /// 进入 / 离开搬运态。实现方应在此关闭 / 恢复物理碰撞，
        /// 避免被扛着时挡路或挡住射线；但**不要**把它从尸体名册里注销。
        /// </summary>
        void SetCarried(bool carried);
    }
}
