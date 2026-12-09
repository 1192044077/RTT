using RTT.AI.StateMachine;
using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 影子模式的幽灵预览调度：每名英雄一组 <see cref="ShadowGhostView"/>（残影 + 虚线 + 落点环）。
    /// <para>
    /// 完全事件驱动：<see cref="ShadowCommandQueuedEvent"/> 点亮、<see cref="ShadowCommandClearedEvent"/>
    /// 与 <see cref="ShadowModeToggledEvent"/> 回收、<see cref="CommandStartedEvent"/> 在同步执行的同一帧
    /// 收掉残影——这就是"按 Enter 残影消失、双人瞬杀"的观感来源。
    /// </para>
    /// <para>
    /// 残影位置每帧重新解析：单位目标按 <see cref="ShadowCommandQueuedEvent.TargetGuardId"/> 找
    /// <see cref="GuardController"/> 的实时坐标（守卫规划期仍在巡逻），非单位目标用入槽快照。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShadowGhostPresenter : MonoBehaviour
    {
        private const float BobAmplitude = 0.05f;
        private const float BobSpeed = 2.2f;

        [Header("颜色")]
        [SerializeField]
        [Tooltip("刃的残影与连线颜色。")]
        private Color _bladeColor = new Color(0.55f, 0.8f, 1f, 0.45f);

        [SerializeField]
        [Tooltip("鸦的残影与连线颜色。")]
        private Color _crowColor = new Color(0.45f, 1f, 0.8f, 0.45f);

        /// <summary>一名英雄的预览状态；视觉对象本身在 <see cref="ShadowGhostView"/> 里。</summary>
        private sealed class Slot
        {
            public ShadowGhostView View;
            public bool Active;
            public int GuardId;
            public Vector3 StaticTarget;
        }

        private readonly Slot[] _slots = new Slot[HeroIds.Count];

        private HeroUnit[] _heroes;
        private GuardController[] _guards;

        private EventSubscription<ShadowCommandQueuedEvent> _queuedSubscription;
        private EventSubscription<ShadowCommandClearedEvent> _clearedSubscription;
        private EventSubscription<ShadowModeToggledEvent> _toggledSubscription;
        private EventSubscription<CommandStartedEvent> _startedSubscription;
        private EventSubscription<CommandFinishedEvent> _finishedSubscription;

        private void Awake()
        {
            // 一次性场景收集，不在 Update 里查（热路径红线）。数量极少（2 英雄 / 数名守卫）。
            _heroes = FindObjectsOfType<HeroUnit>();
            _guards = FindObjectsOfType<GuardController>();
        }

        private void OnEnable()
        {
            _queuedSubscription = EventBus.Subscribe<ShadowCommandQueuedEvent>(OnCommandQueued);
            _clearedSubscription = EventBus.Subscribe<ShadowCommandClearedEvent>(OnCommandCleared);
            _toggledSubscription = EventBus.Subscribe<ShadowModeToggledEvent>(OnModeToggled);
            _startedSubscription = EventBus.Subscribe<CommandStartedEvent>(OnCommandStarted);
            _finishedSubscription = EventBus.Subscribe<CommandFinishedEvent>(OnCommandFinished);
        }

        private void OnDisable()
        {
            DisposeSubscriptions();
            ReleaseAll();
        }

        private void OnDestroy()
        {
            DisposeSubscriptions();

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i]?.View?.Dispose();
                _slots[i] = null;
            }
        }

        /// <summary>
        /// 放在 LateUpdate：残影与连线要贴英雄、守卫本帧的最终坐标（守卫在 Update 里巡逻移动），
        /// 用 Update 会读到上一帧的位置，表现为连线末端比守卫慢一帧。
        /// </summary>
        private void LateUpdate()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (slot == null || !slot.Active) continue;

                Vector3 target = slot.StaticTarget;

                if (slot.GuardId != GuardIds.None)
                {
                    GuardController guard = FindGuard(slot.GuardId);
                    if (guard != null) target = guard.Position;
                }

                Transform heroTransform = FindHero((HeroId)i);
                Vector3 heroPosition = heroTransform != null ? heroTransform.position : target;

                // 轻微上下浮动，让残影看起来"悬着"而不是钉在地上的实体。
                slot.View.Apply(heroPosition, target, Mathf.Sin(Time.time * BobSpeed + i) * BobAmplitude);
            }
        }

        private void OnCommandQueued(ShadowCommandQueuedEvent evt)
        {
            Slot slot = EnsureSlot(evt.Hero);
            if (slot == null) return;

            slot.GuardId = evt.TargetGuardId;
            slot.StaticTarget = evt.TargetPosition;
            slot.Active = true;

            // 先烘当前姿势再显形：残影应该是"此刻本体的影子"，而不是模型导入时的 T-Pose。
            slot.View.CapturePose();
            slot.View.SetVisible(true);

            // 立刻摆到位再等下一帧 Update 精修：否则会有一帧闪在原点。
            Transform heroTransform = FindHero(evt.Hero);
            Vector3 heroPosition = heroTransform != null ? heroTransform.position : evt.TargetPosition;
            slot.View.Apply(heroPosition, evt.TargetPosition, 0f);
        }

        private void OnCommandCleared(ShadowCommandClearedEvent evt)
        {
            if (evt.AllCleared) ReleaseAll();
            else Release(evt.Hero);
        }

        private void OnModeToggled(ShadowModeToggledEvent evt)
        {
            // 兜底：即使某条 Cleared 因订阅顺序被漏掉，关模式也不会留下悬空的残影。
            if (!evt.Enabled) ReleaseAll();
        }

        private void OnCommandStarted(CommandStartedEvent evt)
        {
            // 同步执行的那一帧：指令一开始执行，残影就该消失。
            Release(evt.Hero);
        }

        private void OnCommandFinished(CommandFinishedEvent evt)
        {
            // 指令因任何原因结束（含影子指令同步时被判定失效）：确保不留下残影。
            Release(evt.Hero);
        }

        private Slot EnsureSlot(HeroId hero)
        {
            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return null;

            Slot slot = _slots[index];
            if (slot != null) return slot;

            slot = new Slot
            {
                View = new ShadowGhostView(
                    hero,
                    hero == HeroId.Crow ? _crowColor : _bladeColor,
                    transform,
                    FindHeroMeshes(hero)),
            };

            _slots[index] = slot;
            return slot;
        }

        private void Release(HeroId hero)
        {
            int index = (int)hero;
            if (index < 0 || index >= _slots.Length) return;

            Slot slot = _slots[index];
            if (slot == null || !slot.Active) return;

            slot.Active = false;
            slot.View.SetVisible(false);
        }

        private void ReleaseAll()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (slot == null || !slot.Active) continue;

                slot.Active = false;
                slot.View.SetVisible(false);
            }
        }

        private GuardController FindGuard(int guardId)
        {
            if (_guards == null) return null;

            for (int i = 0; i < _guards.Length; i++)
            {
                GuardController guard = _guards[i];
                if (guard != null && guard.GuardId == guardId) return guard;
            }

            return null;
        }

        private Transform FindHero(HeroId hero)
        {
            if (_heroes == null) return null;

            for (int i = 0; i < _heroes.Length; i++)
            {
                HeroUnit unit = _heroes[i];
                if (unit != null && unit.Id == hero) return unit.transform;
            }

            return null;
        }

        /// <summary>残影要烘的全部蒙皮网格：低模把头和身体拆成两个 SMR，只取第一个会得到"无头剪影"。</summary>
        private SkinnedMeshRenderer[] FindHeroMeshes(HeroId hero)
        {
            Transform heroTransform = FindHero(hero);
            if (heroTransform == null) return null;

            SkinnedMeshRenderer[] meshes = heroTransform.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            return meshes.Length > 0 ? meshes : null;
        }

        private void DisposeSubscriptions()
        {
            _queuedSubscription.Dispose();
            _clearedSubscription.Dispose();
            _toggledSubscription.Dispose();
            _startedSubscription.Dispose();
            _finishedSubscription.Dispose();
        }
    }
}
