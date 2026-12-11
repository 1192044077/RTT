using System;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 程序化步态：给「素材里只有静态姿势、没有行走循环」的状态（蹲行 / 扛尸）补落脚起伏与左右重心转移。
    /// <para>
    /// 为什么不做骨骼级摆动：动画图在 LateUpdate 之后才求值，这一帧写进去的骨骼旋转会被覆盖；
    /// 改视觉根既安全，也不影响 NavMeshAgent 寻路。
    /// </para>
    /// <para>
    /// 相位按 <c>速度 / 步幅速度 / 循环时长</c> 推进，所以不同移速下步频自动对齐，不会因为速度快就乱抖。
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class GaitBob
    {
        [SerializeField, Range(0f, 0.6f)]
        [Tooltip("移动时叠入「走路」片段的权重上限。0 = 纯静态姿势（看起来就是滑行），0.35 左右腿才有动作。")]
        private float _walkBlend;

        [SerializeField, Range(0f, 0.12f)]
        [Tooltip("上下起伏幅度（米）。")]
        private float _bobHeight;

        [SerializeField, Range(0f, 8f)]
        [Tooltip("左右侧倾角度（度），模拟重心在两脚之间转移。")]
        private float _rollDegrees;

        private float _phase;

        /// <summary>默认构造给 Unity 序列化用：全 0，等于关闭步态。</summary>
        public GaitBob() { }

        /// <summary>指定默认值。字段初始化器里用它给蹲行 / 扛尸各一套手感。</summary>
        public GaitBob(float walkBlend, float bobHeight, float rollDegrees)
        {
            _walkBlend = walkBlend;
            _bobHeight = bobHeight;
            _rollDegrees = rollDegrees;
        }

        /// <summary>移动时叠入走路片段的权重上限（0–1）。</summary>
        public float WalkBlend => _walkBlend;

        /// <summary>
        /// 按当前速度推进相位并算出本帧的偏移量。速度为 0 时两个输出都是 0（站定不抖）。
        /// </summary>
        /// <param name="speed">实际水平速度（m/s）。</param>
        /// <param name="stride">走路片段的步幅速度（m/s），用于把速度换算成每秒的循环数。</param>
        /// <param name="cycleLength">走路片段的循环时长（秒）。</param>
        public void Evaluate(
            float deltaTime, float speed, float stride, float cycleLength,
            out float bob, out float roll)
        {
            bob = 0f;
            roll = 0f;

            if (stride <= 0.01f || speed <= 0.01f)
            {
                _phase = 0f;
                return;
            }

            float weight = Mathf.Clamp01(speed / stride);
            if (cycleLength <= 0.01f) cycleLength = 0.67f;

            _phase += speed / stride / cycleLength * Mathf.PI * 2f * deltaTime;
            if (_phase > Mathf.PI * 2f) _phase -= Mathf.PI * 2f;

            // 一个循环两步：|sin| 每步把身体抬到最高，sin 负责左右重心转移。
            bob = Mathf.Abs(Mathf.Sin(_phase)) * _bobHeight * weight;
            roll = Mathf.Sin(_phase) * _rollDegrees * weight;
        }
    }
}
