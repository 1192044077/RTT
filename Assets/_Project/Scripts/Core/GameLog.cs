using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RTT.Core
{
    /// <summary>
    /// 运行时诊断日志的编译期开关。
    /// <para>
    /// <see cref="Verbose(string)"/> 带 <see cref="ConditionalAttribute"/>：**没有定义 <c>RTT_VERBOSE</c> 宏时，
    /// 所有调用点在编译期就被整体剔除**，连字符串拼接的参数求值也不会发生——所以它既不影响性能，
    /// 也不会在 Console 刷屏（录屏 / 打包时最需要这一条）。
    /// </para>
    /// <para>
    /// 需要排查时在 `ProjectSettings > Player > Scripting Define Symbols` 里加 `RTT_VERBOSE` 即可全部恢复。
    /// 真正需要长期可见的异常仍用 <c>Debug.LogWarning</c> / <c>Debug.LogError</c>，不要走这里。
    /// </para>
    /// </summary>
    public static class GameLog
    {
        [Conditional("RTT_VERBOSE")]
        public static void Verbose(string message)
        {
            Debug.Log(message);
        }

        [Conditional("RTT_VERBOSE")]
        public static void Verbose(string message, Object context)
        {
            Debug.Log(message, context);
        }
    }
}
