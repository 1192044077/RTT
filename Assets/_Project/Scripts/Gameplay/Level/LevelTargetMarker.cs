using RTT.Core;
using UnityEngine;

namespace RTT.Gameplay.Level
{
    /// <summary>
    /// 红衣暗杀目标标记：挂在目标守卫身上，把它的 <see cref="IEnemyTarget"/> 暴露给关卡流程。
    /// <para>
    /// 为什么不直接让 <c>LevelFlowController</c> 持有 <c>GuardController</c>：
    /// <c>RTT.Gameplay</c> 的 asmdef 不能引用 <c>RTT.AI</c>（架构红线）。
    /// 这里只面向 Core 的接口契约，编译期零 AI 依赖，运行时由守卫自己实现接口。
    /// </para>
    /// <para>
    /// <see cref="GuardId"/> 刻意做成懒读取：守卫 ID 由 <c>VisionSensor</c> 在 Awake 里分配，
    /// 与本组件的 Awake 顺序无保证，缓存下来可能拿到 <see cref="GuardIds.None"/>。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelTargetMarker : MonoBehaviour
    {
        private IEnemyTarget _target;

        /// <summary>目标守卫 ID；未挂到有效守卫上时为 <see cref="GuardIds.None"/>。</summary>
        public int GuardId => IsAlive ? _target.GuardId : GuardIds.None;

        /// <summary>目标是否已死亡（或标记失效，按"已死"处理以免流程卡死）。</summary>
        public bool IsDead => !IsAlive || _target.IsDead;

        /// <summary>是否正确解析到了守卫接口，供关卡流程做一次启动期自检。</summary>
        public bool IsResolved => IsAlive;

        /// <summary>接口引用不能直接判空（销毁后引用仍在），必须转回 UnityEngine.Object 比较。</summary>
        private bool IsAlive => _target is UnityEngine.Object obj && obj != null;

        private void Awake()
        {
            _target = GetComponentInParent<IEnemyTarget>();
            if (_target == null)
            {
                Debug.LogError(
                    "[LevelTarget] 未在本物体或父级找到 IEnemyTarget（守卫组件），红衣目标判定将失效。", this);
            }
        }

        private void OnDrawGizmosSelected()
        {
            // 红球压在头顶：在 Scene 里一眼能确认"这个守卫就是暗杀目标"。
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.2f, 0.4f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2.2f);
        }
    }
}
