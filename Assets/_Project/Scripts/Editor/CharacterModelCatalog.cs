using RTT.Core;

namespace RTT.EditorTools
{
    /// <summary>
    /// 三个低模与各自动画配置的对照表：路径、目标资产名、对应英雄。
    /// <para>
    /// 单独成文件是因为"生成配置"与"场景挂接"两个工具都要用它，
    /// 写在任一菜单文件里都会变成另一个文件反向依赖菜单，读起来别扭。
    /// </para>
    /// </summary>
    internal static class CharacterModelCatalog
    {
        internal const string ArtFolder = "Assets/_Project/Art/3d";
        internal const string DataFolder = "Assets/_Project/Data/Characters";

        internal struct ModelSpec
        {
            public string FileName;
            public string AssetName;
            public string Label;
            public bool IsHero;
            public HeroId Hero;
        }

        internal static readonly ModelSpec[] Models =
        {
            new ModelSpec { FileName = "character-knight.fbx", AssetName = "CharAnim_Blade", Label = "刃（knight）", IsHero = true, Hero = HeroId.Blade },
            new ModelSpec { FileName = "character-soldier.fbx", AssetName = "CharAnim_Crow", Label = "鸦（soldier）", IsHero = true, Hero = HeroId.Crow },
            // 守卫用 alien：与 zombie 同一套 Generic 绑定（32 个 take，9 个动作槽位全覆盖），动画配置沿用 CharAnim_Guard（资产名不变，
            // 场景与驱动的引用就不会断）。想换回 zombie 只改这一行 FileName / Label 再跑两个菜单即可。
            new ModelSpec { FileName = "character-alien.fbx", AssetName = "CharAnim_Guard", Label = "守卫（alien）", IsHero = false },
        };

        /// <summary>低模 FBX 的工程内路径。</summary>
        internal static string FbxPath(ModelSpec spec) => $"{ArtFolder}/{spec.FileName}";

        /// <summary>该角色动画配置资产的工程内路径。</summary>
        internal static string AssetPath(ModelSpec spec) => $"{DataFolder}/{spec.AssetName}.asset";
    }
}
