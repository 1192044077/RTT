using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 关卡自检的汇总器 + 菜单入口。
    /// <para>
    /// 检查项分成两个文件（<see cref="LevelCheckActors"/> / <see cref="LevelCheckLevel"/>），
    /// 只是为了各自守住 250 行红线；这里只负责「跑一遍、汇总、报出来」。
    /// </para>
    /// <para>
    /// 这套检查存在的理由：层分配错、组件漏挂、NavMesh 断裂都表现为「运行时不报错，但玩法静默失效」——
    /// 墙在 Default 层则视野锥能穿墙、草丛被烘成障碍则藏不进去、守卫漏挂 CorpseInteractable 则杀了没法藏尸。
    /// 人工逐项核对太容易漏。
    /// </para>
    /// </summary>
    public static class LevelSelfCheckMenu
    {
        [MenuItem("Tools/RTT/关卡/1. 关卡自检（层·组件·NavMesh）", priority = 11)]
        public static void Run()
        {
            var result = RunSilent();
            EditorUtility.DisplayDialog(
                "关卡自检",
                result.Errors.Count == 0 && result.Warnings.Count == 0
                    ? "全部通过：层分配、组件、NavMesh、关卡引用都没有问题。"
                    : $"错误 {result.Errors.Count} 条、警告 {result.Warnings.Count} 条。\n详见 Console。",
                "知道了");
        }

        [MenuItem("Tools/RTT/关卡/1b. 关卡自检（静默输出 Console）", priority = 12)]
        private static void RunSilentMenu() => RunSilent();

        public static LevelCheckResult RunSilent()
        {
            var result = new LevelCheckResult();

            LevelCheckActors.Run(result);
            LevelCheckLevel.Run(result);

            var builder = new StringBuilder();
            builder.AppendLine("=== 关卡自检 ===");
            AppendBlock(builder, "错误", result.Errors);
            AppendBlock(builder, "警告", result.Warnings);
            AppendBlock(builder, "信息", result.Notes);

            string text = builder.ToString();
            if (result.Errors.Count > 0) Debug.LogError(text);
            else if (result.Warnings.Count > 0) Debug.LogWarning(text);
            else Debug.Log(text);

            return result;
        }

        private static void AppendBlock(StringBuilder builder, string title, List<string> items)
        {
            if (items.Count == 0) return;

            builder.AppendLine($"-- {title}（{items.Count}）");
            for (int i = 0; i < items.Count; i++) builder.AppendLine("  · " + items[i]);
        }
    }

    /// <summary>一次自检的累积结果。三类信息分开存，方便最后按严重程度决定日志级别。</summary>
    public sealed class LevelCheckResult
    {
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> Notes = new List<string>();

        public void Error(string message) => Errors.Add(message);
        public void Warn(string message) => Warnings.Add(message);
        public void Note(string message) => Notes.Add(message);

        /// <summary>要求物体上挂了某个组件，缺了就记一条错误。</summary>
        public void Require<T>(GameObject target, string label) where T : Component
        {
            if (target.GetComponent<T>() == null) Error($"{target.name} 缺少 {label} 组件。");
        }
    }
}
