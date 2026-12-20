using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    [DisallowMultipleComponent]
    public sealed class SkillActionVfx : MonoBehaviour
    {
        [SerializeField] private SkillFeedbackConfigSO _config;
        private Transform _crow, _blade;
        private SkillConfigSO _throw;
        private Material _material;
        private Transform _stone;
        private LineRenderer _trail, _knife, _flash, _slash;
        private Vector3 _stoneStart, _landing, _knifeStart, _hit, _cut, _forward;
        private float _stoneTime, _knifeTime, _slashTime;
        private bool _pending, _inFlight, _ended;

        private EventSubscription<CommandStartedEvent> _start;
        private EventSubscription<CommandFinishedEvent> _finish;
        private EventSubscription<SoundEmittedEvent> _sound;
        private EventSubscription<GuardKilledEvent> _kill;
        private EventSubscription<LevelEndedEvent> _end;

        private void Awake()
        {
            var shader = Shader.Find("Sprites/Default");
            if (!_config || !shader)
            {
                enabled = false;
                return;
            }
            foreach (var hero in FindObjectsOfType<HeroUnit>())
            {
                if (hero.Id == HeroId.Blade) _blade = hero.transform;
                if (hero.Id != HeroId.Crow) continue;
                _crow = hero.transform;
                if (hero.Config != null) hero.Config.TryGetSkill(SkillType.ThrowStone, out _throw);
            }

            // 每种特效预建一份，双杀时飞刀与斩击可独立播放。
            _material = new Material(shader);
            _trail = Line("StoneTrail", 14, _config.TrailWidth);
            _knife = Line("KnifeTrail", 2, _config.StrikeWidth);
            _flash = Line("KnifeImpact", 24, _config.StrikeWidth * 0.55f, true);
            _slash = Line("BladeSlash", 24, _config.StrikeWidth);
            var stone = new GameObject("ThrownStone");
            _stone = stone.transform;
            _stone.SetParent(transform, false);
            _stone.localScale = Vector3.one * _config.StoneSize;
            stone.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var renderer = stone.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            stone.SetActive(false);
        }

        private LineRenderer Line(string label, int count, float width, bool loop = false)
        {
            var line = PresentationLines.CreateLine(label, transform, width, _material, count, loop);
            if (!loop) line.startWidth = 0f;
            line.enabled = false;
            return line;
        }

        private void OnEnable()
        {
            _start = EventBus.Subscribe<CommandStartedEvent>(OnStart);
            _finish = EventBus.Subscribe<CommandFinishedEvent>(OnFinish);
            _sound = EventBus.Subscribe<SoundEmittedEvent>(OnSound);
            _kill = EventBus.Subscribe<GuardKilledEvent>(OnKill);
            _end = EventBus.Subscribe<LevelEndedEvent>(OnEnd);
        }

        private void OnStart(CommandStartedEvent evt)
        {
            if (_ended || evt.Hero != HeroId.Crow || evt.Skill != SkillType.ThrowStone || !_crow) return;
            _landing = evt.TargetPosition;
            _pending = true;
            TryLaunch();
        }

        private void TryLaunch()
        {
            if (!_pending || !_crow || !_throw) return;
            Vector3 delta = _landing - _crow.position;
            delta.y = 0;
            if (delta.sqrMagnitude <= _throw.CastRange * _throw.CastRange) Launch();
        }

        private void Launch()
        {
            _pending = false;
            _inFlight = true;
            _stoneStart = _crow.position + Vector3.up * _config.HandHeight;
            _stoneTime = 0;
            _stone.position = _stoneStart;
            _stone.gameObject.SetActive(true);
            _trail.enabled = true;
            DrawStone(0);
        }

        private void OnSound(SoundEmittedEvent evt)
        {
            if (_ended || evt.Type != SoundType.StoneThrow || !_crow) return;
            _landing = evt.Position;
            if (_pending) Launch();
            _inFlight = false;
        }

        private void OnFinish(CommandFinishedEvent evt)
        {
            if (evt.Hero != HeroId.Crow) return;
            _pending = false;
            if (_inFlight && evt.Status != CommandStatus.Succeeded) HideStone();
            _inFlight = false;
        }

        private void HideStone()
        {
            _trail.enabled = false;
            _stone.gameObject.SetActive(false);
        }

        private void OnKill(GuardKilledEvent evt)
        {
            if (_ended) return;
            if (evt.Killer == HeroId.Crow && _crow)
            {
                _knifeStart = _crow.position + Vector3.up * _config.HandHeight;
                _hit = evt.Position;
                _knifeTime = 0;
                _knife.enabled = _flash.enabled = true;
                DrawKnife(0);
            }
            else if (evt.Killer == HeroId.Blade && _blade)
            {
                _cut = evt.Position;
                _forward = Vector3.ProjectOnPlane(_cut - _blade.position, Vector3.up).normalized;
                if (_forward == Vector3.zero) _forward = Vector3.forward;
                _slashTime = 0;
                _slash.enabled = true;
                DrawSlash(0);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_ended || dt <= 0 || !_config) return;
            if (_pending) TryLaunch();
            if (_trail.enabled)
            {
                _stoneTime += dt;
                if (_stoneTime >= _config.StoneSeconds) HideStone();
                else DrawStone(_stoneTime / _config.StoneSeconds);
            }
            if (_knife.enabled)
            {
                _knifeTime += dt;
                if (_knifeTime >= _config.KnifeSeconds) _knife.enabled = _flash.enabled = false;
                else DrawKnife(_knifeTime / _config.KnifeSeconds);
            }
            if (_slash.enabled)
            {
                _slashTime += dt;
                if (_slashTime >= _config.SlashSeconds) _slash.enabled = false;
                else DrawSlash(_slashTime / _config.SlashSeconds);
            }
        }

        private void DrawStone(float t)
        {
            _trail.startColor = new Color(1, 1, 1, 0);
            _trail.endColor = _config.StoneTint;
            for (int i = 0; i < _trail.positionCount; i++)
            {
                float u = Mathf.Lerp(Mathf.Max(0, t - 0.42f), t, i / (float)(_trail.positionCount - 1));
                Vector3 p = Vector3.Lerp(_stoneStart, _landing, u) + Vector3.up * (4 * _config.ArcHeight * u * (1 - u));
                _trail.SetPosition(i, p);
                if (i == _trail.positionCount - 1) _stone.position = p;
            }
        }

        private void DrawKnife(float t)
        {
            Color color = _config.KnifeTint;
            color.a *= 1 - t * t;
            _knife.startColor = new Color(1, 1, 1, 0);
            _knife.endColor = _flash.startColor = _flash.endColor = color;
            _knife.SetPosition(0, Vector3.Lerp(_knifeStart, _hit, t * t));
            _knife.SetPosition(1, _hit);
            PresentationLines.SetCircle(_flash, _hit, _config.FlashRadius * (0.8f + t), _config.HandHeight);
        }

        private void DrawSlash(float t)
        {
            Color color = _config.SlashTint;
            color.a *= 1 - t * t;
            _slash.startColor = new Color(1, 0.6f, 0.2f, 0.4f * color.a);
            _slash.endColor = color;
            Vector3 side = Vector3.Cross(Vector3.up, _forward);
            for (int i = 0; i < _slash.positionCount; i++)
            {
                float u = i / (float)(_slash.positionCount - 1);
                float angle = Mathf.Lerp(-1.9f, 1.05f, u) + t * 1.4f;
                Vector3 offset = _forward * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                _slash.SetPosition(i, _cut + (offset - _forward * 0.2f + Vector3.up * (u - 0.1f)) * _config.SlashRadius);
            }
        }

        private void OnEnd(LevelEndedEvent evt)
        {
            _ended = true;
            Clear();
        }

        private void Clear()
        {
            _pending = _inFlight = false;
            if (!_trail) return;
            HideStone();
            _knife.enabled = _flash.enabled = _slash.enabled = false;
        }

        private void OnDisable()
        {
            _start.Dispose();
            _finish.Dispose();
            _sound.Dispose();
            _kill.Dispose();
            _end.Dispose();
            Clear();
        }

        private void OnDestroy()
        {
            if (_stone) Destroy(_stone.gameObject);
            if (_trail) Destroy(_trail.gameObject);
            if (_knife) Destroy(_knife.gameObject);
            if (_flash) Destroy(_flash.gameObject);
            if (_slash) Destroy(_slash.gameObject);
            if (_material) Destroy(_material);
        }
    }
}
