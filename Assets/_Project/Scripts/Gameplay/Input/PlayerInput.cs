using RTT.Core.Events;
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

        // 数字键双击窗口，秒。与 HeroConfigSO.DoubleClickWindow（右键双击冲刺）保持同一手感节奏。
        private const float SlotDoubleClickSeconds = 0.3f;

        private Vector2 _moveAxis;
        private float _zoomDelta;
        private float _rotateDragDelta;
        private int _selectSlot = -1;
        private int _selectSlotDouble = -1;
        private int _lastSelectSlot = -1;
        private float _lastSelectTime = float.NegativeInfinity;
        private int _skillSlotPressed = -1;
        private bool _cyclePressed;
        private bool _primaryPressed;
        private bool _secondaryPressed;
        private bool _toggleStancePressed;
        private bool _cancelPressed;
        private bool _toggleShadowPressed;
        private bool _confirmPressed;
        private bool _restartPressed;
        private Vector3 _lastMousePosition;
        private Ray _pointerRay;
        private bool _hasPointerRay;

        // 结算后锁输入：值在"读取侧"再做门禁，而不是采样时清零。
        // 因为结算可能发生在同帧中段，采样早就做完了，只有读取侧拦得住这一帧漏出去的指令。
        private bool _locked;
        private EventSubscription<LevelEndedEvent> _levelEndedSub;

        /// <summary>本帧是否按下 R（重载关卡）。刻意不受锁输入影响，否则失败后就只能退出 Play 模式。</summary>
        public bool RestartPressed => _restartPressed;
        public bool ToggleHelpPressed { get; private set; }
        public bool ToggleDebugOverlayPressed { get; private set; }
        internal bool ResumePressed => _locked && _cancelPressed;

        /// <summary>输入是否已被锁（关卡结算 / 暂停）。</summary>
        public bool IsLocked => _locked;

        /// <summary>WASD 移动输入，x = 右，y = 前；已做对角归一，长度不超过 1。</summary>
        public Vector2 MoveAxis => _locked ? Vector2.zero : _moveAxis;

        /// <summary>本帧滚轮增量（原始值，未乘灵敏度）。</summary>
        public float ZoomDelta => _locked ? 0f : _zoomDelta;

        /// <summary>
        /// 本帧中键拖拽的横向位移，单位像素（未乘灵敏度）；0 表示没有拖拽。
        /// 相机旋转已从 Q/E 改到这里——Q/E 让位给技能 1 / 技能 2。
        /// </summary>
        public float RotateDragDelta => _locked ? 0f : _rotateDragDelta;

        /// <summary>本帧按下的小队编号键：-1 无，0 = 数字 1，1 = 数字 2。</summary>
        public int SelectSlot => _locked ? -1 : _selectSlot;

        /// <summary>本帧"双击"了哪个小队编号键：-1 无，0 = 数字 1，1 = 数字 2（双击当帧只报一次）。</summary>
        public int SelectSlotDouble => _locked ? -1 : _selectSlotDouble;

        /// <summary>本帧是否按下 Tab（轮切）。</summary>
        public bool CyclePressed => !_locked && _cyclePressed;

        /// <summary>本帧是否按下鼠标左键。</summary>
        public bool PrimaryPressed => !_locked && _primaryPressed;

        /// <summary>本帧是否按下鼠标右键（下达指令）。</summary>
        public bool SecondaryPressed => !_locked && _secondaryPressed;

        /// <summary>本帧是否按下 C（切换当前英雄的站立 / 蹲伏）。</summary>
        public bool ToggleStancePressed => !_locked && _toggleStancePressed;

        /// <summary>
        /// 本帧按下的技能槽位：-1 无，0 = 技能 1（Q），1 = 技能 2（E）。
        /// 槽位到具体技能的映射由英雄自己的 <c>HeroConfigSO.Skills</c> 顺序决定，这里不写死。
        /// </summary>
        public int SkillSlotPressed => _locked ? -1 : _skillSlotPressed;

        /// <summary>本帧是否按下 Esc。用于取消技能瞄准态（以及后续取消影子指令）。</summary>
        public bool CancelPressed => !_locked && _cancelPressed;

        /// <summary>本帧是否按下 Shift（开关影子模式）。左右 Shift 都认。</summary>
        public bool ToggleShadowPressed => !_locked && _toggleShadowPressed;

        /// <summary>本帧是否按下 Enter（影子模式同步执行）。主键盘与小键盘都认。</summary>
        public bool ConfirmPressed => !_locked && _confirmPressed;

        /// <summary>本帧烘焙好的鼠标射线；使用前先检查 <see cref="HasPointerRay"/>。</summary>
        public Ray PointerRay => _pointerRay;

        /// <summary>射线是否可用（指针相机存在，且输入未被锁）。</summary>
        public bool HasPointerRay => !_locked && _hasPointerRay;

        private void OnEnable()
        {
            // 关卡结算 → 立刻锁输入。之后所有读取都返回空值，玩家无法再下达或取消任何指令。
            _levelEndedSub = EventBus.Subscribe<LevelEndedEvent>(OnLevelEnded);
        }

        private void OnDisable() => _levelEndedSub.Dispose();

        private void OnLevelEnded(LevelEndedEvent evt) => _locked = true;

        /// <summary>手动设置输入锁（供 UI 面板在显示期间复用，避免面板上还能点地面）。</summary>
        public void SetInputLocked(bool locked)
        {
            _locked = locked;
        }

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
            SampleZoom();
            SampleCameraDrag();
            SampleDiscreteInput();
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

        private void SampleZoom()
        {
            _zoomDelta = Input.mouseScrollDelta.y;
        }

        /// <summary>
        /// 中键拖拽旋转。用鼠标位移的帧间差（像素）而不是 "Mouse X" 轴：
        /// 轴灵敏度写在 InputManager 里，改一次全局生效，手感不可控；像素差是确定的。
        /// 按下那一帧的位移记为 0，避免刚按下就跳一个角度。
        /// </summary>
        private void SampleCameraDrag()
        {
            Vector3 mousePosition = Input.mousePosition;

            if (Input.GetMouseButton(2) && !Input.GetMouseButtonDown(2))
            {
                _rotateDragDelta = mousePosition.x - _lastMousePosition.x;
            }
            else
            {
                _rotateDragDelta = 0f;
            }

            _lastMousePosition = mousePosition;
        }

        private void SampleDiscreteInput()
        {
            _selectSlot = -1;
            _selectSlotDouble = -1;
            if (Input.GetKeyDown(KeyCode.Alpha1)) _selectSlot = 0;
            else if (Input.GetKeyDown(KeyCode.Alpha2)) _selectSlot = 1;

            if (!_locked) DetectSlotDoubleClick();

            // Q / E 是技能槽位，不是技能本身：具体哪个技能由英雄配置的技能列表顺序决定。
            _skillSlotPressed = -1;
            if (Input.GetKeyDown(KeyCode.Q)) _skillSlotPressed = 0;
            else if (Input.GetKeyDown(KeyCode.E)) _skillSlotPressed = 1;

            _cyclePressed = Input.GetKeyDown(KeyCode.Tab);
            _primaryPressed = Input.GetMouseButtonDown(0);
            _secondaryPressed = Input.GetMouseButtonDown(1);
            _toggleStancePressed = Input.GetKeyDown(KeyCode.C);
            _cancelPressed = Input.GetKeyDown(KeyCode.Escape);
            ToggleHelpPressed = !_locked && Input.GetKeyDown(KeyCode.H);
            ToggleDebugOverlayPressed = Input.GetKeyDown(KeyCode.F3);

            // 影子模式：Shift 开关、Enter 同步。左右 Shift / 主键盘与小键盘 Enter 都认，
            // 免得玩家按了另一半键盘以为功能坏了。
            _toggleShadowPressed = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            _confirmPressed = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

            // R 重载：结算后世界已冻结（timeScale = 0），但 Update 仍会被调用，所以这个键在结算后依然有效。
            _restartPressed = Input.GetKeyDown(KeyCode.R);
        }

        /// <summary>数字键双击识别：同键在窗口内按两次才算；触发后清掉上一击，连按三下不连发。</summary>
        private void DetectSlotDoubleClick()
        {
            if (_selectSlot < 0) return;

            float now = Time.unscaledTime;
            bool isRepeat = _selectSlot == _lastSelectSlot && now - _lastSelectTime <= SlotDoubleClickSeconds;

            _lastSelectSlot = isRepeat ? -1 : _selectSlot;
            _lastSelectTime = isRepeat ? float.NegativeInfinity : now;
            if (isRepeat) _selectSlotDouble = _selectSlot;
        }

        private void SamplePointer()
        {
            _hasPointerRay = _pointerCamera != null;
            if (!_hasPointerRay) return;

            _pointerRay = _pointerCamera.ScreenPointToRay(Input.mousePosition);
        }
    }
}
