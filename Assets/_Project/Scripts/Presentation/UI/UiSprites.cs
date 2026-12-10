using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// HUD 用到的运行时贴图：圆角矩形（9 宫格）与圆形（扇形遮罩）。
    /// <para>
    /// 从 <see cref="UiKit"/> 拆出来是为了守住单文件 250 行的红线——SDF 光栅化的那几十行
    /// 与"建 Canvas / 建按钮"没有共同的话题，混在一起只会让两个职责互相拖累。
    /// </para>
    /// <para>
    /// 都是进程内共享的单例贴图：2 张 64/128 的纹理，比每个面板各生成一份省得多；
    /// <see cref="ResetOnPlay"/> 在进入 Play 时清空静态引用（关闭 Domain Reload 时尤其必要）。
    /// </para>
    /// </summary>
    internal static class UiSprites
    {
        private const int RoundedSize = 64;
        private const int RoundedRadius = 16;
        private const int CircleSize = 128;
        private const int HeartSize = 96;

        // 心形隐函数 (x²+y²-1)³ - x²y³ ≤ 0 的包围盒（数值扫描得出，不是猜的）：
        // x ∈ [-1.135, 1.135]，y ∈ [-1.0, 1.235]。取 1.30 的归一化尺度即可留出 2px 边距。
        private const float HeartScale = 1.30f;
        private const float HeartCenterY = 0.1175f;
        private const int HeartSamples = 3;

        private static Sprite _rounded;
        private static Sprite _circle;
        private static Sprite _heart;

        /// <summary>圆角矩形贴图，边框 16px，供 <c>Image.Type.Sliced</c> 拉伸。</summary>
        internal static Sprite Rounded
        {
            get
            {
                if (_rounded != null) return _rounded;
                _rounded = CreateRounded(RoundedSize, RoundedRadius);
                return _rounded;
            }
        }

        /// <summary>圆形贴图，供技能冷却的 Radial360 遮罩使用。</summary>
        internal static Sprite Circle
        {
            get
            {
                if (_circle != null) return _circle;
                _circle = CreateCircle(CircleSize);
                return _circle;
            }
        }

        /// <summary>心形贴图，供生命值圆点使用（满血红 / 失去暗灰靠 Image.color 染色）。</summary>
        internal static Sprite Heart
        {
            get
            {
                if (_heart != null) return _heart;
                _heart = CreateHeart(HeartSize);
                return _heart;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            _rounded = null;
            _circle = null;
            _heart = null;
        }

        /// <summary>按 SDF 光栅化圆角矩形：内部不透明、四角按半径切圆，边缘 1px 抗锯齿。</summary>
        private static Sprite CreateRounded(int size, int radius)
        {
            var texture = CreateTexture("HudRounded", size);

            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float inner = half - radius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 圆角矩形的有符号距离场：两个轴向的"超出一个半径的量"取正部，
                    // 再减掉半径，得到到边界的有符号距离（内部为负、外部为正）。
                    float px = Mathf.Abs(x + 0.5f - half) - inner;
                    float py = Mathf.Abs(y + 0.5f - half) - inner;
                    float outside = Mathf.Sqrt(Mathf.Max(px, 0f) * Mathf.Max(px, 0f) + Mathf.Max(py, 0f) * Mathf.Max(py, 0f))
                                    + Mathf.Min(Mathf.Max(px, py), 0f)
                                    - radius;

                    byte alpha = (byte)(Mathf.Clamp01(0.5f - outside) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            var border = new Vector4(radius, radius, radius, radius);
            Sprite sprite = Sprite.Create(
                texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = "HudRounded";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        /// <summary>圆形贴图，边缘 1px 抗锯齿。</summary>
        private static Sprite CreateCircle(int size)
        {
            var texture = CreateTexture("HudCircle", size);

            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float radius = half - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    byte alpha = (byte)(Mathf.Clamp01(radius - distance + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            Sprite sprite = Sprite.Create(
                texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
            sprite.name = "HudCircle";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        /// <summary>
        /// 心形贴图：对隐函数 (x²+y²-1)³ - x²y³ ≤ 0 做 3×3 超采样光栅化。
        /// <para>
        /// 用隐函数而不是拼两张圆 + 一个三角：拼出来的接缝在 16px 的小图标上会非常明显，
        /// 而隐函数天然光滑，96px 下边缘也只需要超采样，不必单独算 SDF。
        /// </para>
        /// </summary>
        private static Sprite CreateHeart(int size)
        {
            var texture = CreateTexture("HudHeart", size);

            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float step = 1f / HeartSamples;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int inside = 0;

                    for (int sy = 0; sy < HeartSamples; sy++)
                    {
                        for (int sx = 0; sx < HeartSamples; sx++)
                        {
                            float px = x + (sx + 0.5f) * step;
                            float py = y + (sy + 0.5f) * step;

                            float u = (px - half) / half * HeartScale;
                            // 心形上下不对称（顶到 1.235、底到 -1.0），画的时候整体上移半个偏差，视觉重心才正。
                            float v = (py - half) / half * HeartScale + HeartCenterY;

                            if (IsInsideHeart(u, v)) inside++;
                        }
                    }

                    byte alpha = (byte)(inside / (float)(HeartSamples * HeartSamples) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();

            Sprite sprite = Sprite.Create(
                texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
            sprite.name = "HudHeart";
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static bool IsInsideHeart(float x, float y)
        {
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }

        private static Texture2D CreateTexture(string textureName, int size)
        {
            return new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = textureName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
        }
    }
}
