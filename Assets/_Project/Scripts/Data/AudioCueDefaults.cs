namespace RTT.Data
{
    /// <summary>
    /// <see cref="AudioConfigSO"/> 的默认值表：新建资产时按槽位铺初值，用户只需拖 clip。
    /// 单独抽出来是为了让 SO 本体保持在 250 行以内，同时把「音效设计的默认口味」集中在一处。
    /// </summary>
    internal static class AudioCueDefaults
    {
        public const float Volume = 0.75f;
        public const float PitchMin = 0.97f;
        public const float PitchMax = 1.03f;

        /// <summary>世界内音效：需要 3D 定位与距离衰减。</summary>
        public static bool IsWorldCue(AudioCueType cue)
        {
            switch (cue)
            {
                case AudioCueType.Assassinate:
                case AudioCueType.RangedKill:
                case AudioCueType.KnifeThrow:
                case AudioCueType.StoneImpact:
                case AudioCueType.GuardSuspicious:
                case AudioCueType.GuardAlert:
                case AudioCueType.HeroKilled:
                case AudioCueType.HeroHurt:
                    return true;
                default:
                    return false;
            }
        }

        public static float VolumeFor(AudioCueType cue)
        {
            switch (cue)
            {
                case AudioCueType.Assassinate: return 0.8f;
                case AudioCueType.RangedKill: return 0.75f;
                // 出手音刻意压低：它和命中音只隔 0.1~0.3 秒，响了会糊成一团。
                case AudioCueType.KnifeThrow: return 0.35f;
                case AudioCueType.StoneImpact: return 0.7f;
                case AudioCueType.GuardSuspicious: return 0.55f;
                case AudioCueType.GuardAlert: return 0.7f;
                case AudioCueType.ShadowOn: return 0.55f;
                case AudioCueType.ShadowExecute: return 0.8f;
                case AudioCueType.ShadowOff: return 0.4f;
                case AudioCueType.HeroKilled: return 0.85f;
                case AudioCueType.HeroHurt: return 0.8f;
                case AudioCueType.Victory: return 0.7f;
                case AudioCueType.Defeat: return 0.7f;
                default: return Volume;
            }
        }

        public static float IntervalFor(AudioCueType cue)
        {
            switch (cue)
            {
                // 双杀同帧会连发两次，60ms 的窗口足够让"两声"听起来干脆而不是一坨。
                case AudioCueType.Assassinate: return 0.06f;
                case AudioCueType.RangedKill: return 0.06f;
                case AudioCueType.KnifeThrow: return 0.06f;
                case AudioCueType.StoneImpact: return 0.06f;
                case AudioCueType.GuardSuspicious: return 0.25f;
                // 警戒音最容易叠成噪音：800ms 内只允许一次。
                case AudioCueType.GuardAlert: return 0.8f;
                case AudioCueType.ShadowOn: return 0.1f;
                case AudioCueType.ShadowExecute: return 0.1f;
                case AudioCueType.ShadowOff: return 0.05f;
                case AudioCueType.HeroKilled: return 0.1f;
                // 受伤有 0.8s 无敌帧兜底，350ms 的窗口只用来防同一帧的重复上报。
                case AudioCueType.HeroHurt: return 0.35f;
                case AudioCueType.Victory: return 0.5f;
                case AudioCueType.Defeat: return 0.5f;
                default: return 0f;
            }
        }

        /// <summary>并发上限：世界音允许 3 个同时响，UI 类只允许 1 个。</summary>
        public static int ConcurrencyFor(AudioCueType cue)
        {
            return IsWorldCue(cue) ? 3 : 1;
        }
    }
}
