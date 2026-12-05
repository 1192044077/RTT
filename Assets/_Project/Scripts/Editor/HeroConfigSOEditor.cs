using RTT.Data;
using UnityEditor;

namespace RTT.EditorTools
{
    /// <summary>
    /// HeroConfigSO 的自定义 Inspector：在资产名与 Id 明显不匹配时给出内联黄色提示。
    /// <para>
    /// 为什么不用 OnValidate + Debug.LogWarning：
    /// 1. 复制资产（Ctrl+D）、批量重命名时会成片刷 Console，真正有价值的报错会被淹没；
    /// 2. 日志是"事件"，用户看不到上下文资产，而 HelpBox 就贴在字段旁边，改完立刻消失。
    /// </para>
    /// <para>
    /// 判定采用不区分大小写的「包含」而非相等：
    /// HeroConfig_Crow、Crow_V2、Crow_Test 都算合法，只有名字里完全没有 Id 字样时才提示。
    /// </para>
    /// </summary>
    [CustomEditor(typeof(HeroConfigSO))]
    public sealed class HeroConfigSOEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawMismatchWarning();

            DrawDefaultInspector();
        }

        private void DrawMismatchWarning()
        {
            var config = (HeroConfigSO)target;
            string idName = config.Id.ToString();

            // 用 IndexOf(..., OrdinalIgnoreCase) 而非 string.Contains(string, StringComparison)：
            // 后者在 .NET Standard 2.0 的 API 兼容级别下不存在，前者在所有支持版本上都可用。
            bool nameMatches = config.name.IndexOf(idName, System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (nameMatches) return;

            EditorGUILayout.HelpBox(
                $"资产名「{config.name}」中没有出现 Id「{idName}」。\n\n" +
                "常见原因是新建资产后漏改顶部的 Id 下拉（默认值为 Blade）。" +
                "请确认这个资产确实应该使用该 Id；若是临时测试资产，忽略此提示即可。",
                MessageType.Warning);
        }
    }
}
