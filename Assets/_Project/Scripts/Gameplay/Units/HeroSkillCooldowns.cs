using RTT.Core;
using RTT.Core.Events;
using RTT.Data;
using UnityEngine;

namespace RTT.Gameplay.Units
{
    /// <summary>
    /// 挂在英雄身上的技能冷却表。技能参数（CD 时长）全部来自 <see cref="SkillConfigSO"/>，
    /// 本组件只负责"还剩多久、能不能用"。
    /// <para>
    /// 用定长数组按 <c>(int)SkillType</c> 索引，不用 Dictionary：技能数量固定，
    /// 查询零分配、零哈希计算，且 <c>SkillTypes.Count</c> 是唯一的容量来源。
    /// </para>
    /// <para>
    /// 广播策略（节流）：只在"开始冷却"与"冷却结束"两个时刻各发一次
    /// <see cref="SkillCooldownUpdatedEvent"/>，不逐帧发布进度。
    /// UI 冷却条拿到 Duration 后自己插值即可，逐帧发事件会把 EventBus 变成每帧 GC 源。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroSkillCooldowns : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("所属英雄，留空时在 Awake 中从同物体获取。")]
        private HeroUnit _hero;

        // 下标即 (int)SkillType；[0] 是 None 槽位，永远为空。
        private readonly float[] _remaining = new float[SkillTypes.Count];
        private readonly float[] _duration = new float[SkillTypes.Count];
        private readonly SkillConfigSO[] _configs = new SkillConfigSO[SkillTypes.Count];

        private HeroId _heroId;

        /// <summary>所属英雄标识（Awake 后有效）。</summary>
        public HeroId Hero => _heroId;

        private void Awake()
        {
            if (_hero == null) _hero = GetComponent<HeroUnit>();

            if (_hero == null || _hero.Config == null)
            {
                Debug.LogError($"[HeroSkillCooldowns] {name} 缺少 HeroUnit 或 HeroConfigSO，组件已禁用。", this);
                enabled = false;
                return;
            }

            _heroId = _hero.Id;
            CacheSkills(_hero.Config);
        }

        private void CacheSkills(HeroConfigSO config)
        {
            var skills = config.Skills;

            for (int i = 0; i < skills.Count; i++)
            {
                SkillConfigSO skill = skills[i];
                if (skill == null) continue;

                if (!skill.IsConfigured)
                {
                    Debug.LogWarning($"[HeroSkillCooldowns] {config.name} 的技能列表第 {i} 项没有设置 SkillType，已忽略。", config);
                    continue;
                }

                int index = (int)skill.Skill;
                if (index <= 0 || index >= SkillTypes.Count) continue;

                if (_configs[index] != null)
                {
                    Debug.LogWarning(
                        $"[HeroSkillCooldowns] {config.name} 里 {skill.Skill} 配了不止一份（{_configs[index].name} / {skill.name}），只采用前者。",
                        config);
                    continue;
                }

                _configs[index] = skill;
                _duration[index] = Mathf.Max(0f, skill.CooldownSeconds);
            }
        }

        private void Update()
        {
            // 用缩放时间：影子模式 0.5x 慢动作下冷却也跟着变慢，与"世界里的一切都慢了"一致。
            float deltaTime = Time.deltaTime;

            for (int i = 1; i < SkillTypes.Count; i++)
            {
                float remaining = _remaining[i];
                if (remaining <= 0f) continue;

                remaining -= deltaTime;

                if (remaining > 0f)
                {
                    _remaining[i] = remaining;
                    continue;
                }

                _remaining[i] = 0f;
                PublishCooldown(i, 0f);
            }
        }

        /// <summary>该英雄是否拥有这个技能（配置里有没有）。</summary>
        public bool HasSkill(SkillType skill)
        {
            int index = (int)skill;
            return index > 0 && index < SkillTypes.Count && _configs[index] != null;
        }

        /// <summary>技能是否可用。没有配这个技能时一律返回 false。</summary>
        public bool IsReady(SkillType skill)
        {
            return HasSkill(skill) && _remaining[(int)skill] <= 0f;
        }

        /// <summary>剩余冷却，秒；不可用或无冷却时为 0。</summary>
        public float GetRemaining(SkillType skill)
        {
            int index = (int)skill;
            return index > 0 && index < SkillTypes.Count ? _remaining[index] : 0f;
        }

        /// <summary>该技能的总冷却时长，秒（来自配置）。</summary>
        public float GetDuration(SkillType skill)
        {
            int index = (int)skill;
            return index > 0 && index < SkillTypes.Count ? _duration[index] : 0f;
        }

        /// <summary>取技能配置；没有该技能时为 null。</summary>
        public SkillConfigSO GetConfig(SkillType skill)
        {
            int index = (int)skill;
            return index > 0 && index < SkillTypes.Count ? _configs[index] : null;
        }

        /// <summary>
        /// 尝试开始冷却。技能不存在或仍在冷却中返回 false（不会重置已有的倒计时）。
        /// 无冷却技能直接返回 true，不占用状态、不发事件。
        /// </summary>
        public bool TryBeginCooldown(SkillType skill)
        {
            if (!HasSkill(skill)) return false;

            int index = (int)skill;
            if (_remaining[index] > 0f) return false;

            float duration = _duration[index];
            if (duration <= 0f) return true;

            _remaining[index] = duration;
            PublishCooldown(index, duration);
            return true;
        }

        /// <summary>
        /// 退还冷却：把已经在跑的冷却清零并广播。
        /// <para>
        /// 现状：冷却已改为"结算瞬间才起算"（Kill / 发声 / 扛起 / 放下），失败路径不再需要退还，
        /// 因此目前没有任何指令调用它。保留公开接口，是给将来"必须先扣、失败再退"的技能留出口，
        /// 避免那时又要在 Gameplay 里直接改 <c>_remaining</c>。
        /// </para>
        /// <para>
        /// 主动中断（被新指令替换、组件禁用、玩家取消）不该退还——否则可以"下指令再取消"无限重置冷却。
        /// </para>
        /// </summary>
        /// <returns>确实退掉了冷却时为 true；本来就不在冷却中返回 false（不重复广播）。</returns>
        public bool Refund(SkillType skill)
        {
            int index = (int)skill;
            if (index <= 0 || index >= SkillTypes.Count) return false;
            if (_remaining[index] <= 0f) return false;

            _remaining[index] = 0f;
            PublishCooldown(index, 0f);
            return true;
        }

        private void PublishCooldown(int skillIndex, float remaining)
        {
            EventBus.Publish(new SkillCooldownUpdatedEvent(_heroId, (SkillType)skillIndex, remaining, _duration[skillIndex]));
        }
    }
}
