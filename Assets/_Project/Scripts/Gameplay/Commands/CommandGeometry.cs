using RTT.Core;
using UnityEngine;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 指令层共用的几何 / 朝向 / 视线小工具。
    /// <para>
    /// 为什么不塞进 <see cref="RTT.Gameplay.Units.HeroMotor"/>：那个组件已经超过 250 行的软红线，
    /// 且"转向某个点"是技能指令的需求（暗杀、投石、飞刀各自的朝向目标不同），
    /// 不是移动组件的职责。放这里既能被多条指令复用，也不扩大 HeroMotor 的改动面。
    /// </para>
    /// <para>
    /// 全部为纯静态、无状态、无分配的调用：<see cref="Physics.Linecast"/> 不产生 GC，
    /// 转向只写一次 <c>transform.rotation</c>，可安全放在每帧 Tick 里。
    /// </para>
    /// </summary>
    internal static class CommandGeometry
    {
        /// <summary>XZ 平面距离。俯视角游戏里 Y 差（台阶、斜坡、胶囊枢轴）不代表战术距离。</summary>
        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>XZ 平面距离的平方，用于比较大小、避免开方。</summary>
        public static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        /// <summary>
        /// 让 <paramref name="self"/> 绕 Y 轴以给定角速度转向 <paramref name="point"/>，返回是否已对齐。
        /// <para>
        /// 只改 Y 轴：英雄模型不能因为抬头看守卫而前倾。距离过近（方向退化）时视为已对齐，
        /// 避免在原地抖动地"转向一个点就在脚下"的目标。
        /// </para>
        /// </summary>
        /// <param name="toleranceDegrees">判定"已朝向"的角度容差，度。</param>
        public static bool TurnTowards(
            Transform self,
            Vector3 point,
            float degreesPerSecond,
            float deltaTime,
            float toleranceDegrees)
        {
            Vector3 offset = point - self.position;
            offset.y = 0f;

            // 方向退化（目标与自身重合）：没有可转的方向，直接放行。
            if (offset.sqrMagnitude < 0.0001f) return true;

            float targetYaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            float currentYaw = self.eulerAngles.y;
            float remaining = Mathf.DeltaAngle(currentYaw, targetYaw);

            if (Mathf.Abs(remaining) <= toleranceDegrees) return true;

            float maxStep = Mathf.Max(0f, degreesPerSecond) * deltaTime;
            float applied = Mathf.Clamp(remaining, -maxStep, maxStep);

            self.rotation = Quaternion.Euler(0f, currentYaw + applied, 0f);
            return false;
        }

        /// <summary>
        /// 两点之间是否被 Obstacle 层挡住。只查 <see cref="GameLayers.OccluderMask"/>：
        /// 规格规定只有墙体 / 掩体能挡视线，草丛与单位都不算遮挡物（否则自己人会挡自己的枪线）。
        /// </summary>
        public static bool HasClearLine(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, GameLayers.OccluderMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>把"脚底坐标 + 视线高度"换算成射线端点。</summary>
        public static Vector3 AimPoint(Vector3 basePosition, float aimHeight)
        {
            return new Vector3(basePosition.x, basePosition.y + aimHeight, basePosition.z);
        }
    }
}
