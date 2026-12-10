using System;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// <see cref="CameraJuice"/> 的调参表。抽成独立 [Serializable] 类只为让主组件留在 250 行内，
    /// 数值本身仍然全部暴露在 Inspector 上（嵌套类会被序列化展开）。
    /// </summary>
    [Serializable]
    public sealed class CameraJuiceSettings
    {
        [Header("击杀顿挫")]
        [Tooltip("沿相机本地 -Z 推近的距离（米）。0.3~0.4 是「有冲击但不晕」的区间。")]
        public float PunchDistance = 0.35f;

        [Tooltip("推近用时（秒）。越短越「硬」。")]
        public float PunchInDuration = 0.06f;

        [Tooltip("回弹用时（秒）。比推近长一倍以上才不会显得抽搐。")]
        public float PunchOutDuration = 0.2f;

        [Tooltip("击杀瞬间的 FOV 收缩量（度）。0 = 关闭。")]
        public float FovKick = 1.2f;

        [Tooltip("击杀微震的最大 roll / 俯仰角度（度）。")]
        public float KillShakeAngle = 2.2f;

        [Tooltip("击杀微震的最大位移（米）。")]
        public float KillShakeDistance = 0.06f;

        [Tooltip("击杀微震衰减时长（秒）。")]
        public float KillShakeDuration = 0.28f;

        [Header("警戒 / 受伤 / 阵亡")]
        [Tooltip("守卫进入警戒时的轻抖角度（度）。比击杀更弱，避免「被看一眼就地震」。")]
        public float AlertShakeAngle = 0.5f;

        [Tooltip("警戒轻抖时长（秒）。")]
        public float AlertShakeDuration = 0.18f;

        [Tooltip("英雄受伤时的轻抖角度（度）。介于警戒与阵亡之间。")]
        public float HurtShakeAngle = 1.6f;

        [Tooltip("英雄受伤轻抖时长（秒）。")]
        public float HurtShakeDuration = 0.22f;

        [Tooltip("英雄阵亡的抖动角度（度）。")]
        public float DeathShakeAngle = 3.2f;

        [Tooltip("阵亡抖动时长（秒）。")]
        public float DeathShakeDuration = 0.45f;

        [Header("噪声")]
        [Tooltip("微震噪声频率。越高越「细碎」，20~28 比较接近手持震动的观感。")]
        public float NoiseFrequency = 22f;

        /// <summary>Inspector 里可能被写成 0 或负数，读之前统一夹一次，避免除以 0 / 补间时长非法。</summary>
        public void Sanitize()
        {
            PunchDistance = Mathf.Max(0f, PunchDistance);
            PunchInDuration = Mathf.Max(0.01f, PunchInDuration);
            PunchOutDuration = Mathf.Max(0.01f, PunchOutDuration);
            FovKick = Mathf.Max(0f, FovKick);
            KillShakeAngle = Mathf.Max(0f, KillShakeAngle);
            KillShakeDistance = Mathf.Max(0f, KillShakeDistance);
            KillShakeDuration = Mathf.Max(0.01f, KillShakeDuration);
            AlertShakeAngle = Mathf.Max(0f, AlertShakeAngle);
            AlertShakeDuration = Mathf.Max(0.01f, AlertShakeDuration);
            HurtShakeAngle = Mathf.Max(0f, HurtShakeAngle);
            HurtShakeDuration = Mathf.Max(0.01f, HurtShakeDuration);
            DeathShakeAngle = Mathf.Max(0f, DeathShakeAngle);
            DeathShakeDuration = Mathf.Max(0.01f, DeathShakeDuration);
            NoiseFrequency = Mathf.Max(1f, NoiseFrequency);
        }
    }
}
