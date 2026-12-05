using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 指令的预览数据，供表现层生成幽灵残影与地面连线。
    /// 纯值类型，不持有任何对象引用，保证跨层传递时不会把逻辑层对象漏给表现层。
    /// </summary>
    public readonly struct CommandPreviewData
    {
        /// <summary>是否存在有效目标（为 false 时其余字段无意义）。</summary>
        public readonly bool HasTarget;

        /// <summary>连线起点 / 残影基准：执行者当前位置。</summary>
        public readonly Vector3 ExecutorPosition;

        /// <summary>连线终点 / 残影落点：目标位置。</summary>
        public readonly Vector3 TargetPosition;

        public CommandPreviewData(Vector3 executorPosition, Vector3 targetPosition)
        {
            HasTarget = true;
            ExecutorPosition = executorPosition;
            TargetPosition = targetPosition;
        }

        /// <summary>无预览数据（例如指令尚未确定目标）。</summary>
        public static CommandPreviewData None => default;
    }
}
