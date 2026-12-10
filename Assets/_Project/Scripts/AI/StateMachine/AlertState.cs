using RTT.Core;
using RTT.Core.Events;
using RTT.Core.Perception;
using RTT.Data;
using UnityEngine;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 警戒击杀状态：停止移动、朝目标平滑转身瞄准，前摇走完且目标仍在视线内就开火。
    /// <para>
    /// 前摇（<see cref="GuardPerceptionConfigSO.AimWindupSeconds"/>，默认 0.65s）是留给玩家的反杀窗口：
    /// 玩家在红感叹号亮起后仍可能蹲进草丛、躲进掩体或跑出虚线区，只要目标丢失，前摇就作废。
    /// </para>
    /// <para>
    /// 退场条件不是"目标丢失"而是"警戒值衰减到站下阈值"：如果丢失立刻退出，
    /// 退出瞬间警戒仍是 100，Patrol 下一帧又会升回 Alert，两个状态每帧互踢。
    /// </para>
    /// </summary>
    public sealed class AlertState : IGuardState
    {
        // 视觉抖动宽限：目标在草丛边沿 / 掩体边缘反复进出时，不立刻清空前摇。
        private const float LostTargetGraceSeconds = 0.35f;

        // 开火后与退出警戒后的冷却：Phase 2 还没有英雄死亡流程，不加冷却会对着同一个英雄反复开火。
        private const float CooldownAfterAlertSeconds = 2f;

        private IStealthTarget _target;
        private float _windupElapsed;
        private float _lostElapsed;
        private bool _fired;

        public void Enter(GuardController owner)
        {
            owner.Stop();

            _target = owner.Vision != null ? owner.Vision.VisibleTarget : null;
            _windupElapsed = 0f;
            _lostElapsed = 0f;
            _fired = false;
        }

        public GuardStateType Tick(GuardController owner, float deltaTime)
        {
            GuardPerceptionConfigSO config = owner.Perception;

            // 缺配置或缺视觉传感器时没有"看得见"的概念，直接退回巡逻，不做任何击杀判定。
            if (config == null || owner.Vision == null) return GuardStateType.Patrol;

            if (owner.Vision.HasVisibleTarget) return TickAiming(owner, config, deltaTime);

            return TickLostTarget(owner, config, deltaTime);
        }

        public void Exit(GuardController owner)
        {
            owner.Stop();
            _target = null;
        }

        private GuardStateType TickAiming(GuardController owner, GuardPerceptionConfigSO config, float deltaTime)
        {
            // 每帧刷新目标：允许在前摇期间换成更近的那个英雄，而不是死锁进 Alert 时的旧对象。
            _target = owner.Vision.VisibleTarget;
            _lostElapsed = 0f;

            // 瞄准与转身共用一套朝向逻辑：转过去的过程本身就是"锁定"的表现。
            owner.FaceTowards(_target.FocusPosition);

            // 已经开过火（理论上不会走到这里）：直接收尾，避免重复发击杀事件。
            if (_fired) return GuardStateType.Patrol;

            _windupElapsed += deltaTime;
            if (_windupElapsed < config.AimWindupSeconds) return GuardStateType.Alert;

            Fire(owner, config);
            return GuardStateType.Patrol;
        }

        private GuardStateType TickLostTarget(GuardController owner, GuardPerceptionConfigSO config, float deltaTime)
        {
            // 目标丢失：前摇作废（不能"闪一下"就开火），但要容忍短暂的视觉抖动。
            _lostElapsed += deltaTime;
            if (_lostElapsed >= LostTargetGraceSeconds) _windupElapsed = 0f;

            // 朝最后已知位置保持警戒，直到警戒值降到站下阈值为止（此时 VisionSensor 正在按配置衰减）。
            if (owner.Awareness <= config.AlertStandDownAwareness)
            {
                owner.SuppressAlert(CooldownAfterAlertSeconds);
                return GuardStateType.Patrol;
            }

            return GuardStateType.Alert;
        }

        private void Fire(GuardController owner, GuardPerceptionConfigSO config)
        {
            _fired = true;
            owner.SuppressAlert(CooldownAfterAlertSeconds);

            Vector3 position = _target.FocusPosition;
            HeroId victim = _target.Id;

            // AI 只广播「开火命中」；扣血与死亡判定在 Gameplay 的 HeroHealth（英雄 2 点生命值）。
            // 这样 AI 不必认识生命值实现，将来加陷阱 / 环境伤害也复用同一条链路。
            EventBus.Publish(new GuardFiredEvent(owner.GuardId, victim, position));

            GameLog.Verbose(
                $"[Alert] 守卫 #{owner.GuardId} 开火命中：英雄 {victim}（{position}），" +
                $"瞄准前摇 {config.AimWindupSeconds:F2}s 已走完。");
        }
    }
}
