using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 影子模式的全局参数。纯数据资产，运行时只读，一个关卡共用一份。
    /// <para>
    /// 规格要求"保持实时或 0.5x 慢速"，两种都可能用，因此做成可配资产而不是常量。
    /// 每英雄待命指令上限固定为 1 条，属于规格规则、不是可调参数，故不在此配置。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Shadow Mode Config", fileName = "ShadowModeConfig")]
    public sealed class ShadowModeConfigSO : ScriptableObject
    {
        [SerializeField]
        [Range(0.1f, 1f)]
        [Tooltip("影子模式下的时间缩放。0.5 = 慢动作规划，1 = 完全实时（巡逻位置不会因暂停而失真）。不要填 0：暂停会让残影预览与真实执行结果对不上。")]
        private float _timeScale = 0.5f;

        /// <summary>影子模式生效时的 <c>Time.timeScale</c>。</summary>
        public float TimeScale => _timeScale;

        /// <summary>是否保持实时（不做慢动作），逻辑层据此决定要不要改 timeScale。</summary>
        public bool IsRealtime => Mathf.Approximately(_timeScale, 1f);

        /// <summary>Inspector 编辑时夹取非法值，只修正不弹窗。</summary>
        private void OnValidate()
        {
            _timeScale = Mathf.Clamp(_timeScale, 0.1f, 1f);
        }
    }
}
