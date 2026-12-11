using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// <see cref="CharacterAnimationDriver"/> 的「姿势写入」部分：一次性动作、倒地定格，以及视觉根的附加偏移。
    /// <para>
    /// 单独成文件是为了守住单文件行数上限；这些方法都是 protected，只有子类驱动会调。
    /// </para>
    /// </summary>
    public abstract partial class CharacterAnimationDriver
    {
        /// <summary>播放一次技能动作（播放完自动回到移动状态）。</summary>
        protected void TriggerOneShot(AnimationPlayableSet.Slot slot, float rate = 1f)
        {
            if (_dead || Playables == null || !Playables.IsValid) return;
            if (!Playables.HasClip(slot)) return;

            _oneShotSlot = slot;
            _oneShotRate = Mathf.Max(0.05f, rate);
            _oneShotActive = true;
            Playables.Restart(slot);
        }

        /// <summary>播放倒地并定格在最后一帧；之后不再接受任何动作。</summary>
        protected void TriggerDeath()
        {
            if (_dead) return;

            _dead = true;
            _oneShotActive = false;

            if (Playables == null || !Playables.IsValid) return;

            Playables.Restart(AnimationPlayableSet.Slot.Die);
            Playables.SetTarget(AnimationPlayableSet.Slot.Die, 1f);
            Playables.Apply(0.0001f, 100f);
        }

        /// <summary>
        /// 给视觉根叠加一段世界位移（相对当前帧的同步结果，不累积）。
        /// <para>只改视觉根，不碰逻辑根 <c>transform</c>：逻辑根由 NavMeshAgent 负责，动了会污染寻路。</para>
        /// </summary>
        protected void OffsetVisualPosition(Vector3 worldOffset)
        {
            if (_visual == null) return;
            _visual.position += worldOffset;
        }

        /// <summary>让视觉根绕自身朝向轴侧倾若干度（正数向右倒），用于模拟脚步重心转移。</summary>
        protected void OffsetVisualRoll(float degrees)
        {
            if (_visual == null || Mathf.Approximately(degrees, 0f)) return;

            // 绕「世界空间下角色当前朝向」旋转：换任何模型轴向约定都成立，不用猜 local 轴。
            _visual.rotation = Quaternion.AngleAxis(degrees, _visual.forward) * _visual.rotation;
        }
    }
}
