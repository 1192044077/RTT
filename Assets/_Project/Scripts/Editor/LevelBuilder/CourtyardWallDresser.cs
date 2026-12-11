using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 把白盒墙体（<c>Environment/Walls</c> 下带 BoxCollider 的段）重新"打扮"成 template 套件的模组墙。
    /// <para>
    /// 关键取舍：
    /// ① <b>只换视觉、不碰碰撞</b>——每段墙的 BoxCollider 就是 NavMesh / 视线 / 自检的真值，重建时只删子物体；
    /// ② 模型原尺寸是 4m 长 / 4.15m 高 / 2m 厚，这里按段长做等比拉长，厚度与高度都压到与碰撞盒一致（0.6 × 3.0），
    ///    保证"看见的墙 = 挡人的墙"，也避免 4m 高的墙在 45° 镜头下把整条走廊遮死；
    /// ③ 模型枢轴在<b>底面</b>，放置高度必须取碰撞盒底面（不是中心），否则整排墙会浮空 1.5m。
    /// </para>
    /// </summary>
    internal static class CourtyardWallDresser
    {
        private const string ArtFolder = "Assets/_Project/Art/3d/Scene/";

        private const float TargetHeight = 3.0f;
        private const float MinLengthForFullModule = 3.2f;
        private const int DetailEvery = 3;

        internal struct Result
        {
            internal int Segments;
            internal int Modules;
            internal int Posts;
        }

        /// <summary>重拼整个 Walls 容器。返回统计，供菜单打印。</summary>
        internal static Result Dress(Transform wallsRoot)
        {
            Result result = new Result();
            if (wallsRoot == null) return result;

            GameObject moduleWall = Load("template-wall");
            GameObject moduleHalf = Load("template-wall-half");
            GameObject moduleDetail = Load("template-wall-detail-a");
            GameObject moduleTop = Load("template-wall-top");
            GameObject moduleCorner = Load("template-wall-corner");

            if (moduleWall == null || moduleHalf == null || moduleDetail == null ||
                moduleTop == null || moduleCorner == null)
            {
                return result;
            }

            // 先把所有段的包围盒收齐：判断"墙端是不是已经顶到别的墙"要用到。
            int count = wallsRoot.childCount;
            var segments = new GameObject[count];
            var boxes = new Bounds[count];
            int valid = 0;

            for (int i = 0; i < count; i++)
            {
                Transform child = wallsRoot.GetChild(i);
                BoxCollider box = child.GetComponent<BoxCollider>();
                if (box == null) continue;

                segments[valid] = child.gameObject;
                boxes[valid] = box.bounds;
                valid++;
            }

            result.Segments = valid;

            for (int i = 0; i < valid; i++)
            {
                GameObject segment = segments[i];
                BoxCollider box = segment.GetComponent<BoxCollider>();

                // 上一轮的模组（含转角柱）全删掉；白盒的 Visual 在第一次拼装时已删。
                var kids = new System.Collections.Generic.List<GameObject>();
                foreach (Transform child in segment.transform) kids.Add(child.gameObject);
                foreach (GameObject kid in kids) Object.DestroyImmediate(kid);

                DressSegment(segment, box, boxes, i, moduleWall, moduleHalf, moduleDetail, moduleTop,
                    moduleCorner, ref result);
            }

            return result;
        }

        private static void DressSegment(
            GameObject segment, BoxCollider box, Bounds[] boxes, int selfIndex,
            GameObject moduleWall, GameObject moduleHalf, GameObject moduleDetail,
            GameObject moduleTop, GameObject moduleCorner, ref Result result)
        {
            Vector3 size = box.size;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z;
            float thickness = alongX ? size.z : size.x;

            Vector3 center = segment.transform.position + box.center;
            float floorY = center.y - size.y * 0.5f;
            Quaternion rotation = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            bool outer = segment.name.IndexOf("Outer", System.StringComparison.Ordinal) >= 0;
            bool shortWall = length < MinLengthForFullModule;

            GameObject baseModel = shortWall ? moduleHalf : (outer ? moduleTop : moduleWall);
            float nativeLength = shortWall ? 2f : 4f;
            float nativeThickness = shortWall ? 1.807f : (outer ? 0.618f : 2f);
            float nativeHeight = shortWall ? 4.15f : (outer ? 4.5f : 4.15f);

            int modules = Mathf.Max(1, Mathf.RoundToInt(length / nativeLength));
            float moduleLength = length / modules;
            float scaleX = moduleLength / nativeLength;
            float scaleZ = thickness / nativeThickness;
            float scaleY = TargetHeight / nativeHeight;

            Vector3 axis = rotation * Vector3.right;
            Vector3 thicknessAxis = rotation * Vector3.forward;
            Vector3 start = new Vector3(center.x, floorY, center.z)
                            - axis * (length * 0.5f) + thicknessAxis * (thickness * 0.5f);

            for (int i = 0; i < modules; i++)
            {
                GameObject model = baseModel;
                float sy = scaleY;

                // 每 DetailEvery 个模组换一个带壁柱的，墙体不至于一片平板。
                if (baseModel == moduleWall && (i % DetailEvery) == DetailEvery - 1)
                {
                    model = moduleDetail;
                    sy = TargetHeight / 4.23f;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model, segment.transform);
                instance.name = "m_" + model.name.Replace("template-wall", "w");
                instance.transform.position = start + axis * (moduleLength * (i + 0.5f));
                instance.transform.rotation = rotation;
                instance.transform.localScale = new Vector3(scaleX, sy, scaleZ);

                StripAndLayer(instance);
                result.Modules++;
            }

            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 point = new Vector3(center.x, 0f, center.z) + axis * (length * 0.5f * end);
                if (IsInsideOtherWall(point, boxes, selfIndex)) continue;

                // 转角柱往墙里收半个、厚度压成与墙一致：不往门洞里伸，也不会被角色穿模。
                GameObject post = (GameObject)PrefabUtility.InstantiatePrefab(moduleCorner, segment.transform);
                post.name = "m_corner";
                post.transform.position = new Vector3(point.x, floorY, point.z)
                                          + thicknessAxis * (thickness * 0.5f) - axis * (0.5f * end);
                post.transform.rotation = rotation;
                post.transform.localScale = new Vector3(1f, TargetHeight / 4.05f, thickness);

                StripAndLayer(post);
                result.Posts++;
            }
        }

        private static bool IsInsideOtherWall(Vector3 point, Bounds[] boxes, int selfIndex)
        {
            for (int i = 0; i < boxes.Length; i++)
            {
                if (i == selfIndex) continue;

                Bounds b = boxes[i];
                if (point.x > b.min.x + 0.02f && point.x < b.max.x - 0.02f &&
                    point.z > b.min.z + 0.02f && point.z < b.max.z - 0.02f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>模组只做视觉：删掉模型自带的碰撞体（否则会和白盒 BoxCollider 双份挡路），整棵子树归到 Obstacle 层。</summary>
        private static void StripAndLayer(GameObject instance)
        {
            Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) Object.DestroyImmediate(colliders[i]);
            }

            Transform[] transforms = instance.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                transforms[i].gameObject.layer = Courtyard4ZoneSpec.LayerObstacle;
            }
        }

        private static GameObject Load(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(ArtFolder + fileName + ".fbx");
        }
    }
}
