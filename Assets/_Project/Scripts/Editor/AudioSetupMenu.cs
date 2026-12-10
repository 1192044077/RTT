using System.Collections.Generic;
using System.IO;
using System.Text;
using RTT.Data;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 音频配置的三个入口菜单。只做编排与扫描，配置本体与默认值表分别在
    /// <see cref="AudioConfigSO"/> 与 <c>AudioCueDefaults</c> 里。
    /// </summary>
    public static class AudioSetupMenu
    {
        private const string ConfigFolder = "Assets/_Project/Data";
        private const string ConfigPath = ConfigFolder + "/AudioConfig.asset";
        private const string ClipFolder = "Assets/_Project/Audio";

        // ---------------------------------------------------------------- 菜单

        [MenuItem("Tools/RTT/音频/1. 创建或补全音频配置", priority = 40)]
        public static void CreateOrFillConfig()
        {
            AudioConfigSO config = LoadConfig();
            bool created = false;

            if (config == null)
            {
                if (!Directory.Exists(ConfigFolder)) Directory.CreateDirectory(ConfigFolder);
                config = ScriptableObject.CreateInstance<AudioConfigSO>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                created = true;
            }

            config.EnsureCompleteEntries();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);

            Debug.Log(created
                ? $"[Audio] 已创建 {ConfigPath} 并把 {AudioCueTypes.Count} 个槽位全部铺好。" +
                  $"下一步：把音效放进 {ClipFolder}，再跑菜单「2. 按文件名自动填充 clip」。"
                : $"[Audio] 已补全 {ConfigPath} 的缺失槽位，已配置的条目原样保留。");
        }

        [MenuItem("Tools/RTT/音频/2. 按文件名自动填充 clip（只填空槽）", priority = 41)]
        public static void AutoAssignMissing()
        {
            FillClips(overwrite: false);
        }

        [MenuItem("Tools/RTT/音频/3. 覆盖式重新填充 clip", priority = 42)]
        public static void AutoAssignOverwrite()
        {
            if (!EditorUtility.DisplayDialog(
                    "覆盖式填充",
                    "会把所有槽位的 clip 列表按文件名重新生成，手工拖进去的配置会丢失。继续？",
                    "继续", "取消"))
            {
                return;
            }

            FillClips(overwrite: true);
        }

        [MenuItem("Tools/RTT/音频/4. 定位音频文件夹", priority = 43)]
        public static void SelectClipFolder()
        {
            Object folder = AssetDatabase.LoadAssetAtPath<Object>(ClipFolder);
            if (folder == null)
            {
                Debug.LogWarning($"[Audio] 目录不存在：{ClipFolder}");
                return;
            }

            Selection.activeObject = folder;
            EditorGUIUtility.PingObject(folder);
        }

        // ---------------------------------------------------------------- 扫描

        private static void FillClips(bool overwrite)
        {
            AudioConfigSO config = LoadConfig();
            if (config == null)
            {
                Debug.LogError($"[Audio] 找不到 {ConfigPath}，请先跑菜单「1. 创建或补全音频配置」。");
                return;
            }

            config.EnsureCompleteEntries();

            var buckets = new List<AudioClip>[AudioCueTypes.Count];
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { ClipFolder });

            int unmatched = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;

                int cueIndex = MatchCue(Path.GetFileNameWithoutExtension(path));
                if (cueIndex < 0)
                {
                    unmatched++;
                    continue;
                }

                if (buckets[cueIndex] == null) buckets[cueIndex] = new List<AudioClip>();
                buckets[cueIndex].Add(clip);
            }

            int applied = 0;
            int assignedClips = 0;

            for (int i = 0; i < buckets.Length; i++)
            {
                if (buckets[i] == null || buckets[i].Count == 0) continue;

                var cue = (AudioCueType)i;
                if (!overwrite && config.HasClips(cue)) continue;

                config.SetClips(cue, buckets[i].ToArray());
                applied++;
                assignedClips += buckets[i].Count;
            }

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);

            Debug.Log($"[Audio] 填充 {applied} 个槽位（共 {assignedClips} 条 clip）；" +
                      $"未识别文件 {unmatched} 个（检查文件名是否含槽位关键词，见 {ClipFolder}/README.md）。");
        }

        /// <summary>
        /// 文件名 → 槽位。两边都去掉分隔符并转小写，避免「stone_impact」与「stoneImpact」对不上。
        /// </summary>
        private static int MatchCue(string fileName)
        {
            string normalized = Normalize(fileName);
            if (normalized.Length == 0) return -1;

            for (int i = 0; i < AudioCueTypes.Count; i++)
            {
                string[] keywords = KeywordsFor((AudioCueType)i);
                for (int k = 0; k < keywords.Length; k++)
                {
                    if (normalized.IndexOf(keywords[k], System.StringComparison.OrdinalIgnoreCase) >= 0) return i;
                }
            }

            return -1;
        }

        private static string Normalize(string fileName)
        {
            var builder = new StringBuilder(fileName.Length);

            for (int i = 0; i < fileName.Length; i++)
            {
                char c = fileName[i];
                if (c == '_' || c == '-' || c == ' ' || c == '.') continue;
                builder.Append(char.ToLowerInvariant(c));
            }

            return builder.ToString();
        }

        /// <summary>关键词表（已归一化）。顺序与 <see cref="AudioCueType"/> 一致，先命中先得。</summary>
        private static string[] KeywordsFor(AudioCueType cue)
        {
            switch (cue)
            {
                case AudioCueType.Assassinate:
                    return new[] { "assassinate", "assassin", "stab", "暗杀" };
                case AudioCueType.RangedKill:
                    return new[] { "rangedkill", "knifehit", "knifeimpact", "飞刀命中" };
                case AudioCueType.KnifeThrow:
                    return new[] { "knifethrow", "throw", "飞刀出手", "投掷" };
                case AudioCueType.StoneImpact:
                    return new[] { "stone", "pebble", "rock", "石子" };
                case AudioCueType.GuardSuspicious:
                    return new[] { "suspicious", "question", "hmm", "起疑", "怀疑" };
                case AudioCueType.GuardAlert:
                    return new[] { "alert", "alarm", "shout", "警戒", "警报" };
                case AudioCueType.ShadowOn:
                    return new[] { "shadowon", "slowmo", "slow", "影子开启", "减速" };
                case AudioCueType.ShadowExecute:
                    return new[] { "shadowexecute", "execute", "tick", "同步执行" };
                case AudioCueType.ShadowOff:
                    return new[] { "shadowoff", "toggleoff", "影子关闭" };
                case AudioCueType.HeroKilled:
                    return new[] { "herokilled", "herodeath", "death", "阵亡" };
                case AudioCueType.Victory:
                    return new[] { "victory", "win", "success", "胜利", "获胜" };
                case AudioCueType.Defeat:
                    return new[] { "defeat", "fail", "lose", "失败", "战败" };
                case AudioCueType.HeroHurt:
                    return new[] { "hurt", "damage", "受伤", "ouch" };
                default:
                    return new string[0];
            }
        }

        private static AudioConfigSO LoadConfig()
        {
            return AssetDatabase.LoadAssetAtPath<AudioConfigSO>(ConfigPath);
        }
    }
}
