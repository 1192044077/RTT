using RTT.Core;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 把一条瞄准射线翻译成"落在什么目标上"。纯 C# 类，不挂场景，被
    /// <see cref="SkillTargetingController"/> 持有；拆出来是为了让控制器只管状态机。
    /// <para>
    /// 性能：命中缓冲预分配、接口查询按碰撞体缓存，
    /// 每帧调用不产生堆分配，也不会在帧循环里反复 GetComponent。
    /// </para>
    /// </summary>
    public sealed class SkillTargetResolver
    {
        private const int MaxHits = 8;

        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
        private int _mask;
        private int _targetLayerMask;

        // 准星命中体的接口查询缓存：只有换到另一个碰撞体时才查一次 IEnemyTarget。
        private Collider _cachedCollider;
        private IEnemyTarget _cachedEnemy;
        private int _cachedGuardId;

        public SkillTargetResolver()
        {
            // 构造期不碰 GameLayers：其静态构造会调用 LayerMask.NameToLayer，
            // Unity 禁止在非主线程/构造期访问。掩码改由 Initialize() 在 Awake 阶段解析。
        }

        /// <summary>
        /// 在 Awake 阶段解析层掩码。由宿主在 Awake 中调用恰好一次。
        /// </summary>
        public void Initialize()
        {
            _targetLayerMask = GameLayers.GroundMask | GameLayers.EnemyMask | GameLayers.CorpseMask | GameLayers.BushMask;

            // 障碍层也纳入射线：它本身不是目标，但用来判断"目标是不是躲在墙后面"。
            _mask = _targetLayerMask | GameLayers.ObstacleMask;
        }

        /// <summary>目标层掩码是否有效（Ground / Enemy / Corpse / Bush 至少配上一层）。</summary>
        public bool HasValidMask => _targetLayerMask != 0;

        /// <summary>清空接口缓存。退出瞄准 / 切换技能时调用，避免下次误用旧目标的 ID。</summary>
        public void Reset()
        {
            _cachedCollider = null;
            _cachedEnemy = null;
            _cachedGuardId = GuardIds.None;
        }

        /// <summary>
        /// 解析射线落点。没有命中"当前技能可接受"的目标、或目标被 Obstacle 挡住时返回 false（<paramref name="context"/> 为 default）。
        /// <para>
        /// 先用 <see cref="SkillTargetRules"/> 过滤掉该技能不接受的目标类型，再按优先级挑选：
        /// 避免扛尸点击草丛时被射线后方恰好路过的守卫 / 尸体（优先级更高）抢走目标，
        /// 导致"明明指着草丛却报目标不合法"。
        /// </para>
        /// <para>
        /// 射线用 <see cref="QueryTriggerInteraction.Collide"/>：草丛是 Trigger 体积，
        /// 用 Ignore 会让"把尸体藏进草丛"永远选不到草丛。
        /// </para>
        /// </summary>
        public bool TryResolve(
            in Ray ray,
            float maxDistance,
            HeroId hero,
            SkillType skill,
            bool isCarryingCorpse,
            out SkillTargetContext context)
        {
            context = default;

            int count = Physics.RaycastNonAlloc(ray, _hits, maxDistance, _mask, QueryTriggerInteraction.Collide);

            // 先量出最近墙体的距离：比它更远的目标都躲在墙后，不能选。
            float obstacleDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null) continue;
                if (hit.collider.gameObject.layer != GameLayers.Obstacle) continue;
                if (hit.distance < obstacleDistance) obstacleDistance = hit.distance;
            }

            int bestIndex = -1;
            int bestPriority = -1;
            float bestDistance = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if (hit.collider == null) continue;
                if (hit.distance >= obstacleDistance) continue;

                SkillTargetKind kind = KindOf(hit.collider.gameObject.layer);
                if (kind == SkillTargetKind.None) continue;
                if (!SkillTargetRules.Accepts(skill, kind, isCarryingCorpse)) continue;

                int priority = PriorityOf(kind);
                if (priority < 0) continue;

                if (priority < bestPriority) continue;
                if (priority == bestPriority && hit.distance >= bestDistance) continue;

                bestPriority = priority;
                bestDistance = hit.distance;
                bestIndex = i;
            }

            if (bestIndex < 0) return false;

            RaycastHit best = _hits[bestIndex];
            SkillTargetKind bestKind = KindOf(best.collider.gameObject.layer);
            int guardId = bestKind == SkillTargetKind.Enemy ? ResolveGuardId(best.collider) : GuardIds.None;

            context = new SkillTargetContext(hero, skill, bestKind, best.point, guardId, best.collider);
            return true;
        }

        /// <summary>
        /// 层 → 目标类型。草丛是包住人的体积块：若按命中距离排序，
        /// 站在草丛里的守卫会被草丛"偷走"，所以单位层优先级必须更高。
        /// </summary>
        private static SkillTargetKind KindOf(int layer)
        {
            if (layer == GameLayers.Enemy) return SkillTargetKind.Enemy;
            if (layer == GameLayers.Corpse) return SkillTargetKind.Corpse;
            if (layer == GameLayers.Bush) return SkillTargetKind.Bush;
            if (layer == GameLayers.Ground) return SkillTargetKind.Ground;
            return SkillTargetKind.None;
        }

        private static int PriorityOf(SkillTargetKind kind)
        {
            switch (kind)
            {
                case SkillTargetKind.Enemy:
                case SkillTargetKind.Corpse:
                    return 3;
                case SkillTargetKind.Bush:
                    return 2;
                case SkillTargetKind.Ground:
                    return 1;
                default:
                    return -1;
            }
        }

        private int ResolveGuardId(Collider collider)
        {
            if (collider != _cachedCollider)
            {
                _cachedCollider = collider;
                _cachedEnemy = collider.GetComponentInParent<IEnemyTarget>();
                _cachedGuardId = _cachedEnemy != null ? _cachedEnemy.GuardId : GuardIds.None;
            }

            return _cachedGuardId;
        }
    }
}
