using UnityEngine;

namespace RTT.Data
{
    /// <summary>
    /// 俯视角 RTS 相机配置。纯数据资产，运行时只读；
    /// 语义（单位、是否线性）写在每个字段的 Tooltip 里，避免控制器各写各的解释。
    /// </summary>
    [CreateAssetMenu(menuName = "RTT/Data/Camera Config", fileName = "CameraConfig")]
    public sealed class CameraConfigSO : ScriptableObject
    {
        [Header("平移")]
        [SerializeField]
        [Min(0f)]
        [Tooltip("平移速度基准值，世界单位/秒。控制器可按当前距离做比例缩放，配置里只存基准。")]
        private float _panSpeed = 18f;

        [Header("缩放")]
        [SerializeField]
        [Min(0.01f)]
        [Tooltip("每格滚轮改变的距离（世界单位），线性叠加，不是乘数。")]
        private float _zoomSensitivity = 2.5f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("相机到聚焦点的最近距离。")]
        private float _minDistance = 10f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("相机到聚焦点的最远距离。")]
        private float _maxDistance = 30f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("进入关卡时的初始距离，OnValidate 会夹到 [minDistance, maxDistance]。")]
        private float _defaultDistance = 18f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("滚轮缩放到达目标距离所需的平滑时长，秒。0.01 约等于瞬时到位，0.2 以上会明显拖尾。")]
        private float _zoomSmoothTime = 0.12f;

        [Header("旋转")]
        [SerializeField]
        [Tooltip("中键拖拽的旋转灵敏度，度/像素。0.25 表示横向拖 100 像素转 25°。若觉得方向反了就把值改成负数。")]
        private float _dragRotateDegreesPerPixel = 0.25f;

        [SerializeField]
        [Range(15f, 89f)]
        [Tooltip("相机俯仰角，度。90 度为垂直俯视。注意：由 CameraRig 承担，子相机必须保持 identity 旋转。")]
        private float _pitchAngle = 45f;

        [Header("地图边界（XZ 平面）")]
        [SerializeField]
        [Tooltip("边界下界，仅使用 x / y 分量，分别对应世界坐标的 x / z。请填**世界实际范围**（外墙内侧）。")]
        private Vector2 _boundsMinXZ = new Vector2(-25f, -25f);

        [SerializeField]
        [Tooltip("边界上界，仅使用 x / y 分量，分别对应世界坐标的 x / z。请填**世界实际范围**（外墙内侧）。")]
        private Vector2 _boundsMaxXZ = new Vector2(25f, 25f);

        [SerializeField]
        [Min(0f)]
        [Tooltip("边界内缩，米。聚焦点会被夹到「世界边界再往里收这么多」，免得贴着墙时画面里露出地图外的空白。")]
        private float _edgeInset = 2f;

        [Header("回中")]
        [SerializeField, Tooltip("开局焦点相对双英雄中点的向东偏移（米）。")]
        private float _openingOffsetX = 3f;

        [SerializeField]
        [Min(0.01f)]
        [Tooltip("双击数字键把镜头拉回英雄时的平滑时长，秒。0.01 约等于瞬间切过去，0.3 以上会明显拖尾。")]
        private float _focusSmoothTime = 0.18f;

        public float OpeningOffsetX => _openingOffsetX;
        public float PanSpeed => _panSpeed;
        public float ZoomSensitivity => _zoomSensitivity;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public float DefaultDistance => _defaultDistance;
        public float ZoomSmoothTime => _zoomSmoothTime;
        public float DragRotateDegreesPerPixel => _dragRotateDegreesPerPixel;
        public float PitchAngle => _pitchAngle;
        public Vector2 BoundsMinXZ => _boundsMinXZ;
        public Vector2 BoundsMaxXZ => _boundsMaxXZ;
        public float EdgeInset => _edgeInset;
        public float FocusSmoothTime => _focusSmoothTime;

        /// <summary>边界矩形：x/y 对应世界的 x/z，width/height 对应 x/z 跨度。供控制器做限制与 Gizmos 绘制。</summary>
        public Rect BoundsXZ => Rect.MinMaxRect(_boundsMinXZ.x, _boundsMinXZ.y, _boundsMaxXZ.x, _boundsMaxXZ.y);

        /// <summary>夹取时真正生效的矩形（已按 <see cref="EdgeInset"/> 内缩）。内缩过量时退化为整块边界。</summary>
        public Rect ClampRectXZ
        {
            get
            {
                Rect bounds = BoundsXZ;
                float insetX = Mathf.Min(_edgeInset, bounds.width * 0.5f);
                float insetZ = Mathf.Min(_edgeInset, bounds.height * 0.5f);

                return Rect.MinMaxRect(
                    bounds.xMin + insetX, bounds.yMin + insetZ,
                    bounds.xMax - insetX, bounds.yMax - insetZ);
            }
        }

        /// <summary>把世界坐标的 XZ 投影夹到地图边界（含内缩）内，Y 分量原样返回。</summary>
        public Vector3 ClampToBounds(Vector3 position)
        {
            Rect rect = ClampRectXZ;
            position.x = Mathf.Clamp(position.x, rect.xMin, rect.xMax);
            position.z = Mathf.Clamp(position.z, rect.yMin, rect.yMax);
            return position;
        }

        /// <summary>Inspector 编辑时夹取非法组合，只修正不弹窗，避免打断编辑节奏。</summary>
        private void OnValidate()
        {
            _panSpeed = Mathf.Max(0f, _panSpeed);
            _zoomSensitivity = Mathf.Max(0.01f, _zoomSensitivity);

            _minDistance = Mathf.Max(0.01f, _minDistance);
            _maxDistance = Mathf.Max(_minDistance, _maxDistance);
            _defaultDistance = Mathf.Clamp(_defaultDistance, _minDistance, _maxDistance);
            _zoomSmoothTime = Mathf.Max(0.01f, _zoomSmoothTime);

            _dragRotateDegreesPerPixel = Mathf.Clamp(_dragRotateDegreesPerPixel, -2f, 2f);
            _pitchAngle = Mathf.Clamp(_pitchAngle, 15f, 89f);

            _boundsMaxXZ.x = Mathf.Max(_boundsMinXZ.x, _boundsMaxXZ.x);
            _boundsMaxXZ.y = Mathf.Max(_boundsMinXZ.y, _boundsMaxXZ.y);

            _edgeInset = Mathf.Max(0f, _edgeInset);
            _focusSmoothTime = Mathf.Max(0.01f, _focusSmoothTime);
        }
    }
}
