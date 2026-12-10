using System;
using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 单个音效槽位的配置。一条 cue 可以挂多个 clip，播放时随机取一条并轻微随机音高，
    /// 避免「连杀 5 次听到 5 遍完全一样的音」。
    /// </summary>
    [Serializable]
    public struct AudioCueEntry
    {
        [Tooltip("槽位标识。补全条目时会自动按枚举顺序生成，通常不需要手改。")]
        public AudioCueType Cue;

        [Tooltip("候选音频。留空则该槽位静音（不会报错）。")]
        public AudioClip[] Clips;

        [Range(0f, 1f)]
        [Tooltip("单条基准音量。整体响度由 MasterVolume 再统一收一次。")]
        public float Volume;

        [Range(0.5f, 1.5f)]
        [Tooltip("随机音高下限。0.97 ~ 1.03 是「听不出走音但不会腻」的安全区间。")]
        public float PitchMin;

        [Range(0.5f, 1.5f)]
        [Tooltip("随机音高上限。与下限相等即固定音高。")]
        public float PitchMax;

        [Range(0f, 1f)]
        [Tooltip("0 = 纯 2D（UI/结算），1 = 纯 3D（世界内音效，需单声道才会正确衰减定位）。")]
        public float SpatialBlend;
    }

    /// <summary>
    /// 单个槽位的节流参数：前者防「同一帧连点叠 8 次」，后者防「多守卫同时警戒叠成噪音」。
    /// </summary>
    [Serializable]
    public struct AudioCueThrottle
    {
        public AudioCueType Cue;

        [Min(0f)]
        [Tooltip("同一槽位两次播放的最小间隔，秒。0 表示不限制。")]
        public float MinInterval;

        [Min(1)]
        [Tooltip("同一槽位同时发声的上限。超出时丢弃新请求（不抢占已有声音）。")]
        public int MaxConcurrent;
    }

    /// <summary>
    /// 全部音效的映射表：<see cref="AudioCueType"/> → clip + 音量 + 音高抖动 + 节流。
    /// <para>
    /// 放在 Data 层而不是写死在 <c>AudioEventPlayer</c> 里，是为守住「数值一律进 ScriptableObject」的红线：
    /// 换音效、调音量不需要改代码。默认值表见 <see cref="AudioCueDefaults"/>。
    /// </para>
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/音频配置", fileName = "AudioConfig")]
    public sealed class AudioConfigSO : ScriptableObject
    {
        [SerializeField]
        [Range(0f, 1f)]
        [Tooltip("全局响度。在播放时逐条相乘，不去写 AudioListener.volume（那是全局开关）。")]
        private float _masterVolume = 0.85f;

        [SerializeField]
        [Tooltip("按槽位排列的音效配置。缺失的槽位在播放时静默跳过。")]
        private AudioCueEntry[] _entries = new AudioCueEntry[0];

        [SerializeField]
        [Tooltip("按槽位排列的节流配置。缺失的槽位按「不限制间隔、最多 3 个并发」处理。")]
        private AudioCueThrottle[] _throttles = new AudioCueThrottle[0];

        /// <summary>全局响度，0~1。</summary>
        public float MasterVolume => _masterVolume;

        /// <summary>取槽位配置。线性扫描 12 条，只在发声瞬间调用，无需字典。</summary>
        public bool TryGetEntry(AudioCueType cue, out AudioCueEntry entry)
        {
            if (_entries != null)
            {
                for (int i = 0; i < _entries.Length; i++)
                {
                    if (_entries[i].Cue == cue)
                    {
                        entry = _entries[i];
                        return true;
                    }
                }
            }

            entry = default;
            return false;
        }

        /// <summary>取最小播放间隔（秒）；未配置时返回 0。</summary>
        public float GetMinInterval(AudioCueType cue)
        {
            if (_throttles != null)
            {
                for (int i = 0; i < _throttles.Length; i++)
                {
                    if (_throttles[i].Cue == cue) return _throttles[i].MinInterval;
                }
            }

            return 0f;
        }

        /// <summary>取同时发声上限；未配置时返回 3。</summary>
        public int GetMaxConcurrent(AudioCueType cue)
        {
            if (_throttles != null)
            {
                for (int i = 0; i < _throttles.Length; i++)
                {
                    if (_throttles[i].Cue == cue) return _throttles[i].MaxConcurrent;
                }
            }

            return AudioCueDefaults.ConcurrencyFor(cue);
        }

        /// <summary>
        /// 表为空时（资产刚创建）先在内存里铺一份默认框架，clip 留空由用户拖入。
        /// 不主动落盘——真正的保存由右键菜单「补全缺失的音效条目」负责。
        /// </summary>
        private void OnEnable()
        {
            if (_entries == null || _entries.Length == 0) BuildMissing();
        }

        [ContextMenu("补全缺失的音效条目")]
        private void FillMissingFromContextMenu()
        {
            EnsureCompleteEntries();
        }

        /// <summary>
        /// 补齐缺失的槽位并标记资产为已修改。编辑器菜单
        /// <c>Tools/RTT/音频/1. 创建或补全音频配置</c> 会调它，右键菜单也走这里。
        /// </summary>
        public void EnsureCompleteEntries()
        {
            BuildMissing();

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        /// <summary>该槽位是否已经挂了至少一条可用 clip（自动填充时用来跳过人工配置过的条目）。</summary>
        public bool HasClips(AudioCueType cue)
        {
            if (!TryGetEntry(cue, out AudioCueEntry entry) || entry.Clips == null) return false;

            for (int i = 0; i < entry.Clips.Length; i++)
            {
                if (entry.Clips[i] != null) return true;
            }

            return false;
        }

        /// <summary>整体替换某槽位的 clip 列表（编辑器自动填充用；运行时不调用）。</summary>
        public void SetClips(AudioCueType cue, AudioClip[] clips)
        {
            if (_entries == null) BuildMissing();

            for (int i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].Cue != cue) continue;

                // 数组元素是结构体，这里是对元素的直接写入，会回写到数组里。
                _entries[i].Clips = clips;

#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(this);
#endif
                return;
            }
        }

        /// <summary>补齐所有缺失的 cue；已有条目原样保留，不会覆盖已拖好的 clip。</summary>
        private void BuildMissing()
        {
            var entries = new AudioCueEntry[AudioCueTypes.Count];
            var throttles = new AudioCueThrottle[AudioCueTypes.Count];
            var present = new bool[AudioCueTypes.Count];

            if (_entries != null)
            {
                for (int i = 0; i < _entries.Length; i++)
                {
                    int index = (int)_entries[i].Cue;
                    if (index < 0 || index >= entries.Length || present[index]) continue;
                    entries[index] = _entries[i];
                    present[index] = true;
                }
            }

            if (_throttles != null)
            {
                for (int i = 0; i < _throttles.Length; i++)
                {
                    int index = (int)_throttles[i].Cue;
                    if (index >= 0 && index < throttles.Length) throttles[index] = _throttles[i];
                }
            }

            for (int i = 0; i < entries.Length; i++)
            {
                var cue = (AudioCueType)i;

                if (!present[i])
                {
                    entries[i] = new AudioCueEntry
                    {
                        Cue = cue,
                        Clips = new AudioClip[0],
                        Volume = AudioCueDefaults.VolumeFor(cue),
                        PitchMin = AudioCueDefaults.PitchMin,
                        PitchMax = AudioCueDefaults.PitchMax,
                        SpatialBlend = AudioCueDefaults.IsWorldCue(cue) ? 1f : 0f,
                    };
                }

                if (throttles[i].MaxConcurrent < 1)
                {
                    throttles[i] = new AudioCueThrottle
                    {
                        Cue = cue,
                        MinInterval = AudioCueDefaults.IntervalFor(cue),
                        MaxConcurrent = AudioCueDefaults.ConcurrencyFor(cue),
                    };
                }
            }

            _entries = entries;
            _throttles = throttles;
        }
    }
}
