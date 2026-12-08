using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Commands
{
    /// <summary>
    /// 为远程技能找"能重新看见目标"的射击位（SYSTEM_SPEC 4.3-3：视线丢失时的短时重定位）。
    /// <para>
    /// 做法：以目标为圆心、半径 <c>CastRange × 0.75</c> 撒 12 个方向点，逐点要求
    /// ① 落在 NavMesh 上（走得过去）② 从该点抬眼能看见目标（无 Obstacle 遮挡），
    /// 最后取离英雄最近的那个——少走两步，也更容易在超时前到位。
    /// </para>
    /// <para>
    /// 纯静态、零分配：不建列表、不排序，边扫边比。抽成独立类是为了让"视线恢复"这段
    /// 逻辑能脱离指令单独讲清楚，而不是埋在 <see cref="RangedKillCommand"/> 的 Tick 里。
    /// </para>
    /// </summary>
    internal static class RangedFiringPosition
    {
        // 撒点数：12 个方向（每 30°）足以覆盖走廊与房间拐角；再多只是重复算同一条射线。
        private const int SampleCount = 12;

        // 半径系数：站在射程 75% 处，给"目标继续移动"留出余量，不会一到位就又超出射程。
        private const float RadiusFactor = 0.75f;

        // 候选点吸附到 NavMesh 的搜索半径，米。
        private const float SnapRadius = 1.5f;

        /// <summary>
        /// 搜索一个"在射程内、能看见目标、且落在可行走面"的位置。
        /// </summary>
        /// <param name="targetPosition">目标当前位置（脚底）。</param>
        /// <param name="heroPosition">英雄当前位置，用于挑最近的候选点。</param>
        /// <param name="castRange">技能射程，米。</param>
        /// <param name="aimHeight">视线端点抬高量，米。</param>
        /// <param name="position">找到的射击位；失败时为 default。</param>
        public static bool TryFind(
            Vector3 targetPosition,
            Vector3 heroPosition,
            float castRange,
            float aimHeight,
            out Vector3 position)
        {
            position = default;

            if (castRange <= 0f) return false;

            float radius = castRange * RadiusFactor;
            float bestSqrDistance = float.PositiveInfinity;
            bool found = false;

            for (int i = 0; i < SampleCount; i++)
            {
                float angle = i * (Mathf.PI * 2f / SampleCount);
                Vector3 candidate = targetPosition
                                    + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, SnapRadius, NavMesh.AllAreas)) continue;

                // 候选点必须真的能看见目标：绕过去却发现还隔着墙，等于白跑一趟还耗掉重定位窗口。
                bool clear = CommandGeometry.HasClearLine(
                    CommandGeometry.AimPoint(hit.position, aimHeight),
                    CommandGeometry.AimPoint(targetPosition, aimHeight));

                if (!clear) continue;

                float sqrDistance = CommandGeometry.FlatSqrDistance(hit.position, heroPosition);
                if (sqrDistance >= bestSqrDistance) continue;

                bestSqrDistance = sqrDistance;
                position = hit.position;
                found = true;
            }

            return found;
        }
    }
}
