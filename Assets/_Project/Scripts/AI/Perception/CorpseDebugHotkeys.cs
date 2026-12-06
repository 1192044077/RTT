#if UNITY_EDITOR
using RTT.AI.StateMachine;
using RTT.Core;
using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 尸体链路的临时调试热键（Play 模式）：
    /// <list type="bullet">
    /// <item><c>K</c>：击杀鼠标悬停的守卫；</item>
    /// <item><c>H</c>：把鼠标悬停的尸体标记为已藏入草丛。</item>
    /// </list>
    /// <para>
    /// 与 <see cref="HearingDebugEmitter"/> 同样的创建方式：普通 MonoBehaviour + Update 采样输入
    /// （编辑器后台路径读不到按键），进 Play 自动生成 DontSave 对象，无需挂到场景。
    /// 整个文件包在 #if UNITY_EDITOR 里，打包时剔除。
    /// </para>
    /// </summary>
    public sealed class CorpseDebugHotkeys : MonoBehaviour
    {
        private static CorpseDebugHotkeys s_instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateIfMissing()
        {
            if (s_instance != null) return;

            var host = new GameObject("[CorpseDebugHotkeys]") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(host);

            s_instance = host.AddComponent<CorpseDebugHotkeys>();
            Debug.Log("[CorpseDebug] 已就绪：K = 击杀鼠标悬停的守卫；H = 把鼠标悬停的尸体标记为已藏入草丛。");
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.K)) TryKill();
            else if (Input.GetKeyDown(KeyCode.H)) TryHideCorpse();
        }

        private void TryKill()
        {
            RaycastHit[] hits = HoveredHits(out string error);
            if (hits == null)
            {
                Debug.LogWarning($"[CorpseDebug] {error}");
                return;
            }

            GuardController nearest = null;
            float nearestDistance = float.PositiveInfinity;

            for (int i = 0; i < hits.Length; i++)
            {
                GuardController guard = hits[i].collider.GetComponentInParent<GuardController>();

                // RaycastAll 不保证顺序，按命中距离自己挑最近的。
                if (guard == null || guard.IsDead) continue;
                if (hits[i].distance >= nearestDistance) continue;

                nearestDistance = hits[i].distance;
                nearest = guard;
            }

            if (nearest == null)
            {
                Debug.LogWarning("[CorpseDebug] 鼠标没有悬停在可击杀的守卫上。");
                return;
            }

            // HeroId 没有 None：调试击杀归到 Blade，真实凶手由暗杀技能传入。
            nearest.Kill(HeroId.Blade);
        }

        private void TryHideCorpse()
        {
            RaycastHit[] hits = HoveredHits(out string error);
            if (hits == null)
            {
                Debug.LogWarning($"[CorpseDebug] {error}");
                return;
            }

            for (int i = 0; i < hits.Length; i++)
            {
                CorpseInteractable corpse = hits[i].collider.GetComponentInParent<CorpseInteractable>();
                if (corpse == null || !corpse.IsCorpse) continue;

                corpse.MarkHidden();
                Debug.Log($"[CorpseDebug] 尸体 {corpse.name} 已标记为藏入草丛，守卫将完全无视它。");
                return;
            }

            Debug.LogWarning("[CorpseDebug] 鼠标没有悬停在尸体上。");
        }

        private static RaycastHit[] HoveredHits(out string error)
        {
            error = null;

            Camera viewCamera = Camera.main;
            if (viewCamera == null)
            {
                error = "场景里没有 MainCamera，无法从鼠标发射射线。";
                return null;
            }

            Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);

            // 不限层：守卫物体不一定被放到 Enemy 层，用层掩码会漏掉最该测的目标。
            // RaycastAll 只在按键瞬间调用一次，不在帧循环里，分配可以接受。
            return Physics.RaycastAll(ray, 500f, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
#endif
