using UnityEngine;

namespace RTT.Data
{
    [CreateAssetMenu(menuName = "RTT/Data/Skill Feedback", fileName = "SkillFeedback")]
    public sealed class SkillFeedbackConfigSO : ScriptableObject
    {
        [Header("投石")]
        [Min(0.01f)] public float StoneSeconds = 0.25f;
        [Min(0)] public float ArcHeight = 1.65f;
        [Min(0)] public float HandHeight = 0.35f;
        [Min(0.01f)] public float StoneSize = 0.24f;
        [Min(0.01f)] public float TrailWidth = 0.055f;
        public Color StoneTint = new Color(1f, 0.82f, 0.5f);
        [Header("飞刀与暗杀")]
        [Min(0.01f)] public float KnifeSeconds = 0.18f;
        [Min(0.01f)] public float SlashSeconds = 0.22f;
        [Min(0.01f)] public float StrikeWidth = 0.15f;
        [Min(0.01f)] public float FlashRadius = 0.68f;
        [Min(0.01f)] public float SlashRadius = 1.15f;
        public Color KnifeTint = new Color(0.58f, 0.98f, 1f);
        public Color SlashTint = new Color(1f, 0.24f, 0.15f);
        [Header("环境音")]
        [Range(0, 1)] public float Volume = 0.15f;
        [Range(0, 1)] public float ShadowVolumeRatio = 0.42f;
        [Range(0.1f, 1)] public float ShadowPitch = 0.85f;
        [Min(0.01f)] public float FadeSeconds = 0.6f;
    }
}
