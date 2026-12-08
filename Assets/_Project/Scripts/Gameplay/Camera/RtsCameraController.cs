using RTT.Data;
using RTT.Gameplay.Inputs;
using UnityEngine;

namespace RTT.Gameplay.Cameras
{
    /// <summary>
    /// 俯视角 RTS 相机控制器，挂在 CameraRig 上。
    /// <para>
    /// 层级约定：
    /// <code>
    /// CameraRig              // 本脚本；位置 = 地面聚焦点，rotation = (pitch, yaw, 0)
    /// └── Main Camera        // localPosition = (0, 0, -distance)，localRotation = identity
    /// </code>
    /// 俯仰角由 Rig 承担，子相机必须保持 identity，否则会与配置中的 pitch 叠加造成画面翻转。
    /// </para>
    /// <para>
    /// 性能约束：Update 中不调用 Camera.main / Find* / GetComponent* / LINQ，不产生任何托管分配。
    /// 时间源使用 unscaledDeltaTime，使它在影子模式慢动作下依然跟手。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RtsCameraController : MonoBehaviour
    {
        [Header("配置")]
        [SerializeField]
        [Tooltip("相机参数来源，必填。")]
        private CameraConfigSO _config;

        [Header("引用")]
        [SerializeField]
        [Tooltip("输入来源，留空时在 Awake 中从场景查找一次。")]
        private PlayerInput _input;

        [SerializeField]
        [Tooltip("子相机（Main Camera）的 Transform。留空时在 Awake 中从子级自动获取一次。")]
        private Transform _cameraTransform;

        // 运行时状态。yaw 独立维护，避免反复读取 eulerAngles 带来的角度回绕与精度抖动。
        private float _yaw;
        private float _currentDistance;
        private float _targetDistance;
        private float _zoomVelocity;

        /// <summary>当前水平朝向，度。</summary>
        public float CurrentYaw => _yaw;

        /// <summary>当前相机距离（已平滑），米。</summary>
        public float CurrentDistance => _currentDistance;

        /// <summary>当前使用的配置。</summary>
        public CameraConfigSO Config => _config;

        private void Awake()
        {
            if (_config == null)
            {
                Debug.LogError("[RtsCameraController] 未指定 CameraConfigSO，控制器已禁用。", this);
                enabled = false;
                return;
            }

            if (_input == null)
            {
                _input = FindObjectOfType<PlayerInput>();
                if (_input == null)
                {
                    Debug.LogError("[RtsCameraController] 场景中缺少 PlayerInput，控制器已禁用。", this);
                    enabled = false;
                    return;
                }
            }

            if (_cameraTransform == null)
            {
                // 全限定 UnityEngine.Camera：本命名空间名（Cameras）虽不冲突，但保持显式更安全。
                Camera childCamera = GetComponentInChildren<Camera>(true);
                if (childCamera == null)
                {
                    Debug.LogError("[RtsCameraController] 未找到子级 Camera 组件，控制器已禁用。", this);
                    enabled = false;
                    return;
                }
                _cameraTransform = childCamera.transform;
            }

            // 强制子相机归零：俯仰完全由 Rig 的配置驱动，避免场景里残留的 45° 被叠加。
            _cameraTransform.localRotation = Quaternion.identity;

            _yaw = Mathf.Repeat(transform.eulerAngles.y, 360f);
            _targetDistance = Mathf.Clamp(_config.DefaultDistance, _config.MinDistance, _config.MaxDistance);
            _currentDistance = _targetDistance;

            ApplyTransform();
        }

        private void Update()
        {
            // unscaled：Time.timeScale 被慢动作/暂停拉低时，相机仍然跟手。
            float deltaTime = Time.unscaledDeltaTime;

            HandleRotation();
            HandleZoom(deltaTime);
            HandlePan(deltaTime);

            ApplyTransform();
        }

        /// <summary>
        /// 中键拖拽旋转 yaw：角度增量直接按"像素 × 度/像素"累加，不做缓动，
        /// 保证"拖多少转多少"可预判。Q / E 已改为技能键，旋转不再有键盘入口。
        /// </summary>
        private void HandleRotation()
        {
            float drag = _input.RotateDragDelta;
            if (drag == 0f) return;

            _yaw = Mathf.Repeat(_yaw + drag * _config.DragRotateDegreesPerPixel, 360f);
        }

        /// <summary>滚轮只改变目标距离，实际距离用 SmoothDamp 追过去，得到丝滑且不可能跳穿地面的缩放。</summary>
        private void HandleZoom(float deltaTime)
        {
            float scroll = _input.ZoomDelta;
            if (scroll != 0f)
            {
                _targetDistance = Mathf.Clamp(
                    _targetDistance - scroll * _config.ZoomSensitivity,
                    _config.MinDistance,
                    _config.MaxDistance);
            }

            _currentDistance = Mathf.SmoothDamp(
                _currentDistance,
                _targetDistance,
                ref _zoomVelocity,
                _config.ZoomSmoothTime,
                Mathf.Infinity,
                deltaTime);
        }

        /// <summary>WASD 平移，方向取相机朝向在 XZ 平面的投影，因此旋转后依然符合视觉直觉。</summary>
        private void HandlePan(float deltaTime)
        {
            Vector2 move = _input.MoveAxis;
            if (move.x == 0f && move.y == 0f) return;

            // 已由 PlayerInput 完成对角归一，此处只需按相机朝向投影到世界 XZ。
            float x = move.x;
            float z = move.y;

            // 俯仰绕 X 轴，不影响 XZ 基向量，所以只需 yaw 即可还原屏幕方向。
            float yawRadians = _yaw * Mathf.Deg2Rad;
            float sinYaw = Mathf.Sin(yawRadians);
            float cosYaw = Mathf.Cos(yawRadians);

            // forwardXZ = (sinYaw, 0, cosYaw)，rightXZ = (cosYaw, 0, -sinYaw)
            float directionX = sinYaw * z + cosYaw * x;
            float directionZ = cosYaw * z - sinYaw * x;

            // 拉远时视野更大，平移也应更快；以**默认视距**为 1 倍基准，开局手感即等于配置值。
            float speed = _config.PanSpeed * (_currentDistance / _config.DefaultDistance);
            float step = speed * deltaTime;

            Vector3 nextPosition = transform.position;
            nextPosition.x += directionX * step;
            nextPosition.z += directionZ * step;

            // 夹在 XZ 地图边界内，Y 保留场景中摆放的高度。
            transform.position = _config.ClampToBounds(nextPosition);
        }

        /// <summary>把 yaw / 距离写回 Transform。俯仰每帧从配置读取，方便运行时调参。</summary>
        private void ApplyTransform()
        {
            transform.localRotation = Quaternion.Euler(_config.PitchAngle, _yaw, 0f);

            // 子相机沿 Rig 的 -Z 后退 distance；配合 Rig 的俯仰，相机始终看向聚焦点。
            _cameraTransform.localPosition = new Vector3(0f, 0f, -_currentDistance);
        }

        private void OnDrawGizmosSelected()
        {
            if (_config == null) return;

            // 地图边界线框（青色）：Scene 视图直接看出相机活动范围。
            Rect bounds = _config.BoundsXZ;
            Vector3 center = new Vector3(bounds.center.x, transform.position.y, bounds.center.y);
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.8f);
            Gizmos.DrawWireCube(center, new Vector3(bounds.width, 0.01f, bounds.height));

            // 当前视线方向与距离（黄色）。
            float distance = Application.isPlaying ? _currentDistance : _config.DefaultDistance;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawLine(
                transform.position,
                transform.position + Quaternion.Euler(_config.PitchAngle, _yaw, 0f) * Vector3.forward * distance);
        }
    }
}
