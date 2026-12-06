using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 守卫感知与战斗参数。纯数据资产，运行时只读。
    /// <para>
    /// 视野锥形状、警戒值涨落速率、草丛贴身发现距离、听觉防穿墙倍率与开火前摇全部收口在此，
    /// 后续调参只改资产、不改任何 AI 代码。
    /// </para>
    /// <para>
    /// 只存玩法数值，不存运行时状态：当前警戒值、当前锁定目标等由感知组件持有。
    /// 警戒值量程 0–100 属于规格固定规则，定义在 Core 的 <c>GuardAwareness</c>，这里不重复配置。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Guard Perception Config", fileName = "GuardPerceptionConfig")]
    public sealed class GuardPerceptionConfigSO : ScriptableObject
    {
        [Header("视野锥")]
        [SerializeField]
        [Range(1f, 179f)]
        [Tooltip("视野全角，度。规格默认 70°；单侧角 = 全角 / 2。")]
        private float _fieldAngle = 70f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("实线区距离，米。区内无论站立还是蹲伏都会被看到；射线裁剪也以此构建近端填充。")]
        private float _solidRange = 7f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("虚线区距离，米。区内只有站立会被看到，蹲伏不可见；必须 ≥ 实线区距离。")]
        private float _dashedRange = 14f;

        [SerializeField]
        [Min(2)]
        [Tooltip("扇形内射线采样数量（含两侧边界）。70° 视野按每 2° 一条约为 36 条；数量越多裁剪越贴合，成本也越高。")]
        private int _raySampleCount = 36;

        [Header("警戒值（0–100，满值即 Alert）")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("警戒值基础增长速率，点/秒。实际增速按距离在实线 / 虚线区间内插值放大：贴脸最快，虚线边缘最慢。")]
        private float _awarenessGainPerSecond = 60f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("警戒值衰减速率，点/秒。目标不可见时按此速率回落至 0。")]
        private float _awarenessDecayPerSecond = 20f;

        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("虚线边缘处的增速倍率。实际增速按 距离/虚线距离 从 1 线性衰减到该值，实现「越近涨越快」；设为 1 则全文匀速。")]
        private float _awarenessFarGainMultiplier = 0.35f;

        [Header("草丛掩护")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("目标处于草丛隐身状态时的贴身发现距离，米。近于此距离时草丛不再提供掩护。默认 1.5m。")]
        private float _bushPointBlankRange = 1.5f;

        [Header("听觉")]
        [SerializeField]
        [Min(1f)]
        [Tooltip("防穿墙校验的路径长度倍率。守卫到声源的 NavMesh 路径长度超过「传播半径 × 该倍率」时视为被墙体隔绝。规格固定为 1.3，禁止小于 1（那等于关闭校验）。")]
        private float _hearingPathLengthMultiplier = 1.3f;

        [Header("战斗")]
        [SerializeField]
        [Range(0.1f, 2f)]
        [Tooltip("进入 Alert 后、开火前的瞄准前摇，秒。设计目标区间 0.5–0.8s：足够玩家看到红感叹号并做出反应，又不至于拖沓。")]
        private float _aimWindupSeconds = 0.65f;

        public float FieldAngleDegrees => _fieldAngle;

        /// <summary>单侧视野角，度。扇形判定与射线采样都使用半角。</summary>
        public float HalfFieldAngleDegrees => _fieldAngle * 0.5f;

        public float SolidRange => _solidRange;
        public float DashedRange => _dashedRange;
        public int RaySampleCount => _raySampleCount;
        public float AwarenessGainPerSecond => _awarenessGainPerSecond;
        public float AwarenessDecayPerSecond => _awarenessDecayPerSecond;

        /// <summary>虚线边缘处的增速倍率（0–1），用于实现"越近涨越快"。</summary>
        public float AwarenessFarGainMultiplier => _awarenessFarGainMultiplier;
        public float BushPointBlankRange => _bushPointBlankRange;
        public float HearingPathLengthMultiplier => _hearingPathLengthMultiplier;
        public float AimWindupSeconds => _aimWindupSeconds;

        /// <summary>Inspector 编辑时夹取非法组合，只修正不弹窗，避免打断调参节奏。</summary>
        private void OnValidate()
        {
            _fieldAngle = Mathf.Clamp(_fieldAngle, 1f, 179f);

            _solidRange = Mathf.Max(0f, _solidRange);
            _dashedRange = Mathf.Max(_solidRange, _dashedRange);
            _raySampleCount = Mathf.Max(2, _raySampleCount);

            _awarenessGainPerSecond = Mathf.Max(0f, _awarenessGainPerSecond);
            _awarenessDecayPerSecond = Mathf.Max(0f, _awarenessDecayPerSecond);
            _awarenessFarGainMultiplier = Mathf.Clamp01(_awarenessFarGainMultiplier);

            // 贴身发现距离超过实线区就没有意义了：那种情况下目标本来就会被一眼看到。
            _bushPointBlankRange = Mathf.Clamp(_bushPointBlankRange, 0f, _solidRange);

            _hearingPathLengthMultiplier = Mathf.Max(1f, _hearingPathLengthMultiplier);
            _aimWindupSeconds = Mathf.Clamp(_aimWindupSeconds, 0.1f, 2f);
        }
    }
}
