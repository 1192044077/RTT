using UnityEngine;
using UnityEngine.AI;

namespace RTT.Gameplay.Level
{
    // 场景中的 Agent 默认禁用，等 NavMeshSurface (-102) 注册网格后，
    // 在 HeroMotor 和 GuardController (0) 初始化前启用一次。
    [DefaultExecutionOrder(-101)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class LevelNavigationStartup : MonoBehaviour
    {
        private void Awake()
        {
            if (!TryGetComponent<NavMeshAgent>(out var agent))
                return;

            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                agent.enabled = false;
                Debug.LogError($"[Navigation] {name} 未能绑定关卡导航网格，请检查出生点和烘焙数据。", this);
            }
        }
    }
}
