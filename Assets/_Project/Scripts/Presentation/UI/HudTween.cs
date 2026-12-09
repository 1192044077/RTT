using DG.Tweening;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// HUD 动画的统一入口：把 DOTween 的"忽略时间缩放"与常用缓动固化成几个调用点。
    /// <para>
    /// 为什么每条补间都强制 <c>SetUpdate(true)</c>：关卡结算时逻辑层会把 <c>Time.timeScale</c> 置 0 冻结世界，
    /// 而结算弹窗恰恰是在那一刻才开始播的。用缩放时间的补间会在 timeScale = 0 时原地不动（时间增量为 0），
    /// 表现为"点了结算但面板永远不出现"——这是接入 DOTween 时最容易踩的一个坑。
    /// </para>
    /// <para>
    /// 补间目标一律是 <see cref="CanvasGroup"/> / <see cref="RectTransform"/> 这类"自己的 UI 对象"，
    /// 不碰逻辑层状态；销毁时由各组件调 <see cref="Kill"/> 收尾，避免场景重载后残留补间去写已销毁对象。
    /// </para>
    /// </summary>
    internal static class HudTween
    {
        /// <summary>UI 淡入淡出的默认时长（秒，真实时间）。</summary>
        internal const float FadeDuration = 0.22f;

        /// <summary>弹窗缩放弹入的默认时长（秒，真实时间）。</summary>
        internal const float PopDuration = 0.34f;

        /// <summary>
        /// 显式开启 DOTween 安全模式，不依赖 `Assets/Resources/DOTweenSettings.asset`。
        /// <para>
        /// 为什么必须显式调：没有 Settings 资产时 DOTween 走的是内部默认值，一旦默认值被改成非安全模式，
        /// "快速重试"重载场景时残留的那一帧补间仍会去写已销毁的 CanvasGroup，直接抛空引用。
        /// 这里在进场景前定死 safeMode，Setup 面板装不装都不影响结算流程。
        /// </para>
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureSafeMode()
        {
            DOTween.Init(useSafeMode: true);
        }

        /// <summary>把 <see cref="CanvasGroup.alpha"/> 缓动到目标值。</summary>
        internal static Tweener Fade(CanvasGroup group, float to, float duration)
        {
            if (group == null) return null;

            // 先杀掉同目标上的旧补间：连续两次结算 / 快速重试时不会出现两个补间抢同一个 alpha。
            DOTween.Kill(group);

            return DOTween
                .To(() => group.alpha, value => group.alpha = value, to, duration)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true);
        }

        /// <summary>面板从 <paramref name="fromScale"/> 弹到 1（OutBack 带轻微过冲，是结算弹窗的常见手感）。</summary>
        internal static Tweener Pop(RectTransform rect, float fromScale, float duration)
        {
            if (rect == null) return null;

            DOTween.Kill(rect);
            rect.localScale = Vector3.one * fromScale;

            return DOTween
                .To(() => rect.localScale, value => rect.localScale = value, Vector3.one, duration)
                .SetEase(Ease.OutBack, 1.35f)
                .SetUpdate(true);
        }

        /// <summary>把一组目标的 alpha 从 0 淡到目标值（用于弹窗内的统计行逐条浮现）。</summary>
        internal static Tweener FadeAfter(CanvasGroup group, float to, float duration, float delay)
        {
            if (group == null) return null;

            DOTween.Kill(group);
            group.alpha = 0f;

            return DOTween
                .To(() => group.alpha, value => group.alpha = value, to, duration)
                .SetEase(Ease.OutCubic)
                .SetDelay(delay)
                .SetUpdate(true);
        }

        /// <summary>终止某个 UI 对象上的全部补间（OnDestroy 收尾用）。</summary>
        internal static void Kill(Object target)
        {
            if (target != null) DOTween.Kill(target);
        }
    }
}
