using RTT.Core.Perception;
using RTT.Data;
using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 视野扇形的 Scene 视图可视化。只被 <see cref="VisionSensor.OnDrawGizmosSelected"/> 调用，
    /// 不参与运行时逻辑，也不在 Update 路径上。
    /// <para>
    /// 实线区画成连续弧线（绿），虚线区画成隔段跳过的点划线（黄），
    /// 与 Spec 里"近处实线填充 / 远处虚线/斜纹"的视觉约定呼应，方便调参时对照。
    /// </para>
    /// </summary>
    internal static class VisionGizmos
    {
        private const int SolidSegments = 16;
        private const int DashedSegments = 24;

        /// <summary>画实线区与虚线区两个扇形。</summary>
        internal static void DrawSectors(Vector3 eye, Vector3 forward, GuardPerceptionConfigSO config)
        {
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            DrawArc(eye, forward, right, config.HalfFieldAngleDegrees, config.SolidRange,
                SolidSegments, true, new Color(0.25f, 1f, 0.45f, 0.9f));

            DrawArc(eye, forward, right, config.HalfFieldAngleDegrees, config.DashedRange,
                DashedSegments, false, new Color(1f, 0.85f, 0.2f, 0.7f));
        }

        /// <summary>画当前扇形射线的截断点（仅 Play 模式，编辑期没有采样数据）。</summary>
        internal static void DrawFanPoints(Vector3 eye, VisionRayFan fan)
        {
            if (!Application.isPlaying || fan == null) return;

            Gizmos.color = new Color(0.25f, 0.9f, 1f, 0.6f);

            Vector3[] points = fan.Points;
            for (int i = 0; i < fan.SampleCount; i++)
            {
                Gizmos.DrawLine(eye, points[i]);
            }
        }

        /// <summary>画到可见目标的视线（红）。</summary>
        internal static void DrawVisibleTarget(Vector3 eye, IStealthTarget target)
        {
            if (target == null) return;

            Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.95f);
            Gizmos.DrawLine(eye, target.FocusPosition);
        }

        /// <summary>单条弧线：两条边缘射线 + 弧。solid 为 false 时隔段绘制，形成点划线。</summary>
        private static void DrawArc(Vector3 eye, Vector3 forward, Vector3 right,
            float halfAngleDegrees, float radius, int segments, bool solid, Color color)
        {
            if (radius <= 0f || segments < 2) return;

            Gizmos.color = color;

            Vector3 previous = eye + Direction(forward, right, -halfAngleDegrees) * radius;
            Gizmos.DrawLine(eye, previous);

            for (int i = 1; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-halfAngleDegrees, halfAngleDegrees, i / (float)segments);
                Vector3 current = eye + Direction(forward, right, angle) * radius;

                if (solid || (i & 1) == 0) Gizmos.DrawLine(previous, current);

                previous = current;
            }

            Gizmos.DrawLine(eye, previous);
        }

        /// <summary>绕 Y 轴偏移 angleDegrees 的水平方向。</summary>
        private static Vector3 Direction(Vector3 forward, Vector3 right, float angleDegrees)
        {
            float radians = angleDegrees * Mathf.Deg2Rad;
            return forward * Mathf.Cos(radians) + right * Mathf.Sin(radians);
        }
    }
}
