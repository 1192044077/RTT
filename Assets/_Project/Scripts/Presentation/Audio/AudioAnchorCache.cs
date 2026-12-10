using RTT.AI.Perception;
using RTT.Core;
using RTT.Gameplay.Units;
using UnityEngine;

namespace RTT.Presentation.Audio
{
    /// <summary>
    /// 守卫 ID / 英雄 ID → 场景锚点 的一次性查找表。
    /// <para>
    /// 存在的理由：<see cref="RTT.Core.Events.GuardStateChangedEvent"/> 只带 GuardId 不带坐标，
    /// 而警戒音要贴着守卫响，所以在开场扫一次场景建表，运行期只做线性查找。
    /// </para>
    /// <para>
    /// 场景里守卫只有个位数、英雄固定两名，用数组比字典少一次哈希与装箱，也避免了 Update 内的分配。
    /// </para>
    /// </summary>
    internal sealed class AudioAnchorCache
    {
        private Transform[] _heroAnchors;
        private int[] _guardIds;
        private Transform[] _guardAnchors;
        private int _guardCount;

        /// <summary>开场调用一次：扫 HeroUnit 与 VisionSensor。</summary>
        public void Build()
        {
            _heroAnchors = new Transform[2];

            HeroUnit[] heroes = Object.FindObjectsOfType<HeroUnit>();
            for (int i = 0; i < heroes.Length; i++)
            {
                int index = (int)heroes[i].Id;
                if (index >= 0 && index < _heroAnchors.Length)
                {
                    _heroAnchors[index] = heroes[i].transform;
                }
            }

            VisionSensor[] sensors = Object.FindObjectsOfType<VisionSensor>();
            _guardIds = new int[sensors.Length];
            _guardAnchors = new Transform[sensors.Length];
            _guardCount = sensors.Length;

            for (int i = 0; i < sensors.Length; i++)
            {
                _guardIds[i] = sensors[i].GuardId;
                _guardAnchors[i] = sensors[i].transform;
            }
        }

        /// <summary>取守卫位置；找不到时退回 fallback（通常是宿主物体自身坐标）。</summary>
        public Vector3 GuardPosition(int guardId, Vector3 fallback)
        {
            for (int i = 0; i < _guardCount; i++)
            {
                if (_guardIds[i] != guardId) continue;
                Transform anchor = _guardAnchors[i];
                return anchor != null ? anchor.position : fallback;
            }

            return fallback;
        }

        /// <summary>取英雄位置；找不到时退回 fallback。</summary>
        public Vector3 HeroPosition(HeroId hero, Vector3 fallback)
        {
            if (_heroAnchors == null) return fallback;

            int index = (int)hero;
            if (index < 0 || index >= _heroAnchors.Length) return fallback;

            Transform anchor = _heroAnchors[index];
            return anchor != null ? anchor.position : fallback;
        }
    }
}
