using RTT.Core;
using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 单个英雄的移动与噪音参数。纯数据资产，运行时只读；
    /// 一个 HeroId 对应一份配置（HeroConfig_Blade / HeroConfig_Crow）。
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Hero Config", fileName = "HeroConfig")]
    public sealed class HeroConfigSO : ScriptableObject
    {
        [Header("标识")]
        [SerializeField]
        [Tooltip("该配置归属的英雄，必须与资产名一一对应。默认值即 HeroId.Blade（枚举值 0）。")]
        private HeroId _heroId;

        [Header("移动")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("站立移速，米/秒。")]
        private float _walkSpeed = 4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("蹲伏移速，米/秒；设计意图约为站立的 60%。")]
        private float _crouchSpeed = 2.4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("冲刺移速，米/秒。冲刺会自动解除蹲伏。")]
        private float _sprintSpeed = 6.5f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("转向角速度，度/秒。")]
        private float _turnAngularSpeed = 720f;

        [Header("噪音")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("冲刺脚步的噪音传播半径，米（由听觉系统消费）。")]
        private float _sprintNoiseRadius = 6f;

        // 刻意不叫 HeroId：属性若与枚举类型同名，会在本类内部遮蔽类型名，
        // 导致后续在本类里写 HeroId.Crow 之类的表达式解析到属性而非枚举。
        public HeroId Id => _heroId;
        public float WalkSpeed => _walkSpeed;
        public float CrouchSpeed => _crouchSpeed;
        public float SprintSpeed => _sprintSpeed;
        public float TurnAngularSpeed => _turnAngularSpeed;
        public float SprintNoiseRadius => _sprintNoiseRadius;

        /// <summary>Inspector 编辑时保证 crouch ≤ walk ≤ sprint，只修正不弹窗。</summary>
        private void OnValidate()
        {
            _walkSpeed = Mathf.Max(0f, _walkSpeed);
            _crouchSpeed = Mathf.Clamp(_crouchSpeed, 0f, _walkSpeed);
            _sprintSpeed = Mathf.Max(_walkSpeed, _sprintSpeed);
            _turnAngularSpeed = Mathf.Max(0f, _turnAngularSpeed);
            _sprintNoiseRadius = Mathf.Max(0f, _sprintNoiseRadius);
        }
    }
}
