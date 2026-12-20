using RTT.Core.Events;
using RTT.Data;
using UnityEngine;

namespace RTT.Presentation.Audio
{
    [DisallowMultipleComponent]
    public sealed class AmbientAudioPlayer : MonoBehaviour
    {
        [SerializeField] private SkillFeedbackConfigSO _config;
        [SerializeField] private AudioClip _clip;

        private AudioSource _source;
        private bool _shadow;
        private bool _ended;
        private EventSubscription<ShadowModeToggledEvent> _mode;
        private EventSubscription<LevelEndedEvent> _end;

        private void Awake()
        {
            if (_clip == null || _config == null)
            {
                enabled = false;
                return;
            }

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 0;
            _source.clip = _clip;
        }

        private void OnEnable()
        {
            if (_source == null || _ended) return;
            _mode = EventBus.Subscribe<ShadowModeToggledEvent>(OnMode);
            _end = EventBus.Subscribe<LevelEndedEvent>(OnEnded);
            _source.volume = 0;
            _source.Play();
        }

        private void OnMode(ShadowModeToggledEvent evt) => _shadow = evt.Enabled;
        private void OnEnded(LevelEndedEvent evt) => _ended = true;

        private void Update()
        {
            if (_source == null || _config == null || !_source.isPlaying) return;
            float step = Time.unscaledDeltaTime / _config.FadeSeconds;
            float volume = _config.Volume * (_shadow ? _config.ShadowVolumeRatio : 1f);
            _source.volume = Mathf.MoveTowards(_source.volume, _ended ? 0f : volume, step * _config.Volume);
            _source.pitch = Mathf.MoveTowards(_source.pitch, _shadow ? _config.ShadowPitch : 1f, step);
            if (_ended && _source.volume <= 0) _source.Stop();
        }

        private void OnDisable()
        {
            _mode.Dispose();
            _end.Dispose();
            if (_source != null) _source.Stop();
        }

        private void OnDestroy()
        {
            _mode.Dispose();
            _end.Dispose();
            if (_source != null) Destroy(_source);
        }
    }
}
