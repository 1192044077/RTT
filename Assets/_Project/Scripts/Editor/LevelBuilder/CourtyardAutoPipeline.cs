using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 4 区庭院的一键入口：重建地形与角色 → 重烘 NavMesh → 连通性采样验收 → 跑工程自带关卡自检 → 保存。
    /// <para>
    /// 顺序不能换：NavMesh 必须在守卫/墙体都生成之后烘，采样校验又必须在烘完之后跑。
    /// </para>
    /// </summary>
    internal static class CourtyardAutoPipeline
    {
        [MenuItem("Tools/RTT/关卡/2. 一键生成并验收4区庭院", priority = 22)]
        internal static void Run()
        {
            CourtyardLevelBuilder.BuildAll();

            NavMeshSurface surface = ConfigureAndBakeNavMesh();
            int failures = ValidateNavMesh();

            if (surface == null)
            {
                Debug.LogError("[4区] 找不到 NavMeshSurface，NavMesh 未烘焙。");
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            // 直接调自检入口：菜单名里带斜杠会被 Unity 当成子菜单分隔符，用字符串找不可靠。
            LevelSelfCheckMenu.Run();

            if (failures > 0)
            {
                Debug.LogError($"[4区] 验收未通过：{failures} 个采样点不在 NavMesh 上，请查看上方逐条日志。");
            }
            else
            {
                Debug.Log("[4区] 验收通过：全部采样点均在 NavMesh 上，场景已保存。");
            }
        }

        private static NavMeshSurface ConfigureAndBakeNavMesh()
        {
            NavMeshSurface surface = Object.FindObjectOfType<NavMeshSurface>();
            if (surface == null) return null;

            // 显式排除 Bush(7)：草丛是视觉遮挡 + Trigger，烘进 NavMesh 会变成一堵看不见的墙。
            surface.layerMask = (1 << Courtyard4ZoneSpec.LayerGround) | (1 << Courtyard4ZoneSpec.LayerObstacle);
            surface.collectObjects = CollectObjects.All;

            // AI Navigation 1.1 没有公开的 agentRadius / stepHeight 属性，构建参数在 m_BuildSettings 里。
            // 走序列化接口改，写的就是 Inspector 的 Bake 面板那份，会随场景落盘。
            var serialized = new SerializedObject(surface);
            SerializedProperty build = serialized.FindProperty("m_BuildSettings");

            if (build != null)
            {
                SerializedProperty radius = build.FindPropertyRelative("agentRadius");
                SerializedProperty climb = build.FindPropertyRelative("agentClimb");
                if (radius != null) radius.floatValue = 0.4f;
                if (climb != null) climb.floatValue = 0.4f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            surface.BuildNavMesh();
            Debug.Log($"[4区] NavMesh 已重烘：layerMask={surface.layerMask}（agentRadius 0.4 / agentClimb 0.4）");
            return surface;
        }

        private static int ValidateNavMesh()
        {
            var samples = new List<(string Label, Vector3 Position)>();

            foreach ((string Label, Vector3 Position) point in Courtyard4ZoneSpec.NavMeshValidationPoints)
            {
                samples.Add((point.Label, point.Position));
            }

            foreach (Courtyard4ZoneSpec.GuardSpec guard in Courtyard4ZoneSpec.Guards)
            {
                samples.Add((guard.Name, guard.Position));
            }

            foreach (Courtyard4ZoneSpec.HeroSpawnSpec hero in Courtyard4ZoneSpec.Heroes)
            {
                samples.Add((hero.Name, hero.Position));
            }

            int failures = 0;

            foreach ((string Label, Vector3 Position) sample in samples)
            {
                if (NavMesh.SamplePosition(sample.Position, out NavMeshHit hit, 0.5f, NavMesh.AllAreas))
                {
                    float gap = Vector3.Distance(sample.Position, hit.position);
                    if (gap > 0.35f)
                    {
                        Debug.LogWarning($"[4区] 采样点 {sample.Label} 偏移较大：{gap:F2}m（可能贴墙或被掩体挤压）");
                    }
                }
                else
                {
                    failures++;
                    Debug.LogError(
                        $"[4区] 采样点 {sample.Label} ({sample.Position.x}, {sample.Position.z}) 不在 NavMesh 上 —— " +
                        "检查该处是否被墙体封死、或被草丛/掩体挡住。");
                }
            }

            Debug.Log($"[4区] NavMesh 连通性采样 {samples.Count} 个点，失败 {failures} 个。");
            return failures;
        }
    }
}
