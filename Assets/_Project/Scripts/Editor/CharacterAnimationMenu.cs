using UnityEditor;

namespace RTT.EditorTools
{
    /// <summary>
    /// 角色动画接入的两个入口菜单。只做编排，具体逻辑分别在
    /// <see cref="CharacterAnimationAssetBuilder"/> 与 <see cref="CharacterSceneAttacher"/> 里。
    /// </summary>
    public static class CharacterAnimationMenu
    {
        [MenuItem("Tools/RTT/角色动画/1. 生成动画配置 (SO)", priority = 20)]
        public static void GenerateSets()
        {
            CharacterAnimationAssetBuilder.BuildAll();
        }

        [MenuItem("Tools/RTT/角色动画/2. 挂接模型到英雄与守卫", priority = 21)]
        public static void AttachModels()
        {
            CharacterSceneAttacher.AttachAll();
        }
    }
}
