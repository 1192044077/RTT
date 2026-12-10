using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using UnityEngine;

namespace RTT.Presentation.Audio
{
    /// <summary>
    /// 音效总线：把逻辑层的事件翻译成「播哪条音、在哪播」。
    /// <para>
    /// 只订阅、不反向调用任何玩法代码；位置全部来自事件字段或 <see cref="AudioAnchorCache"/>（开场建一次）。
    /// </para>
    /// <para>
    /// 命名刻意避开 <see cref="AudioListener"/>：那是引擎组件，同名会让人以为是 MonoBehaviour 回调接口。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioEventPlayer : MonoBehaviour
    {
        [Header("配置")]
        [SerializeField]
        [Tooltip("音效映射表，必填。缺失的槽位静默跳过。")]
        private AudioConfigSO _config;

        [Header("音源池")]
        [SerializeField]
        [Min(4)]
        [Tooltip("同时发声上限。16 足够覆盖双杀 + 石子 + 多人警戒，再多只会互相掩盖。")]
        private int _voiceCapacity = 16;

        // 运行期状态：按 cue 索引，全部预分配。
        private AudioSourcePool _pool;
        private readonly AudioAnchorCache _anchors = new AudioAnchorCache();
        private float[] _lastPlayedAt;
        private float[] _minInterval;
        private int[] _maxConcurrent;

        // 同帧下发计数：同步执行与「手动取消/强制退出」都只广播 ShadowModeToggledEvent(false)，
        // 靠「退出这一帧有没有指令真正下发」来区分，避免为此新增 Core 事件。
        private int _issueFrame = -1;
        private int _issueCount;

        private EventSubscription<GuardKilledEvent> _guardKilledSub;
        private EventSubscription<HeroKilledEvent> _heroKilledSub;
        private EventSubscription<HeroDamagedEvent> _heroDamagedSub;
        private EventSubscription<SoundEmittedEvent> _soundSub;
        private EventSubscription<GuardStateChangedEvent> _guardStateSub;
        private EventSubscription<CommandStartedEvent> _commandStartedSub;
        private EventSubscription<ShadowModeToggledEvent> _shadowToggledSub;
        private EventSubscription<LevelEndedEvent> _levelEndedSub;

        private void Awake()
        {
            if (_config == null)
            {
                Debug.LogError("[AudioEventPlayer] 未指定 AudioConfigSO，音效已禁用。", this);
                enabled = false;
                return;
            }

            _pool = new AudioSourcePool(transform, _voiceCapacity);

            _lastPlayedAt = new float[AudioCueTypes.Count];
            _minInterval = new float[AudioCueTypes.Count];
            _maxConcurrent = new int[AudioCueTypes.Count];

            for (int i = 0; i < AudioCueTypes.Count; i++)
            {
                var cue = (AudioCueType)i;
                // 负数初值保证「第一条必然放行」，省掉 firstPlay 分支。
                _lastPlayedAt[i] = -1000f;
                _minInterval[i] = _config.GetMinInterval(cue);
                _maxConcurrent[i] = _config.GetMaxConcurrent(cue);
            }

            _anchors.Build();
        }

        private void OnEnable()
        {
            _guardKilledSub = EventBus.Subscribe<GuardKilledEvent>(OnGuardKilled);
            _heroKilledSub = EventBus.Subscribe<HeroKilledEvent>(OnHeroKilled);
            _heroDamagedSub = EventBus.Subscribe<HeroDamagedEvent>(OnHeroDamaged);
            _soundSub = EventBus.Subscribe<SoundEmittedEvent>(OnSoundEmitted);
            _guardStateSub = EventBus.Subscribe<GuardStateChangedEvent>(OnGuardStateChanged);
            _commandStartedSub = EventBus.Subscribe<CommandStartedEvent>(OnCommandStarted);
            _shadowToggledSub = EventBus.Subscribe<ShadowModeToggledEvent>(OnShadowModeToggled);
            _levelEndedSub = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable()
        {
            _guardKilledSub.Dispose();
            _heroKilledSub.Dispose();
            _heroDamagedSub.Dispose();
            _soundSub.Dispose();
            _guardStateSub.Dispose();
            _commandStartedSub.Dispose();
            _shadowToggledSub.Dispose();
            _levelEndedSub.Dispose();
        }

        // ---------------------------------------------------------------- 事件处理

        /// <summary>击杀：刃 = 暗杀闷响，鸦 = 飞刀金属脆响。位置直接用事件坐标。</summary>
        private void OnGuardKilled(GuardKilledEvent evt)
        {
            AudioCueType cue = evt.Killer == HeroId.Crow
                ? AudioCueType.RangedKill
                : AudioCueType.Assassinate;

            TryPlay(cue, evt.Position);
        }

        private void OnHeroKilled(HeroKilledEvent evt)
        {
            TryPlay(AudioCueType.HeroKilled, evt.Position);
        }

        /// <summary>受伤：只在掉血时响；生命值归零的那一枪会同时补一条阵亡音（两条 cue 不互斥）。</summary>
        private void OnHeroDamaged(HeroDamagedEvent evt)
        {
            TryPlay(AudioCueType.HeroHurt, evt.Position);
        }

        /// <summary>
        /// 只有石子走一次性音效：脚步是持续音（该由循环声源处理），
        /// 枪声当前玩法里没有对应开火，忽略不影响判定。
        /// </summary>
        private void OnSoundEmitted(SoundEmittedEvent evt)
        {
            if (evt.Type != SoundType.StoneThrow) return;
            TryPlay(AudioCueType.StoneImpact, evt.Position);
        }

        private void OnGuardStateChanged(GuardStateChangedEvent evt)
        {
            if (evt.Current == evt.Previous) return;

            if (evt.Current == GuardStateType.Suspicious)
            {
                TryPlay(AudioCueType.GuardSuspicious, _anchors.GuardPosition(evt.GuardId, transform.position));
            }
            else if (evt.Current == GuardStateType.Alert)
            {
                TryPlay(AudioCueType.GuardAlert, _anchors.GuardPosition(evt.GuardId, transform.position));
            }
        }

        /// <summary>飞刀出手音在「指令开始执行」瞬间给，让点击有立刻的听觉回应。</summary>
        private void OnCommandStarted(CommandStartedEvent evt)
        {
            if (_issueFrame != Time.frameCount)
            {
                _issueFrame = Time.frameCount;
                _issueCount = 0;
            }

            _issueCount++;

            if (evt.Skill != SkillType.RangedKill) return;
            TryPlay(AudioCueType.KnifeThrow, _anchors.HeroPosition(evt.Hero, transform.position));
        }

        private void OnShadowModeToggled(ShadowModeToggledEvent evt)
        {
            if (evt.Enabled)
            {
                TryPlay(AudioCueType.ShadowOn, transform.position);
                return;
            }

            // 同一帧内有指令下发 = 一键同步执行；没有 = 玩家手动取消或被强制退出。
            bool executed = _issueFrame == Time.frameCount && _issueCount > 0;
            TryPlay(executed ? AudioCueType.ShadowExecute : AudioCueType.ShadowOff, transform.position);
        }

        private void OnLevelEnded(LevelEndedEvent evt)
        {
            if (evt.Result == LevelResultType.Victory)
            {
                TryPlay(AudioCueType.Victory, transform.position);
            }
            else if (evt.Result == LevelResultType.Defeat)
            {
                TryPlay(AudioCueType.Defeat, transform.position);
            }
        }

        // ---------------------------------------------------------------- 播放

        private void TryPlay(AudioCueType cue, Vector3 position)
        {
            if (!_config.TryGetEntry(cue, out AudioCueEntry entry))
            {
                Debug.LogWarning($"[AudioEventPlayer] AudioConfig 缺少槽位 {cue}，已跳过。", this);
                return;
            }

            if (entry.Clips == null || entry.Clips.Length == 0) return;

            int index = (int)cue;
            float now = Time.unscaledTime;

            if (now - _lastPlayedAt[index] < _minInterval[index]) return;
            if (_pool.CountActive((byte)cue) >= _maxConcurrent[index]) return;

            AudioClip clip = entry.Clips[UnityEngine.Random.Range(0, entry.Clips.Length)];
            if (clip == null) return;

            float pitch = entry.PitchMax > entry.PitchMin
                ? UnityEngine.Random.Range(entry.PitchMin, entry.PitchMax)
                : entry.PitchMin;

            // master volume 在这里乘掉，不去改 AudioListener.volume——那是全局开关，
            // 一旦被这里写过，其它系统的音量就无法独立调整了。
            if (!_pool.TryPlay(
                    (byte)cue,
                    clip,
                    entry.Volume * _config.MasterVolume,
                    pitch,
                    position,
                    entry.SpatialBlend))
            {
                return;
            }

            _lastPlayedAt[index] = now;
        }
    }
}
