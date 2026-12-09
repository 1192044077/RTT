using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 关卡阶段推进。阶段 1 → 阶段 2 时广播，供 HUD 换文案、撤离点亮起光圈。
    /// <para>
    /// 初始化也会广播一次（<see cref="LevelObjectiveStage.EliminateTarget"/>），
    /// 因为表现层在 OnEnable 订阅、早于逻辑层的 Start，没有这一条就得不到初始阶段。
    /// </para>
    /// </summary>
    public readonly struct ObjectiveUpdatedEvent
    {
        /// <summary>当前阶段。</summary>
        public readonly LevelObjectiveStage Stage;

        /// <summary>红衣暗杀目标的守卫 ID；未标记时为 <see cref="GuardIds.None"/>。</summary>
        public readonly int TargetGuardId;

        /// <summary>截至此刻的累计击杀数，便于 HUD 直接显示、省去再订阅一份击杀事件。</summary>
        public readonly int KillCount;

        public ObjectiveUpdatedEvent(LevelObjectiveStage stage, int targetGuardId, int killCount)
        {
            Stage = stage;
            TargetGuardId = targetGuardId;
            KillCount = killCount;
        }
    }

    /// <summary>
    /// 关卡结算（胜利 / 失败）。逻辑层发一次、不再撤回；表现层据此弹面板并锁输入。
    /// <para>
    /// 字段刻意带齐规格 §5 要求的统计数据（耗时 / 击杀数 / 是否全程零警戒），
    /// 免得 UI 再去各处拼装——拼装逻辑散到表现层就必然会两处口径不一致。
    /// </para>
    /// </summary>
    public readonly struct LevelEndedEvent
    {
        /// <summary>结算结果。</summary>
        public readonly LevelResultType Result;

        /// <summary>
        /// 通关耗时（秒）。用 unscaled 时间差算：影子模式会把 <c>Time.timeScale</c> 压到 0.5，
        /// 若用缩放时间，录屏上显示的耗时只有真实时长的一半。
        /// </summary>
        public readonly float ElapsedSeconds;

        /// <summary>本局累计击杀的守卫数（含红衣目标）。</summary>
        public readonly int KillCount;

        /// <summary>是否全程零警戒：整局没有任何守卫进入过 <see cref="GuardStateType.Alert"/>。</summary>
        public readonly bool WasZeroAlert;

        /// <summary>是否存在阵亡英雄（失败时为 true）。</summary>
        public readonly bool HasFallenHero;

        /// <summary>阵亡的英雄；<see cref="HasFallenHero"/> 为 false 时无意义。</summary>
        public readonly HeroId FallenHero;

        public LevelEndedEvent(
            LevelResultType result,
            float elapsedSeconds,
            int killCount,
            bool wasZeroAlert,
            bool hasFallenHero,
            HeroId fallenHero)
        {
            Result = result;
            ElapsedSeconds = elapsedSeconds;
            KillCount = killCount;
            WasZeroAlert = wasZeroAlert;
            HasFallenHero = hasFallenHero;
            FallenHero = fallenHero;
        }

        /// <summary>是否胜利，省去监听方到处写比较。</summary>
        public bool IsVictory => Result == LevelResultType.Victory;
    }
}
