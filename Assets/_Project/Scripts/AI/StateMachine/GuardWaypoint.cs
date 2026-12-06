using System;
using UnityEngine;

namespace RTT.AI.StateMachine
{
    /// <summary>
    /// 一个巡逻路点。位置、停留时长、到达后朝向都在场景里直接配，不需要额外资产。
    /// <para>
    /// 巡逻按数组顺序<b>往返</b>：走到最后一个点后原路返回，不首尾直连。
    /// </para>
    /// <para>
    /// 朝向用欧拉角存（只取 Y）：比存 Quaternion 更好读，复制粘贴到 Transform 里也直观。
    /// 填 <c>(0,0,0)</c> 表示"朝向下一个路点"，站岗/单路点情况则回退到初始朝向。
    /// </para>
    /// </summary>
    [Serializable]
    public struct GuardWaypoint
    {
        [Tooltip("路点世界坐标（Y 取守卫脚底高度即可，agent 会自动贴合 NavMesh）。\n第 0 个点是巡逻起点，建议放在守卫脚下。")]
        public Vector3 Position;

        [Min(0f)]
        [Tooltip("到达该点后停留的秒数。停留期间保持抵达时的朝向，不转身。\n填 0 表示不停顿，直接进入转身 / 出发。\n第 0 个点的时长同时也是开局的等待时间：进入 Patrol 时先站在起点等这么久再出发。")]
        public float WaitSeconds;

        [Tooltip("停留结束、出发前转向的朝向（欧拉角，仅 Y 生效）。\n填 (0,0,0) 表示转向下一个路点方向；往返巡逻时即折返方向。")]
        public Vector3 LookEuler;
    }
}
