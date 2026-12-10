using RTT.Gameplay.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 给场景里所有英雄补挂 <see cref="HeroHealth"/>。
    /// <para>
    /// 组件是「不挂即静默失效」的类型：守卫开火只广播 <c>GuardFiredEvent</c>，
    /// 没有 HeroHealth 就没人认领伤害，表现为「被开枪打中但一点事都没有」。
    /// 所以提供一键挂载，而不是让用户逐个空物体找。
    /// </para>
    /// </summary>
    public static class HeroHealthSetupMenu
    {
        [MenuItem("Tools/RTT/关卡/0. 给所有英雄挂 HeroHealth", priority = 10)]
        public static void AttachToAllHeroes()
        {
            HeroUnit[] heroes = Object.FindObjectsOfType<HeroUnit>();
            if (heroes.Length == 0)
            {
                Debug.LogWarning("[HeroHealth] 场景里没有 HeroUnit，先确认英雄已经摆进场景。");
                return;
            }

            int added = 0;

            for (int i = 0; i < heroes.Length; i++)
            {
                HeroUnit hero = heroes[i];

                if (hero.GetComponent<HeroHealth>() != null) continue;

                // 记 Undo：批量挂载出问题时可以一次 Ctrl+Z 撤掉。
                Undo.AddComponent<HeroHealth>(hero.gameObject);
                added++;
            }

            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(heroes[0].gameObject.scene);
                Debug.Log($"[HeroHealth] 已给 {added} 个英雄挂上生命值组件（现有生命上限取各自 HeroConfigSO.MaxHealth）。");
            }
            else
            {
                Debug.Log($"[HeroHealth] 场景里 {heroes.Length} 个英雄都已经挂过了，无需重复挂载。");
            }
        }
    }
}
