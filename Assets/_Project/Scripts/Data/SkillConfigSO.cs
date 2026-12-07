using RTT.Core;
using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 单个主动技能的参数。纯数据资产，运行时只读。
    /// <para>
    /// 射程、冷却、前摇、声响半径、是否要求直线视野全部收口在此，
    /// 逻辑层（各 SkillCommand）只读这些属性，不允许出现魔法数字。
    /// 一个资产对应一个 <see cref="SkillType"/>，由英雄的 <see cref="HeroConfigSO"/> 持有。
    /// </para>
    /// <para>
    /// 只存玩法数值，不存运行时状态：剩余冷却、当前目标由技能组件或指令自己持有。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Skill Config", fileName = "SkillConfig")]
    public sealed class SkillConfigSO : ScriptableObject
    {
        [Header("标识")]
        [SerializeField]
        [Tooltip("该配置对应的技能。必须与所属英雄匹配（刃：暗杀 / 藏尸；鸦：投石 / 飞刀）。")]
        private SkillType _skillType = SkillType.Assassinate;

        [Header("施法")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("施法射程，米。近战暗杀填交互半径（约 1.8m），投石 / 飞刀填远程射程。超出射程时指令会先寻路靠近。")]
        private float _castRange = 1.8f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("冷却时间，秒。设为 0 表示无冷却（规格允许投石近乎无冷却）。")]
        private float _cooldownSeconds = 4f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("前摇时长，秒。暗杀约 0.2–0.3s 保持手感；飞刀 0.5–0.8s，与守卫开火前摇同级。")]
        private float _windupSeconds = 0.25f;

        [Header("声响")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("技能结算时产生的声响传播半径，米。0 = 完全静音（暗杀、藏尸、飞刀）。投石填 8m 左右。")]
        private float _noiseRadius;

        [Header("视线")]
        [SerializeField]
        [Tooltip("是否要求施法者与目标之间无 Obstacle 遮挡。飞刀 / 吹箭必须开启；近战与投石关闭。")]
        private bool _requiresLineOfSight;

        public SkillType Skill => _skillType;
        public float CastRange => _castRange;
        public float CooldownSeconds => _cooldownSeconds;
        public float WindupSeconds => _windupSeconds;

        /// <summary>声响传播半径，米；为 0 表示静音。</summary>
        public float NoiseRadius => _noiseRadius;

        public bool RequiresLineOfSight => _requiresLineOfSight;

        /// <summary>是否为静音技能，省去调用方反复写半径比较。</summary>
        public bool IsSilent => _noiseRadius <= 0f;

        /// <summary>是否配置了有效技能类型（新建资产默认值有效，仅防止手工清成 None）。</summary>
        public bool IsConfigured => _skillType != SkillType.None;

        /// <summary>Inspector 编辑时夹取非法值，只修正不弹窗。</summary>
        private void OnValidate()
        {
            _castRange = Mathf.Max(0f, _castRange);
            _cooldownSeconds = Mathf.Max(0f, _cooldownSeconds);
            _windupSeconds = Mathf.Max(0f, _windupSeconds);
            _noiseRadius = Mathf.Max(0f, _noiseRadius);
        }
    }
}
