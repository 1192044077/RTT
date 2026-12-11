using RTT.EditorTools.LevelBuilder;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 菜单入口：把 4 区庭院的白盒墙体换成 template 套件的模组墙。
    /// <para>
    /// 只动 <c>Level_Courtyard/Environment/Walls</c> 下面每一段墙的子物体，
    /// 段本身与它的 BoxCollider 保持原样——NavMesh、视线遮挡、关卡自检都不受影响。
    /// 独立成菜单是因为"一键生成 / 重建"仍然产出白盒墙，重跑之后需要再把墙打扮回来。
    /// </para>
    /// </summary>
    public static class LevelWallDressMenu
    {
        [MenuItem("Tools/RTT/关卡/4. 重拼墙体（template 套件）", priority = 14)]
        public static void Run()
        {
            Transform walls = FindWalls();
            if (walls == null)
            {
                Debug.LogError(
                    "[重拼墙体] 没找到 Level_Courtyard/Environment/Walls。" +
                    "先跑「关卡/2. 一键生成」或「3. 重建」把白盒关卡生成出来。");
                return;
            }

            CourtyardWallDresser.Result result = CourtyardWallDresser.Dress(walls);

            if (result.Segments == 0)
            {
                Debug.LogError("[重拼墙体] Walls 下面没有任何带 BoxCollider 的墙段，已中止（模板件可能没导入）。");
                return;
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

            Debug.Log(
                $"[重拼墙体] {result.Segments} 段墙 → {result.Modules} 个模组 + {result.Posts} 根转角柱（高度统一压到 3.0m 对齐碰撞盒）。");
        }

        private static Transform FindWalls()
        {
            GameObject level = GameObject.Find("Level_Courtyard");
            if (level != null)
            {
                Transform environment = level.transform.Find("Environment");
                if (environment != null)
                {
                    Transform walls = environment.Find("Walls");
                    if (walls != null) return walls;
                }
            }

            // 兜底：场景里直接叫 Walls 的容器（旧关卡结构）。
            GameObject fallback = GameObject.Find("Walls");
            return fallback != null ? fallback.transform : null;
        }
    }
}
