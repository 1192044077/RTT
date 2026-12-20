using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 发布打包入口：把庭院关卡打成 Windows 64 位独立程序，输出到 Build/Windows/RTT.exe。
    /// 也支持命令行：Tuanjie.exe -batchmode -projectPath . -executeMethod RTT.EditorTools.BuildMenu.BuildWindows64Batch -quit
    /// </summary>
    internal static class BuildMenu
    {
        internal const string MainScene = "Assets/_Project/Scenes/Level_Courtyard_4Zone.scene";
        internal const string OutputDir = "Build/Windows";
        internal const string ExeName = "RTT.exe";
        internal const string ReleaseVersion = "0.2.0";

        [MenuItem("Tools/RTT/发布/打包 Windows 64 位", priority = 100)]
        public static void BuildWindows64()
        {
            if (!File.Exists(MainScene))
            {
                Debug.LogError($"[Build] 找不到主场景：{MainScene}");
                return;
            }

            // 构建场景列表只保留正式关卡，避免编辑器里空列表导致打出来是空包。
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
            PlayerSettings.bundleVersion = ReleaseVersion;

            if (Directory.Exists(OutputDir))
            {
                Directory.Delete(OutputDir, true);
            }
            Directory.CreateDirectory(OutputDir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScene },
                locationPathName = OutputDir + "/" + ExeName,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Build] 打包失败：{summary.result}，错误 {summary.totalErrors} 条。");
                return;
            }

            double mb = summary.totalSize / (1024.0 * 1024.0);
            Debug.Log($"[Build] 打包成功：{OutputDir}/{ExeName}（{mb:F1} MB，耗时 {summary.totalTime.TotalSeconds:F1}s）");
        }

        /// <summary>供 -batchmode -executeMethod 调用；失败时抛异常让进程返回非零退出码。</summary>
        public static void BuildWindows64Batch()
        {
            BuildWindows64();
            if (!File.Exists(OutputDir + "/" + ExeName))
            {
                throw new Exception("[Build] 未生成可执行文件：" + OutputDir + "/" + ExeName);
            }
        }
    }
}
