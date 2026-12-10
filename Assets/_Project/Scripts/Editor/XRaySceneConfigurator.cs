using RTT.Core;
using RTT.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace RTT.EditorTools
{
    /// <summary>
    /// X-Ray 的场景 / 管线接线：把角色模型固定到剪影层，并把 <see cref="XRaySilhouetteFeature"/>
    /// 建进 URP-Renderer.asset、接好三份材质。
    /// </summary>
    internal static class XRaySceneConfigurator
    {
        private const string FeatureName = "XRay Silhouette";

        /// <summary>把每个角色的模型渲染器固定到 XRayHero / XRayGuard 层（根节点 Collider 层不动）。</summary>
        internal static int ConfigureCharacters()
        {
            if (!EnsureLayer(XRayLayers.HeroSlot, XRayLayers.HeroName)) return 0;
            if (!EnsureLayer(XRayLayers.GuardSlot, XRayLayers.GuardName)) return 0;

            int heroLayer = LayerMask.NameToLayer(XRayLayers.HeroName);
            int guardLayer = LayerMask.NameToLayer(XRayLayers.GuardName);
            if (heroLayer < 0 || guardLayer < 0) return 0;

            int count = 0;
            CharacterAnimationDriver[] drivers = Object.FindObjectsOfType<CharacterAnimationDriver>(true);

            foreach (CharacterAnimationDriver driver in drivers)
            {
                if (driver == null) continue;

                RemoveLegacyTagger(driver);

                Transform visual = ResolveVisual(driver);
                if (visual == null) continue;

                int layer = driver is HeroAnimationDriver ? heroLayer : guardLayer;

                foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.gameObject.layer == layer) continue;

                    Undo.RecordObject(renderer.gameObject, "设置 X-Ray 层");
                    renderer.gameObject.layer = layer;
                }

                count++;
            }

            return count;
        }

        /// <summary>确保 URP-Renderer.asset 里有且只有一个 X-Ray Feature，并接好材质 / 层掩码。</summary>
        internal static bool InstallFeature(Material heroMaterial, Material guardMaterial, Material occluderMaterial)
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(XRaySetupMenu.RendererPath);
            if (rendererData == null)
            {
                Debug.LogError($"[X-Ray] 找不到 Renderer Data：{XRaySetupMenu.RendererPath}");
                return false;
            }

            var dataSerialized = new SerializedObject(rendererData);
            SerializedProperty features = dataSerialized.FindProperty("m_RendererFeatures");
            if (features == null)
            {
                Debug.LogError("[X-Ray] 读不到 m_RendererFeatures，请手动添加 Feature。");
                return false;
            }

            XRaySilhouetteFeature feature = FindFeature(features);
            bool created = false;

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<XRaySilhouetteFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, rendererData);

                dataSerialized.Update();
                features = dataSerialized.FindProperty("m_RendererFeatures");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                dataSerialized.ApplyModifiedProperties();

                created = true;
            }

            ApplySettings(feature, heroMaterial, guardMaterial, occluderMaterial);
            DisableLegacyRenderObjects(features);

            EditorUtility.SetDirty(rendererData);
            if (created) AssetDatabase.SaveAssets();

            return true;
        }

        private static XRaySilhouetteFeature FindFeature(SerializedProperty features)
        {
            for (int i = 0; i < features.arraySize; i++)
            {
                if (features.GetArrayElementAtIndex(i).objectReferenceValue is XRaySilhouetteFeature existing)
                {
                    return existing;
                }
            }

            return null;
        }

        private static void ApplySettings(
            XRaySilhouetteFeature feature, Material heroMaterial, Material guardMaterial, Material occluderMaterial)
        {
            int heroLayer = XRayLayers.Hero >= 0 ? XRayLayers.Hero : XRayLayers.HeroSlot;
            int guardLayer = XRayLayers.Guard >= 0 ? XRayLayers.Guard : XRayLayers.GuardSlot;

            var serialized = new SerializedObject(feature);
            SerializedProperty settings = serialized.FindProperty("_settings");
            if (settings == null) return;

            settings.FindPropertyRelative("passEvent").intValue = (int)RenderPassEvent.AfterRenderingTransparents;
            // 遮挡层 = 墙 + 草丛：草丛是不透明可进入的遮挡物，蹲在里面的人要靠 X-Ray 出剪影才看得见。
            settings.FindPropertyRelative("occluderLayerMask").intValue = OccluderMask();
            settings.FindPropertyRelative("heroLayerMask").intValue = 1 << heroLayer;
            settings.FindPropertyRelative("guardLayerMask").intValue = 1 << guardLayer;
            settings.FindPropertyRelative("occluderDepthMaterial").objectReferenceValue = occluderMaterial;
            settings.FindPropertyRelative("heroSilhouetteMaterial").objectReferenceValue = heroMaterial;
            settings.FindPropertyRelative("guardSilhouetteMaterial").objectReferenceValue = guardMaterial;

            SerializedProperty active = serialized.FindProperty("m_Active");
            if (active != null) active.boolValue = true;

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);
        }

        /// <summary>旧的 Render Objects（XRay Hero / XRay Guard）会重复绘制，统一停用。</summary>
        private static void DisableLegacyRenderObjects(SerializedProperty features)
        {
            for (int i = 0; i < features.arraySize; i++)
            {
                Object asset = features.GetArrayElementAtIndex(i).objectReferenceValue;
                if (asset == null || asset is XRaySilhouetteFeature) continue;
                if (asset.name.IndexOf("XRay", System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                var serialized = new SerializedObject(asset);
                SerializedProperty active = serialized.FindProperty("m_Active");
                if (active == null) continue;

                active.boolValue = false;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
            }
        }

        /// <summary>旧方案在角色上挂的运行时切层组件，留着会把层改回去，统一删掉。</summary>
        private static void RemoveLegacyTagger(CharacterAnimationDriver driver)
        {
            var tagger = driver.GetComponent("XRayOcclusionTagger");
            if (tagger != null) Undo.DestroyObjectImmediate(tagger);
        }

        /// <summary>优先读驱动上拖好的 <c>_visual</c>；没绑定就退到子级 Animator 所在节点。</summary>
        private static Transform ResolveVisual(CharacterAnimationDriver driver)
        {
            var serialized = new SerializedObject(driver);
            SerializedProperty visualProperty = serialized.FindProperty("_visual");
            if (visualProperty != null && visualProperty.objectReferenceValue is Transform visual) return visual;

            Animator animator = driver.GetComponentInChildren<Animator>(true);
            return animator != null ? animator.transform : null;
        }

        /// <summary>
        /// 遮挡层掩码：Obstacle(6) + Bush(7)。
        /// 草丛是不透明可进入的遮挡物，本体必须参与遮挡深度，蹲在里面的人才会像墙后一样出剪影。
        /// </summary>
        private static int OccluderMask()
        {
            int obstacle = LayerMask.NameToLayer(GameLayers.ObstacleName);
            int bush = LayerMask.NameToLayer(GameLayers.BushName);

            // 层名被改坏时退回工程约定的固定槽位，避免一键接入写出 0 掩码（等于关掉整条 X-Ray）。
            if (obstacle < 0) obstacle = 6;
            if (bush < 0) bush = 7;

            return (1 << obstacle) | (1 << bush);
        }

        /// <summary>层不存在时写入指定槽位；槽位被别的名字占用则报错而不是覆盖。</summary>
        private static bool EnsureLayer(int slot, string layerName)
        {
            if (LayerMask.NameToLayer(layerName) >= 0) return true;

            Object[] tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0)
            {
                Debug.LogError($"[X-Ray] 读不到 TagManager.asset，请手动在 Tags and Layers 添加 {layerName}。");
                return false;
            }

            var tagManager = new SerializedObject(tagManagerAssets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            SerializedProperty slotProperty = layers.GetArrayElementAtIndex(slot);

            string occupied = slotProperty.stringValue;
            if (!string.IsNullOrEmpty(occupied) && occupied != layerName)
            {
                Debug.LogError($"[X-Ray] 层槽位 {slot} 已被 \"{occupied}\" 占用，无法写入 \"{layerName}\"。");
                return false;
            }

            slotProperty.stringValue = layerName;
            tagManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            return true;
        }
    }
}
