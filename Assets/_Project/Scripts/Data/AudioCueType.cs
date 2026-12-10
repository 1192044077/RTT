using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 表现层音效槽位。与 <see cref="RTT.Core.SoundType"/> 刻意分开：
    /// 后者是"哪种声音会被守卫听见"（玩法判定），这里是"要播哪条音频"（听感）。
    /// 两者并非一一对应——例如一次暗杀在玩法上不产生声音，但表现层必须给反馈。
    /// <para>
    /// 新增槽位时同步改 <see cref="AudioCueTypes.Count"/>，池化数组按它分配。
    /// </para>
    /// </summary>
    public enum AudioCueType : byte
    {
        [InspectorName("暗杀")] Assassinate = 0,
        [InspectorName("飞刀命中")] RangedKill = 1,
        [InspectorName("飞刀出手")] KnifeThrow = 2,
        [InspectorName("石子落地")] StoneImpact = 3,
        [InspectorName("守卫起疑")] GuardSuspicious = 4,
        [InspectorName("守卫警戒")] GuardAlert = 5,
        [InspectorName("影子开启")] ShadowOn = 6,
        [InspectorName("同步执行")] ShadowExecute = 7,
        [InspectorName("影子关闭")] ShadowOff = 8,
        [InspectorName("英雄阵亡")] HeroKilled = 9,
        [InspectorName("胜利结算")] Victory = 10,
        [InspectorName("失败结算")] Defeat = 11,

        // 新槽位一律追加到末尾：枚举值已写进已有 AudioConfig.asset 的序列化数据，
        // 插在中间会让旧资产的「胜利 / 失败」被读成别的槽位。
        [InspectorName("英雄受伤")] HeroHurt = 12,
    }

    /// <summary><see cref="AudioCueType"/> 的元信息（枚举自身无法声明常量，故单独放一个静态类）。</summary>
    public static class AudioCueTypes
    {
        /// <summary>槽位总数，同时是各类按 cue 索引的数组长度。</summary>
        public const int Count = 13;
    }
}
