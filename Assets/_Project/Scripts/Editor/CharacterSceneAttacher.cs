using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using RTT.Presentation;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 把低模实例挂到场景里的英雄 / 守卫身上，并接好动画驱动的引用。
    /// <para>
    /// 全部操作走 <see cref="Undo"/>：<c>Ctrl+Z</c> 一步退回，不会把场景改坏；
    /// 重复执行是幂等的（已存在的模型子节点会复用、已有驱动不会重复添加）。
    /// </para>
    /// </summary>
    internal static class CharacterSceneAttacher
    {
        internal static void AttachAll()
        {
            var heroUnits = Object.FindObjectsOfType<HeroUnit>();
            foreach (HeroUnit hero in heroUnits)
            {
                if (hero == null) continue;

                CharacterModelCatalog.ModelSpec spec = hero.Id == HeroId.Crow
                    ? CharacterModelCatalog.Models[1]
                    : CharacterModelCatalog.Models[0];

                Attach(hero.gameObject, spec, typeof(HeroAnimationDriver));
            }

            var guards = Object.FindObjectsOfType<GuardController>();
            foreach (GuardController guard in guards)
            {
                if (guard == null) continue;
                Attach(guard.gameObject, CharacterModelCatalog.Models[2], typeof(GuardAnimationDriver));
            }

            Debug.Log(
                $"[角色动画] 已挂接 {heroUnits.Length} 个英雄、{guards.Length} 个守卫。" +
                "若模型背对移动方向，把驱动上的“模型朝向校正”改成 180；若陷进地面，调“地面偏移”。");
        }

        private static void Attach(GameObject root, CharacterModelCatalog.ModelSpec spec, System.Type driverType)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelCatalog.FbxPath(spec));
            var setAsset = AssetDatabase.LoadAssetAtPath<CharacterAnimationSetSO>(CharacterModelCatalog.AssetPath(spec));

            if (modelAsset == null)
            {
                Debug.LogError($"[角色动画] 找不到模型 {CharacterModelCatalog.FbxPath(spec)}，{root.name} 未挂接。");
                return;
            }

            if (setAsset == null)
            {
                Debug.LogError(
                    $"[角色动画] 找不到动画配置 {CharacterModelCatalog.AssetPath(spec)}，请先执行“1. 生成动画配置 (SO)”。");
                return;
            }

            if (!TryAddDriver(root, driverType, out CharacterAnimationDriver driver))
            {
                return;
            }

            Undo.SetCurrentGroupName($"挂接角色模型：{root.name}");
            int group = Undo.GetCurrentGroup();

            GameObject instance = FindExistingModel(root.transform, modelAsset.name);
            if (instance == null)
            {
                instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                Undo.RegisterCreatedObjectUndo(instance, "挂接角色模型");
            }

            DisableWhiteBoxBodies(root, instance.transform);
            WireDriver(driver, root, instance.transform, setAsset, driverType);

            Undo.CollapseUndoOperations(group);
        }

        /// <summary>取已有驱动或新建；已有驱动类型不符时直接跳过（两个驱动会互相抢动画图权重）。</summary>
        private static bool TryAddDriver(GameObject root, System.Type driverType, out CharacterAnimationDriver driver)
        {
            driver = root.GetComponent<CharacterAnimationDriver>();
            if (driver == null)
            {
                driver = Undo.AddComponent(root, driverType) as CharacterAnimationDriver;
                return driver != null;
            }

            if (driverType.IsInstanceOfType(driver)) return true;

            Debug.LogWarning(
                $"[角色动画] {root.name} 上已挂着 {driver.GetType().Name}，与预期 {driverType.Name} 不一致，已跳过。");
            return false;
        }

        private static void WireDriver(
            CharacterAnimationDriver driver,
            GameObject root,
            Transform modelRoot,
            CharacterAnimationSetSO setAsset,
            System.Type driverType)
        {
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("_visual").objectReferenceValue = modelRoot;
            serialized.FindProperty("_set").objectReferenceValue = setAsset;

            if (driverType == typeof(HeroAnimationDriver))
            {
                serialized.FindProperty("_hero").objectReferenceValue = root.GetComponent<HeroUnit>();
                serialized.FindProperty("_motor").objectReferenceValue = root.GetComponent<HeroMotor>();
                serialized.FindProperty("_carry").objectReferenceValue = root.GetComponent<HeroCarryState>();
            }
            else
            {
                serialized.FindProperty("_guard").objectReferenceValue = root.GetComponent<GuardController>();
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject FindExistingModel(Transform root, string modelName)
        {
            foreach (Transform child in root)
            {
                if (child.name == modelName) return child.gameObject;
            }

            return null;
        }

        /// <summary>
        /// 关掉白盒身体的 MeshRenderer：特征是"同一物体上还挂着 Collider"（胶囊/立方体本体）。
        /// 视野锥之类只有 MeshRenderer 没有 Collider，不会被误关。Collider 必须保留——点击选中靠它。
        /// </summary>
        private static void DisableWhiteBoxBodies(GameObject root, Transform modelRoot)
        {
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.IsChildOf(modelRoot)) continue;
                if (renderer.GetComponent<Collider>() == null) continue;

                Undo.RecordObject(renderer, "关闭白盒身体");
                renderer.enabled = false;
            }
        }
    }
}
