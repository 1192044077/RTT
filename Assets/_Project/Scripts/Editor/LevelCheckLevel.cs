using RTT.AI.Perception;
using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Gameplay.Level;
using RTT.Gameplay.Units;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace RTT.EditorTools
{
    /// <summary>
    /// 关卡自检的「关卡接线 + NavMesh」部分：
    /// 目标标记 / 撤离区 / 关卡控制器引用是否接好，以及关键点是否连通、草丛是否还能走进去。
    /// </summary>
    public static class LevelCheckLevel
    {
        /// <summary>NavMesh 采样容差：偏离蓝色区域超过该值即视为不在 NavMesh 上。</summary>
        private const float NavMeshTolerance = 0.5f;

        public static void Run(LevelCheckResult result)
        {
            CheckWiring(result);
            CheckNavMesh(result);
        }

        // ---------------------------------------------------------------- 接线

        private static void CheckWiring(LevelCheckResult result)
        {
            LevelTargetMarker[] markers = Object.FindObjectsOfType<LevelTargetMarker>();
            if (markers.Length != 1)
            {
                result.Error($"场景里有 {markers.Length} 个 LevelTargetMarker，应恰好 1 个（挂红衣目标）。");
            }
            else if (markers[0].GetComponentInParent<GuardController>() == null)
            {
                result.Error($"{markers[0].name} 不在守卫身上，阶段 1 的完成判定不会触发。");
            }

            ExtractionZone[] zones = Object.FindObjectsOfType<ExtractionZone>();
            if (zones.Length == 0)
            {
                result.Error("场景里没有 ExtractionZone。");
            }

            for (int i = 0; i < zones.Length; i++)
            {
                var box = zones[i].GetComponent<BoxCollider>();
                if (box == null)
                {
                    result.Error($"{zones[i].name} 缺少 BoxCollider（范围载体）。");
                }
                else if (!box.isTrigger)
                {
                    // 组件本身不做物理检测，但残留的非 Trigger 盒子会把英雄顶开，属于隐藏事故。
                    result.Error($"{zones[i].name} 的 BoxCollider 未勾 Is Trigger，会把英雄顶开。");
                }
            }

            LevelFlowController[] flows = Object.FindObjectsOfType<LevelFlowController>();
            if (flows.Length != 1)
            {
                result.Error($"场景里有 {flows.Length} 个 LevelFlowController，应恰好 1 个。");
                return;
            }

            var serialized = new SerializedObject(flows[0]);
            if (serialized.FindProperty("_extractionZone").objectReferenceValue == null)
            {
                result.Warn("LevelFlowController 的 _extractionZone 未指定（留空会自动查找，但最好显式连上）。");
            }

            if (serialized.FindProperty("_target").objectReferenceValue == null)
            {
                result.Error("LevelFlowController 的 _target 未指定，阶段 1 永远不会完成。");
            }
        }

        // ---------------------------------------------------------------- NavMesh

        private static void CheckNavMesh(LevelCheckResult result)
        {
            HeroUnit[] heroes = Object.FindObjectsOfType<HeroUnit>();
            VisionSensor[] guards = Object.FindObjectsOfType<VisionSensor>();
            ExtractionZone[] zones = Object.FindObjectsOfType<ExtractionZone>();

            if (heroes.Length == 0) return;

            Vector3 from = heroes[0].transform.position;

            // 1. 起点与守卫是否真的落在蓝色区域内
            CheckOnNavMesh(from, "英雄起点", result);
            for (int i = 0; i < guards.Length; i++)
            {
                CheckOnNavMesh(guards[i].transform.position, guards[i].name, result);
            }

            // 2. 起点到每个关键点是否 PathComplete（连通性）
            for (int i = 0; i < guards.Length; i++)
            {
                EnsureReachable(from, guards[i].transform.position, $"起点 → {guards[i].name}", result);
            }

            for (int i = 0; i < zones.Length; i++)
            {
                EnsureReachable(from, zones[i].transform.position, $"起点 → {zones[i].name}", result);
            }

            // 3. 草丛必须可走：排除烘焙的意思是「不作为障碍」，而不是「烘成洞」
            Collider[] colliders = Object.FindObjectsOfType<Collider>();
            int bushCount = 0;

            for (int i = 0; i < colliders.Length; i++)
            {
                GameObject go = colliders[i].gameObject;
                if (go.layer != GameLayers.Bush) continue;

                bushCount++;
                if (!NavMesh.SamplePosition(go.transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                    || Vector3.Distance(hit.position, go.transform.position) > NavMeshTolerance)
                {
                    result.Error($"草丛 {go.name} 处不在 NavMesh 上（被烘成障碍或空洞），蹲进去藏不住。");
                }
            }

            result.Note($"NavMesh 覆盖：{heroes.Length} 英雄 / {guards.Length} 守卫 / {zones.Length} 撤离区 / {bushCount} 草丛。");
        }

        private static void CheckOnNavMesh(Vector3 position, string label, LevelCheckResult result)
        {
            if (!NavMesh.SamplePosition(ToGround(position), out _, NavMeshTolerance, NavMesh.AllAreas))
            {
                result.Error($"{label} 不在 NavMesh 上（{position}），所有移动都会被忽略。");
            }
        }

        /// <summary>
        /// 角色根节点在胶囊中心（y = 1），而 NavMesh 贴在 y = 0。
        /// 直接拿 transform.position 采样会差整整 1m，必然超出 0.5m 容差 —— 这里统一先落到地面。
        /// </summary>
        private static Vector3 ToGround(Vector3 position)
        {
            return new Vector3(position.x, 0f, position.z);
        }

        private static void EnsureReachable(Vector3 from, Vector3 to, string label, LevelCheckResult result)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(ToGround(from), ToGround(to), NavMesh.AllAreas, path))
            {
                result.Error($"{label}：NavMesh 查询失败（终点可能不在蓝色区域内）。");
                return;
            }

            if (path.status != NavMeshPathStatus.PathComplete)
            {
                result.Error($"{label}：路径不完整（{path.status}），该区域与起点不连通。");
            }
        }
    }
}
