using System.Collections.Generic;
using RTT.Core;
using RTT.Data;
using RTT.Gameplay.Units;
using UnityEngine;
using UnityEngine.UI;

namespace RTT.Presentation
{
    /// <summary>
    /// 单张英雄卡片的视图（非 MonoBehaviour，由 <see cref="HeroSkillHud"/> 持有）。
    /// <para>
    /// 只负责"把状态画出来"：选中高亮、姿态图标、Q/E 两个技能槽与冷却遮罩。
    /// 数据一律在刷新时从 <see cref="HeroSkillCooldowns"/> 直接读，卡片自己不缓存状态，
    /// 这样逻辑层的冷却结算与 HUD 显示永远是同一个来源，不会出现"技能已好但条还没走完"。
    /// </para>
    /// </summary>
    internal sealed class HeroCardView
    {
        private const float CardWidth = 304f;
        private const float CardHeight = 152f;
        private const float SlotSize = 90f;
        private const float SlotGap = 12f;
        private const float Padding = 16f;

        // 技能槽与冷却遮罩的配色是纯视觉常量，不值得开成 Inspector 字段。
        private static readonly Color SlotBackground = new Color(0.05f, 0.07f, 0.09f, 0.92f);
        private static readonly Color MaskColor = new Color(0.02f, 0.03f, 0.05f, 0.78f);
        private static readonly Color CoolingAccent = new Color(0.98f, 0.72f, 0.38f, 1f);

        private static readonly string[] SlotKeyLabels = { "Q", "E" };

        private readonly HeroId _heroId;
        private readonly Color _cardColor;
        private readonly Color _activeColor;
        private readonly Color _textColor;
        private readonly Color _dimColor;

        private readonly Image _frame;
        private readonly Outline _outline;
        private readonly Text _stanceText;
        private readonly UiSkillIcons _icons;
        private readonly Image[] _borders = new Image[2];
        private int _aimed = -1;
        private static readonly Color IdleBorder = new Color32(88, 111, 134, 255);
        private readonly Image _stanceIconImage;

        private readonly Text[] _slotNames = new Text[2];
        private readonly Image[] _slotMasks = new Image[2];
        private readonly Text[] _slotTimers = new Text[2];
        private readonly SkillType[] _skills = new SkillType[2];
        private readonly HeroHealthPips _healthPips;

        // -2 是"从未写过"的哨兵值，保证第一帧必定刷一次文本（0 会被误判成"已经写过 0 秒"）。
        private readonly int[] _shownSeconds = { -2, -2 };

        /// <summary>该卡片对应的英雄。</summary>
        internal HeroId HeroId => _heroId;

        /// <summary>卡片根节点，供宿主排布位置。</summary>
        internal RectTransform Rect => _frame.rectTransform;

