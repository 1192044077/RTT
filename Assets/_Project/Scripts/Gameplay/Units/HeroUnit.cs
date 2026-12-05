using RTT.Core;
using RTT.Data;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 英雄标识组件：只负责把场景对象与 <see cref="HeroConfigSO"/> 绑定起来，
    /// 并缓存被点击检测使用的 Collider。不含任何移动或表现逻辑。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroUnit : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("该英雄的参数配置，必填。")]
        private HeroConfigSO _config;

        private Collider _hitCollider;

        /// <summary>英雄标识，来自配置。读取前请确认 <see cref="Config"/> 不为空。</summary>
        public HeroId Id => _config.Id;

        /// <summary>英雄参数配置。</summary>
        public HeroConfigSO Config => _config;

        /// <summary>用于点击选中的碰撞体（Awake 中从子级缓存一次）。</summary>
        public Collider HitCollider => _hitCollider;

        private void Awake()
        {
            if (_config == null)
            {
                Debug.LogError($"[HeroUnit] {name} 未绑定 HeroConfigSO，组件已禁用。", this);
                enabled = false;
                return;
            }

            _hitCollider = GetComponentInChildren<Collider>(true);
            if (_hitCollider == null)
            {
                Debug.LogError($"[HeroUnit] {name} 身上没有 Collider，点击选中将无法命中。", this);
            }
        }
    }
}
