using RTT.Core.Events;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    [DisallowMultipleComponent]
    public sealed class PauseMenuPanel : MonoBehaviour
    {
        private static readonly Color Accent = new Color32(108, 228, 222, 255);
        private static readonly Color Ink = new Color32(13, 24, 34, 255);
        private static readonly Color Paper = new Color32(230, 239, 246, 255);
        private static readonly Color Secondary = new Color32(42, 57, 73, 255);
        private Canvas _canvas;
        private RectTransform _card;
        private CanvasGroup _group;
        private EventSubscription<PauseToggledEvent> _pause;

        private void Awake()
        {
            UiKit.EnsureEventSystem();
            _canvas = UiKit.CreateCanvas("PauseMenu", 45);
            _canvas.enabled = false;
            _group = _canvas.gameObject.AddComponent<CanvasGroup>();
            var shade = UiKit.CreateImage("Shade", _canvas.transform, new Color32(4, 9, 18, 182), null, false);
            shade.raycastTarget = true;
            UiKit.Stretch(shade.rectTransform);
            _card = UiKit.CreateImage("Card", _canvas.transform, new Color32(16, 25, 38, 250),
                UiSprites.Rounded, true).rectTransform;
            _card.sizeDelta = new Vector2(1000, 632);
            Label("Title", "游戏暂停", -438, 239, 46, Paper, 440);
            Label("Escape", "ESC   /   继续游戏", 236, 239, 23, Accent, 220);
            Rule(179);
            Label("Units", "角色与行动", -438, 132, 26, Accent, 360);
            Label("Camera", "镜头与战术", 28, 132, 26, Accent, 360);
            Row(0, "1 / 2 · Tab", "切换角色", "WASD", "移动镜头");
            Row(1, "右键 / 双击", "移动 / 冲刺", "滚轮 / 中键拖动", "缩放 / 旋转");
            Row(2, "C", "蹲伏 / 站立", "双击 1 / 2", "镜头回到角色");
            Row(3, "Q / E", "瞄准技能", "Shift", "切换影子模式");
            Row(4, "左键 / 右键", "确认 / 取消瞄准", "Enter", "同步执行");
            Row(5, "Esc", "取消瞄准 / 待命", "H / R", "操作提示 / 重开");
            Rule(-159);
            ActionButton("Resume", "继续游戏", -298, PauseMenuAction.Resume, Accent, Ink);
            ActionButton("Restart", "重新开始", 0, PauseMenuAction.Restart, Secondary, Paper);
            ActionButton("Quit", "退出游戏", 298, PauseMenuAction.Quit, Secondary, new Color32(255, 166, 158, 255));
        }

        private void Row(int index, string key, string action, string otherKey, string otherAction)
        {
            float y = 82 - index * 41;
            var muted = new Color32(176, 193, 211, 255);
            Label("Key", key, -438, y, 22, Paper, 172);
            Label("Action", action, -252, y, 22, muted, 240);
            Label("Key", otherKey, 28, y, 22, Paper, 174);
            Label("Action", otherAction, 220, y, 22, muted, 232);
        }

        private void Label(string name, string value, float x, float y, int size, Color tint, float width)
        {
            var label = UiKit.CreateText(name, _card, value, size, tint, TextAnchor.MiddleLeft,
                size > 24 ? FontStyle.Bold : FontStyle.Normal);
            label.rectTransform.sizeDelta = new Vector2(width, size + 16);
            label.rectTransform.anchoredPosition = new Vector2(x + width / 2, y);
        }

        private void Rule(float y)
        {
            var line = UiKit.CreateImage("Divider", _card, Secondary, null, false);
            line.rectTransform.sizeDelta = new Vector2(876, 2);
            line.rectTransform.anchoredPosition = new Vector2(0, y);
        }

        private void ActionButton(string name, string label, float x, PauseMenuAction action, Color bg, Color fg)
        {
            Button button = UiKit.CreateButton(name, _card, label, 28, bg, fg);
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(278, 78);
            rect.anchoredPosition = new Vector2(x, -231);
            button.onClick.AddListener(() => EventBus.Publish(new PauseMenuRequestedEvent(action)));
        }

        private void OnEnable() => _pause = EventBus.Subscribe<PauseToggledEvent>(OnPause);

        private void OnPause(PauseToggledEvent evt)
        {
            _canvas.enabled = evt.IsPaused;
            HudTween.Kill(_group);
            HudTween.Kill(_card);
            if (!evt.IsPaused) return;
            _group.alpha = 0;
            HudTween.Fade(_group, 1f, HudTween.FadeDuration);
            HudTween.Pop(_card, 0.94f, HudTween.PopDuration);
        }

        private void OnDisable()
        {
            _pause.Dispose();
            HudTween.Kill(_group);
            HudTween.Kill(_card);
            if (_canvas != null) _canvas.enabled = false;
        }

        private void OnDestroy()
        {
            OnDisable();
            if (_canvas != null) Destroy(_canvas.gameObject);
        }
    }
}