        internal HeroCardView(RectTransform parent, HeroUnit hero, UiSkillIcons icons, Color cardColor, Color activeColor, Color textColor)
        {
            _icons = icons;
            _heroId = hero.Id;
            _cardColor = cardColor;
            _activeColor = activeColor;
            _textColor = textColor;
            _dimColor = new Color(textColor.r, textColor.g, textColor.b, 0.5f);

            IReadOnlyList<SkillConfigSO> configs = hero.Config != null ? hero.Config.Skills : null;
            for (int i = 0; i < SlotKeyLabels.Length; i++)
            {
                SkillConfigSO config = configs != null && i < configs.Count ? configs[i] : null;
                _skills[i] = config != null ? config.Skill : SkillType.None;
            }

            Image frame = UiKit.CreateImage($"Card_{hero.Id}", parent, cardColor, UiSprites.Rounded, sliced: true);
            frame.rectTransform.sizeDelta = new Vector2(CardWidth, CardHeight);
            _frame = frame;

            // 用 Outline 做"选中描边"：比再叠一张描边贴图省对象，也省得自己做描边 Sprite。
            _outline = frame.gameObject.AddComponent<Outline>();
            _outline.effectDistance = new Vector2(2f, -2f);
            _outline.effectColor = Color.clear;

            Text nameText = UiKit.CreateText(
                "Name", frame.transform, HeroDisplayName(hero.Id),
                22, textColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(nameText.rectTransform, new Vector2(0f, 1f), new Vector2(Padding, -Padding), new Vector2(190f, 30f));

            _stanceIconImage = UiKit.CreateImage("StanceIcon", frame.transform, textColor, icons.Stance(false), false);
            UiKit.Place(_stanceIconImage.rectTransform, Vector2.right, new Vector2(-26, 44), new Vector2(48, 48));
            _stanceText = UiKit.CreateText("Stance", frame.transform, "站立", 19, textColor, TextAnchor.MiddleCenter);
            UiKit.Place(_stanceText.rectTransform, Vector2.right, new Vector2(-16, 18), new Vector2(68, 24));

            for (int i = 0; i < SlotKeyLabels.Length; i++)
            {
                Vector2 position = new Vector2(Padding + i * (SlotSize + SlotGap), 14f);
                BuildSlot(frame.transform, i, position);
            }

            _healthPips = new HeroHealthPips(frame.transform, hero.Config != null ? hero.Config.MaxHealth : 2);
        }

        /// <summary>刷新生命值（圆点的布局与配色都在 <see cref="HeroHealthPips"/> 里）。</summary>
        internal void SetHealth(int current, int max)
        {
            _healthPips?.SetHealth(current, max);
        }

        /// <summary>当前操控英雄高亮：底板变亮 + 描边点亮。</summary>
        internal void SetSelected(bool selected, Color accent)
        {
            _frame.color = selected ? _activeColor : _cardColor;
            _outline.effectColor = selected ? accent : Color.clear;
        }

        internal void SetStance(StanceType stance)
        {
            bool crouching = stance == StanceType.Crouching;

            _stanceIconImage.sprite = _icons.Stance(crouching);
            _stanceIconImage.color = crouching ? new Color(0.55f, 0.86f, 0.96f, 1f) : new Color(0.92f, 0.92f, 0.92f, 1f);
            _stanceText.text = crouching ? "蹲伏" : "站立";
            _stanceText.color = crouching ? new Color(0.55f, 0.86f, 0.96f, 1f) : _textColor;
        }

        /// <summary>每帧从冷却表同步两个技能槽（遮罩比例 + 剩余整秒）。</summary>
        internal void RefreshCooldowns(HeroSkillCooldowns cooldowns)
        {
            if (cooldowns == null) return;

            for (int i = 0; i < _skills.Length; i++)
            {
                if (_skills[i] == SkillType.None) continue;
                ApplyCooldown(i, cooldowns.GetRemaining(_skills[i]), cooldowns.GetDuration(_skills[i]));
            }
        }

        /// <summary>冷却事件到达时立刻刷新对应槽位，避免"事件已到但等到下一帧才更新"的一帧延迟。</summary>
        internal void NotifyCooldown(SkillType skill, float remaining, float duration)
        {
            for (int i = 0; i < _skills.Length; i++)
            {
                if (_skills[i] != skill) continue;
                ApplyCooldown(i, remaining, duration);
                return;
            }
        }

        private void BuildSlot(Transform parent, int index, Vector2 position)
        {
            Image border = UiKit.CreateImage($"Slot_{SlotKeyLabels[index]}", parent, IdleBorder, UiSprites.Rounded, true);
            UiKit.Place(border.rectTransform, Vector2.zero, position, Vector2.one * SlotSize);
            _borders[index] = border;
            Image slot = UiKit.CreateImage("Face", border.transform, SlotBackground, UiSprites.Rounded, true);
            slot.rectTransform.sizeDelta = Vector2.one * (SlotSize - 6);
            var icon = UiKit.CreateImage("Icon", slot.transform, _textColor, _icons.Skill(_skills[index]), false);
            icon.enabled = icon.sprite != null;
            UiKit.Place(icon.rectTransform, Vector2.zero, new Vector2(27, 28), Vector2.one * 51);

            Text key = UiKit.CreateText("Key", slot.transform, SlotKeyLabels[index], 22,
                new Color32(116, 220, 255, 255), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(key.rectTransform, Vector2.up, new Vector2(2, -3), new Vector2(25, 28));
            Text label = UiKit.CreateText("Skill", slot.transform, SkillShortName(_skills[index]), 20,
                _textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(label.rectTransform, Vector2.zero, new Vector2(0, 2), new Vector2(84, 25));
            _slotNames[index] = label;

            // 冷却遮罩：圆形贴图 + Radial360 扇形填充，fillAmount = 剩余 / 总时长。
            Image mask = UiKit.CreateImage("Cooldown", slot.transform, MaskColor, UiSprites.Circle, sliced: false);
            mask.type = Image.Type.Filled;
            mask.fillMethod = Image.FillMethod.Radial360;
            mask.fillOrigin = (int)Image.Origin360.Top;
            mask.fillClockwise = true;
            mask.fillAmount = 0f;
            UiKit.Place(mask.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SlotSize - 6f, SlotSize - 6f));
            mask.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            mask.gameObject.SetActive(false);
            _slotMasks[index] = mask;

            Text timer = UiKit.CreateText(
                "Timer", slot.transform, string.Empty, 29, CoolingAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Place(timer.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SlotSize, SlotSize));
            timer.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _slotTimers[index] = timer;
        }

        internal void SetTargeting(SkillType skill)
        {
            if (_aimed >= 0) _borders[_aimed].color = IdleBorder;
            _aimed = skill == SkillType.None ? -1 : System.Array.IndexOf(_skills, skill);
        }

        internal void Pulse(Color accent)
        {
            if (_aimed < 0) return;
            float intensity = 0.75f + 0.25f * Mathf.Cos(Time.unscaledTime * 7f);
            _borders[_aimed].color = Color.Lerp(IdleBorder, accent, intensity);
        }

        private void ApplyCooldown(int index, float remaining, float duration)
        {
            bool cooling = remaining > 0.01f && duration > 0.01f;

            if (_slotMasks[index].gameObject.activeSelf != cooling) _slotMasks[index].gameObject.SetActive(cooling);
            if (cooling) _slotMasks[index].fillAmount = Mathf.Clamp01(remaining / duration);

            // 只在"剩余整秒"变化时改文本：每帧写 text 会持续产生 string 垃圾。
            int seconds = cooling ? Mathf.CeilToInt(remaining) : 0;
            if (seconds == _shownSeconds[index]) return;

            _shownSeconds[index] = seconds;
            _slotTimers[index].text = cooling ? seconds.ToString() : string.Empty;
            _slotNames[index].color = cooling ? _dimColor : _textColor;
        }

        private static string HeroDisplayName(HeroId hero)
        {
            switch (hero)
            {
                case HeroId.Blade: return "刃  ·  BLADE";
                case HeroId.Crow: return "鸦  ·  CROW";
                default: return hero.ToString();
            }
        }

        private static string SkillShortName(SkillType skill)
        {
            switch (skill)
            {
                case SkillType.Assassinate: return "暗杀";
                case SkillType.CarryCorpse: return "搬运";
                case SkillType.ThrowStone: return "投石";
                case SkillType.RangedKill: return "飞刀";
                default: return "—";
            }
        }
    }
}
