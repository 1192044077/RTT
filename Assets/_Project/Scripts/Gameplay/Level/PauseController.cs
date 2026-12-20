using RTT.Core.Events;
using RTT.Gameplay.Commands;
using RTT.Gameplay.Inputs;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Gameplay.Level
{
    // 输入在 -100 采样。必须在瞄准和影子队列处理 Esc 之前判断本帧归属。
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LevelFlowController))]
    public sealed class PauseController : MonoBehaviour
    {
        private PlayerInput _input;
        private LevelFlowController _flow;
        private bool _paused;
        private bool _resumePending;
        private bool _ended;
        private bool _restarting;
        private float _previousScale;
        private EventSubscription<PauseMenuRequestedEvent> _menu;
        private EventSubscription<LevelEndedEvent> _end;

        private void Awake()
        {
            _flow = GetComponent<LevelFlowController>();
            _input = FindObjectOfType<PlayerInput>();
        }

        private void OnEnable()
        {
            _menu = EventBus.Subscribe<PauseMenuRequestedEvent>(OnMenu);
            _end = EventBus.Subscribe<LevelEndedEvent>(OnEnded);
        }

        private void Update()
        {
            if (_ended || _restarting || _flow == null || _flow.HasEnded || _input == null) return;
            if (_input.RestartPressed)
            {
                Restart();
                return;
            }
            if (_paused)
            {
                if (_input.ResumePressed) _resumePending = true;
                return;
            }
            if (_input.IsLocked) return;
            if (_input.ToggleHelpPressed) EventBus.Publish(new ToggleHelpEvent());
            if (!_input.CancelPressed || SkillTargetingState.IsActive) return;
            var shadow = ShadowModeManager.Instance;
            if (shadow != null && shadow.IsActive) return;

            _previousScale = Time.timeScale;
            _paused = true;
            _input.SetInputLocked(true);
            Time.timeScale = 0f;
            EventBus.Publish(new PauseToggledEvent(true));
        }

        private void OnMenu(PauseMenuRequestedEvent evt)
        {
            if (!_paused || _ended || _restarting || _flow == null || _flow.HasEnded) return;
            switch (evt.Action)
            {
                case PauseMenuAction.Resume:
                    _resumePending = true;
                    break;
                case PauseMenuAction.Restart:
                    Restart();
                    break;
                case PauseMenuAction.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        // 保持输入锁至所有 Update 消费完毕，防止继续按钮的点击穿透到场景。
        private void LateUpdate()
        {
            if (_resumePending && _paused && !_ended) Close(true);
        }

        private void Close(bool resume)
        {
            _resumePending = false;
            if (!_paused) return;
            _paused = false;
            if (resume)
            {
                if (_input != null) _input.SetInputLocked(false);
                Time.timeScale = _previousScale;
            }
            EventBus.Publish(new PauseToggledEvent(false));
        }

        private void Restart()
        {
            _restarting = true;
            Close(false);
            _flow.RestartLevel();
        }

        private void OnEnded(LevelEndedEvent evt)
        {
            _ended = true;
            Close(false);
        }

        private void OnDisable()
        {
            _menu.Dispose();
            _end.Dispose();
            Close(!_ended);
        }

        private void OnDestroy()
        {
            _menu.Dispose();
            _end.Dispose();
            if (_paused && !_ended) Time.timeScale = 1f;
        }
    }
}
