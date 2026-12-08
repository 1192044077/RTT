using RTT.Core;
using RTT.Gameplay.Inputs;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 姿态切换输入：按 C 切换当前选中英雄的 Standing / Crouching。
    /// 场景级单实例，只负责"把按键翻译成一次姿态调用"，速度同步由 <see cref="HeroMotor"/> 完成。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroStanceController : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        [SerializeField]
        [Tooltip("选择器，用于取当前操控英雄，留空时在 Awake 中从场景查找一次。")]
        private HeroSelectionManager _selection;

        private HeroUnit[] _heroes;
        private HeroMotor[] _motors;
        private HeroCarryState[] _carryStates;

        private void Awake()
        {
            if (_input == null) _input = FindObjectOfType<PlayerInput>();
            if (_selection == null) _selection = FindObjectOfType<HeroSelectionManager>();

            if (_input == null || _selection == null)
            {
                Debug.LogError("[HeroStanceController] 缺少 PlayerInput 或 HeroSelectionManager，组件已禁用。", this);
                enabled = false;
                return;
            }

            BuildBindings();
        }

        /// <summary>Awake 时缓存英雄与移动组件的对应关系，避免在 Update 中 GetComponent。</summary>
        private void BuildBindings()
        {
            int count = _selection.Heroes.Count;
            _heroes = new HeroUnit[count];
            _motors = new HeroMotor[count];
            _carryStates = new HeroCarryState[count];

            for (int i = 0; i < count; i++)
            {
                HeroUnit hero = _selection.Heroes[i];
                _heroes[i] = hero;
                _motors[i] = hero != null ? hero.GetComponent<HeroMotor>() : null;
                _carryStates[i] = hero != null ? hero.GetComponent<HeroCarryState>() : null;

                if (hero != null && _motors[i] == null)
                {
                    Debug.LogError($"[HeroStanceController] {hero.name} 缺少 HeroMotor，无法切换姿态。", hero);
                }
            }
        }

        private void Update()
        {
            if (!_input.ToggleStancePressed) return;

            HeroUnit current = _selection.CurrentHero;
            HeroMotor motor = FindMotor(current);
            if (motor == null) return;

            // 搬运尸体时按 C 视为"放下并蹲下"：先就地放下（在草丛里就顺势藏起来），再进入蹲伏。
            HeroCarryState carry = FindCarryState(current);
            if (carry != null && carry.IsCarrying)
            {
                carry.DropAtCurrentPosition();
                motor.SetStance(StanceType.Crouching);
                return;
            }

            motor.SetStance(motor.Stance == StanceType.Standing
                ? StanceType.Crouching
                : StanceType.Standing);
        }

        private HeroCarryState FindCarryState(HeroUnit hero)
        {
            if (hero == null) return null;

            for (int i = 0; i < _heroes.Length; i++)
            {
                if (_heroes[i] == hero) return _carryStates[i];
            }
            return null;
        }

        private HeroMotor FindMotor(HeroUnit hero)
        {
            if (hero == null) return null;

            for (int i = 0; i < _heroes.Length; i++)
            {
                if (_heroes[i] == hero) return _motors[i];
            }
            return null;
        }
    }
}
