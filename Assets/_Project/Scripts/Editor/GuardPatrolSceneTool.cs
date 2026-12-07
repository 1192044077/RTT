#if UNITY_EDITOR
using RTT.AI.Perception;
using RTT.AI.StateMachine;
using RTT.Data;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools
{
    /// <summary>
    /// 巡逻路线的 Scene 视图可视化（不需要进入 Play）。
    /// <para>
    /// 画三样东西：路点与连线（**不闭合**，与往返巡逻一致）、每段中点的行进方向箭头、
    /// 每个路点的停留时长标签；另外按 <see cref="GuardPerceptionConfigSO"/> 画视野扇形，
    /// 未选中守卫也能看到，方便面试时一眼展示整条巡逻链路。
    /// </para>
    /// <para>
    /// 守卫列表每 <see cref="RefreshInterval"/> 秒刷新一次：Scene 视图在拖动时每帧重绘，
    /// 每帧 <c>FindObjectsOfType</c> 会产生无谓的分配。
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    public static class GuardPatrolSceneTool
    {
        private const double RefreshInterval = 0.5;

        private static GuardController[] s_guards;
        private static VisionSensor[] s_sensors;
        private static double s_nextRefreshTime;

        private static readonly Color WaypointColor = new Color(1f, 0.85f, 0.2f, 0.9f);
        private static readonly Color StartColor = new Color(0.3f, 1f, 0.4f, 0.95f);
        private static readonly Color PathColor = new Color(1f, 0.85f, 0.2f, 0.7f);
        private static readonly Color StandColor = new Color(0.2f, 0.9f, 1f, 0.9f);
        private static readonly Color SolidConeColor = new Color(0.35f, 1f, 0.45f, 0.45f);
        private static readonly Color DashedConeColor = new Color(1f, 0.85f, 0.25f, 0.3f);

        static GuardPatrolSceneTool()
        {
            SceneView.duringSceneGui += OnSceneGui;
        }

        private static void OnSceneGui(SceneView view)
        {
            // 运行时由各组件自己的 Gizmos 负责，这里避免重复画。
            if (Application.isPlaying) return;

            if (s_guards == null || EditorApplication.timeSinceStartup >= s_nextRefreshTime)
            {
                s_guards = Object.FindObjectsOfType<GuardController>();
                CacheSensors();
                s_nextRefreshTime = EditorApplication.timeSinceStartup + RefreshInterval;
            }

            for (int i = 0; i < s_guards.Length; i++)
            {
                GuardController guard = s_guards[i];
                if (guard == null) continue;

                DrawWaypoints(guard);
                DrawVision(guard, s_sensors[i]);
            }
        }

        /// <summary>
        /// 与 <see cref="s_guards"/> 同索引缓存视觉传感器。
        /// Edit Mode 下 <c>GuardController.Awake</c> 不执行，<c>guard.Vision</c> 恒为 null，
        /// 只能在这里直接 <c>GetComponent</c>；放在 0.5 秒刷新块里，不进 Scene 重绘热路径。
        /// </summary>
        private static void CacheSensors()
        {
            int count = s_guards.Length;

            if (s_sensors == null || s_sensors.Length != count)
            {
                s_sensors = new VisionSensor[count];
            }

            for (int i = 0; i < count; i++)
            {
                GuardController guard = s_guards[i];
                s_sensors[i] = guard != null ? guard.GetComponent<VisionSensor>() : null;
            }
        }

        private static void DrawWaypoints(GuardController guard)
        {
            int count = guard.WaypointCount;
            Vector3 origin = guard.transform.position + Vector3.up * 0.1f;

            // 站岗 / 单点驻守：只画站位与开场观察方向。
            if (count <= 1)
            {
                Handles.color = StandColor;
                Handles.DrawSolidDisc(origin, Vector3.up, 0.18f);

                // 站岗朝向取当前 Transform：Edit Mode 下 InitialYaw 还是 0（Awake 不执行），
                // 直接读角度还能在旋转守卫时实时跟随，不用等下一次刷新。
                float yaw = Mathf.Repeat(guard.transform.eulerAngles.y, 360f);
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                DrawArrow(origin, forward, 1.5f, 0.3f);

                Handles.Label(origin + Vector3.up * 0.35f, $"{guard.name} 站岗");
                return;
            }

            for (int i = 0; i < count; i++)
            {
                GuardWaypoint waypoint = guard.GetWaypoint(i);
                Vector3 position = waypoint.Position + Vector3.up * 0.1f;

                Handles.color = i == 0 ? StartColor : WaypointColor;
                Handles.DrawSolidDisc(position, Vector3.up, i == 0 ? 0.22f : 0.16f);

                Handles.Label(position + Vector3.up * 0.3f, $"{i}");

                // 往返巡逻：只连相邻点，末点不连回起点（那条捷径实际不存在）。
                if (i < count - 1)
                {
                    Vector3 next = guard.GetWaypoint(i + 1).Position + Vector3.up * 0.1f;
                    Handles.color = PathColor;
                    Handles.DrawLine(position, next);

                    Vector3 direction = next - position;
                    if (direction.sqrMagnitude > 1e-4f)
                    {
                        DrawArrow(position + direction * 0.5f, direction.normalized, 0.7f, 0.22f);
                    }
                }

                if (waypoint.WaitSeconds > 0.01f)
                {
                    Handles.Label(position + Vector3.up * 0.55f, $"停留 {waypoint.WaitSeconds:F1}s");
                }
            }
        }

        private static void DrawVision(GuardController guard, VisionSensor sensor)
        {
            // 传感器由 CacheSensors 传入，而不是读 guard.Vision：Edit Mode 下 Awake 没跑，后者恒为 null。
            if (sensor == null || sensor.Config == null) return;
            if (!sensor.isActiveAndEnabled) return;

            GuardPerceptionConfigSO config = sensor.Config;

            // 扇形贴地画（与 VisionCone 的贴地 Mesh 一致），俯视时最容易读。
            Vector3 eye = sensor.transform.position;
            eye.y = guard.transform.position.y + 0.05f;

            Vector3 forward = sensor.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) return;
            forward.Normalize();

            float halfAngle = config.HalfFieldAngleDegrees;

            Handles.color = SolidConeColor;
            DrawSector(eye, forward, halfAngle, config.SolidRange);

            Handles.color = DashedConeColor;
            DrawSector(eye, forward, halfAngle, config.DashedRange);
        }

        private static void DrawSector(Vector3 eye, Vector3 forward, float halfAngle, float radius)
        {
            Vector3 leftDirection = Quaternion.Euler(0f, -halfAngle, 0f) * forward;
            Vector3 rightDirection = Quaternion.Euler(0f, halfAngle, 0f) * forward;

            Handles.DrawLine(eye, eye + leftDirection * radius);
            Handles.DrawLine(eye, eye + rightDirection * radius);

            Handles.DrawWireArc(eye, Vector3.up, leftDirection, halfAngle * 2f, radius, 1f);
        }

        private static void DrawArrow(Vector3 position, Vector3 direction, float length, float headSize)
        {
            if (direction.sqrMagnitude < 1e-4f) return;

            Vector3 tip = position + direction * length;
            Handles.DrawLine(position, tip);

            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            Handles.DrawLine(tip, tip - direction * headSize + side * headSize * 0.6f);
            Handles.DrawLine(tip, tip - direction * headSize - side * headSize * 0.6f);
        }
    }
}
#endif
