using RTT.Core;
using RTT.Core.Events;
using RTT.Core.Perception;
using RTT.Data;
using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 守卫视觉传感器：双区视野判定 + 警戒值维护。
    /// <para>
    /// 判定顺序按"廉价 → 昂贵"排列：距离 → 夹角 → 姿态/草丛规则 → 遮挡射线。
    /// 绝大多数帧在夹角一步就返回，真正昂贵的遮挡射线只对少数候选目标执行。
    /// </para>
    /// <para>
    /// 双区规则（对应 SYSTEM_SPEC 2.1）：
    /// 1. 实线区内无论站立 / 蹲伏都可见；
    /// 2. 虚线区内只有站立可见，蹲伏不可见；
    /// 3. 草丛隐身（草丛内 + 蹲伏）仅贴身距离内可见；
    /// 4. 以上均需透过 Obstacle 层无遮挡。
    /// </para>
    /// <para>
    /// 警戒值 0–100（量程与"满值即 Alert"由 <see cref="GuardAwareness"/> 固定），
    /// 可见时按距离插值增速（越近越快），不可见时按衰减速率回落。
    /// 状态机（Task 4）只读取 <see cref="Awareness"/>，本组件不反向驱动 AI。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VisionSensor : MonoBehaviour
    {
        /// <summary>警戒值变化超过该幅度才广播一次，避免每帧刷事件。</summary>
        private const float AwarenessPublishEpsilon = 0.5f;

        /// <summary>方向向量的退化阈值（平方长度）。</summary>
        private const float MinDirectionSqrMagnitude = 1e-6f;

        [Header("配置")]
        [SerializeField]
        [Tooltip("感知参数来源，必填。")]
        private GuardPerceptionConfigSO _config;

        [Header("眼睛")]
        [SerializeField]
        [Tooltip("眼睛节点（射线起点）。留空时按「自身位置 + 高度」推算。填了可以让射线绕开模型头部。")]
        private Transform _eyeAnchor;

        [SerializeField]
        [Min(0f)]
        [Tooltip("未指定眼睛节点时，射线起点相对自身位置的高度偏移（米）。贴的是模型骨骼，不是玩法参数，所以留在组件上。")]
        private float _fallbackEyeHeight = 1.6f;

        [Header("调试")]
        [SerializeField]
        [Tooltip("在 Console 打印目标数、最近目标距离、可见性与警戒值（每秒一条 + 可见性翻转时即时一条）。仅供排查，会产生字符串分配，正式演示请关闭。")]
        private bool _logAwareness;

        private static int s_nextGuardId;

        private int _guardId;
        private VisionRayFan _fan;
        private IStealthTarget _visibleTarget;
        private ICorpseTarget _visibleCorpse;
        private float _awareness;
        private float _awarenessFloor;
        private float _debugLogTimer;
        private bool _wasVisible;

        /// <summary>守卫编号（进入 Play 时按 Awake 顺序分配，用于事件标识）。</summary>
        public int GuardId => _guardId;

        /// <summary>当前警戒值（0–100）。</summary>
        public float Awareness => _awareness;

        /// <summary>是否有可见目标。</summary>
        public bool HasVisibleTarget => _visibleTarget != null;

        /// <summary>当前可见目标（最近的一个）；无目标时为 null。</summary>
        public IStealthTarget VisibleTarget => _visibleTarget;

        /// <summary>视野内是否有未被藏匿、也未被调查过的尸体。</summary>
        public bool HasVisibleCorpse => _visibleCorpse != null;

        /// <summary>当前可见尸体（最近的一个）；无尸体时为 null。</summary>
        public ICorpseTarget VisibleCorpse => _visibleCorpse;

        /// <summary>扇形采样缓存。表现层（Task 3）据此构建视野 Mesh。</summary>
        public VisionRayFan Fan => _fan;

        /// <summary>射线起点：优先眼睛节点，否则按高度推算。</summary>
        public Vector3 EyePosition =>
            _eyeAnchor != null ? _eyeAnchor.position : transform.position + Vector3.up * _fallbackEyeHeight;

        /// <summary>感知配置。</summary>
        public GuardPerceptionConfigSO Config => _config;

        /// <summary>
        /// 外部维持的警戒下限（0–100）。用于"没直接看见英雄、但确实在疑心"的场景
        /// （例如发现尸体后前往查看），视野锥会保持黄色。传 0 解除。
        /// <para>
        /// 之所以做成下限而不是直接改值：调查结束后只要解除下限，警戒值就会按配置速率自然回落，
        /// 不需要调用方记住原来的数值。
        /// </para>
        /// </summary>
        public void SetAwarenessFloor(float floor)
        {
            float clamped = Mathf.Clamp(floor, 0f, GuardAwareness.Max);

            if (Mathf.Approximately(_awarenessFloor, clamped)) return;

            _awarenessFloor = clamped;

            // 立即抬上来，不让表现层等下一帧才变黄。
            if (_awareness >= _awarenessFloor) return;

            float previous = _awareness;
            _awareness = _awarenessFloor;
            EventBus.Publish(new GuardAwarenessChangedEvent(_guardId, previous, _awareness));
        }

        private void Awake()
        {
            // 只做一次编号分配：编辑期不会执行 Awake，所以 GuardId 只在 Play 中有意义。
            _guardId = s_nextGuardId++;

            if (_config == null)
            {
                Debug.LogError($"[VisionSensor] {name} 未绑定 GuardPerceptionConfigSO，传感器已禁用。", this);
                enabled = false;
                return;
            }

            // 扇形缓存只在这里分配一次；配置改了采样数才会重建（见 EnsureFan）。
            _fan = new VisionRayFan(_config.RaySampleCount);
        }

        private void Update()
        {
            EnsureFan();

            float deltaTime = Time.deltaTime;
            Vector3 eye = EyePosition;
            Vector3 forward = FlatForward();

            // 1) 刷新扇形截断点：供表现层构 Mesh，也是"视觉上能看到什么"的几何依据。
            _fan.Sample(eye, forward, _config.HalfFieldAngleDegrees, _config.DashedRange, GameLayers.OccluderMask);

            // 2) 找出最近的可见目标。目标数量极少（本 Demo 2 个），线性扫描比任何结构都划算。
            IStealthTarget nearest = null;
            float nearestVisibleDistance = float.PositiveInfinity;

            // 顺便记下"最近的目标距离（不管可见与否）"，调试时能区分"走太远"与"被挡住"。
            float nearestAnyDistance = float.PositiveInfinity;

            int count = StealthTargetRegistry.Count;
            for (int i = 0; i < count; i++)
            {
                IStealthTarget target = StealthTargetRegistry.Get(i);
                if (target == null) continue;

                bool visible = IsVisible(target, eye, forward, out float distance);
                if (distance < nearestAnyDistance) nearestAnyDistance = distance;

                if (!visible) continue;
                if (distance >= nearestVisibleDistance) continue;

                nearest = target;
                nearestVisibleDistance = distance;
            }

            _visibleTarget = nearest;

            // 3) 尸体单独扫一遍：规则比英雄少两条（不蹲、不享受草丛掩护），不值得硬塞进上面的判定链。
            _visibleCorpse = FindVisibleCorpse(eye, forward);

            // 4) 推进警戒值并广播变化。尸体不涨警戒，只作为"去查看"的触发条件。
            UpdateAwareness(nearest != null, nearestVisibleDistance, deltaTime);
            LogStatusIfEnabled(nearest != null, nearestAnyDistance);
        }

        /// <summary>
        /// 找最近的可发现尸体。判定链：距离 → 夹角 → 遮挡。
        /// 已藏进草丛（IsHidden）或已被调查过（IsInvestigated）的尸体直接跳过。
        /// </summary>
        private ICorpseTarget FindVisibleCorpse(Vector3 eye, Vector3 forward)
        {
            int count = CorpseRegistry.Count;
            if (count == 0) return null;

            float cosHalfAngle = Mathf.Cos(_config.HalfFieldAngleDegrees * Mathf.Deg2Rad);
            float maxSqrDistance = _config.DashedRange * _config.DashedRange;

            ICorpseTarget nearest = null;
            float nearestSqrDistance = float.PositiveInfinity;

            for (int i = 0; i < count; i++)
            {
                ICorpseTarget corpse = CorpseRegistry.Get(i);
                if (corpse == null || corpse.IsHidden || corpse.IsInvestigated) continue;

                Vector3 offset = corpse.Position - eye;
                Vector3 flatOffset = new Vector3(offset.x, 0f, offset.z);
                float sqrDistance = flatOffset.sqrMagnitude;

                if (sqrDistance > maxSqrDistance) continue;

                if (sqrDistance > MinDirectionSqrMagnitude
                    && Vector3.Dot(forward, flatOffset / Mathf.Sqrt(sqrDistance)) < cosHalfAngle)
                {
                    continue;
                }

                float rayDistance = offset.magnitude;
                // 只有墙（Obstacle）挡尸体视线；草丛不挡（草丛只做视觉遮挡，见 XRaySilhouetteFeature）。
                if (rayDistance > MinDirectionSqrMagnitude
                    && Physics.Raycast(
                        eye,
                        offset / rayDistance,
                        rayDistance,
                        GameLayers.OccluderMask,
                        QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                if (sqrDistance >= nearestSqrDistance) continue;

                nearestSqrDistance = sqrDistance;
                nearest = corpse;
            }

            return nearest;
        }

        /// <summary>采样数随配置变化时重建缓存。只在数值真的变了才分配。</summary>
        private void EnsureFan()
        {
            if (_fan != null && _fan.SampleCount == _config.RaySampleCount) return;

            _fan = new VisionRayFan(_config.RaySampleCount);
        }

        /// <summary>贴地的朝向。俯仰角不参与视野判定，扇形始终在地面展开。</summary>
        private Vector3 FlatForward()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;

            if (forward.sqrMagnitude < MinDirectionSqrMagnitude) return Vector3.forward;
            return forward.normalized;
        }

        /// <summary>
        /// 单个目标是否可见。规则顺序：距离 → 夹角 → 草丛 → 姿态 → 遮挡。
        /// </summary>
        private bool IsVisible(IStealthTarget target, Vector3 eye, Vector3 forward, out float distance)
        {
            distance = 0f;

            Vector3 offset = target.FocusPosition - eye;
            Vector3 flatOffset = new Vector3(offset.x, 0f, offset.z);
            float flatDistance = flatOffset.magnitude;

            // 无论结论如何都输出水平距离：调用方用它排序，调试日志也靠它区分"走太远"与"被挡住"。
            distance = flatDistance;

            if (flatDistance > _config.DashedRange) return false;

            // 夹角只比水平方向：守卫与英雄站在不同高度不影响"是否在视野里"。
            if (flatOffset.sqrMagnitude > MinDirectionSqrMagnitude)
            {
                float cosHalfAngle = Mathf.Cos(_config.HalfFieldAngleDegrees * Mathf.Deg2Rad);
                if (Vector3.Dot(forward, flatOffset / flatDistance) < cosHalfAngle) return false;
            }

            // 草丛隐身：只有贴到极近才暴露（蹲在草丛里被守卫擦身而过）。
            if (target.IsHidden && flatDistance > _config.BushPointBlankRange) return false;

            // 虚线区：蹲伏不可见；实线区不受姿态影响。
            if (flatDistance > _config.SolidRange && target.IsCrouching) return false;

            // 遮挡：只打 Obstacle 层，命中即被挡住。目标自身在 Hero 层，不会被这条射线打中。
            // 草丛（Bush）刻意不参与：草丛只是视觉遮挡（X-Ray 剪影 + 挡住镜头），
            // 不切断守卫视线——否则蹲进不透明草丛就等于隐身，潜行难度会被直接抹平。
            float rayDistance = offset.magnitude;
            if (rayDistance <= MinDirectionSqrMagnitude) return true;

            return !Physics.Raycast(
                eye,
                offset / rayDistance,
                rayDistance,
                GameLayers.OccluderMask,
                QueryTriggerInteraction.Ignore);
        }

        /// <summary>推进警戒值；变化足够大或跨过 0 才广播，避免每帧刷屏。</summary>
        private void UpdateAwareness(bool visible, float distance, float deltaTime)
        {
            float previous = _awareness;

            if (visible)
            {
                // 距离归一化到 0 → 虚线距离；越近倍率越接近 1，越远越接近配置的下限倍率。
                float distanceRatio = _config.DashedRange > 0f
                    ? Mathf.Clamp01(distance / _config.DashedRange)
                    : 0f;

                float gainMultiplier = Mathf.Lerp(1f, _config.AwarenessFarGainMultiplier, distanceRatio);
                _awareness = Mathf.Min(GuardAwareness.Max, _awareness + _config.AwarenessGainPerSecond * gainMultiplier * deltaTime);
            }
            else
            {
                _awareness = Mathf.Max(0f, _awareness - _config.AwarenessDecayPerSecond * deltaTime);
            }

            // 外部下限（调查尸体等）统一兜底：可见时也不低于它，避免"刚发现时颜色偏绿"再慢慢转黄。
            if (_awareness < _awarenessFloor) _awareness = _awarenessFloor;

            if (_logAwareness && visible != _wasVisible)
            {
                _wasVisible = visible;
                string verdict = visible ? $"发现目标（{distance:F1}m）" : "丢失目标";
                GameLog.Verbose($"[VisionSensor #{_guardId}] {verdict}，警戒 {previous:F1} → {_awareness:F1}");
            }

            if (!ShouldPublish(previous, _awareness)) return;

            EventBus.Publish(new GuardAwarenessChangedEvent(_guardId, previous, _awareness));
        }

        /// <summary>每秒一条状态快照：目标数 / 最近距离 / 可见性 / 警戒值，用来快速定位"为什么没涨"。</summary>
        private void LogStatusIfEnabled(bool visible, float nearestAnyDistance)
        {
            if (!_logAwareness) return;
            if (Time.time - _debugLogTimer < 1f) return;

            _debugLogTimer = Time.time;

            string nearestText = float.IsPositiveInfinity(nearestAnyDistance)
                ? "无目标"
                : $"{nearestAnyDistance:F1}m";

            GameLog.Verbose(
                $"[VisionSensor #{_guardId}] 目标数={StealthTargetRegistry.Count}  最近目标={nearestText}  " +
                $"可见={visible}  警戒={_awareness:F1}/{GuardAwareness.Max:F0}");
        }

        /// <summary>是否值得广播：幅度够大，或发生"从无到有 / 从有到无"的边沿。</summary>
        private static bool ShouldPublish(float previous, float current)
        {
            if (Mathf.Abs(current - previous) >= AwarenessPublishEpsilon) return true;

            return (previous <= 0f && current > 0f) || (previous > 0f && current <= 0f);
        }

        private void OnDrawGizmosSelected()
        {
            if (_config == null) return;

            Vector3 eye = EyePosition;
            Vector3 forward = FlatForward();

            VisionGizmos.DrawSectors(eye, forward, _config);
            VisionGizmos.DrawFanPoints(eye, _fan);
            VisionGizmos.DrawVisibleTarget(eye, _visibleTarget);
        }

        /// <summary>进入 Play 时重置编号；关闭 Domain Reload 时静态字段会跨 Play 存活。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetGuardIds()
        {
            s_nextGuardId = 0;
        }
    }
}
