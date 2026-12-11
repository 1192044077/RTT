using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 4 区庭院的 10 名守卫巡逻路线与 NavMesh 连通性采样点。坐标与设计表同源，一字未改。
    /// </summary>
    public static partial class Courtyard4ZoneSpec
    {
        // ============================================================
        // 9. 10 名守卫与巡逻路点
        // ============================================================
        public static readonly GuardSpec[] Guards =
        {
            new GuardSpec("Guard_1A_Static", -18.0f, -10.0f, 90f, false),
            new GuardSpec(
                "Guard_1B_Patrol", -11.0f, -5.0f, 180f, false,
                new WaypointSpec("WP_1A", -11.0f,  -5.0f),
                new WaypointSpec("WP_1B", -11.0f, -15.0f)
            ),

            new GuardSpec("Guard_2A_Static_Lookout", 12.0f, -4.0f, 180f, false),
            new GuardSpec(
                "Guard_2B_Patrol", 0.0f, -5.0f, 180f, false,
                new WaypointSpec("WP_2A", 0.0f,  -5.0f),
                new WaypointSpec("WP_2B", 0.0f, -15.0f)
            ),

            new GuardSpec("Guard_3A_MutualA",  3.0f, 12.0f, 125f, false),
            new GuardSpec("Guard_3B_MutualB", 11.0f,  6.0f, 305f, false),
            new GuardSpec(
                "Guard_3C_Patrol", 0.0f, 15.5f, 90f, false,
                new WaypointSpec("WP_3A",  0.0f, 15.5f),
                new WaypointSpec("WP_3B", 16.0f, 15.5f)
            ),

            new GuardSpec(
                "Guard_4A_Target_Red", -18.0f, 13.0f, 90f, true,
                new WaypointSpec("WP_4A", -18.0f, 13.0f),
                new WaypointSpec("WP_4B", -12.0f, 13.0f)
            ),
            new GuardSpec("Guard_4B_Static", -10.0f, 6.0f, 315f, false),
            new GuardSpec(
                "Guard_4C_Patrol_Escort", -22.0f, 6.0f, 90f, false,
                new WaypointSpec("WP_4C", -22.0f,  6.0f),
                new WaypointSpec("WP_4D", -16.0f,  5.0f),
                new WaypointSpec("WP_4E", -22.0f, 14.0f)
            ),
        };

        // ============================================================
        // 10. NavMesh 连通性自动验收采样点
        // ============================================================
        public static readonly (string Label, Vector3 Position)[] NavMeshValidationPoints =
        {
            ("Door_1To2",       new Vector3(-6.0f,  0f, -10.0f)),
            ("Door_2To3_West",  new Vector3( 0.0f,  0f,   0.0f)),
            ("Door_2To3_East",  new Vector3(12.0f,  0f,   0.0f)),
            ("Door_3To4",       new Vector3(-6.0f,  0f,  10.0f)),
            ("Bush_1A_Center",  new Vector3(-21.0f, 0f,  -5.0f)),
            ("Bush_2A_Center",  new Vector3(  3.0f, 0f, -15.0f)),
            ("Bush_3A_Center",  new Vector3( -1.0f, 0f,  12.5f)),
            ("Bush_4A_Center",  new Vector3(-13.0f, 0f,  15.5f)),
            ("Extraction_Mid",  new Vector3(-26.0f, 0f,  10.0f)),
        };
    }
}
