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

        [SerializeField]
        [Min(0f)]
        [Tooltip("视线端点高度，米。仅要求视线的技能使用：从双方脚底各自抬高该值再连线，" +
                 "否则从脚底连脚底会被台阶与矮掩体误判成遮挡。约等于胸口高度。")]
        private float _aimHeight = 1.1f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("视线丢失后的重定位窗口，秒。飞刀执行中目标躲到墙后时，会在这段时间内尝试走到能重新看见目标的位置；" +
                 "超时则优雅失败并广播 LineOfSightBlocked。0 = 不重定位，一丢视线立刻失败。")]
        private float _losRecoveryTimeoutSeconds = 2f;

        [Header("藏尸（仅 CarryCorpse 使用）")]
        [SerializeField]
        [Range(0.1f, 1f)]
        [Tooltip("搬运尸体时的移速倍率（相对站立速度）。0.55 表示降到 55%。")]
        private float _carrySpeedMultiplier = 0.55f;

        [SerializeField]
        [Tooltip("被扛尸体相对英雄的本地偏移：z 为身前距离（米），y 一般留 0（与英雄根同高；尸体的贴地偏移由动画驱动的 groundOffset 负责）。")]
        private Vector3 _carryOffset = new Vector3(0f, 0f, 1.95f);

        [SerializeField]
        [Tooltip("搬运尸体期间该技能是否仍可使用。藏尸技能自身为 true（用于放下），暗杀必须为 false。")]
        private bool _usableWhileCarrying;

        public SkillType Skill => _skillType;
        public float CastRange => _castRange;
        public float CooldownSeconds => _cooldownSeconds;
        public float WindupSeconds => _windupSeconds;

        /// <summary>声响传播半径，米；为 0 表示静音。</summary>
        public float NoiseRadius => _noiseRadius;

        public bool RequiresLineOfSight => _requiresLineOfSight;

        /// <summary>视线校验时双方各自抬高的高度，米（脚底 → 胸口）。</summary>
        public float AimHeight => _aimHeight;

        /// <summary>视线丢失后的重定位窗口，秒；0 表示一丢视线立刻失败。</summary>
        public float LosRecoveryTimeoutSeconds => _losRecoveryTimeoutSeconds;

        /// <summary>搬运尸体时的移速倍率（相对站立速度）。</summary>
        public float CarrySpeedMultiplier => _carrySpeedMultiplier;

        /// <summary>被扛尸体相对英雄的本地偏移（z 为身前距离，y 一般留 0）。</summary>
        public Vector3 CarryOffset => _carryOffset;

        /// <summary>搬运尸体期间该技能是否仍可使用（藏尸技能自身为 true）。</summary>
        public bool UsableWhileCarrying => _usableWhileCarrying;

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
            _aimHeight = Mathf.Max(0f, _aimHeight);
            _losRecoveryTimeoutSeconds = Mathf.Max(0f, _losRecoveryTimeoutSeconds);
            _carrySpeedMultiplier = Mathf.Clamp(_carrySpeedMultiplier, 0.1f, 1f);
        }
    }
}
