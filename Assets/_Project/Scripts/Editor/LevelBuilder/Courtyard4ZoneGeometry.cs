using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 4 区庭院的墙体、掩体、灯笼、草丛坐标表。坐标与 <c>Courtyard4ZoneSpec</c> 同源，一字未改。
    /// </summary>
    public static partial class Courtyard4ZoneSpec
    {
        // ============================================================
        // 5. 墙体清单（Layer: Obstacle(6), 仅挂 BoxCollider, 净门洞 4.0m）
        // ============================================================
        public static readonly BoxSpec[] Walls =
        {
            // --- 外围四面封口墙 ---
            new BoxSpec("Wall_Outer_West",  -28.3f,   0.0f, WallThickness, WallHeight, 37.2f),
            new BoxSpec("Wall_Outer_East",   20.3f,   0.0f, WallThickness, WallHeight, 37.2f),
            new BoxSpec("Wall_Outer_South",  -4.0f, -18.3f, 48.0f,         WallHeight, WallThickness),
            new BoxSpec("Wall_Outer_North",  -4.0f,  18.3f, 48.0f,         WallHeight, WallThickness),

            // --- 1区 与 4区 视觉隔离双墙 ---
            new BoxSpec("Wall_Z1_North", -18.0f, -1.7f, 20.0f, WallHeight, WallThickness),
            new BoxSpec("Wall_Z4_South", -18.0f,  1.7f, 20.0f, WallHeight, WallThickness),

            // --- 1区 → 2区 隔墙与走廊（门洞 Z: -12 ~ -8） ---
            new BoxSpec("Wall_Z1_East_South", -7.7f, -15.0f, WallThickness, WallHeight, 6.0f),
            new BoxSpec("Wall_Z1_East_North", -7.7f,  -4.7f, WallThickness, WallHeight, 6.6f),
            new BoxSpec("Wall_Z2_West_South", -4.3f, -15.0f, WallThickness, WallHeight, 6.0f),
            new BoxSpec("Wall_Z2_West_North", -4.3f,  -4.7f, WallThickness, WallHeight, 6.6f),
            new BoxSpec("Wall_Corr12_South",  -6.0f, -12.3f, 4.0f,          WallHeight, WallThickness),
            new BoxSpec("Wall_Corr12_North",  -6.0f,  -7.7f, 4.0f,          WallHeight, WallThickness),

            // --- 2区 → 3区 双门洞隔墙与双走廊（西门 X: -2 ~ 2，东门 X: 10 ~ 14） ---
            new BoxSpec("Wall_Z2_North_Left",  -3.3f, -1.7f, 2.6f, WallHeight, WallThickness),
            new BoxSpec("Wall_Z2_North_Mid",    6.0f, -1.7f, 8.0f, WallHeight, WallThickness),
            new BoxSpec("Wall_Z2_North_Right", 17.0f, -1.7f, 6.0f, WallHeight, WallThickness),

            new BoxSpec("Wall_Z3_South_Left",  -3.3f,  1.7f, 2.6f, WallHeight, WallThickness),
            new BoxSpec("Wall_Z3_South_Mid",    6.0f,  1.7f, 8.0f, WallHeight, WallThickness),
            new BoxSpec("Wall_Z3_South_Right", 17.0f,  1.7f, 6.0f, WallHeight, WallThickness),

            new BoxSpec("Wall_Corr23W_West",  -2.3f, 0.0f, WallThickness, WallHeight, 4.0f),
            new BoxSpec("Wall_Corr23W_East",   2.3f, 0.0f, WallThickness, WallHeight, 4.0f),
            new BoxSpec("Wall_Corr23E_West",   9.7f, 0.0f, WallThickness, WallHeight, 4.0f),
            new BoxSpec("Wall_Corr23E_East",  14.3f, 0.0f, WallThickness, WallHeight, 4.0f),

            // --- 3区 → 4区 隔墙与走廊（门洞 Z: 8 ~ 12） ---
            new BoxSpec("Wall_Z3_West_South", -4.3f,  4.7f, WallThickness, WallHeight, 6.6f),
            new BoxSpec("Wall_Z3_West_North", -4.3f, 15.0f, WallThickness, WallHeight, 6.0f),
            new BoxSpec("Wall_Z4_East_South", -7.7f,  4.7f, WallThickness, WallHeight, 6.6f),
            new BoxSpec("Wall_Z4_East_North", -7.7f, 15.0f, WallThickness, WallHeight, 6.0f),
            new BoxSpec("Wall_Corr34_South",  -6.0f,  7.7f, 4.0f,          WallHeight, WallThickness),
            new BoxSpec("Wall_Corr34_North",  -6.0f, 12.3f, 4.0f,          WallHeight, WallThickness),
        };

        // ============================================================
        // 6. 掩体与地标（Layer: Obstacle(6), 高度 >= 1.2m 防翻越）
        // ============================================================
        public static readonly BoxSpec[] Props =
        {
            new BoxSpec("Prop_Crate_1A",  -15.0f, -13.0f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Barrel_1A", -26.5f, -16.5f, 1.4f, 1.2f, 1.4f),

            new BoxSpec("Prop_Rockery_2A",  6.0f, -10.0f, 4.0f, 2.2f, 4.0f),
            new BoxSpec("Prop_Crate_2A",   -2.8f,  -6.5f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Crate_2B",   15.0f, -11.0f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Barrel_2A",  18.5f, -16.5f, 1.6f, 1.2f, 1.4f),

            new BoxSpec("Prop_Crate_3A",   -2.5f,  4.5f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Crate_3B",   14.0f,  4.0f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Pillar_3A",  16.5f, 10.0f, 2.2f, 2.4f, 2.2f),

            new BoxSpec("Prop_Crate_4A",  -19.0f,  9.0f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Crate_4B",  -14.0f,  9.0f, 1.2f, 1.2f, 1.2f),
            new BoxSpec("Prop_Barrel_4A", -26.5f,  3.5f, 1.6f, 1.2f, 1.4f),
        };

        // ============================================================
        // 7. 灯笼路标（Layer: Obstacle(6), CapsuleCollider r=0.15 h=2.4）
        // ============================================================
        public static readonly LanternSpec[] Lanterns =
        {
            new LanternSpec("Prop_Lantern_1A",  -9.0f,  -7.2f, true),
            new LanternSpec("Prop_Lantern_1B", -22.0f, -15.5f, false),
            new LanternSpec("Prop_Lantern_2A",  -2.5f,  -2.8f, true),
            new LanternSpec("Prop_Lantern_2B",  14.8f,  -2.8f, true),
            new LanternSpec("Prop_Lantern_3A",  -2.8f,   7.2f, true),
            new LanternSpec("Prop_Lantern_3B",  18.0f,  15.5f, false),
            new LanternSpec("Prop_Lantern_4A", -23.5f,  13.5f, true),
            new LanternSpec("Prop_Lantern_4B",  -9.0f,  13.0f, false),
        };

        // ============================================================
        // 8. 草丛（Layer: Bush(7), IsTrigger=true, NavMesh 烘焙必须排除）
        // ============================================================
        public static readonly BoxSpec[] Bushes =
        {
            new BoxSpec("Bush_1A", -21.0f,  -5.0f, 4.0f, 2.0f, 3.0f),
            new BoxSpec("Bush_2A",   3.0f, -15.0f, 4.0f, 2.0f, 3.0f),
            new BoxSpec("Bush_3A",  -1.0f,  12.5f, 4.0f, 2.0f, 3.0f),
            new BoxSpec("Bush_4A", -13.0f,  15.5f, 4.0f, 2.0f, 3.0f),
        };
    }
}
