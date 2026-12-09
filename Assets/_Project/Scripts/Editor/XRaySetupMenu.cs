using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// X-Ray 剪影的材质生成入口。
    /// <para>
    /// 三份材质：英雄剪影（青蓝）、守卫剪影（暗红）、遮挡物线性深度（无颜色）。
    /// 生成完跑「2. 一键接入」把 Feature 建进 URP-Renderer.asset 并接线。
    /// </para>
    /// </summary>
    internal static class XRaySetupMenu
    {
        internal const string SilhouetteShaderPath = "Assets/_Project/Shaders/XRaySilhouette.shader";
        internal const string OccluderShaderPath = "Assets/_Project/Shaders/XRayOccluderDepth.shader";

        private const string MaterialFolder = "Assets/_Project/Art";

        internal const string HeroMaterialPath = MaterialFolder + "/XRay_Hero.mat";
        internal const string GuardMaterialPath = MaterialFolder + "/XRay_Guard.mat";
        internal const string OccluderMaterialPath = MaterialFolder + "/XRay_OccluderDepth.mat";

        internal const string RendererPath = "Assets/_Project/Settings/URP-Renderer.asset";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private static readonly Color HeroColor = new Color(0.25f, 0.86f, 1f, 0.55f);
        private static readonly Color GuardColor = new Color(0.86f, 0.16f, 0.16f, 0.55f);

        [MenuItem("Tools/RTT/X-Ray/1. 生成剪影材质", priority = 1)]
        public static void CreateMaterials()
        {
            var created = GenerateMaterials();
            if (created == null)
            {
                Debug.LogError("[X-Ray] 材质生成失败，请确认两个 Shader 已导入。");
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[X-Ray] 已生成 XRay_Hero.mat / XRay_Guard.mat / XRay_OccluderDepth.mat。");
        }

        [MenuItem("Tools/RTT/X-Ray/2. 一键接入", priority = 2)]
        public static void Install()
        {
            var created = GenerateMaterials();
            if (created == null)
            {
                Debug.LogError("[X-Ray] 材质生成失败，请确认两个 Shader 已导入。");
                return;
            }

            int characters = XRaySceneConfigurator.ConfigureCharacters();
            bool featureOk = XRaySceneConfigurator.InstallFeature(
                created.Value.Hero, created.Value.Guard, created.Value.Occluder);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!featureOk)
            {
                Debug.LogWarning(
                    "[X-Ray] 角色层已配好，但 URP Feature 未能自动创建。" +
                    "请在 URP-Renderer.asset 上 Add Renderer Feature → XRay Silhouette Feature，再拖入三份材质。");
                return;
            }

            Debug.Log(
                $"[X-Ray] 接入完成：{characters} 个角色模型已固定到 XRayHero/XRayGuard 层，" +
                "URP Feature 已建好并接线（旧的 Render Objects 已停用）。进 Play 验证即可。");
        }

        /// <summary>三份材质；任何一份失败返回 null。</summary>
        private static (Material Hero, Material Guard, Material Occluder)? GenerateMaterials()
        {
            var silhouetteShader = AssetDatabase.LoadAssetAtPath<Shader>(SilhouetteShaderPath);
            var occluderShader = AssetDatabase.LoadAssetAtPath<Shader>(OccluderShaderPath);
            if (silhouetteShader == null || occluderShader == null) return null;

            Material hero = CreateOrUpdateMaterial(HeroMaterialPath, silhouetteShader);
            Material guard = CreateOrUpdateMaterial(GuardMaterialPath, silhouetteShader);
            Material occluder = CreateOrUpdateMaterial(OccluderMaterialPath, occluderShader);
            if (hero == null || guard == null || occluder == null) return null;

            hero.SetColor(BaseColorId, HeroColor);
            guard.SetColor(BaseColorId, GuardColor);
            EditorUtility.SetDirty(hero);
            EditorUtility.SetDirty(guard);

            return (hero, guard, occluder);
        }

        private static Material CreateOrUpdateMaterial(string path, Shader shader)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (material == null)
            {
                material = new Material(shader);
                material.name = System.IO.Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
