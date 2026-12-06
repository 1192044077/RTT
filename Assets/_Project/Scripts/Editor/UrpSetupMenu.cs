using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RTT.EditorTools
{
    /// <summary>
    /// 一键把项目从内置渲染管线切到 URP。只跑一次，之后可以删掉（保留也无害）。
    /// <para>
    /// 做三件事：
    /// 1. 生成 UniversalRendererData 与 UniversalRenderPipelineAsset；
    /// 2. 把管线资产挂到 GraphicsSettings（Quality 未单独覆盖时即全局生效）；
    /// 3. 把 shader 为 Standard 的材质就地转成 URP/Lit —— 材质 GUID 不变，场景引用不会断。
    /// </para>
    /// <para>
    /// 为什么用脚本而不是手动点：材质只有 3 个，但手动改要逐个搬运 _Color → _BaseColor、
    /// _Glossiness → _Smoothness，容易漏；脚本可重复执行、结果确定。
    /// </para>
    /// </summary>
    internal static class UrpSetupMenu
    {
        private const string ProjectFolder = "Assets/_Project";
        private const string SettingsFolder = ProjectFolder + "/Settings";
        private const string RendererPath = SettingsFolder + "/URP-Renderer.asset";
        private const string PipelinePath = SettingsFolder + "/URP-Pipeline.asset";

        private const string StandardShaderName = "Standard";
        private const string UrpLitShaderName = "Universal Render Pipeline/Lit";
        private const string WhiteBoxPath = ProjectFolder + "/Art/WhiteBox.mat";

        [MenuItem("RTT/Setup/切换到 URP")]
        private static void Setup()
        {
            UniversalRendererData rendererData = LoadOrCreateRenderer();
            if (rendererData == null) return;

            UniversalRenderPipelineAsset pipeline = LoadOrCreatePipeline(rendererData);
            if (pipeline == null) return;

            GraphicsSettings.defaultRenderPipeline = pipeline;

            int converted = ConvertStandardMaterials();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[URP Setup] 完成。默认管线 = {(GraphicsSettings.defaultRenderPipeline != null ? GraphicsSettings.defaultRenderPipeline.name : "未设置")}，" +
                $"转换材质 {converted} 个。\n" +
                "若 Project Settings > Graphics 的 Scriptable Render Pipeline Settings 仍为空，请手动拖入 URP-Pipeline.asset。");
        }

        private static UniversalRendererData LoadOrCreateRenderer()
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data != null) return data;

            EnsureSettingsFolder();

            data = ScriptableObject.CreateInstance<UniversalRendererData>();
            data.name = "URP-Renderer";
            AssetDatabase.CreateAsset(data, RendererPath);

            return data;
        }

        private static UniversalRenderPipelineAsset LoadOrCreatePipeline(UniversalRendererData rendererData)
        {
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline != null) return pipeline;

            EnsureSettingsFolder();

            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            if (pipeline == null)
            {
                Debug.LogError("[URP Setup] 创建 UniversalRenderPipelineAsset 失败，请确认 URP 包已正确安装。");
                return null;
            }

            pipeline.name = "URP-Pipeline";
            AssetDatabase.CreateAsset(pipeline, PipelinePath);

            return pipeline;
        }

        private static void EnsureSettingsFolder()
        {
            if (AssetDatabase.IsValidFolder(SettingsFolder)) return;

            AssetDatabase.CreateFolder(ProjectFolder, "Settings");
        }

        /// <summary>把 Assets/_Project 下所有 Standard 材质转成 URP/Lit，保留颜色与光滑度。</summary>
        private static int ConvertStandardMaterials()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                Debug.LogError($"[URP Setup] 找不到 {UrpLitShaderName}，材质未转换。");
                return 0;
            }

            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { ProjectFolder });
            int converted = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

                if (material == null || material.shader == null) continue;
                if (material.shader.name != StandardShaderName) continue;

                // 必须先读旧值再换 shader：换完之后 _Color / _Glossiness 就不存在了。
                Color baseColor = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                float smoothness = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0.5f;
                float metallic = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;

                material.shader = urpLit;
                material.SetColor("_BaseColor", baseColor);
                material.SetFloat("_Smoothness", smoothness);
                material.SetFloat("_Metallic", metallic);

                EditorUtility.SetDirty(material);
                converted++;

                Debug.Log($"[URP Setup] 材质已转换：{path}");
            }

            return converted;
        }

        /// <summary>
        /// 把当前已加载场景里仍引用内建 Default-Material 的渲染器，就地换成项目内的 URP 材质。
        /// <para>
        /// 为什么需要这一步：场景里有 5 个渲染器（地面、英雄等）压根没用项目材质，
        /// 用的是引擎内置 Default-Material（Standard 着色器），切到 URP 后必然粉红。
        /// 内置资源不可修改，只能替换成一份等价的白色 URP 材质。
        /// </para>
        /// <para>
        /// 直接改内存中的场景对象，不重写 .scene 文件，因此不会冲掉你未保存的改动；
        /// 执行完自行 Ctrl+S 保存即可。
        /// </para>
        /// </summary>
        [MenuItem("RTT/Setup/修复场景中的内建材质")]
        private static void FixBuiltInMaterials()
        {
            Shader urpLit = Shader.Find(UrpLitShaderName);
            if (urpLit == null)
            {
                Debug.LogError($"[URP Setup] 找不到 {UrpLitShaderName}，无法修复。请确认 URP 包已安装且项目已切到 URP。");
                return;
            }

            Material whiteBox = LoadOrCreateWhiteBoxMaterial(urpLit);
            if (whiteBox == null) return;

            int replaced = 0;

            MeshRenderer[] meshRenderers = Object.FindObjectsOfType<MeshRenderer>(true);
            for (int i = 0; i < meshRenderers.Length; i++)
            {
                replaced += ReplaceBuiltIn(meshRenderers[i], whiteBox);
            }

            // 后续接入 Mixamo 后英雄会换成蒙皮网格，这里一并处理，避免那时再踩一次。
            SkinnedMeshRenderer[] skinnedRenderers = Object.FindObjectsOfType<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinnedRenderers.Length; i++)
            {
                replaced += ReplaceBuiltIn(skinnedRenderers[i], whiteBox);
            }

            Debug.Log($"[URP Setup] 场景内建材质已替换：{replaced} 个渲染器 → WhiteBox.mat。请 Ctrl+S 保存场景。");
        }

        /// <summary>渲染器上所有"内建 Standard / 丢失 shader / 空材质"的槽位，都换成 URP 材质。返回替换数量。</summary>
        private static int ReplaceBuiltIn(Renderer renderer, Material replacement)
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < materials.Length; i++)
            {
                if (!IsBuiltInStandard(materials[i])) continue;

                materials[i] = replacement;
                changed = true;
            }

            if (!changed) return 0;

            renderer.sharedMaterials = materials;
            EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
            return 1;
        }

        private static bool IsBuiltInStandard(Material material)
        {
            // 空槽位与丢失 shader 的材质在 URP 下同样是粉色，一并替换。
            if (material == null) return true;

            Shader shader = material.shader;
            if (shader == null) return true;

            return shader.name == StandardShaderName || shader.name == "Hidden/InternalErrorShader";
        }

        /// <summary>创建/复用一个白色 URP 材质，等价于原来的 Default-Material。</summary>
        private static Material LoadOrCreateWhiteBoxMaterial(Shader urpLit)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(WhiteBoxPath);
            if (material == null)
            {
                material = new Material(urpLit) { name = "WhiteBox" };
                AssetDatabase.CreateAsset(material, WhiteBoxPath);
            }

            if (material.shader != urpLit) material.shader = urpLit;

            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);

            AssetDatabase.SaveAssets();
            return material;
        }
    }
}
