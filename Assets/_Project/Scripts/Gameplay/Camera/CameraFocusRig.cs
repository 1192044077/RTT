using UnityEngine;

namespace RTT.Gameplay.Cameras
{
    /// <summary>
    /// 相机"回中"状态机（双击数字键把镜头拉回英雄）：向目标点做 SmoothDamp 收拢，玩家一推镜头就放弃。
    /// <para>
    /// 抽出来的原因：它只是"目标点 + 速度 + 一个开关"的纯数学，和相机其余职责（旋转 / 缩放 / 边界夹取）
    /// 没有共同话题。边界夹取留给调用方，因为那要用到 <see cref="RTT.Data.CameraConfigSO"/>。
    /// </para>
    /// </summary>
    internal sealed class CameraFocusRig
    {
        private Vector3 _target;
        private Vector3 _velocity;

        /// <summary>是否正在回中。</summary>
        internal bool IsActive { get; private set; }

        /// <summary>回中目标点（世界坐标）。</summary>
        internal Vector3 Target => _target;

        /// <summary>开始（或改写）回中目标，速度清零，避免上一段的惯性把镜头甩过去。</summary>
        internal void Begin(Vector3 target)
        {
            _target = target;
            _velocity = Vector3.zero;
            IsActive = true;
        }

        /// <summary>放弃回中。</summary>
        internal void Cancel()
        {
            IsActive = false;
            _velocity = Vector3.zero;
        }

        /// <summary>
        /// 推进一步。返回 false 表示当前不在回中，<paramref name="next"/> 等于 <paramref name="current"/>。
        /// 到位判定要同时看距离与速度：SmoothDamp 是渐近收敛，只看距离会一直拖到最后一丝。
        /// </summary>
        internal bool Step(Vector3 current, float smoothTime, float deltaTime, out Vector3 next)
        {
            if (!IsActive)
            {
                next = current;
                return false;
            }

            next = Vector3.SmoothDamp(current, _target, ref _velocity, smoothTime, Mathf.Infinity, deltaTime);

            if ((next - _target).sqrMagnitude <= 0.0001f && _velocity.sqrMagnitude <= 0.01f)
            {
                IsActive = false;
            }

            return true;
        }
    }
}
