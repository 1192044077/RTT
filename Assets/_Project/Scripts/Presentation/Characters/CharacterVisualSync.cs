using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 视觉模型跟随逻辑根：位置短时平滑 + 朝向按角速度追上 + 保留模型自身的轴向修正。
    /// <para>
    /// 从 <see cref="CharacterAnimationDriver"/> 抽出来的原因：它是纯数学（SmoothDamp + MoveTowardsAngle），
    /// 与"怎么选动画"没有共同话题，混在一起两边都读得累。
    /// </para>
    /// <para>
    /// Y 只加固定偏移、<b>不参与插值</b>：一旦把 Y 也拿去做平滑，台阶/斜坡上一个插值滞后就会把角色拽进地面，
    /// 这是"穿地"最典型的来源。水平方向做平滑则是为了吃掉 NavMeshAgent 每帧的瞬时位置修正。
    /// </para>
    /// </summary>
    internal sealed class CharacterVisualSync
    {
        private Quaternion _restRotation = Quaternion.identity;
        private Vector3 _smoothedPosition;
        private Vector3 _followVelocity;
        private float _yaw;
        private bool _ready;

        /// <summary>记录模型自身的本地旋转（轴向修正），之后只在其上叠加 Y 轴朝向。</summary>
        internal void Begin(Transform visual)
        {
            _restRotation = visual != null ? visual.localRotation : Quaternion.identity;
            _ready = false;
        }

        internal void Apply(
            Transform root,
            Transform visual,
            float groundOffset,
            float smoothTime,
            float yawOffset,
            float yawDegreesPerSecond,
            float deltaTime)
        {
            if (root == null || visual == null) return;

            Vector3 targetPosition = root.position + Vector3.up * groundOffset;
            float targetYaw = root.eulerAngles.y + yawOffset;

            if (!_ready)
            {
                // 第一帧直接落位：否则出场瞬间会从原点滑过来。
                _smoothedPosition = targetPosition;
                _yaw = targetYaw;
                _ready = true;
            }

            _smoothedPosition = smoothTime <= 0.0001f
                ? targetPosition
                : Vector3.SmoothDamp(_smoothedPosition, targetPosition, ref _followVelocity, smoothTime, Mathf.Infinity, deltaTime);

            _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, yawDegreesPerSecond * deltaTime);

            visual.position = _smoothedPosition;
            visual.rotation = Quaternion.AngleAxis(_yaw, Vector3.up) * _restRotation;
        }
    }
}
