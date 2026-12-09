using System.Collections.Generic;
using RTT.Core;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Level
{
    /// <summary>
    /// 撤离区判定：双英雄是否全部站进指定矩形范围。
    /// <para>
    /// 刻意不用 <c>OnTriggerEnter</c>：英雄由 NavMeshAgent 驱动、身上没有 Rigidbody，
    /// 静态 Collider 平移不会产生触发事件（工程里最常见的"代码没问题但永远不触发"）。
    /// 改为每帧拿两个英雄的位置做一次盒内判定——只有 2 次坐标比较，比配 Rigidbody 更可控。
    /// </para>
    /// <para>
    /// <see cref="BoxCollider"/> 只作为"范围的可视化与编辑载体"，不参与物理：
    /// 在 Scene 里拖拽它即可调整撤离区大小，判定同步生效。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ExtractionZone : MonoBehaviour
    {
        [Header("范围")]
        [SerializeField]
        [Tooltip("撤离区边界，留空时取本物体上的 BoxCollider。它的 center / size 就是判定范围。")]
        private BoxCollider _area;

        [Header("英雄")]
        [SerializeField]
        [Tooltip("英雄名单来源，留空时在 Awake 中从场景查找一次。")]
        private HeroSelectionManager _heroSelection;

        [Header("表现钩子（可留空，Phase 4 美术任务再挂）")]
        [SerializeField]
        [Tooltip("撤离区开启时才显示的对象，例如绿色地面光圈。留空则不做任何显隐。")]
        private GameObject _armedVisual;

        private HeroUnit[] _heroes;
        private int _insideCount;
        private bool _armed;

        /// <summary>撤离区是否已开启。未开启时即使双英雄站在里面也不算数。</summary>
        public bool IsArmed => _armed;

        /// <summary>当前处于区域内的英雄数量（未开启时恒为 0）。</summary>
        public int InsideCount => _insideCount;

        /// <summary>双英雄是否全部在区域内。未开启时恒为 false —— 这是"目标未死不能撤离"的唯一闸门。</summary>
        public bool AreAllHeroesInside => _armed && _insideCount >= HeroIds.Count;

        private void Awake()
        {
            if (_area == null) _area = GetComponent<BoxCollider>();
            if (_heroSelection == null) _heroSelection = FindObjectOfType<HeroSelectionManager>();

            if (_heroSelection == null)
            {
                Debug.LogError("[ExtractionZone] 未找到 HeroSelectionManager，撤离判定将永远不成立。", this);
                enabled = false;
                return;
            }

            IReadOnlyList<HeroUnit> heroes = _heroSelection.Heroes;
            _heroes = new HeroUnit[heroes.Count];
            for (int i = 0; i < heroes.Count; i++) _heroes[i] = heroes[i];

            if (_area != null && !_area.isTrigger)
            {
                // 不参与物理，isTrigger 只是让 Scene 里的绿色框更符合直觉。
                Debug.LogWarning("[ExtractionZone] BoxCollider 建议勾选 Is Trigger（本组件不做物理检测）。", this);
            }

            ApplyArmedVisual();
        }

        /// <summary>开启 / 关闭撤离判定。开启瞬间立即刷新一次，避免"站在里面等一帧"的延迟。</summary>
        public void SetArmed(bool armed)
        {
            if (_armed == armed) return;
            _armed = armed;

            if (armed)
            {
                Refresh();
            }
            else
            {
                _insideCount = 0;
            }

            ApplyArmedVisual();
        }

        private void Update()
        {
            if (!_armed) return;
            Refresh();
        }

        /// <summary>用位掩码记录"哪个英雄在区域内"：英雄数量固定为 2，位运算即可，无需集合或字典。</summary>
        private void Refresh()
        {
            int mask = 0;
            for (int i = 0; i < _heroes.Length; i++)
            {
                HeroUnit hero = _heroes[i];
                if (hero == null) continue;
                if (!Contains(hero.transform.position)) continue;

                int index = (int)hero.Id;
                if (index < 0 || index >= HeroIds.Count) continue;
                mask |= 1 << index;
            }

            int count = 0;
            for (int i = 0; i < HeroIds.Count; i++)
            {
                if ((mask & (1 << i)) != 0) count++;
            }

            _insideCount = count;
        }

        /// <summary>
        /// 只比较 XZ，忽略高度：英雄与撤离区不会永远贴在同一 Y 上（斜坡、台阶），
        /// 若把 Y 也算进去，玩家会觉得"明明站在光圈里却不算"。
        /// </summary>
        private bool Contains(Vector3 worldPosition)
        {
            if (_area == null) return false;

            Vector3 local = transform.InverseTransformPoint(worldPosition) - _area.center;
            Vector3 half = _area.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z;
        }

        private void ApplyArmedVisual()
        {
            if (_armedVisual != null) _armedVisual.SetActive(_armed);
        }

        private void OnDrawGizmosSelected()
        {
            BoxCollider area = _area != null ? _area : GetComponent<BoxCollider>();
            if (area == null) return;

            Gizmos.color = Application.isPlaying && _armed
                ? new Color(0.25f, 1f, 0.35f, 0.9f)
                : new Color(0.7f, 0.7f, 0.7f, 0.9f);

            Matrix4x4 previous = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(area.center, area.size);

            // 贴地一圈：撤离区是"站进去"的，看地面轮廓比看立体框更直观。
            Vector3 flat = new Vector3(area.size.x, 0.02f, area.size.z);
            Vector3 groundCenter = new Vector3(area.center.x, -area.center.y + 0.01f, area.center.z);
            Gizmos.DrawWireCube(groundCenter, flat);

            Gizmos.matrix = previous;
        }
    }
}
