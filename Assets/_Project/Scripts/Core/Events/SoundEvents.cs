using UnityEngine;

namespace RTT.Core.Events
{
    /// <summary>
    /// 声音事件广播（脚步 / 投石 / 枪声）。
    /// <para>
    /// 听觉传感器的消费顺序固定为：距离剔除 → NavMesh 路径长度防穿墙校验 → 进入 Suspicious。
    /// 刻意不携带发声者身份：守卫调查的是声音落点，不追踪是谁发出的。
    /// </para>
    /// </summary>
    public readonly struct SoundEmittedEvent
    {
        /// <summary>发声点的世界坐标（投石为落点，脚步为英雄脚下）。</summary>
        public readonly Vector3 Position;

        /// <summary>传播半径，米。距离超出该值直接忽略。</summary>
        public readonly float Radius;

        /// <summary>声音类型，默认只影响表现层特效，不改变听觉判定。</summary>
        public readonly SoundType Type;

        public SoundEmittedEvent(Vector3 position, float radius, SoundType type)
        {
            Position = position;
            Radius = radius;
            Type = type;
        }
    }
}
