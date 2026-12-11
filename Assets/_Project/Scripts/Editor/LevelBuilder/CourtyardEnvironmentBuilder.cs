using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

namespace RTT.EditorTools.LevelBuilder
{
    /// <summary>
    /// 生成 4 区庭院的环境静态部分：地面、墙体、掩体、灯笼、草丛。
    /// <para>
    /// 所有 Box 都按"父节点定位 + 子节点出视觉"的套路：父节点强制 <c>localScale = one</c> 只挂 BoxCollider，
    /// 视觉 Cube 放子节点并按尺寸缩放。这样碰撞体的底面严格贴 Y = 0，不会出现"半个箱子埋进地里"。
    /// </para>
    /// </summary>
    internal static class CourtyardEnvironmentBuilder
    {
        private const float LanternRadius = 0.15f;
        private const float LanternHeight = 2.4f;

        internal static Transform Build(Transform root, Material wallMaterial, Material bushMaterial)
        {
            Transform env = CourtyardLevelBuilder.EnsureChild(root, "Environment");

            // 地面要跨重建复用（它身上挂着 NavMeshSurface），先拎到场景根躲过下面的清空。
            GameObject groundHost = FindExistingGround(env);
            if (groundHost != null) groundHost.transform.SetParent(null, false);

            CourtyardLevelBuilder.ClearChildren(env);

            // NavMeshSurface 必须留在 Ground 上（后续烘焙用它），其余容器单独分层放，便于排查。
            Transform walls = CourtyardLevelBuilder.EnsureChild(env, "Walls");
            Transform props = CourtyardLevelBuilder.EnsureChild(env, "Props");
            Transform lanterns = CourtyardLevelBuilder.EnsureChild(env, "Lanterns");
            Transform bushes = CourtyardLevelBuilder.EnsureChild(env, "Bushes");

            foreach (Courtyard4ZoneSpec.BoxSpec spec in Courtyard4ZoneSpec.Walls)
            {
                CreateBox(walls, spec, Courtyard4ZoneSpec.LayerObstacle, false, wallMaterial);
            }

            foreach (Courtyard4ZoneSpec.BoxSpec spec in Courtyard4ZoneSpec.Props)
            {
                CreateBox(props, spec, Courtyard4ZoneSpec.LayerObstacle, false, wallMaterial);
            }

            foreach (Courtyard4ZoneSpec.LanternSpec spec in Courtyard4ZoneSpec.Lanterns)
            {
                CreateLantern(lanterns, spec, wallMaterial);
            }

            foreach (Courtyard4ZoneSpec.BoxSpec spec in Courtyard4ZoneSpec.Bushes)
            {
                CreateBox(bushes, spec, Courtyard4ZoneSpec.LayerBush, true, bushMaterial);
            }

            return BuildGround(env, groundHost);
        }

        /// <summary>优先认 <c>Environment/Ground</c>，首次运行时退回到原场景里的 <c>Plane</c>。</summary>
        private static GameObject FindExistingGround(Transform env)
        {
            Transform existing = env.Find("Ground");
            if (existing != null) return existing.gameObject;

            return GameObject.Find("Plane");
        }

        /// <summary>
        /// 复用场景里那块带 <see cref="NavMeshSurface"/> 的 Plane（找不到才新建），
        /// 这样烘焙设置与 GroundClickMask 的点击面都保持原样。
        /// </summary>
        private static Transform BuildGround(Transform env, GameObject ground)
        {
            if (ground == null)
            {
                ground = GameObject.CreatePrimitive(PrimitiveType.Plane);

                Collider primitiveCollider = ground.GetComponent<Collider>();
                if (primitiveCollider != null) Object.DestroyImmediate(primitiveCollider);

                ground.AddComponent<MeshCollider>();
                ground.AddComponent<NavMeshSurface>();
            }

            ground.name = "Ground";
            ground.layer = Courtyard4ZoneSpec.LayerGround;
            ground.transform.SetParent(env, false);
            ground.transform.position = Courtyard4ZoneSpec.GroundCenter;
            ground.transform.localRotation = Quaternion.identity;

            // Unity 内置 Plane 是 10x10 单位，按目标尺寸换算缩放比。
            ground.transform.localScale = new Vector3(
                Courtyard4ZoneSpec.GroundSize.x / 10f,
                1f,
                Courtyard4ZoneSpec.GroundSize.z / 10f);

            return ground.transform;
        }

        private static GameObject CreateBox(
            Transform parent,
            Courtyard4ZoneSpec.BoxSpec spec,
            int layer,
            bool isTrigger,
            Material material)
        {
            var go = new GameObject(spec.Name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.position = spec.Center;
            go.transform.localRotation = Quaternion.Euler(0f, spec.Yaw, 0f);

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, spec.Size.y * 0.5f, 0f);
            box.size = spec.Size;
            box.isTrigger = isTrigger;

            CreateVisual(go.transform, spec.Size, material);
            return go;
        }

        private static void CreateLantern(Transform parent, Courtyard4ZoneSpec.LanternSpec spec, Material material)
        {
            var go = new GameObject(spec.Name);
            go.layer = Courtyard4ZoneSpec.LayerObstacle;
            go.transform.SetParent(parent, false);
            go.transform.position = spec.Position;

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = LanternRadius;
            capsule.height = LanternHeight;
            capsule.center = new Vector3(0f, LanternHeight * 0.5f, 0f);

            CreateVisual(go.transform, new Vector3(LanternRadius * 2f, LanternHeight, LanternRadius * 2f), material);

            if (!spec.AddWarmLight) return;

            var lightGo = new GameObject("Light");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, LanternHeight, 0f);

            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.38f, 1f);
            light.range = 5f;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
        }

        private static void CreateVisual(Transform parent, Vector3 size, Material material)
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";

            // 关键：遮挡判定是按 Renderer 所在物体的层过滤的。
            // CreatePrimitive 生成的对象在 Default(0) 层，若只给父节点设了 Obstacle/Bush，
            // 这面墙在 X-Ray 遮挡图里等于不存在 —— 人就永远不出剪影。必须同步到视觉子物体。
            visual.layer = parent.gameObject.layer;

            Collider primitiveCollider = visual.GetComponent<Collider>();
            if (primitiveCollider != null) Object.DestroyImmediate(primitiveCollider);

            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            visual.transform.localScale = size;

            var renderer = visual.GetComponent<MeshRenderer>();
            if (material != null) renderer.sharedMaterial = material;

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        /// <summary>取场景里旧白盒物体的材质，换模型时视觉风格保持一致。</summary>
        internal static Material FindLegacyMaterial(string objectName, Material fallback)
        {
            GameObject legacy = GameObject.Find(objectName);
            if (legacy == null) return fallback;

            var renderer = legacy.GetComponent<MeshRenderer>();
            return renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial : fallback;
        }
    }
}
