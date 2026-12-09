using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// HUD 的 UGUI 基建：Canvas、圆角面板、文字、按钮，以及运行时生成的圆角 / 圆形贴图。
    /// <para>
    /// 全部在运行时用代码搭建，项目里不需要任何 UI 预制体、字体资产或贴图资产。
    /// 字体取 <c>LegacyRuntime.ttf</c>（2022 起内建 Arial 已移除），与 <see cref="HudGfx"/> 的 TextMesh 保持一致；
    /// 圆角贴图在初始化时按 SDF 光栅化一次，带 1px 抗锯齿，9 宫格拉伸后不会被拉变形。
    /// </para>
    /// <para>
    /// 只被各 HUD 组件的 <c>Awake</c> 调用，不进热路径。静态缓存由
    /// <see cref="ResetOnPlay"/> 在进入 Play 时重置，避免关闭 Domain Reload 后残留已销毁的贴图引用。
    /// </para>
    /// </summary>
    internal static class UiKit
    {
        /// <summary>Canvas 参考分辨率宽度（1920×1080 下 1 UI 单位 = 1 像素）。</summary>
        internal const int ReferenceWidth = 1920;

        /// <summary>Canvas 参考分辨率高度。</summary>
        internal const int ReferenceHeight = 1080;

        private static Font _font;

        /// <summary>UI 统一字体。</summary>
        internal static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _font = null;
        }

        /// <summary>创建一个全屏 Overlay Canvas（含 Scaler 与射线检测）。</summary>
        internal static Canvas CreateCanvas(string canvasName, int sortingOrder)
        {
            var host = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

            var canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        /// <summary>场景里没有 EventSystem 时补一个（只有结算面板的按钮需要，但重复创建会互相抢点击）。</summary>
        internal static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            if (Object.FindObjectOfType<EventSystem>() != null) return;

            // StandaloneInputModule 对应项目的旧版 Input 体系（与 PlayerInput 一致）。
            new GameObject("HudEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        /// <summary>创建空 RectTransform 节点。</summary>
        internal static RectTransform CreateNode(string nodeName, Transform parent)
        {
            var host = new GameObject(nodeName, typeof(RectTransform));
            var rect = host.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>创建带背景图的节点。<paramref name="sliced"/> 为 true 时用 9 宫格拉伸圆角贴图。</summary>
        internal static Image CreateImage(string nodeName, Transform parent, Color color, Sprite sprite, bool sliced)
        {
            RectTransform rect = CreateNode(nodeName, parent);
            rect.gameObject.AddComponent<CanvasRenderer>();

            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sliced && sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;

            return image;
        }

        /// <summary>创建文字。<paramref name="content"/> 可为空，后续随时改写。</summary>
        internal static Text CreateText(
            string nodeName,
            Transform parent,
            string content,
            int fontSize,
            Color color,
            TextAnchor alignment,
            FontStyle style = FontStyle.Normal)
        {
            var host = new GameObject(nodeName, typeof(RectTransform));
            host.transform.SetParent(parent, false);

            var text = host.AddComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.text = content;
            text.supportRichText = true;
            text.raycastTarget = false;

            // HUD 文案长度会随状态变化（如 45.3 秒 → 102.4 秒），溢出模式设为 Overflow 避免文字被裁。
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            return text;
        }

        /// <summary>创建按钮（圆角底板 + 居中文字），返回 Button；底板 Image 可从 <c>targetGraphic</c> 取。</summary>
        internal static Button CreateButton(
            string nodeName,
            Transform parent,
            string label,
            int fontSize,
            Color background,
            Color textColor)
        {
            Image background_ = CreateImage(nodeName, parent, background, UiSprites.Rounded, sliced: true);
            background_.raycastTarget = true;

            var button = background_.gameObject.AddComponent<Button>();
            button.targetGraphic = background_;

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.pressedColor = new Color(0.74f, 0.74f, 0.74f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            Text text = CreateText("Label", background_.transform, label, fontSize, textColor, TextAnchor.MiddleCenter);
            text.raycastTarget = false;
            Stretch(text.rectTransform);

            return button;
        }

        /// <summary>把节点锚定到父级的某个点（anchor 与 pivot 相同），并设置尺寸与位置。</summary>
        internal static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>铺满父级。</summary>
        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

    }
}
