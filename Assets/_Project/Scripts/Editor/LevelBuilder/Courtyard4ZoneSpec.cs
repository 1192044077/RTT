using System;
using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 4 区 U 型庭院完整教学关（54x42m 地面，48x36m 可玩区，10 名守卫）纯数据规范。
    /// 所有坐标为世界坐标 (X, 0, Z)，墙体/掩体底部严格对齐 Y = 0。
    /// <para>
    /// 只放结构定义、常量与"起/合"两端的点位；墙体与掩体在 <c>Courtyard4ZoneGeometry</c>，
    /// 守卫与校验点在 <c>Courtyard4ZoneActors</c>。拆成 partial 只为守住 250 行红线，坐标一字未改。
    /// </para>
    /// </summary>
    public static partial class Courtyard4ZoneSpec
    {
        // ============================================================
        // 1. 工程常量与资产路径
        // ============================================================
        // 团结引擎的场景扩展名是 .scene（不是 .unity），另存路径跟随引擎，避免产出打不开的文件。
        public const string TargetScenePath = "Assets/_Project/Scenes/Level_Courtyard_4Zone.scene";
        public const string RootObjectName = "Level_Courtyard";

        public const int LayerGround = 3;
        public const int LayerObstacle = 6;
        public const int LayerBush = 7;

        public const string GuardPerceptionAssetPath = "Assets/_Project/Data/Courtyard_GuardPerception.asset";
        public const string GuardConfigAssetPath = "Assets/_Project/Data/Courtyard_GuardConfig.asset";
        public const string CameraConfigAssetPath = "Assets/_Project/Data/Courtyard_CameraConfig.asset";
        public const string HeroBladeConfigAssetPath = "Assets/_Project/Data/Courtyard_HeroConfig_Blade.asset";
        public const string HeroCrowConfigAssetPath = "Assets/_Project/Data/Courtyard_HeroConfig_Crow.asset";

        // 地图地面与相机边界（外墙内侧 X: -28..20, Z: -18..18；外墙实体在 x=-28.3 / 20.3、z=±18.3）
        public static readonly Vector3 GroundCenter = new Vector3(-4f, 0f, 0f);
        public static readonly Vector3 GroundSize = new Vector3(54f, 0.2f, 42f);
        public static readonly Vector2 CameraBoundsMinXZ = new Vector2(-28f, -18f);
        public static readonly Vector2 CameraBoundsMaxXZ = new Vector2(20f, 18f);

        public const float WallThickness = 0.6f;
        public const float WallHeight = 3.0f;

        /// <summary>守卫 / 英雄根节点在胶囊中心，胶囊高 2m → 站立高度基准 y = 1。</summary>
        public const float ActorGroundY = 1.0f;

        // ============================================================
        // 2. 数据结构
        // ============================================================
        public readonly struct BoxSpec
        {
            public readonly string Name;
            public readonly Vector3 Center; // 底面中心坐标 (X, 0, Z)
            public readonly Vector3 Size;   // BoxCollider 尺寸 (W, H, D)
            public readonly float Yaw;

            public BoxSpec(string name, float x, float z, float sizeX, float sizeY, float sizeZ, float yaw = 0f)
            {
                Name = name;
                Center = new Vector3(x, 0f, z);
                Size = new Vector3(sizeX, sizeY, sizeZ);
                Yaw = yaw;
            }
        }

        public readonly struct LanternSpec
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly bool AddWarmLight;

            public LanternSpec(string name, float x, float z, bool addWarmLight = true)
            {
                Name = name;
                Position = new Vector3(x, 0f, z);
                AddWarmLight = addWarmLight;
            }
        }

        public readonly struct ZoneMarkerSpec
        {
            public readonly string Name;
            public readonly Vector3 Position;

            public ZoneMarkerSpec(string name, float x, float z)
            {
                Name = name;
                Position = new Vector3(x, 0f, z);
            }
        }

        public readonly struct HeroSpawnSpec
        {
            public readonly string Name;
            public readonly string ConfigAssetPath;
            public readonly Vector3 Position;
            public readonly float Yaw;

            public HeroSpawnSpec(string name, string configAssetPath, float x, float z, float yaw)
            {
                Name = name;
                ConfigAssetPath = configAssetPath;
                Position = new Vector3(x, 0f, z);
                Yaw = yaw;
            }
        }

        public readonly struct WaypointSpec
        {
            public readonly string Name;
            public readonly Vector3 WorldPosition;

            public WaypointSpec(string name, float x, float z)
            {
                Name = name;
                WorldPosition = new Vector3(x, 0f, z);
            }
        }

        public readonly struct GuardSpec
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly bool IsRedTarget;
            public readonly WaypointSpec[] Waypoints;

            public GuardSpec(string name, float x, float z, float yaw, bool isRedTarget = false, params WaypointSpec[] waypoints)
            {
                Name = name;
                Position = new Vector3(x, 0f, z);
                Yaw = yaw;
                IsRedTarget = isRedTarget;
                Waypoints = waypoints ?? Array.Empty<WaypointSpec>();
            }
        }

        // ============================================================
        // 3. 分区标记
        // ============================================================
        public static readonly ZoneMarkerSpec[] Zones =
        {
            new ZoneMarkerSpec("Zone_1_Entry", -18f, -10f),
            new ZoneMarkerSpec("Zone_2_EastCloister", 8f, -10f),
            new ZoneMarkerSpec("Zone_3_CentralCourtyard", 8f, 10f),
            new ZoneMarkerSpec("Zone_4_InnerSanctum", -18f, 10f),
        };

        // ============================================================
        // 4. 英雄出生点与撤离区
        // ============================================================
        public static readonly HeroSpawnSpec[] Heroes =
        {
            new HeroSpawnSpec("Hero_Blade", HeroBladeConfigAssetPath, -25f, -11f, 90f),
            new HeroSpawnSpec("Hero_Crow", HeroCrowConfigAssetPath, -25f, -9f, 90f),
        };

        public static readonly BoxSpec ExtractionZone =
            new BoxSpec("ExtractionZone", -26f, 10f, 4.0f, 2.5f, 6.0f);
    }
}
