using RTT.Data;
using RTT.Gameplay.Cameras;
using RTT.Gameplay.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 4 区 U 型庭院的幂等生成器：只接管 <c>Level_Courtyard</c> 下的 Environment / Zones / Guards / Heroes，
    /// 相机、输入、HUD、音效等系统对象一律不动。
    /// <para>
    /// 重建前先把当前场景另存为 <see cref="Courtyard4ZoneSpec.TargetScenePath"/>，
    /// 原 <c>SampleScene</c> 永远不会被写入。
    /// </para>
    /// </summary>
    internal static class CourtyardLevelBuilder
    {
        [MenuItem("Tools/RTT/关卡/3. 重建 4 区庭院（仅地形与角色）", priority = 23)]
        internal static void BuildFromMenu()
        {
            BuildAll();
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[4区] 地形与角色已重建并保存。");
        }

        internal static void BuildAll()
        {
            if (!EnsureTargetScene()) return;

            Transform root = EnsureRoot();
            Material wallMaterial = CourtyardEnvironmentBuilder.FindLegacyMaterial("Obstacle", null);
            Material bushMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Bush.mat");

            CourtyardEnvironmentBuilder.Build(root, wallMaterial, bushMaterial);
            BuildZones(root);
            CourtyardActorBuilder.Build(root);
            BuildExtractionZone();
            WireLevelFlow();
            ApplyCameraConfig();
            CleanupLegacy();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        // ---------------------------------------------------------------- 场景与容器

        /// <summary>不是目标场景就先"另存为"，保证原 3 区场景不被改写。</summary>
        private static bool EnsureTargetScene()
        {
            Scene active = SceneManager.GetActiveScene();

            if (active.path == Courtyard4ZoneSpec.TargetScenePath) return true;

            if (!EditorSceneManager.SaveScene(active, Courtyard4ZoneSpec.TargetScenePath))
            {
                Debug.LogError($"[4区] 另存场景失败：{Courtyard4ZoneSpec.TargetScenePath}");
                return false;
            }

            Debug.Log($"[4区] 已另存为新场景 {Courtyard4ZoneSpec.TargetScenePath}（原场景未改动）。");
            return true;
        }

        private static Transform EnsureRoot()
        {
            GameObject rootGo = GameObject.Find(Courtyard4ZoneSpec.RootObjectName);
            if (rootGo == null) rootGo = new GameObject(Courtyard4ZoneSpec.RootObjectName);

            rootGo.transform.position = Vector3.zero;
            rootGo.transform.rotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;

            return rootGo.transform;
        }

        internal static Transform EnsureChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        internal static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static void BuildZones(Transform root)
        {
            Transform container = EnsureChild(root, "Zones");
            ClearChildren(container);

            foreach (Courtyard4ZoneSpec.ZoneMarkerSpec spec in Courtyard4ZoneSpec.Zones)
            {
                var go = new GameObject(spec.Name);
                go.transform.SetParent(container, false);
                go.transform.position = spec.Position;
            }
        }

        // ---------------------------------------------------------------- 撤离区与关卡接线

        private static void BuildExtractionZone()
        {
            GameObject zone = GameObject.Find("ExtractionZone");
            if (zone == null)
            {
                zone = new GameObject("ExtractionZone");
                zone.AddComponent<BoxCollider>();
                zone.AddComponent<ExtractionZone>();
            }

            Courtyard4ZoneSpec.BoxSpec spec = Courtyard4ZoneSpec.ExtractionZone;

            // 缩放过会把盒子的世界尺寸放大，统一归一，交给 BoxCollider.size 表达。
            // 层必须归到 Ground：它只是个 Trigger 判定盒、没有 Renderer，既不被烘焙采集，也不会挡住点击地面，
            // 而留在 Default 层会让关卡自检直接报错。
            zone.layer = Courtyard4ZoneSpec.LayerGround;
            zone.transform.position = new Vector3(spec.Center.x, Courtyard4ZoneSpec.ActorGroundY, spec.Center.z);
            zone.transform.rotation = Quaternion.identity;
            zone.transform.localScale = Vector3.one;

            var box = zone.GetComponent<BoxCollider>();
            if (box == null) box = zone.AddComponent<BoxCollider>();

            box.center = new Vector3(0f, spec.Size.y * 0.5f, 0f);
            box.size = spec.Size;
            box.isTrigger = true;
        }

        private static void WireLevelFlow()
        {
            var flow = Object.FindObjectOfType<LevelFlowController>();
            if (flow == null)
            {
                Debug.LogError("[4区] 场景里找不到 LevelFlowController，撤离判定不会生效。");
                return;
            }

            var zone = Object.FindObjectOfType<ExtractionZone>();
            var target = Object.FindObjectOfType<LevelTargetMarker>();

            if (target == null)
            {
                Debug.LogError("[4区] 没有找到任何 LevelTargetMarker（红衣目标未挂上），关卡胜利条件无法成立。");
            }

            var serialized = new SerializedObject(flow);
            serialized.FindProperty("_extractionZone").objectReferenceValue = zone;
            serialized.FindProperty("_target").objectReferenceValue = target;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>把相机配置换成 Courtyard 变体，并就地更新它的活动边界。</summary>
        private static void ApplyCameraConfig()
        {
            var cameraConfig = AssetDatabase.LoadAssetAtPath<CameraConfigSO>(Courtyard4ZoneSpec.CameraConfigAssetPath);
            if (cameraConfig == null)
            {
                Debug.LogError($"[4区] 找不到相机配置 {Courtyard4ZoneSpec.CameraConfigAssetPath}");
                return;
            }

            var configSerialized = new SerializedObject(cameraConfig);
            configSerialized.FindProperty("_boundsMinXZ").vector2Value = Courtyard4ZoneSpec.CameraBoundsMinXZ;
            configSerialized.FindProperty("_boundsMaxXZ").vector2Value = Courtyard4ZoneSpec.CameraBoundsMaxXZ;
            configSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cameraConfig);

            var rig = Object.FindObjectOfType<RtsCameraController>();
            if (rig == null)
            {
                Debug.LogError("[4区] 场景里找不到 RtsCameraController（相机配置未生效）。");
                return;
            }

            var rigSerialized = new SerializedObject(rig);
            rigSerialized.FindProperty("_config").objectReferenceValue = cameraConfig;
            rigSerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>旧白盒的地形、路点与空容器清掉，避免与新生成的物体叠在一起。</summary>
        private static void CleanupLegacy()
        {
            string[] legacyNames = { "WP_1", "WP_2", "WP_3", "Obstacle", "Grass" };

            foreach (string name in legacyNames)
            {
                GameObject legacy = GameObject.Find(name);
                if (legacy != null) Object.DestroyImmediate(legacy);
            }

            GameObject whiteBox = GameObject.Find("Level_WhiteBox");
            if (whiteBox != null && whiteBox.transform.childCount == 0) Object.DestroyImmediate(whiteBox);
        }
    }
}
