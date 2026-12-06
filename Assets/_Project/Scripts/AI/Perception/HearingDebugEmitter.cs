#if UNITY_EDITOR
using RTT.Core;
using RTT.Core.Events;
using UnityEngine;

namespace RTT.AI.Perception
{
    /// <summary>
    /// 听觉闭环的临时调试发声器：Play 模式下按 <c>G</c>，在鼠标指向的地面位置发出一声石子噪音。
    /// <para>
    /// 为什么不用 EditorApplication.update 里的 Input：那条路径只在编辑器前台、且 Game 视图有焦点时
    /// 才能采到按键，实测常常按了没反应。这里用普通 MonoBehaviour 的 Update，
    /// 输入采样与 <c>PlayerInput</c>（右键移动）完全相同，行为可预期。
    /// </para>
    /// <para>
    /// 整个文件包在 #if UNITY_EDITOR 里，打包时被剔除；运行时通过
    /// <see cref="RuntimeInitializeOnLoadMethodAttribute"/> 自动创建，不需要手动挂到场景。
    /// 半径固定 8m 仅为调试，正式石子技能会把半径放进技能配置。
    /// </para>
    /// </summary>
    public sealed class HearingDebugEmitter : MonoBehaviour
    {
        private const float DebugSoundRadius = 8f;

        private static HearingDebugEmitter s_instance;

        /// <summary>进入 Play 后自动生成一个常驻调试对象（不进场景文件，也不会被保存）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateIfMissing()
        {
            if (s_instance != null) return;

            var host = new GameObject("[HearingDebugEmitter]") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(host);

            s_instance = host.AddComponent<HearingDebugEmitter>();
            Debug.Log($"[HearingDebug] 已就绪：把鼠标指向地面按 G 发一声石子（半径 {DebugSoundRadius}m）。");
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.G)) return;

            Camera viewCamera = Camera.main;
            if (viewCamera == null)
            {
                Debug.LogWarning("[HearingDebug] 场景里没有 MainCamera，无法定位石子落点。");
                return;
            }

            Ray ray = viewCamera.ScreenPointToRay(Input.mousePosition);

            if (!Physics.Raycast(ray, out RaycastHit hit, 500f, GameLayers.GroundClickMask, QueryTriggerInteraction.Ignore))
            {
                Debug.LogWarning("[HearingDebug] 鼠标没有指向 Ground 层的碰撞体，石子未发出。");
                return;
            }

            EventBus.Publish(new SoundEmittedEvent(hit.point, DebugSoundRadius, SoundType.StoneThrow));
            Debug.Log($"[HearingDebug] 石子落点 {hit.point}（半径 {DebugSoundRadius}m）");
        }
    }
}
#endif
