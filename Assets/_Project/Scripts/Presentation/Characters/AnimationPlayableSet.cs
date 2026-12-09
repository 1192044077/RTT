using RTT.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace RTT.Presentation
{
    /// <summary>
    /// 一个角色的 Playable 动画图：9 路动作片段 + 权重混合 + 单次动作计时。
    /// <para>
    /// 为什么不用 AnimatorController：状态机与过渡是资产里的黑盒，改一个阈值要开面板；
    /// 而"速度→权重→播放速度"这套映射本质上是纯计算，写在代码里既可直接 review，
    /// 也天然满足"判定逻辑不许进 StateMachineBehaviour"的约束（本工程根本没有那份资产）。
    /// </para>
    /// <para>
    /// 只由 <see cref="CharacterAnimationDriver"/> 持有，不承诺对外稳定；外部请通过驱动间接使用。
    /// </para>
    /// </summary>
    public sealed class AnimationPlayableSet
    {
        /// <summary>槽位数量，与 <see cref="Slot"/> 一一对应。</summary>
        public const int SlotCount = 9;

        /// <summary>前 5 个槽位（Idle~Carry）是循环动作，其余是单次动作。</summary>
        private const int LoopSlotCount = 5;

        /// <summary>动作槽位。顺序即混合器输入端口号，不要随意调整。</summary>
        public enum Slot
        {
            Idle = 0,
            Walk = 1,
            Sprint = 2,
            Crouch = 3,
            Carry = 4,
            Attack = 5,
            Throw = 6,
            Ranged = 7,
            Die = 8,
        }

        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[SlotCount];
        private readonly float[] _lengths = new float[SlotCount];
        private readonly float[] _weights = new float[SlotCount];
        private readonly float[] _targets = new float[SlotCount];
        private readonly float[] _times = new float[SlotCount];
        private readonly float[] _rates = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private bool _valid;

        /// <summary>图是否已成功建立。</summary>
        public bool IsValid => _valid;

        /// <summary>片段时长（秒）；没有该片段时为 0。</summary>
        public float Length(Slot slot)
        {
            return IsIndex(slot) ? _lengths[(int)slot] : 0f;
        }

        /// <summary>该槽位是否真的配了片段。</summary>
        public bool HasClip(Slot slot)
        {
            return IsIndex(slot) && _playables[(int)slot].IsValid();
        }

        /// <summary>建立动画图。返回 false 表示缺素材或参数不全，驱动应当降级为不动画。</summary>
        public bool Build(Animator animator, CharacterAnimationSetSO set)
        {
            Dispose();

            if (animator == null || set == null) return false;

            AnimationClip[] clips =
            {
                set.Idle, set.Walk, set.Sprint, set.Crouch, set.Carry,
                set.Attack, set.ThrowAttack, set.RangedAttack, set.Die,
            };

            _graph = PlayableGraph.Create("CharacterAnimation");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

            _mixer = AnimationMixerPlayable.Create(_graph, SlotCount);

            for (int i = 0; i < SlotCount; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null) continue;

                AnimationClipPlayable playable = AnimationClipPlayable.Create(_graph, clip);
                playable.SetApplyFootIK(false);
                playable.SetSpeed(1d);

                _graph.Connect(playable, 0, _mixer, i);
                _playables[i] = playable;
                _lengths[i] = clip.length;

                // 全部从 0 权重起步，由驱动逐帧推上去，避免第一帧所有动作叠在一起。
                _mixer.SetInputWeight(i, 0f);
                _weights[i] = 0f;
                _targets[i] = 0f;
            }

            var output = AnimationPlayableOutput.Create(_graph, "CharacterAnimation", animator);
            output.SetSourcePlayable(_mixer);

            _graph.Play();
            _valid = true;
            return true;
        }

        /// <summary>清空本帧的目标权重（驱动每帧开头调用一次，再逐个 SetTarget）。</summary>
        public void ClearTargets()
        {
            for (int i = 0; i < SlotCount; i++) _targets[i] = 0f;
        }

        /// <summary>设置目标权重；实际权重由 <see cref="Apply"/> 平滑逼近。</summary>
        public void SetTarget(Slot slot, float weight)
        {
            if (!IsIndex(slot)) return;
            _targets[(int)slot] = Mathf.Clamp01(weight);
        }

        /// <summary>把实际权重朝目标推进（每帧调用）：权重平滑让动作切换不"啪"地一下跳变。</summary>
        public void Apply(float deltaTime, float fadeSpeed)
        {
            if (!_valid) return;

            float maxDelta = Mathf.Max(0.0001f, fadeSpeed) * Mathf.Max(0.0001f, deltaTime);

            for (int i = 0; i < SlotCount; i++)
            {
                float weight = Mathf.MoveTowards(_weights[i], _targets[i], maxDelta);
                if (Mathf.Approximately(weight, _weights[i])) continue;

                _weights[i] = weight;
                _mixer.SetInputWeight(i, weight);
            }
        }

        /// <summary>把单次动作倒回起点并置 1 权重（由驱动配合 <see cref="Advance"/> 使用）。</summary>
        public void Restart(Slot slot)
        {
            if (!IsIndex(slot)) return;

            int index = (int)slot;
            _times[index] = 0f;
            if (_playables[index].IsValid()) _playables[index].SetTime(0d);
        }

        /// <summary>
        /// 手动推进单次动作的时间；到达片尾时钉在最后一帧并返回 true。
        /// <para>
        /// 为什么不让图自己走：单次动作要"播完停住"而不是循环，而导入的 take 默认可能带循环。
        /// 自己管时间最稳，且能在片尾精确停在最后一帧（死亡定格就靠这个）。
        /// </para>
        /// </summary>
        public bool Advance(Slot slot, float deltaTime, float rate)
        {
            if (!_valid || !IsIndex(slot)) return true;

            int index = (int)slot;
            float length = _lengths[index];
            if (length <= 0f) return true;

            AnimationClipPlayable playable = _playables[index];
            if (!playable.IsValid()) return true;

            _times[index] += Mathf.Max(0f, deltaTime) * Mathf.Max(0f, rate);

            if (_times[index] >= length)
            {
                _times[index] = length;
                playable.SetTime(length);
                return true;
            }

            playable.SetTime(_times[index]);
            return false;
        }

        /// <summary>设置某槽位的播放倍率（配合步幅速度用，消滑步）。循环动作由 <see cref="AdvanceLooping"/> 按此倍率推进。</summary>
        public void SetSpeed(Slot slot, float speed)
        {
            if (!IsIndex(slot)) return;
            _rates[(int)slot] = Mathf.Max(0.05f, speed);
        }

        /// <summary>
        /// 手动推进循环动作（Idle / Walk / Sprint / Crouch / Carry）。
        /// <para>
        /// 为什么循环也要自己推：FBX 导入的 take 默认 <c>loopTime = false</c>，
        /// 交给图自己播的话，每个循环动作播完一遍就停在最后一帧——待机看着正常（首尾帧接近），
        /// 一旦走起来就变成"摆着定格姿势滑行"，即俗称的"走路动作没了"。
        /// </para>
        /// </summary>
        public void AdvanceLooping(float deltaTime)
        {
            if (!_valid) return;

            float step = Mathf.Max(0f, deltaTime);

            for (int i = 0; i < LoopSlotCount; i++)
            {
                float length = _lengths[i];
                if (length <= 0f || !_playables[i].IsValid()) continue;

                _times[i] += step * _rates[i];
                if (_times[i] >= length) _times[i] = Mathf.Repeat(_times[i], length);

                _playables[i].SetTime(_times[i]);
            }
        }

        /// <summary>销毁动画图。重复调用安全。</summary>
        public void Dispose()
        {
            _valid = false;

            if (_graph.IsValid()) _graph.Destroy();
            _graph = default;

            for (int i = 0; i < SlotCount; i++)
            {
                _playables[i] = default;
                _lengths[i] = 0f;
                _weights[i] = 0f;
                _targets[i] = 0f;
                _times[i] = 0f;
                _rates[i] = 1f;
            }
        }

        private static bool IsIndex(Slot slot)
        {
            int index = (int)slot;
            return index >= 0 && index < SlotCount;
        }
    }
}
