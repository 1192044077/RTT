using System.Collections.Generic;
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

        [Header("操控")]
        [SerializeField]
        [Min(0.05f)]
        [Tooltip("双击判定的时间窗，秒。两次右键间隔小于该值且落点接近时触发冲刺。")]
        private float _doubleClickWindow = 0.3f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("双击判定的落点位移容差，米。两次点击距离超过该值视为两次独立点击。")]
        private float _doubleClickMaxDistance = 0.5f;

        [Header("噪音")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("冲刺脚步的噪音传播半径，米（由听觉系统消费）。")]
        private float _sprintNoiseRadius = 6f;

        [Header("生存")]
        [SerializeField]
        [Min(1)]
        [Tooltip("生命值上限。Phase 4 固定为 2：挨一枪掉 1 点，第二枪阵亡。")]
        private int _maxHealth = 2;

        [Header("技能")]
        [SerializeField]
        [Tooltip("该英雄拥有的主动技能配置，顺序无关；同一 SkillType 只应出现一次。刃：暗杀 / 藏尸；鸦：投石 / 飞刀。")]
        private SkillConfigSO[] _skills;

        // 空数组单例：避免 Skills 访问器每次返回都 new 一个（会被 Update 里的 UI 刷新放大成 GC）。
        private static readonly SkillConfigSO[] EmptySkills = new SkillConfigSO[0];

        // 刻意不叫 HeroId：属性若与枚举类型同名，会在本类内部遮蔽类型名，
        // 导致后续在本类里写 HeroId.Crow 之类的表达式解析到属性而非枚举。
        public HeroId Id => _heroId;
        public float WalkSpeed => _walkSpeed;
        public float CrouchSpeed => _crouchSpeed;
        public float SprintSpeed => _sprintSpeed;
        public float TurnAngularSpeed => _turnAngularSpeed;
        public float DoubleClickWindow => _doubleClickWindow;
        public float DoubleClickMaxDistance => _doubleClickMaxDistance;
        public float SprintNoiseRadius => _sprintNoiseRadius;

        /// <summary>生命值上限，最小为 1。</summary>
        public int MaxHealth => Mathf.Max(1, _maxHealth);

        /// <summary>该英雄拥有的技能配置，未配置时为空集合（不为 null）。</summary>
        public IReadOnlyList<SkillConfigSO> Skills => _skills ?? EmptySkills;

        /// <summary>
        /// 按技能类型取配置。未配置返回 false 且 <paramref name="config"/> 为 null，
        /// 调用方据此判定"该英雄没有这个技能"，不要用 try/catch 或空引用探测。
        /// </summary>
        public bool TryGetSkill(SkillType skill, out SkillConfigSO config)
        {
            if (_skills != null)
            {
                for (int i = 0; i < _skills.Length; i++)
                {
                    SkillConfigSO candidate = _skills[i];
                    if (candidate != null && candidate.Skill == skill)
                    {
                        config = candidate;
                        return true;
                    }
                }
            }

            config = null;
            return false;
        }

        /// <summary>Inspector 编辑时保证 crouch ≤ walk ≤ sprint，只修正不弹窗。</summary>
        private void OnValidate()
        {
            _walkSpeed = Mathf.Max(0f, _walkSpeed);
            _crouchSpeed = Mathf.Clamp(_crouchSpeed, 0f, _walkSpeed);
            _sprintSpeed = Mathf.Max(_walkSpeed, _sprintSpeed);
            _turnAngularSpeed = Mathf.Max(0f, _turnAngularSpeed);
            _doubleClickWindow = Mathf.Max(0.05f, _doubleClickWindow);
            _doubleClickMaxDistance = Mathf.Max(0.01f, _doubleClickMaxDistance);
            _sprintNoiseRadius = Mathf.Max(0f, _sprintNoiseRadius);
        }
    }
}
