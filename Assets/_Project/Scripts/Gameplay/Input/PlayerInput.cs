using UnityEngine;

namespace RTT.Gameplay.Inputs
{
    /// <summary>
    /// 单点输入采样。每帧只在这里读取一次 Input，其余模块全部读它的只读属性，
    /// 键位映射、对角归一、射线烘焙都收敛在这一个文件里，后续替换 Input System 只需改这里。
    /// <para>
    /// <see cref="DefaultExecutionOrderAttribute"/> 设为 -100：Unity 不保证同帧各组件 Update 顺序，
    /// 若消费方先于本组件执行就会读到上一帧的输入（表现为偶发丢按键）。
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerInput : MonoBehaviour
    {
        [Header("引用")]
        [SerializeField]
        [Tooltip("用于屏幕坐标转射线。留空时在 Awake 中用 Camera.main 兜底一次。")]
        private Camera _pointerCamera;

        private Vector2 _moveAxis;
        private float _zoomDelta;
        private float _rotateAxis;
        private int _selectSlot = -1;
        private bool _cyclePressed;
        private bool _primaryPressed;
        private bool _secondaryPressed;
        private bool _toggleStancePressed;
        private Ray _pointerRay;
        private bool _hasPointerRay;

        /// <summary>WASD 移动输入，x = 右，y = 前；已做对角归一，长度不超过 1。</summary>
        public Vector2 MoveAxis => _moveAxis;

        /// <summary>本帧滚轮增量（原始值，未乘灵敏度）。</summary>
        public float ZoomDelta => _zoomDelta;

        /// <summary>Q / E 旋转输入：-1 左转，+1 右转，0 无输入。</summary>
        public float RotateAxis => _rotateAxis;

        /// <summary>本帧按下的小队编号键：-1 无，0 = 数字 1，1 = 数字 2。</summary>
        public int SelectSlot => _selectSlot;

        /// <summary>本帧是否按下 Tab（轮切）。</summary>
        public bool CyclePressed => _cyclePressed;

        /// <summary>本帧是否按下鼠标左键。</summary>
        public bool PrimaryPressed => _primaryPressed;

        /// <summary>本帧是否按下鼠标右键（下达指令）。</summary>
        public bool SecondaryPressed => _secondaryPressed;

        /// <summary>本帧是否按下 C（切换当前英雄的站立 / 蹲伏）。</summary>
        public bool ToggleStancePressed => _toggleStancePressed;

        /// <summary>本帧烘焙好的鼠标射线；使用前先检查 <see cref="HasPointerRay"/>。</summary>
        public Ray PointerRay => _pointerRay;

        /// <summary>射线是否可用（指针相机存在）。</summary>
        public bool HasPointerRay => _hasPointerRay;

        private void Awake()
        {
            if (_pointerCamera == null)
            {
                // Awake 中一次性兜底，不属于 Update 热路径。
                _pointerCamera = Camera.main;
                if (_pointerCamera == null)
                {
                    Debug.LogWarning("[PlayerInput] 未找到指针相机，点击选中将不可用（键盘操作不受影响）。", this);
                }
            }
        }

        private void Update()
        {
            SampleMove();
            SampleZoomAndRotate();
            SampleSelection();
            SamplePointer();
        }

        private void SampleMove()
        {
            float x = 0f;
            float z = 0f;
            if (Input.GetKey(KeyCode.D)) x += 1f;
            if (Input.GetKey(KeyCode.A)) x -= 1f;
            if (Input.GetKey(KeyCode.W)) z += 1f;
            if (Input.GetKey(KeyCode.S)) z -= 1f;

            // 对角归一：避免斜向移动成为 1.41 倍速。
            float magnitudeSquared = x * x + z * z;
            if (magnitudeSquared > 1f)
            {
                float inverseMagnitude = 1f / Mathf.Sqrt(magnitudeSquared);
                x *= inverseMagnitude;
                z *= inverseMagnitude;
            }

            _moveAxis = new Vector2(x, z);
        }

        private void SampleZoomAndRotate()
        {
            _zoomDelta = Input.mouseScrollDelta.y;

            float rotate = 0f;
            if (Input.GetKey(KeyCode.Q)) rotate -= 1f;
            if (Input.GetKey(KeyCode.E)) rotate += 1f;
            _rotateAxis = rotate;
        }

        private void SampleSelection()
        {
            _selectSlot = -1;
            if (Input.GetKeyDown(KeyCode.Alpha1)) _selectSlot = 0;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) _selectSlot = 1;

            _cyclePressed = Input.GetKeyDown(KeyCode.Tab);
            _primaryPressed = Input.GetMouseButtonDown(0);
            _secondaryPressed = Input.GetMouseButtonDown(1);
            _toggleStancePressed = Input.GetKeyDown(KeyCode.C);
        }

        private void SamplePointer()
        {
            _hasPointerRay = _pointerCamera != null;
            if (!_hasPointerRay) return;

            _pointerRay = _pointerCamera.ScreenPointToRay(Input.mousePosition);
        }
    }
}
