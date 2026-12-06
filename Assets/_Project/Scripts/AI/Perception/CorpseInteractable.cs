using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 挂在守卫身上的尸体交互件：活着时不注册、什么也不做，死亡时由
    /// <see cref="RTT.AI.StateMachine.GuardController.ApplyDeath"/> 调用 <see cref="EnableCorpse"/> 正式成为尸体。
    /// <para>
    /// 为什么不放在 OnEnable 里注册：守卫活着时也是"一具待死的身体"，
    /// 若一进场就进尸体名册，守卫会立刻发现自己脚下的尸体。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CorpseInteractable : MonoBehaviour, ICorpseTarget
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("感知采样点相对尸体原点的抬升高度（米）。尸体躺在地上，贴着地面取点即可。")]
        private float _sampleHeight = 0.3f;

        private bool _isCorpse;
        private bool _isHidden;
        private bool _isInvestigated;

        /// <summary>是否已经成为尸体（死亡后为 true）。</summary>
        public bool IsCorpse => _isCorpse;

        public Vector3 Position => transform.position + Vector3.up * _sampleHeight;

        public bool IsHidden => _isHidden;

        public bool IsInvestigated => _isInvestigated;

        /// <summary>转为尸体并进入名册。幂等，重复调用不会重复注册。</summary>
        public void EnableCorpse()
        {
            if (_isCorpse) return;

            _isCorpse = true;

            if (isActiveAndEnabled) CorpseRegistry.Register(this);
        }

        /// <summary>藏进草丛（或从草丛取出）。藏着的尸体守卫完全无视。</summary>
        public void MarkHidden(bool hidden = true)
        {
            _isHidden = hidden;
        }

        /// <summary>标记为已被发现，之后不再触发新的调查。</summary>
        public void MarkInvestigated()
        {
            _isInvestigated = true;
        }

        private void OnEnable()
        {
            // 组件被重新启用时补注册（禁用时已注销，不能指望 EnableCorpse 再调一次）。
            if (_isCorpse) CorpseRegistry.Register(this);
        }

        private void OnDisable()
        {
            if (_isCorpse) CorpseRegistry.Unregister(this);
        }

        private void OnDestroy()
        {
            if (_isCorpse) CorpseRegistry.Unregister(this);
        }
    }
}
