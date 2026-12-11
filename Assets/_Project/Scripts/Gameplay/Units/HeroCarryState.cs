using RTT.Core;
using RTT.Data;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 英雄的"搬运尸体"状态：持有被扛的尸体、让它躺在英雄身前、搬运时降速并强制站立。
    /// <para>
    /// 为什么独立成组件而不是塞进指令：搬运是**持续状态**，跨越多条指令
    /// （扛起 → 自由移动 → 放下）。<see cref="RTT.Gameplay.Commands.ICommand"/> 的契约是"结束即释放"，
    /// 装不下这种跨指令的状态。
    /// </para>
    /// <para>
    /// 强制站立：规格要求搬运时不能蹲伏。玩家按 C 想蹲下时，由
    /// <see cref="HeroStanceController"/> 先调用 <see cref="DropAtCurrentPosition"/> 放下，再进入蹲伏。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroCarryState : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("所属英雄，留空时从同物体获取。")]
        private HeroUnit _hero;

        [SerializeField]
        [Tooltip("移动组件，留空时从同物体获取。")]
        private HeroMotor _motor;

        [SerializeField]
        [Tooltip("隐身状态，用于判断就地放下时是否在草丛内；留空时从同物体获取。")]
        private HeroStealthState _stealth;

        private ICarryableCorpse _corpse;
        private Vector3 _carryOffset;

        /// <summary>是否正在搬运尸体。</summary>
        public bool IsCarrying => _corpse != null;

        /// <summary>正在搬运的尸体；未搬运时为 null。</summary>
        public ICarryableCorpse CarriedCorpse => _corpse;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();
            if (_motor == null) _motor = GetComponent<HeroMotor>();
            if (_stealth == null) _stealth = GetComponent<HeroStealthState>();

            if (_hero == null || _motor == null)
            {
                Debug.LogError("[HeroCarryState] 缺少 HeroUnit 或 HeroMotor，组件已禁用。", this);
                enabled = false;
            }
        }

        /// <summary>开始搬运。强制站立、按配置降速，并把尸体摆到英雄身前。</summary>
        public void BeginCarry(ICarryableCorpse corpse, SkillConfigSO config)
        {
            if (corpse == null || config == null || IsCarrying) return;

            _corpse = corpse;
            _carryOffset = config.CarryOffset;

            // 搬运必然站立：不允许蹲着扛。
            _motor.SetStance(StanceType.Standing);
            _motor.SetSpeedMultiplier(config.CarrySpeedMultiplier);

            corpse.SetCarried(true);
            UpdateCorpseAnchor();
        }

        /// <summary>在指定落点放下尸体。hideInBush 为 true 时标记为已藏入草丛。</summary>
        public void DropAt(Vector3 position, bool hideInBush)
        {
            if (!IsCarrying) return;

            ICarryableCorpse corpse = _corpse;
            _corpse = null;

            if (_motor != null) _motor.SetSpeedMultiplier(1f);

            // 场景卸载时尸体可能已先一步销毁：接口引用不为 null，但底层对象已失效。
            if (corpse is Object unityObject && unityObject == null) return;

            corpse.Transform.position = position;
            corpse.MarkHidden(hideInBush);
            corpse.SetCarried(false);
        }

        /// <summary>
        /// 就地放下：当前站在草丛里就顺势藏起来。按 C 想蹲伏时由姿态控制器调用。
        /// </summary>
        public void DropAtCurrentPosition()
        {
            if (!IsCarrying) return;

            bool inBush = _stealth != null && _stealth.IsInBush;
            DropAt(transform.position, inBush);
        }

        /// <summary>
        /// 放在 LateUpdate：<see cref="HeroMotor"/> 的 NavMeshAgent 在本帧 Update 阶段完成位移，
        /// 若在 Update 里贴锚点，尸体用的还是英雄上一帧的位置，表现为扛着走时尸体一直慢一帧（拖影）。
        /// </summary>
        private void LateUpdate()
        {
            if (!IsCarrying) return;

            UpdateCorpseAnchor();
        }

        /// <summary>
        /// 把尸体摆到英雄身前：朝向直接跟英雄走，位置按 <see cref="SkillConfigSO.CarryOffset"/> 摆。
        /// <para>
        /// 不用"按包围盒反推视觉中心"那套：尸体的视觉根（模型实例）由
        /// <c>CharacterVisualSync</c> 自己按"逻辑根 + 地面偏移 + 朝向"摆放，并不是刚性父子关系，
        /// 拿 Renderer.bounds 去反推只会把根节点推到奇怪的地方。躺姿相对根节点的固定偏移直接写进配置值即可。
        /// </para>
        /// </summary>
        private void UpdateCorpseAnchor()
        {
            if (_corpse == null) return;

            Quaternion rotation = transform.rotation;
            Vector3 anchor = transform.position + rotation * _carryOffset;

            _corpse.Transform.SetPositionAndRotation(anchor, rotation);
        }

        private void OnDisable()
        {
            // 组件被禁用（切场景 / 关闭）时把尸体放回原地，避免它永久挂在英雄身前。
            if (IsCarrying) DropAtCurrentPosition();
        }
    }
}
