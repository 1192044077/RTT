using RTT.AI.Perception;
using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Gameplay.Commands;
using RTT.Gameplay.Level;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 关卡自检的「角色与层」部分：英雄组件齐套、守卫组件齐套、守卫互保间距、层分配。
    /// </summary>
    public static class LevelCheckActors
    {
        /// <summary>允许出现在带 Collider 物体上的层：Ground / Obstacle / Bush / Hero / Enemy / Corpse。</summary>
        private static readonly string[] AllowedLayerNames =
            { "Ground", "Obstacle", "Bush", "Hero", "Enemy", "Corpse" };

        public static void Run(LevelCheckResult result)
        {
            CheckHeroes(result);
            CheckGuards(result);
            CheckLayers(result);
        }

        private static void CheckHeroes(LevelCheckResult result)
        {
            HeroUnit[] heroes = Object.FindObjectsOfType<HeroUnit>();

            if (heroes.Length != 2)
            {
                result.Error($"场景里找到 {heroes.Length} 个 HeroUnit，关卡设计需要 2 个。");
            }

            for (int i = 0; i < heroes.Length; i++)
            {
                HeroUnit hero = heroes[i];
                GameObject go = hero.gameObject;

                result.Require<HeroMotor>(go, "HeroMotor");
                result.Require<HeroStealthState>(go, "HeroStealthState");
                result.Require<HeroHealth>(go, "HeroHealth");
                result.Require<HeroSkillCooldowns>(go, "HeroSkillCooldowns");
                result.Require<SkillTargetingController>(go, "SkillTargetingController");
                result.Require<CommandExecutor>(go, "CommandExecutor");

                if (go.layer != GameLayers.Hero)
                {
                    result.Error($"{go.name} 不在 Hero 层（当前 {LayerMask.LayerToName(go.layer)}），点击选取会失效。");
                }

                result.Note($"英雄 {hero.Id}：{go.name} @ {go.transform.position}");
            }
        }

        private static void CheckGuards(LevelCheckResult result)
        {
            VisionSensor[] guards = Object.FindObjectsOfType<VisionSensor>();

            if (guards.Length < 6)
            {
                result.Warn($"场景里有 {guards.Length} 个 VisionSensor（守卫）。庭院关卡需要 6 名：A 区 2、B 区 2、C 区 2。");
            }

            var positions = new Vector3[guards.Length];
            var names = new string[guards.Length];
            float dashedRange = -1f;

            for (int i = 0; i < guards.Length; i++)
            {
                VisionSensor guard = guards[i];
                GameObject go = guard.gameObject;

                result.Require<HearingSensor>(go, "HearingSensor");
                result.Require<CorpseInteractable>(go, "CorpseInteractable");

                if (go.layer != GameLayers.Enemy)
                {
                    result.Error($"{go.name} 不在 Enemy 层（当前 {LayerMask.LayerToName(go.layer)}）。");
                }

                if (guard.Config == null)
                {
                    result.Error($"{go.name} 的 VisionSensor 没有指定 GuardPerceptionConfigSO，会直接禁用。");
                }
                else if (dashedRange < 0f)
                {
                    dashedRange = guard.Config.DashedRange;
                }
                else if (!Mathf.Approximately(dashedRange, guard.Config.DashedRange))
                {
                    result.Warn($"{go.name} 的感知虚线圈与其他守卫不一致（{guard.Config.DashedRange} vs {dashedRange}），" +
                                "多半是漏换 Courtyard_GuardPerception。");
                }

                positions[i] = go.transform.position;
                names[i] = go.name;
                result.Note($"守卫：{go.name} @ {go.transform.position}（{LayerMask.LayerToName(go.layer)}）");
            }

            // 互保校验：两名守卫间距超过虚线射程，就构不成「互相看得见对方的尸体」。
            // 只在同区之间比：多区关卡里跨区本来就隔着墙，两两全比会刷出几十条无意义警告。
            if (dashedRange <= 0f) return;

            for (int i = 0; i < positions.Length; i++)
            {
                int zoneI = ZoneOf(names[i]);
                if (zoneI < 0 || names[i].IndexOf("Mutual", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                for (int j = i + 1; j < positions.Length; j++)
                {
                    if (zoneI != ZoneOf(names[j]) ||
                        names[j].IndexOf("Mutual", System.StringComparison.OrdinalIgnoreCase) < 0) continue;

                    float distance = Vector3.Distance(positions[i], positions[j]);
                    if (distance <= dashedRange) continue;

                    result.Warn($"守卫对 {names[i]} / {names[j]} 间距 {distance:F1}m > 虚线射程 {dashedRange:F1}m，" +
                                "互保失效（杀掉一个不会被另一个看见）。");
                }
            }
        }

        /// <summary>从守卫名取区号，未知区号不参与互保检查。</summary>
        private static int ZoneOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;

            int underscore = name.IndexOf('_');
            if (underscore < 0 || underscore + 1 >= name.Length) return -1;

            char digit = name[underscore + 1];
            return digit >= '0' && digit <= '9' ? digit - '0' : -1;
        }

        private static void CheckLayers(LevelCheckResult result)
        {
            Collider[] colliders = Object.FindObjectsOfType<Collider>();

            for (int i = 0; i < colliders.Length; i++)
            {
                GameObject go = colliders[i].gameObject;
                string layerName = LayerMask.LayerToName(go.layer);

                if (System.Array.IndexOf(AllowedLayerNames, layerName) >= 0) continue;
                if ((Physics.IgnoreRaycastLayer & (1 << go.layer)) != 0 && colliders[i].isTrigger &&
                    go.TryGetComponent<ExtractionZone>(out _)) continue;

                // Default(0) 是最常见的事故：墙在 Default 层时视野射线不把它当遮挡，直接穿墙发现玩家。
                result.Error($"带 Collider 的 {go.name} 在 {layerName} 层；墙/道具应设 Obstacle，地面应设 Ground。");
            }

            if (!HasLayerCollider(GameLayers.Ground)) result.Error("场景里没有 Ground 层的地面，NavMesh 无处烘焙。");
            if (!HasLayerCollider(GameLayers.Obstacle)) result.Error("场景里没有 Obstacle 层的墙体/道具。");
            if (!HasLayerCollider(GameLayers.Bush)) result.Error("场景里没有 Bush 层的草丛，藏尸与蹲伏掩护无法验证。");
        }

        private static bool HasLayerCollider(int layer)
        {
            Collider[] colliders = Object.FindObjectsOfType<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i].gameObject.layer == layer) return true;
            }

            return false;
        }
    }
}
