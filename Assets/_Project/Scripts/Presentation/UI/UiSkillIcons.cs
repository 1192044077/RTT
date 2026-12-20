using RTT.Core;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>每个 HUD 创建一套图标，两张卡共享。坐标使用左上角为原点的 32 × 32 网格。</summary>
    internal sealed class UiSkillIcons
    {
        private enum Glyph { Dagger, Carry, Stone, Sight, Stand, Crouch }
        private readonly Sprite[] _sprites = new Sprite[6];

        internal UiSkillIcons()
        {
            for (int i = 0; i < _sprites.Length; i++) _sprites[i] = Draw((Glyph)i);
        }

        internal Sprite Skill(SkillType skill)
        {
            switch (skill)
            {
                case SkillType.Assassinate: return _sprites[(int)Glyph.Dagger];
                case SkillType.CarryCorpse: return _sprites[(int)Glyph.Carry];
                case SkillType.ThrowStone: return _sprites[(int)Glyph.Stone];
                case SkillType.RangedKill: return _sprites[(int)Glyph.Sight];
                default: return null;
            }
        }

        internal Sprite Stance(bool crouch) => _sprites[(int)(crouch ? Glyph.Crouch : Glyph.Stand)];

        internal void Dispose()
        {
            foreach (var sprite in _sprites)
            {
                if (sprite == null) continue;
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
        }

        private static Sprite Draw(Glyph glyph)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = glyph.ToString(), hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                    if (Inside(glyph, (x * 2 + i + 0.5f) / 4, (y * 2 + j + 0.5f) / 4)) hits++;
                pixels[(size - 1 - y) * size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 4));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                100, 0, SpriteMeshType.FullRect);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static bool Inside(Glyph glyph, float x, float y)
        {
            var p = new Vector2(x, y);
            switch (glyph)
            {
                case Glyph.Dagger:
                    float along = x - y;
                    return (along >= -5 && along < 28 && Mathf.Abs(x + y - 32) < (28 - along) * 0.21f)
                        || Line(p, 7, 13, 19, 25, 1.9f) || Line(p, 4, 28, 13, 19, 2.3f);
                case Glyph.Carry:
                    // 横卧人形与托举的手臂。
                    return Disk(p, 6, 9, 3.6f) || Line(p, 13, 11, 21, 11, 3.1f)
                        || Line(p, 20, 11, 28, 6, 2.4f) || Line(p, 4, 27, 12, 19, 3)
                        || Line(p, 12, 19, 21, 19, 2.4f) || Line(p, 21, 19, 29, 14, 2.4f);
                case Glyph.Stone:
                    float d = Vector2.Distance(p, new Vector2(9, 22));
                    return Disk(p, 9, 22, 5.5f) || (x > 8 && y < 23 &&
                        (Mathf.Abs(d - 12) < 1.8f || Mathf.Abs(d - 20) < 1.8f));
                case Glyph.Sight:
                    float radius = Vector2.Distance(p, new Vector2(16, 16));
                    return Mathf.Abs(radius - 10) < 1.7f || radius < 2.7f ||
                        (radius > 6 && radius < 15 && (Mathf.Abs(x - 16) < 1.7f || Mathf.Abs(y - 16) < 1.7f));
                case Glyph.Stand:
                    return Disk(p, 16, 5, 3.6f) || Line(p, 16, 12, 16, 18, 4)
                        || Line(p, 11, 12, 8, 19, 2) || Line(p, 21, 12, 24, 19, 2)
                        || Line(p, 14, 18, 12, 29, 2.4f) || Line(p, 18, 18, 20, 29, 2.4f);
                default:
                    return Disk(p, 21, 7, 3.6f) || Line(p, 15, 13, 9, 21, 3.7f)
                        || Line(p, 16, 13, 21, 17, 2) || Line(p, 21, 17, 28, 14, 2)
                        || Line(p, 10, 22, 21, 21, 2.6f) || Line(p, 21, 21, 24, 29, 2.3f)
                        || Line(p, 10, 22, 14, 28, 2.2f) || Line(p, 14, 28, 4, 28, 2.2f);
            }
        }

        private static bool Disk(Vector2 p, float x, float y, float r) =>
            (p - new Vector2(x, y)).sqrMagnitude <= r * r;

        private static bool Line(Vector2 p, float x, float y, float u, float v, float r)
        {
            var delta = p - new Vector2(x, y);
            var axis = new Vector2(u - x, v - y);
            float t = Mathf.Clamp01(Vector2.Dot(delta, axis) / axis.sqrMagnitude);
            return (delta - t * axis).sqrMagnitude <= r * r;
        }
    }
}
