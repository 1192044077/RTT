using System.Collections.Generic;
using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Cameras;
using RTT.Gameplay.Inputs;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 双英雄选择器：唯一决定"当前操控哪个英雄"的地方。
    /// <para>
    /// 支持：数字键 1 / 2 精确选中、Tab 轮切、左键点击 Hero 层。
    /// 点击落空（地面 / 空气 / 墙体）不做任何处理，保持当前选中——这是 Mimimi 式手感的关键。
    /// </para>
    /// <para>
    /// 状态变化只通过 <see cref="EventBus"/> 广播 <see cref="HeroSwitchedEvent"/>，
    /// 不直接操作材质、UI 或任何表现层组件。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroSelectionManager : MonoBehaviour
    {
        [Header("输入"), SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        [Header("英雄"), SerializeField]
        [Tooltip("场景中的全部英雄，顺序不作要求（Tab 按此顺序轮切）。")]
        private HeroUnit[] _heroes = new HeroUnit[HeroIds.Count];

        [Header("镜头"), SerializeField]
        [Tooltip("开局对焦双英雄，双击数字键回中。留空时在 Awake 查找一次。")]
        private RtsCameraController _camera;

        private HeroUnit _current;

        /// <summary>当前选中的英雄；Start 之前可能为空，配合 <see cref="HasSelection"/> 使用。</summary>
        public HeroUnit CurrentHero => _current;

        /// <summary>是否存在有效选中。</summary>
        public bool HasSelection => _current != null;

        /// <summary>当前选中的英雄标识。</summary>
        public HeroId CurrentHeroId => _current != null ? _current.Id : default;

        /// <summary>场景中登记的全部英雄（只读视图，供其他系统在初始化时建立缓存，不要修改）。</summary>
        public IReadOnlyList<HeroUnit> Heroes => _heroes;

        private void Awake()
        {
            if (_input == null) _input = FindObjectOfType<PlayerInput>();

            // 相机不是必需依赖：缺了只是不回中，别因此禁用整个选择器。
            if (_camera == null) _camera = FindObjectOfType<RtsCameraController>();

            if (!ValidateSetup())
            {
                enabled = false;
            }
        }

        private void Start()
        {
            // Start 广播初始选中，确保表现层已在 OnEnable 订阅。
            _current = _heroes[0];
            if (_current == null || !_current.isActiveAndEnabled) return;
            if (_camera != null && _camera.isActiveAndEnabled && _camera.Config != null)
            {
                Vector3 center = _current.transform.position;
                if (_heroes.Length > 1 && _heroes[1] != null && _heroes[1].isActiveAndEnabled)
                    center = Vector3.Lerp(center, _heroes[1].transform.position, 0.5f);
                _camera.SnapTo(center + Vector3.right * _camera.Config.OpeningOffsetX);
            }
            EventBus.Publish(new HeroSwitchedEvent(_current.Id, _current.Id));
            GameLog.Verbose($"[HeroSelection] 初始选中：{_current.Id}");
        }

        private void Update()
        {
            HandleSlotKeys();
            HandleFocusRequest();
            HandleCycle();
            HandleClick();
        }

        /// <summary>数字键 1 / 2 直接映射到固定 HeroId，不受数组顺序影响。</summary>
        private void HandleSlotKeys()
        {
            int slot = _input.SelectSlot;
            if (slot < 0) return;

            SelectById(slot == 0 ? HeroId.Blade : HeroId.Crow);
        }

        /// <summary>
        /// 双击 1 / 2：把镜头拉回该英雄。单击已经完成选中，这里只管镜头；
        /// 仍按槽位查一遍英雄，避免"数组里没有这个 id"时把镜头拉到别人身上。
        /// </summary>
        private void HandleFocusRequest()
        {
            int slot = _input.SelectSlotDouble;
            if (slot < 0 || _camera == null) return;

            HeroUnit hero = ResolveById(slot == 0 ? HeroId.Blade : HeroId.Crow);
            if (hero == null) return;

            _camera.FocusOn(hero.transform.position);
        }

        /// <summary>Tab 按数组顺序轮切。</summary>
        private void HandleCycle()
        {
            if (!_input.CyclePressed) return;

            int index = IndexOf(_current);
            if (index < 0)
            {
                Select(_heroes[0]);
                return;
            }

            Select(_heroes[(index + 1) % _heroes.Length]);
        }

        /// <summary>左键只在 Hero 层上判定；未命中直接返回，不清空当前选中。</summary>
        private void HandleClick()
        {
            // 瞄准态里的左键是"确认技能目标"；确认的那一帧指针也归技能所有，
            // 否则点到另一个英雄会顺手切换选中、把刚确认的瞄准踢掉。
            if (SkillTargetingState.IsActive || SkillTargetingState.IsPointerConsumedThisFrame) return;

            if (!_input.PrimaryPressed || !_input.HasPointerRay) return;

            if (!Physics.Raycast(
                    _input.PointerRay,
                    out RaycastHit hit,
                    float.PositiveInfinity,
                    GameLayers.HeroMask,
                    QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // 与 Awake 缓存好的 Collider 做引用比对，避免在 Update 中调用 GetComponent。
            for (int i = 0; i < _heroes.Length; i++)
            {
                HeroUnit hero = _heroes[i];
                if (hero != null && hero.HitCollider == hit.collider)
                {
                    Select(hero);
                    return;
                }
            }

            // 命中了 Hero 层但不在英雄表里：视为无效点击，保持现状。
        }

        private void SelectById(HeroId id)
        {
            HeroUnit hero = ResolveById(id);
            if (hero != null) Select(hero);
        }

        /// <summary>按 HeroId 查英雄；表里没有则返回 null（不打印，调用方自己决定要不要处理）。</summary>
        private HeroUnit ResolveById(HeroId id)
        {
            for (int i = 0; i < _heroes.Length; i++)
            {
                HeroUnit hero = _heroes[i];
                if (hero != null && hero.Id == id) return hero;
            }

            return null;
        }

        private int IndexOf(HeroUnit hero)
        {
            if (hero == null) return -1;

            for (int i = 0; i < _heroes.Length; i++)
            {
                if (_heroes[i] == hero) return i;
            }
            return -1;
        }

        private void Select(HeroUnit hero)
        {
            if (hero == null || hero == _current) return; // 重复选中：不广播、不打印

            HeroId previous = _current != null ? _current.Id : hero.Id;
            _current = hero;

            EventBus.Publish(new HeroSwitchedEvent(previous, _current.Id));
            GameLog.Verbose($"[HeroSelection] 当前选中：{_current.Id}");
        }

        private bool ValidateSetup()
        {
            bool valid = true;

            if (_input == null)
            {
                Debug.LogError("[HeroSelectionManager] 场景中缺少 PlayerInput，组件已禁用。", this);
                valid = false;
            }

            if (_heroes == null || _heroes.Length != HeroIds.Count)
            {
                Debug.LogError($"[HeroSelectionManager] Heroes 数组长度必须是 {HeroIds.Count}。", this);
                return false;
            }

            for (int i = 0; i < _heroes.Length; i++)
            {
                if (_heroes[i] == null)
                {
                    Debug.LogError($"[HeroSelectionManager] Heroes[{i}] 为空。", this);
                    valid = false;
                }
                else if (_heroes[i].Config == null)
                {
                    Debug.LogError($"[HeroSelectionManager] Heroes[{i}] 未绑定 HeroConfigSO。", this);
                    valid = false;
                }
            }

            for (int i = 0; i < _heroes.Length; i++)
            {
                if (_heroes[i] == null || _heroes[i].Config == null) continue;

                for (int j = i + 1; j < _heroes.Length; j++)
                {
                    if (_heroes[j] == null || _heroes[j].Config == null) continue;
                    if (_heroes[i].Id == _heroes[j].Id)
                    {
                        Debug.LogError(
                            $"[HeroSelectionManager] Heroes[{i}]({_heroes[i].name}) 与 Heroes[{j}]({_heroes[j].name}) 的 HeroId 都是 {_heroes[i].Id}，" +
                            $"对应配置为 {_heroes[i].Config.name} / {_heroes[j].Config.name}。请检查 SO 顶部的 Id 字段是否漏改。", this);
                        valid = false;
                    }
                }
            }

            return valid;
        }
    }
}
