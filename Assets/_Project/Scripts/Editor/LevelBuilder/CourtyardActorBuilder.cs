using RTT.AI.StateMachine;
using RTT.Data;
using RTT.Gameplay.Level;
using RTT.Gameplay.Units;
using RTT.Presentation;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 生成 10 名守卫与 2 名英雄，并绑定感知 / 巡逻 / 关卡配置。
    /// <para>
    /// 工程里守卫没有做 Prefab（都是场景对象，带 <c>VisionCone</c>、动画驱动与低模子物体），
    /// 所以"PreFab 优先"退化为：能找到 Prefab 就实例化，找不到就直接克隆场景里的现有守卫，
    /// 这样新增的守卫同样带着视野锥与模型，不会变成"只有逻辑没有外观"的空壳。
    /// </para>
    /// </summary>
    internal static class CourtyardActorBuilder
    {
        internal static void Build(Transform root)
        {
            GuardPerceptionConfigSO perception =
                AssetDatabase.LoadAssetAtPath<GuardPerceptionConfigSO>(Courtyard4ZoneSpec.GuardPerceptionAssetPath);
            GuardConfigSO guardConfig =
                AssetDatabase.LoadAssetAtPath<GuardConfigSO>(Courtyard4ZoneSpec.GuardConfigAssetPath);

            if (perception == null) Debug.LogError($"[4区] 缺少感知配置 {Courtyard4ZoneSpec.GuardPerceptionAssetPath}");
            if (guardConfig == null) Debug.LogError($"[4区] 缺少守卫配置 {Courtyard4ZoneSpec.GuardConfigAssetPath}");

            BuildGuards(root, perception, guardConfig);
            BuildHeroes(root);
        }

        private static void BuildGuards(Transform root, GuardPerceptionConfigSO perception, GuardConfigSO config)
        {
            Transform container = CourtyardLevelBuilder.EnsureChild(root, "Guards");
            CourtyardLevelBuilder.ClearChildren(container);

            // 先取模板再清理：模板本身就是待删除的旧守卫之一，得在删除前克隆出来。
            GameObject template = FindGuardTemplate();
            if (template == null)
            {
                Debug.LogError("[4区] 场景里找不到任何 GuardController 可作为守卫模板，守卫生成中止。");
                return;
            }

            var oldGuards = Object.FindObjectsOfType<GuardController>(true);

            foreach (Courtyard4ZoneSpec.GuardSpec spec in Courtyard4ZoneSpec.Guards)
            {
                GameObject clone = InstantiateTemplate(template, container);
                clone.name = spec.Name;
                clone.transform.position = new Vector3(spec.Position.x, Courtyard4ZoneSpec.ActorGroundY, spec.Position.z);
                clone.transform.rotation = Quaternion.Euler(0f, spec.Yaw, 0f);

                TrimOptionalMarkers(clone, spec.IsRedTarget);
                BindGuard(clone, perception, config, spec);
                CreateWaypointGizmos(clone.transform, spec);
            }

            for (int i = 0; i < oldGuards.Length; i++)
            {
                if (oldGuards[i] == null) continue;
                if (oldGuards[i].transform.IsChildOf(container)) continue;

                Object.DestroyImmediate(oldGuards[i].gameObject);
            }
        }

        private static void BuildHeroes(Transform root)
        {
            Transform container = CourtyardLevelBuilder.EnsureChild(root, "Heroes");

            foreach (Courtyard4ZoneSpec.HeroSpawnSpec spec in Courtyard4ZoneSpec.Heroes)
            {
                GameObject hero = GameObject.Find(spec.Name);
                if (hero == null)
                {
                    Debug.LogError($"[4区] 场景里找不到 {spec.Name}，跳过（请先保留原英雄对象）。");
                    continue;
                }

                hero.transform.SetParent(container, false);
                hero.transform.position = new Vector3(spec.Position.x, Courtyard4ZoneSpec.ActorGroundY, spec.Position.z);
                hero.transform.rotation = Quaternion.Euler(0f, spec.Yaw, 0f);

                var unit = hero.GetComponent<HeroUnit>();
                var heroConfig = AssetDatabase.LoadAssetAtPath<HeroConfigSO>(spec.ConfigAssetPath);

                if (unit == null) { Debug.LogError($"[4区] {spec.Name} 上没有 HeroUnit"); continue; }
                if (heroConfig == null) { Debug.LogError($"[4区] 找不到英雄配置 {spec.ConfigAssetPath}"); continue; }

                var serialized = new SerializedObject(unit);
                serialized.FindProperty("_config").objectReferenceValue = heroConfig;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BindGuard(GameObject guard, GuardPerceptionConfigSO perception, GuardConfigSO config, Courtyard4ZoneSpec.GuardSpec spec)
        {
            var controller = guard.GetComponent<GuardController>();
            if (controller == null) return;

            var controllerSerialized = new SerializedObject(controller);
            controllerSerialized.FindProperty("_config").objectReferenceValue = config;
            WriteWaypoints(controllerSerialized.FindProperty("_waypoints"), spec);
            controllerSerialized.ApplyModifiedPropertiesWithoutUndo();

            var sensor = guard.GetComponent<RTT.AI.Perception.VisionSensor>();
            if (sensor != null)
            {
                var sensorSerialized = new SerializedObject(sensor);
                sensorSerialized.FindProperty("_config").objectReferenceValue = perception;
                sensorSerialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void WriteWaypoints(SerializedProperty array, Courtyard4ZoneSpec.GuardSpec spec)
        {
            if (array == null) return;

            array.arraySize = spec.Waypoints.Length;
            for (int i = 0; i < spec.Waypoints.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                Courtyard4ZoneSpec.WaypointSpec wp = spec.Waypoints[i];

                element.FindPropertyRelative("Position").vector3Value =
                    new Vector3(wp.WorldPosition.x, 0f, wp.WorldPosition.z);
                element.FindPropertyRelative("WaitSeconds").floatValue = 0f;

                // (0,0,0) = 朝向下一个路点，往返巡逻时即折返方向。
                element.FindPropertyRelative("LookEuler").vector3Value = Vector3.zero;
            }
        }

        /// <summary>路点除了写进组件，还留个子物体在 Scene 视图里点到：文档要求 WP_&lt;区&gt;&lt;序号&gt; 命名。</summary>
        private static void CreateWaypointGizmos(Transform guard, Courtyard4ZoneSpec.GuardSpec spec)
        {
            foreach (Courtyard4ZoneSpec.WaypointSpec wp in spec.Waypoints)
            {
                var go = new GameObject(wp.Name);
                go.layer = Courtyard4ZoneSpec.LayerObstacle;
                go.transform.SetParent(guard, false);
                go.transform.position = wp.WorldPosition;
            }
        }

        /// <summary>非红衣目标要去掉关卡标记；目标则确保两个标记都在。</summary>
        private static void TrimOptionalMarkers(GameObject guard, bool isTarget)
        {
            var targetMarker = guard.GetComponent<LevelTargetMarker>();

            if (!isTarget)
            {
                if (targetMarker != null) Object.DestroyImmediate(targetMarker);
                return;
            }

            if (targetMarker == null) guard.AddComponent<LevelTargetMarker>();

            // ObjectiveWorldMarker 是 UI 世界标记，模板守卫上可能没有，补一个并在运行时自查。
            if (guard.GetComponent<ObjectiveWorldMarker>() == null) guard.AddComponent<ObjectiveWorldMarker>();
        }

        private static GameObject FindGuardTemplate()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab Guard"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && prefab.GetComponent<GuardController>() != null) return prefab;
            }

            // 退路：优先挑带关卡标记的那个（组件最全），克隆后按需再摘掉。
            var guards = Object.FindObjectsOfType<GuardController>(true);
            GuardController fallback = null;

            for (int i = 0; i < guards.Length; i++)
            {
                if (guards[i] == null) continue;
                if (guards[i].GetComponent<LevelTargetMarker>() != null) return guards[i].gameObject;
                if (fallback == null) fallback = guards[i];
            }

            return fallback != null ? fallback.gameObject : null;
        }

        private static GameObject InstantiateTemplate(GameObject template, Transform parent)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(template))
            {
                return (GameObject)PrefabUtility.InstantiatePrefab(template, parent);
            }

            return Object.Instantiate(template, parent);
        }
    }
}
