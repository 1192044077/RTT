using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 单个角色的动画素材配置：动作片段 + 各档步幅速度。
    /// <para>
    /// 用配置资产而不是在驱动里拖 9 个 clip 字段，因为三个角色（刃 / 鸦 / 守卫）各有一份，
    /// 放成资产后可以复用、可以给编辑器菜单自动填充，也不会出现"改了一个角色忘了改另一个"。
    /// </para>
    /// <para>
    /// 步幅速度是<b>消滑步的关键</b>：它表示"这段走路动画按 1 倍速播放时，角色实际每秒前进多少米"。
    /// 运行时会用 <c>实际速度 / 步幅速度</c> 去调播放速度，让腿频和位移对上。
    /// 默认值请尽量贴近 <c>HeroConfigSO</c> / <c>GuardConfigSO</c> 里的真实移速。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/角色动画配置", fileName = "CharAnim_New")]
    public sealed class CharacterAnimationSetSO : ScriptableObject
    {
        [Header("移动")]
        [SerializeField] private AnimationClip _idle;
        [SerializeField] private AnimationClip _walk;
        [SerializeField] private AnimationClip _sprint;
        [SerializeField]
        [Tooltip("蹲伏：素材没有单独的蹲行动作，蹲着走也用它，靠播放速度配合位移。")]
        private AnimationClip _crouch;

        [Header("技能")]
        [SerializeField] private AnimationClip _attack;
        [SerializeField] private AnimationClip _throwAttack;
        [SerializeField] private AnimationClip _rangedAttack;

        [Header("状态")]
        [SerializeField]
        [Tooltip("扛尸姿态（简化层）：扛着东西走路时用它，不做 AvatarMask 上下半身分层。")]
        private AnimationClip _carry;
        [SerializeField] private AnimationClip _die;

        [Header("步幅速度（m/s，1 倍速播放对应的前进速度）")]
        [SerializeField] private float _walkStrideSpeed = 1.6f;
        [SerializeField] private float _sprintStrideSpeed = 3.6f;
        [SerializeField] private float _crouchStrideSpeed = 0.9f;

        public AnimationClip Idle => _idle;
        public AnimationClip Walk => _walk;
        public AnimationClip Sprint => _sprint;
        public AnimationClip Crouch => _crouch;
        public AnimationClip Attack => _attack;
        public AnimationClip ThrowAttack => _throwAttack;
        public AnimationClip RangedAttack => _rangedAttack;
        public AnimationClip Carry => _carry;
        public AnimationClip Die => _die;

        /// <summary>走路步幅速度，至少 0.1 防止除零。</summary>
        public float WalkStrideSpeed => Mathf.Max(0.1f, _walkStrideSpeed);

        /// <summary>冲刺步幅速度。</summary>
        public float SprintStrideSpeed => Mathf.Max(0.1f, _sprintStrideSpeed);

        /// <summary>蹲伏步幅速度。</summary>
        public float CrouchStrideSpeed => Mathf.Max(0.1f, _crouchStrideSpeed);

        /// <summary>至少要有待机与死亡两个片段，否则驱动无从下手。</summary>
        public bool IsUsable => _idle != null && _die != null;
    }
}
