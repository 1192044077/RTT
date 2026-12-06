using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 守卫移动与到达判定参数。纯数据资产，运行时只读。
    /// <para>
    /// 与 <see cref="GuardPerceptionConfigSO"/> 分开：那份描述"看得见/听得见多少"，
    /// 这份描述"怎么走、怎么转"。两类参数的调参节奏不同，混在一起会让资产变得难懂。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Guard Config", fileName = "GuardConfig")]
    public sealed class GuardConfigSO : ScriptableObject
    {
        [Header("移动")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("巡逻移动速度，米/秒。")]
        private float _moveSpeed = 1.7f;

        [Header("转向")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("转向角速度，度/秒。太小会走成螃蟹步，太大会显得生硬；180–360 之间比较自然。")]
        private float _turnSpeedDegrees = 240f;

        [Header("到达判定")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("到达容差（米），会与 NavMeshAgent 的 Stopping Distance 相加。改大可容忍路点落在墙角。")]
        private float _arriveTolerance = 0.15f;

        public float MoveSpeed => _moveSpeed;
        public float TurnSpeedDegrees => _turnSpeedDegrees;
        public float ArriveTolerance => _arriveTolerance;

        /// <summary>Inspector 编辑时夹取非法值，只修正不弹窗。</summary>
        private void OnValidate()
        {
            _moveSpeed = Mathf.Max(0f, _moveSpeed);
            _turnSpeedDegrees = Mathf.Max(0f, _turnSpeedDegrees);
            _arriveTolerance = Mathf.Max(0f, _arriveTolerance);
        }
    }
}
