using RTT.Core;
using RTT.Core.Events;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 选中反馈：在当前操控英雄脚下显示高亮光环。
    /// 只订阅 <see cref="HeroSwitchedEvent"/>，不轮询任何逻辑层状态。
    /// <para>
    /// 光环刻意不设为英雄的子物体：蹲伏反馈会纵向缩放英雄根节点，作为子物体会被一起压扁。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroSelectionFeedback : MonoBehaviour
    {
        [Header("光环")]
        [SerializeField]
        [Min(0.1f)]
        [Tooltip("光环直径（米）。")]
        private float _diameter = 1.5f;

        [SerializeField]
        [Min(0.001f)]
        [Tooltip("光环厚度（米）。太薄会在某些角度闪烁。")]
        private float _thickness = 0.02f;

        [SerializeField]
        [Tooltip("离地高度偏移，避免与地面 Z-Fighting。")]
        private float _groundOffset = 0.02f;

        [SerializeField]
        [Tooltip("光环颜色（含透明度）。")]
        private Color _color = new Color(0.25f, 0.85f, 1f, 0.35f);

        private EventSubscription<HeroSwitchedEvent> _selectionSubscription;
        private HeroUnit[] _heroes;
        private GameObject _ring;
        private Transform _ringTransform;
        private Material _material;
        private HeroUnit _currentHero;
        private bool _warnedMissingHero;

        private void Awake()
        {
            // 一次性查找：把 HeroId 映射到场景中的英雄，之后不再搜索。
            _heroes = FindObjectsOfType<HeroUnit>();

            // 必须留字段持有：材质是运行时 new 出来的，不缓存就无从销毁。
            _material = WhiteBoxVisuals.CreateTransparentMaterial(_color);
            if (_material == null) return;

            _ring = WhiteBoxVisuals.CreateDisc("SelectionRing", _diameter, _thickness, _material);
            _ringTransform = _ring.transform;
            _ring.SetActive(false);
        }

        private void OnEnable()
        {
            _selectionSubscription = EventBus.Subscribe<HeroSwitchedEvent>(OnHeroSwitched);
        }

        private void OnDisable()
        {
            _selectionSubscription.Dispose();
        }

        /// <summary>即使组件从未被禁用过，也保证订阅被完整解除；同时回收运行时创建的光环与材质。</summary>
        private void OnDestroy()
        {
            _selectionSubscription.Dispose();

            // 光环是本脚本 CreatePrimitive 出来的，材质是 new Material，两者都不归场景管理，必须自己收。
            if (_ring != null) Destroy(_ring);
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            if (_ring == null) return;

            bool visible = _currentHero != null;
            if (_ring.activeSelf != visible) _ring.SetActive(visible);
            if (!visible) return;

            _ringTransform.position = _currentHero.transform.position + Vector3.up * _groundOffset;
        }

        private void OnHeroSwitched(HeroSwitchedEvent evt)
        {
            _currentHero = FindHero(evt.Current);

            if (_currentHero != null || _warnedMissingHero) return;

            _warnedMissingHero = true;
            Debug.LogWarning($"[HeroSelectionFeedback] 在场景中找不到 HeroId={evt.Current} 的英雄，光环不会显示。");
        }

        private HeroUnit FindHero(HeroId id)
        {
            for (int i = 0; i < _heroes.Length; i++)
            {
                HeroUnit hero = _heroes[i];
                if (hero != null && hero.Id == id) return hero;
            }
            return null;
        }
    }
}
