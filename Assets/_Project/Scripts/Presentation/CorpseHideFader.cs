using RTT.AI.Perception;
using UnityEngine;

namespace RTT.Presentation
{
    /// <summary>
    /// 藏尸渐隐：尸体被标记为"已藏入草丛"后，1.6s 内缓缓下沉并缩小，最后整具尸体关闭。
    /// <para>
    /// 为什么用下沉 + 缩小而不是透明度渐隐：尸体是完整角色模型（多个材质槽），
    /// 逐材质切透明要复制材质实例、处理 URP 的 <c>_Surface</c> 属性，换美术后还得重做；
    /// 下沉是纯 Transform 操作，任何模型都成立，观感上就是"被草丛吞没"。
    /// </para>
    /// <para>
    /// 为什么轮询而不是新增事件：<see cref="CorpseInteractable"/> 在 AI 层，为它加 Core 事件
    /// 要同时改两个程序集；而尸体数量是常数级、开局就已存在，<c>Awake</c> 收集一次后每帧读一个
    /// bool，比新增一条事件契约更轻（与瞄准预览读 <c>CurrentTarget</c> 同一取舍）。
    /// </para>
    /// <para>
    /// 只影响表现：关掉本组件后藏尸逻辑照旧（守卫依然无视藏好的尸体），只是不再有下沉动画。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CorpseHideFader : MonoBehaviour
    {
        private const float FadeSeconds = 1.6f;
        private const float SinkDepth = 1.4f;
        private const float EndScale = 0.15f;

        /// <summary>单具尸体的渐隐状态。用类而不是结构体，避免在数组里反复装箱。</summary>
        private sealed class Fader
        {
            public CorpseInteractable Corpse;
            public Transform Body;
            public Vector3 Origin;
            public Vector3 OriginScale;
            public float Elapsed;
            public bool Running;
            public bool Done;
        }

        private Fader[] _faders;

        private void Awake()
        {
            // 一次性收集：尸体在开局就已存在（守卫死亡只换状态，不会新建对象），
            // 因此不需要在 LateUpdate 里 Find。
            CorpseInteractable[] corpses = FindObjectsOfType<CorpseInteractable>();
            _faders = new Fader[corpses.Length];

            for (int i = 0; i < corpses.Length; i++)
            {
                _faders[i] = new Fader
                {
                    Corpse = corpses[i],
                    Body = corpses[i].transform,
                };
            }
        }

        private void LateUpdate()
        {
            if (_faders == null) return;

            float deltaTime = Time.deltaTime;

            for (int i = 0; i < _faders.Length; i++)
            {
                Fader fader = _faders[i];
                if (fader.Done) continue;

                // 场景卸载 / 尸体被销毁：Unity 对象判定会返回 true，直接停手。
                if (fader.Corpse == null || fader.Body == null)
                {
                    fader.Done = true;
                    continue;
                }

                if (!fader.Running)
                {
                    if (!fader.Corpse.IsHidden) continue;
                    BeginFade(fader);
                }

                // 中途被重新拿出来（MarkHidden(false)）：还原外观，等下次再藏。
                if (!fader.Corpse.IsHidden)
                {
                    Restore(fader);
                    continue;
                }

                fader.Elapsed += deltaTime;
                float t = Mathf.Clamp01(fader.Elapsed / FadeSeconds);

                // 先慢后快：前半程几乎不动（尸体还在草丛里若隐若现），后半程迅速沉没。
                float eased = t * t;

                fader.Body.position = fader.Origin + Vector3.down * (SinkDepth * eased);
                fader.Body.localScale = fader.OriginScale * Mathf.Lerp(1f, EndScale, eased);

                if (t < 1f) continue;

                fader.Done = true;
                fader.Body.gameObject.SetActive(false);
            }
        }

        private static void BeginFade(Fader fader)
        {
            fader.Running = true;
            fader.Elapsed = 0f;
            fader.Origin = fader.Body.position;
            fader.OriginScale = fader.Body.localScale;
        }

        private static void Restore(Fader fader)
        {
            fader.Running = false;
            fader.Elapsed = 0f;
            fader.Body.position = fader.Origin;
            fader.Body.localScale = fader.OriginScale;
        }
    }
}
