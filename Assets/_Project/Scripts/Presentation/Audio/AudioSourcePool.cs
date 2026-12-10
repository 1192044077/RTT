using UnityEngine;

namespace RTT.Presentation.Audio
{
    /// <summary>
    /// 固定容量的 <see cref="AudioSource"/> 池。
    /// <para>
    /// 所有声源在构造时一次性建好并挂在宿主节点下，运行期只有 Play 和参数赋值，
    /// 不创建、不销毁 GameObject，也不重新分配材质/混音器，因此不产生 GC。
    /// </para>
    /// <para>
    /// 没有空闲声源时抢占"最早结束"的那个（而不是最早开始），这样听感上损失最小：
    /// 快放完的短促音被截断几乎听不出来，刚开响的长音被切掉则会显得很假。
    /// </para>
    /// </summary>
    public sealed class AudioSourcePool
    {
        private readonly AudioSource[] _sources;
        private readonly byte[] _cueOf;
        private readonly float[] _endAt;

        /// <summary>建池。宿主节点下会多出 capacity 个子物体（仅启动时一次）。</summary>
        public AudioSourcePool(Transform parent, int capacity)
        {
            if (capacity < 1) capacity = 1;

            _sources = new AudioSource[capacity];
            _cueOf = new byte[capacity];
            _endAt = new float[capacity];

            for (int i = 0; i < capacity; i++)
            {
                var child = new GameObject($"AudioVoice_{i:D2}");
                // worldPositionStays = false：声源坐标由播放时按世界坐标写入，不继承宿主缩放的偏移。
                child.transform.SetParent(parent, false);

                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 3f;
                source.maxDistance = 28f;
                // 俯视 RTS 里没有声源移动，多普勒只会把音高拖坏。
                source.dopplerLevel = 0f;
                // 旁通混响区：SFX 混响一多就不"脆"，和一次性反馈的设计目标冲突。
                source.bypassReverbZones = true;

                _sources[i] = source;
                _endAt[i] = -1f;
            }
        }

        /// <summary>指定槽位当前正在响的声源数量，用于并发上限判定。</summary>
        public int CountActive(byte cue)
        {
            float now = Time.unscaledTime;
            int count = 0;

            for (int i = 0; i < _sources.Length; i++)
            {
                if (_endAt[i] > now && _cueOf[i] == cue) count++;
            }

            return count;
        }

        /// <summary>
        /// 播放一条音效。返回 false 表示池为空（理论上不会发生，除非 capacity 为 0）。
        /// </summary>
        /// <param name="cue">槽位标识，仅用于并发统计。</param>
        /// <param name="clip">要播放的音频，必须非空。</param>
        /// <param name="volume">最终音量（调用方已乘过 master volume）。</param>
        /// <param name="pitch">最终音高。</param>
        /// <param name="position">世界坐标；2D 音效忽略该值。</param>
        /// <param name="spatialBlend">0 = 2D，1 = 3D。</param>
        public bool TryPlay(
            byte cue,
            AudioClip clip,
            float volume,
            float pitch,
            Vector3 position,
            float spatialBlend)
        {
            if (clip == null) return false;

            int index = FindFreeVoice();
            if (index < 0) index = FindEndingSoonest();
            if (index < 0) return false;

            AudioSource source = _sources[index];
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = spatialBlend;
            source.Play();

            _cueOf[index] = cue;
            // 用 unscaledTime 记账：影子模式把 timeScale 压到 0.35 时，
            // 声源本身仍按真实时间播完，用缩放时间会把声源误判成"永远在响"。
            _endAt[index] = Time.unscaledTime + clip.length / Mathf.Max(0.01f, pitch);
            return true;
        }

        private int FindFreeVoice()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_endAt[i] <= now) return i;
            }

            return -1;
        }

        private int FindEndingSoonest()
        {
            int best = -1;
            float smallest = float.MaxValue;

            for (int i = 0; i < _sources.Length; i++)
            {
                if (_endAt[i] >= smallest) continue;
                smallest = _endAt[i];
                best = i;
            }

            return best;
        }
    }
}
