using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// 卡片右上角的生命值心形（Phase 4：每个英雄 2 点血）。
    /// <para>
    /// 从 <see cref="HeroCardView"/> 里抽出来的原因有二：卡片本体已经接近 250 行红线；
    /// 生命值显示将来可能换成血条或心形，独立成类后替换时不用动卡片布局。
    /// </para>
    /// </summary>
    internal sealed class HeroHealthPips
    {
        private const float PipSize = 18f;
        private const float PipGap = 4f;
        private const float CornerInset = 16f;

        // 满血红、失去转暗灰：同为心形贴图，只换颜色，因此看起来是「同一颗心的熄灭」而不是换了图标。
        private static readonly Color PipFull = new Color(0.95f, 0.32f, 0.30f, 1f);
        private static readonly Color PipEmpty = new Color(0.22f, 0.20f, 0.22f, 0.85f);

        private readonly Image[] _pips;

        internal HeroHealthPips(Transform parent, int maxHealth)
        {
            int count = Mathf.Max(1, maxHealth);
            _pips = new Image[count];

            float rowWidth = count * PipSize + (count - 1) * PipGap;
            RectTransform row = UiKit.CreateNode("Health", parent);
            UiKit.Place(
                row,
                new Vector2(1f, 1f),
                new Vector2(-CornerInset, -CornerInset - 6f),
                new Vector2(rowWidth, PipSize));

            for (int i = 0; i < count; i++)
            {
                Image pip = UiKit.CreateImage($"Pip_{i}", row, PipFull, UiSprites.Heart, sliced: false);
                UiKit.Place(
                    pip.rectTransform,
                    new Vector2(0f, 1f),
                    new Vector2(i * (PipSize + PipGap), 0f),
                    new Vector2(PipSize, PipSize));
                _pips[i] = pip;
            }

            SetHealth(count, count);
        }

        /// <summary>前 current 个点保持红色，其余转暗灰；超出 max 的点直接隐藏（换英雄配置时用）。</summary>
        internal void SetHealth(int current, int max)
        {
            for (int i = 0; i < _pips.Length; i++)
            {
                Image pip = _pips[i];
                if (pip == null) continue;

                pip.color = i < current ? PipFull : PipEmpty;
                pip.gameObject.SetActive(i < max);
            }
        }
    }
}
