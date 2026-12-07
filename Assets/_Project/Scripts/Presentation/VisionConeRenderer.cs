using RTT.AI.Perception;
using RTT.Core;
using RTT.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace RTT.Presentation
{
    /// <summary>
    /// 视野锥贴地 Mesh 的表现层驱动：读取 <see cref="VisionSensor"/> 缓存好的扇形端点，
    /// 每帧原地更新一张扇形网格，并同步材质上的警戒值与双区距离。
    /// <para>
    /// 性能约定：
    /// 1. 顶点数组与索引数组只在初始化（或采样数变化）时分配，LateUpdate 里只写不分配；
    /// 2. 不调用 RecalculateBounds / RecalculateNormals —— 包围盒按最大半径手算，Shader 是无光照的，不需要法线；
    /// 3. 材质属性全部走 <see cref="Shader.PropertyToID"/> 缓存，不在帧内拼字符串。
    /// </para>
    /// <para>
    /// 双区（实线 / 虚线）由 Shader 按"到眼睛的距离"分段着色，本组件只提供一张完整扇形，
    /// 避免两套几何在交界处产生接缝。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VisionConeRenderer : MonoBehaviour
    {
        private const string MeshName = "VisionConeMesh";

        private static readonly int AwarenessId = Shader.PropertyToID("_Awareness");
        private static readonly int EyePositionId = Shader.PropertyToID("_EyePosition");
        private static readonly int SolidRangeId = Shader.PropertyToID("_SolidRange");
        private static readonly int DashedRangeId = Shader.PropertyToID("_DashedRange");

        [Header("引用")]
        [SerializeField]
        [Tooltip("数据来源，留空时从同物体 / 父级查找。")]
        private VisionSensor _sensor;

        [Header("贴地")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("Mesh 压在地面上方的偏移（米），配合 Shader 的深度偏移一起消除 Z-Fighting。")]
        private float _groundOffset = 0.02f;

        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private Mesh _mesh;
        private Material _material;

        private Vector3[] _vertices;
        private int[] _triangles;
        private int _sampleCount = -1;
        private bool _coneHidden;

        private void Awake()
        {
            if (_sensor == null) _sensor = GetComponent<VisionSensor>();
            if (_sensor == null) _sensor = GetComponentInParent<VisionSensor>();

            _meshFilter = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();

            if (_sensor == null)
            {
                Debug.LogError($"[VisionConeRenderer] {name} 的同物体与父级上都没有 VisionSensor，组件已禁用。", this);
                enabled = false;
                return;
            }

            // 用 material（实例）而不是 sharedMaterial：两个守卫共用一个资产时，
            // 警戒色会互相覆盖，谁更新得晚就显示谁的颜色。
            _material = _meshRenderer.material;

            if (_material == null)
            {
                Debug.LogError($"[VisionConeRenderer] {name} 的 MeshRenderer 没有指派材质（应为 VisionCone.mat），组件已禁用。", this);
                enabled = false;
                return;
            }

            _mesh = new Mesh { name = MeshName };
            _mesh.MarkDynamic();
            _meshFilter.sharedMesh = _mesh;

            // 白盒风格：地面贴片不需要投影与接受阴影，省一次阴影 pass。
            _meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _meshRenderer.receiveShadows = false;
        }

        /// <summary>
        /// 视野锥的顶点更新。放在 LateUpdate 而不是 Update：
        /// <see cref="VisionSensor.Update"/>（采样射线）与 <see cref="GuardController.Update"/>（把转身写进 Transform）
        /// 都先于 LateUpdate 执行，这里拿到的端点与朝向一定是同帧最新的，
        /// 否则守卫转身时锥体总比身体慢一帧，看起来像拖影。
        /// </summary>
        private void LateUpdate()
        {
            // 传感器被禁用（守卫死亡）时立刻收掉锥体。不走事件：需要匹配 GuardId 且要防重入，
            // 而"传感器还开着吗"本身就是最直接的判据。
            if (_sensor == null || !_sensor.isActiveAndEnabled)
            {
                HideCone();
                return;
            }

            ShowCone();

            VisionRayFan fan = _sensor.Fan;
            GuardPerceptionConfigSO config = _sensor.Config;

            // 传感器的 Awake 可能晚于本组件的 Awake（同物体上组件顺序不确定），第一帧前拿不到缓存就跳过。
            if (fan == null || config == null) return;

            EnsureBuffers(fan.SampleCount);

            Vector3 eye = _sensor.EyePosition;
            float groundY = _sensor.transform.position.y + _groundOffset;

            // 扇形端点是在眼睛高度采到的，这里投影到地面：平地关卡下等价于"贴地视野"。
            _vertices[0] = transform.InverseTransformPoint(new Vector3(eye.x, groundY, eye.z));

            Vector3[] points = fan.Points;
            int count = fan.SampleCount;

            for (int i = 0; i < count; i++)
            {
                Vector3 point = points[i];
                _vertices[i + 1] = transform.InverseTransformPoint(new Vector3(point.x, groundY, point.z));
            }

            _mesh.SetVertices(_vertices);

            // 手动包围盒：所有顶点都在"眼睛为球心、虚线距离为半径"的范围内。
            float radius = config.DashedRange;
            _mesh.bounds = new Bounds(_vertices[0], new Vector3(radius * 2f, 0.2f, radius * 2f));

            // 每帧只写 4 个标量/向量属性，零分配。
            _material.SetFloat(AwarenessId, GuardAwareness.Normalize(_sensor.Awareness));
            _material.SetVector(EyePositionId, eye);
            _material.SetFloat(SolidRangeId, config.SolidRange);
            _material.SetFloat(DashedRangeId, config.DashedRange);
        }

        /// <summary>隐藏锥体（守卫死亡时调用）。用 bool 防重复写，避免每帧无意义地改 renderer.enabled。</summary>
        private void HideCone()
        {
            if (_coneHidden) return;

            _coneHidden = true;
            if (_meshRenderer != null) _meshRenderer.enabled = false;
        }

        /// <summary>恢复显示锥体。与 <see cref="HideCone"/> 成对，只在状态真的变化时写一次。</summary>
        private void ShowCone()
        {
            if (!_coneHidden) return;

            _coneHidden = false;
            if (_meshRenderer != null) _meshRenderer.enabled = true;
        }

        /// <summary>按采样数重建顶点 / 索引缓冲。只有初始化与配置变更时会分配。</summary>
        private void EnsureBuffers(int sampleCount)
        {
            if (_sampleCount == sampleCount) return;

            _sampleCount = sampleCount;
            _vertices = new Vector3[sampleCount + 1];
            _triangles = new int[(sampleCount - 1) * 3];

            int index = 0;
            for (int i = 0; i < sampleCount - 1; i++)
            {
                _triangles[index++] = 0;        // 扇形中心
                _triangles[index++] = i + 1;    // 当前端点
                _triangles[index++] = i + 2;    // 下一个端点
            }

            _mesh.Clear();

            // 先写入顶点再设索引：索引指向不存在的顶点会报错。
            _mesh.SetVertices(_vertices);
            _mesh.SetTriangles(_triangles, 0, true);
        }

        private void OnDestroy()
        {
            // Mesh 与材质都是运行时新建的实例，不归场景管理，必须自己回收。
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
