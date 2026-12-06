using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 视野扇形采样器：从眼睛沿扇形均匀发射射线，只检测 Obstacle 层，产出每条射线的截断点。
    /// <para>
    /// 性能约束：
    /// 1. 点数组在构造时按采样数一次性分配，之后原地复用，采样过程零托管分配；
    /// 2. 单条射线用 <c>Physics.Raycast(origin, dir, out hit, ...)</c> 而非 RaycastNonAlloc：
    ///    单射线不需要多命中结果，out 参数版本本身零分配，且保证取到最近命中；
    ///    RaycastNonAlloc 的结果顺序不保证，拿缓冲区第 0 项可能得到更远的遮挡面，裁出穿透的扇形。
    /// </para>
    /// <para>
    /// 只负责"采样 + 缓存"，不生成 Mesh——渲染是表现层的事（Task 3）。
    /// </para>
    /// </summary>
    public sealed class VisionRayFan
    {
        // 扇形最低采样数：1 个点无法表达扇形，2 个点只有两条边。
        private const int MinSampleCount = 2;

        private readonly Vector3[] _points;

        /// <summary>按采样数分配缓存数组（只在此处分配一次）。</summary>
        public VisionRayFan(int sampleCount)
        {
            _points = new Vector3[Mathf.Max(MinSampleCount, sampleCount)];
        }

        /// <summary>采样点数量，等于射线数量。</summary>
        public int SampleCount => _points.Length;

        /// <summary>缓存的世界坐标命中点。表现层可直接读取用于构建 Mesh，请勿写入。</summary>
        public Vector3[] Points => _points;

        /// <summary>
        /// 刷新整条扇形：每条射线要么落在 Obstacle 上，要么取传播半径末端。
        /// </summary>
        /// <param name="origin">射线起点（守卫眼睛）。</param>
        /// <param name="forward">朝向；Y 分量会被忽略，扇形始终贴地展开。</param>
        /// <param name="halfAngleDegrees">单侧视野角。</param>
        /// <param name="radius">扇形半径（虚线区距离）。</param>
        /// <param name="occluderMask">遮挡层掩码，只用 <c>GameLayers.OccluderMask</c>。</param>
        public void Sample(Vector3 origin, Vector3 forward, float halfAngleDegrees, float radius, int occluderMask)
        {
            Vector3 flatForward = forward;
            flatForward.y = 0f;

            // 退化朝向（俯视/仰视的守卫）回退到世界 +Z，避免出现零向量导致方向塌缩。
            if (flatForward.sqrMagnitude < 1e-6f) flatForward = Vector3.forward;
            flatForward.Normalize();

            // 绕 Y 轴旋转 90° 的右向量：forward=(0,0,1) 时 right=(1,0,0)。
            Vector3 right = new Vector3(flatForward.z, 0f, -flatForward.x);

            int count = _points.Length;
            float step = (halfAngleDegrees * 2f) / (count - 1);

            for (int i = 0; i < count; i++)
            {
                float angleRadians = (-halfAngleDegrees + step * i) * Mathf.Deg2Rad;
                Vector3 direction = flatForward * Mathf.Cos(angleRadians) + right * Mathf.Sin(angleRadians);

                _points[i] = Physics.Raycast(
                    origin,
                    direction,
                    out RaycastHit hit,
                    radius,
                    occluderMask,
                    QueryTriggerInteraction.Ignore)
                    ? hit.point
                    : origin + direction * radius;
            }
        }
    }
}
