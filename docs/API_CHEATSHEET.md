# API_CHEATSHEET.md — Phase 1/2 对外接口速查

> **用途**：新阶段联调旧模块时**只读本文件，不读实现**（遵循 `AGENTS.md §6` 读取约束）。
> 内容为源码公开签名摘录（2026-12-08 抽取），不含实现细节。只列"能被外部调用/依赖"的部分，私有实现与 Debug 工具不在此列。
> 如与实际源码不符，以源码为准并**回写本文件**（仍属覆盖式更新）。

---

## 0. Core（`RTT.Core` / `RTT.Core.Events`）

### GameLayers（static，⚠ 只能在 `Awake` 及之后访问）
```
const string GroundName/ObstacleName/BushName/HeroName/EnemyName/CorpseName
static readonly int Ground(3) / Obstacle(6) / Bush(7) / Hero(8) / Enemy(9) / Corpse(10)
static readonly int GroundMask / ObstacleMask / BushMask / HeroMask / EnemyMask / CorpseMask
static readonly int UnitMask        // Hero | Enemy | Corpse
static readonly int OccluderMask    // 仅 Obstacle：守卫视野 / 飞刀视线 / 准星预览 / 暗杀校验（草丛不挡视线）
static readonly int GroundClickMask // 地面点选
static readonly int MissingLayerCount;  static bool IsComplete
```

### Enums（均 `: byte`）
```
HeroId       { Blade=0, Crow=1 }                  HeroIds.Count = 2
StanceType   { Standing, Crouching }
CommandStatus{ Idle, Running, Succeeded, Failed, Cancelled }  + IsFinished() 扩展
GuardStateType { Patrol, Suspicious, Alert, Dead }
SoundType    { Footstep, StoneThrow, Gunshot }
SkillType    { None=0, Assassinate, CarryCorpse, ThrowStone, RangedKill }   SkillTypes.Count = 5
CommandFailReason { None, NoTarget, InvalidTarget, TargetDead, OutOfRange,
                    OnCooldown, LineOfSightBlocked, PathNotFound, HeroUnavailable,
                    StaleCommand }   // 影子模式同步瞬间指令已失效
GuardIds.None = -1        GuardAwareness.Max = 100f        GuardAwareness.Normalize(float) -> [0,1]
LevelObjectiveStage { EliminateTarget=0, ReachExtraction=1, Finished=2 }   // Phase 4
LevelResultType     { None=0, Victory=1, Defeat=2 }                       // Phase 4
```

### EventBus（static，`T : struct`）
```
EventSubscription<T> Subscribe<T>(Action<T> handler)
void Unsubscribe<T>(Action<T> handler)
void Publish<T>(in T evt)
int  GetSubscriberCount<T>()
void ClearAll()                       // SubsystemRegistration 时自动调用
struct EventSubscription<T> : IDisposable { bool IsActive; void Dispose(); }  // 可变 struct
```

### 跨程序集契约（Gameplay / AI 互不引用，全靠它们）
```
IStealthTarget   { HeroId Id; Vector3 FocusPosition; bool IsHidden; bool IsCrouching; }
IEnemyTarget     { int GuardId; bool IsDead; }
IAssassinTarget  : IEnemyTarget { Vector3 Position; void Kill(HeroId killer); }
ICarryableCorpse { Vector3 Position; bool IsHidden; Transform Transform;
                   void MarkHidden(bool hidden = true); void SetCarried(bool carried); }
ICorpseTarget    { Vector3 Position; bool IsHidden; bool IsInvestigated;
                   void MarkInvestigated(); }            // AI 命名空间
```

### 注册表
```
StealthTargetRegistry : Capacity / Count / Register / Unregister / Clear / 索引访问
CorpseRegistry        : Capacity=8 / Count / Get(int) / Register / Unregister / Clear
```

---

## 1. Data（`RTT.Data`，全部 `ScriptableObject`，只读属性）

```
CameraConfigSO : OpeningOffsetX 3（开局双英雄中点向东偏移，米） | PanSpeed 18 | ZoomSensitivity 2.5 | MinDistance 10 | MaxDistance 30
                 DefaultDistance 18 | ZoomSmoothTime 0.12 | DragRotateDegreesPerPixel 0.25
                 PitchAngle 45 | BoundsMinXZ | BoundsMaxXZ | EdgeInset(视点内缩,默认2)
                 FocusSmoothTime(双击回中平滑,默认0.18) | BoundsXZ(Rect) | ClampRectXZ(Rect,已内缩) | ClampToBounds(Vector3)
RtsCameraController : CurrentYaw | CurrentDistance | Config | IsFocusing | FocusOn(Vector3) | CancelFocus() | SnapTo(Vector3)（取消回中，立即夹取 XZ，保留 Y）
HeroConfigSO   : Id | WalkSpeed | CrouchSpeed | SprintSpeed | TurnAngularSpeed
                 DoubleClickWindow 0.3 | DoubleClickMaxDistance 0.5 | SprintNoiseRadius
                 Skills(SkillConfigSO[]) | TryGetSkill(SkillType, out SkillConfigSO)
GuardConfigSO  : MoveSpeed 1.7 | TurnSpeedDegrees 240 | ArriveTolerance 0.15
GuardPerceptionConfigSO : FieldAngleDegrees 70 | HalfFieldAngleDegrees | SolidRange 7 | DashedRange 14
                 RaySampleCount 36 | AwarenessGainPerSecond 60 | AwarenessDecayPerSecond 20
                 AwarenessFarGainMultiplier 0.35 | BushPointBlankRange 1.5
                 HearingPathLengthMultiplier 1.3 | AimWindupSeconds 0.65
                 AlertStandDownAwareness 25 | InvestigateLookSeconds 3.5
                 InvestigateLookSweepDegrees 60 | CorpseAwareness 50
SkillFeedbackConfigSO : 投石弧高与时长、飞刀和刀光参数、环境音量与影子模式音高（Courtyard_SkillFeedback）
SkillConfigSO  : Skill | CastRange | CooldownSeconds | WindupSeconds | NoiseRadius
                 RequiresLineOfSight | AimHeight(视线两端抬高,默认1.1m) | LosRecoveryTimeoutSeconds(默认2s,0=不重定位)
                 CarrySpeedMultiplier | CarryOffset | UsableWhileCarrying | IsSilent | IsConfigured
ShadowModeConfigSO : TimeScale 0.5 | IsRealtime
```

---

## 2. Gameplay（`RTT.Gameplay.*`）

### Inputs
```
PlayerInput（[DefaultExecutionOrder(-100)]，唯一读 Input 的地方）
  MoveAxis(Vector2,已归一) | ZoomDelta | RotateDragDelta | SelectSlot(int) | SelectSlotDouble(int)
  CyclePressed | PrimaryPressed | SecondaryPressed | ToggleStancePressed
  SkillSlotPressed(int, Q=0/E=1) | CancelPressed | PointerRay | HasPointerRay
  ToggleShadowPressed(Shift) | ConfirmPressed(Enter) | ToggleHelpPressed(H)
  ToggleDebugOverlayPressed(F3，暂停和结算时也可开关)
```
键位：WASD 平移 / 滚轮缩放 / 中键拖拽旋转 / 1、2、Tab 选人 / 左键确认 / 右键下令 / C 姿态 / Q、E 技能 / Esc 取消 / Shift 影子模式 / Enter 同步执行。

### Units
```
HeroUnit          : Id | Config | HitCollider
HeroMotor         : Hero | Id | Stance | IsSprinting | IsMoving | IsReadyToMove | Destination
                    MoveTo(Vector3, bool sprint) | Stop() | SetSpeedMultiplier(float)
                    SetStance(StanceType) | HasArrived(Vector3) | IsPathUnreachable()
                    // 姿态真值唯一来源；冲刺自动站起
HeroStealthState  : IsInBush | IsHidden | Id | FocusPosition | IsCrouching   (IStealthTarget)
HeroSelectionManager : CurrentHero | HasSelection | CurrentHeroId | Heroes(IReadOnlyList<HeroUnit>)
HeroStanceController : （场景级，C 键，无公开成员）
HeroSkillCooldowns   : Hero(HeroId) | HasSkill | IsReady | GetRemaining | GetDuration
                       GetConfig(SkillType) | TryBeginCooldown(SkillType) | Refund(SkillType)
  // 冷却时机：各指令在"结算瞬间"才 TryBeginCooldown（Kill / 发声 / 扛起 / 放下），
  // 中途取消或寻路失败不扣；Refund 目前无调用方，保留给将来"先扣后退"的技能
                       // Refund 只由指令的失败路径调用（目标已死/视线彻底丢失），主动取消不退
HeroCarryState       : IsCarrying | CarriedCorpse
                       BeginCarry(ICarryableCorpse, SkillConfigSO)
                       DropAt(Vector3, bool hideInBush) | DropAtCurrentPosition()
```

### 技能瞄准
```
SkillTargetKind   : None / Enemy / Corpse / Bush / Ground
SkillTargetContext{ HeroId Hero; SkillType Skill; SkillTargetKind Kind; Vector3 Position;
                    int TargetGuardId; Collider TargetCollider; bool IsValid; bool HasUnitTarget; }
SkillTargetingState（static）: IsActive | IsPointerConsumedThisFrame
                               Enter() | Exit() | ConsumePointerThisFrame()
SkillTargetResolver: ctor() → Initialize()（必须由宿主 Awake 调）
                     HasValidMask | Reset()
                     TryResolve(in Ray ray, float maxDistance, HeroId, SkillType, bool isCarryingCorpse, out SkillTargetContext)
SkillTargetingController: IsTargeting | ActiveSkill | CurrentTarget
                          event Action<SkillTargetContext> TargetConfirmed
```

### Commands
```
ICommand { HeroId Hero; SkillType Skill; CommandPreviewData Preview; bool CanExecute();
           void Execute(); CommandStatus Tick(float dt); void Cancel(); }
  // Skill：移动/测试指令为 None，技能指令返回自身枚举（事件与重复下达拦截都用它）
  // Cancel 仅表示"被主动中断"（替换/禁用/取消）；Succeeded/Failed 由实现方在 Tick 返回前自行收尾
CommandPreviewData(readonly struct) { HasTarget; ExecutorPosition; TargetPosition; static None }
CommandExecutor : CurrentCommand | HasCommand | Status | Hero(HeroUnit)
                  TryIssue(ICommand) | CancelCurrentCommand()   // 先校验后才取消旧指令

MoveCommand(HeroMotor motor, Vector3 destination, bool sprint)
AssassinateCommand(HeroMotor, HeroSkillCooldowns, SkillConfigSO, IAssassinTarget, HeroId)
CarryCorpseCommand(HeroMotor, HeroSkillCooldowns, SkillConfigSO, ICarryableCorpse, HeroCarryState, HeroId)
DropCorpseCommand(HeroMotor, HeroSkillCooldowns, HeroCarryState, Vector3 dropPoint, bool hideInBush, HeroId)
ThrowStoneCommand(HeroMotor, HeroSkillCooldowns, SkillConfigSO, Vector3 landingPoint, HeroId)
RangedKillCommand(HeroMotor, HeroSkillCooldowns, SkillConfigSO, IAssassinTarget, HeroId)
CommandGeometry(static, internal) : FlatDistance | FlatSqrDistance | TurnTowards | HasClearLine | AimPoint
SkillTargetRules(static, internal) : Accepts(SkillType, SkillTargetKind, bool isCarryingCorpse)
RangedFiringPosition(static, internal) : TryFind(target, hero, castRange, aimHeight, out Vector3)
                                       // 4.3-3 视线丢失时的射击位搜索：12 方向 × 0.75 射程，取最近可见点

SkillCommandFactory.TryCreate(HeroUnit, HeroMotor, HeroSkillCooldowns, HeroCarryState,
                              in SkillTargetContext, out ICommand, out CommandFailReason)

ShadowModeManager : Instance(static) | IsActive | QueuedCount
                    Submit(HeroId, SkillType, int targetGuardId, ICommand, CommandExecutor) → bool   // static
                      // 未开启影子模式 → 直接 executor.TryIssue；开启 → 入槽待命（英雄原地不动）
ShadowCommandQueue : Count | HasAny
                     TrySet(HeroId, in Entry, out bool replaced) | TryTake | TryPeek | Clear(HeroId) | ClearAll()
ShadowCommandQueue.Entry{ ICommand Command; SkillType Skill; Vector3 TargetPosition; int TargetGuardId; }
ShadowHeroRoster : Build(HeroSelectionManager) | Find(HeroId) | DrawQueuedLinks(queue)   // 英雄 → Motor/Executor 绑定表
ShadowSyncExecutor(static, internal) : ExecuteAll(queue, roster) → int   // 同帧批量下发；失效指令发 StaleCommand 并跳过
```

### Camera
```
RtsCameraController : CurrentYaw | CurrentDistance | Config
```

---

## 3. AI（`RTT.AI.*`）

```
VisionSensor : GuardId | Awareness | HasVisibleTarget | VisibleTarget
               HasVisibleCorpse | VisibleCorpse | Fan | EyePosition | Config
               SetAwarenessFloor(float)          // 尸体调查用警戒下限
HearingSensor: HasHeardSound | LastHeardPosition | LastHeardType | LastHeardTime | Config
               TryConsumeHeardSound(out Vector3 position, out SoundType type)

GuardController : Agent | Vision | Hearing | Config | Perception | Awareness(G/O)
                  CanEscalateToAlert | IsDead | InitialYaw | InitialPosition
                  WaypointCount | CurrentState | GuardId | Position | IsReadyToMove
                  GetWaypoint(int)
                  FaceYaw(float) | FaceTowards(Vector3) | IsFacingYaw(float, float tol)
                  MoveTo(Vector3) | Stop() | HasArrived(Vector3) | IsPathUnreachable() | IsStalled
                  SuppressAlert(float seconds) | RequestInvestigation(Vector3)
                  TryConsumeInvestigateRequest(out Vector3) | Kill(HeroId killer)

GuardStateMachine(GuardController owner) : CurrentType | IsActive
                  Register(GuardStateType, IGuardState) | Enter(GuardStateType) | Exit()
                  ForceTransition(GuardStateType) | Tick(float dt)

IGuardState { void Enter(GuardController owner);
              GuardStateType Tick(GuardController owner, float deltaTime);
              void Exit(GuardController owner); }     // Tick 只报意图
GuardWaypoint(struct) { Position; WaitSeconds; LookEuler; }   // LookEuler==0 → 朝下一站
GuardLook(static, internal) : FaceInvestigatePoint(GuardController, Vector3) | FaceMovement(GuardController)
                              // 看得见落点才盯；被墙挡住或偏离前进方向 >75° 时朝向路径拐角

CorpseInteractable : IsCorpse | Position | IsHidden | IsInvestigated | Transform
                     EnableCorpse() | MarkHidden(bool) | MarkInvestigated() | SetCarried(bool)
```

---

## 4. Presentation（只订阅、不反向依赖）

`HeroSelectionFeedback` / `HeroBodyFeedback` / `MoveMarkerFeedback` / `VisionConeRenderer` /
`GuardStatusPresenter` / `SoundPulseFeedback` — 均无对外 API，新功能只需**发事件**即可。

`SkillActionVfx`（Feedback）复用投石、飞刀和暗杀特效。投石监听 CommandStarted / Finished 和 SoundEmitted，击杀监听 GuardKilled。使用缩放时间，结算时清理。

> **红线**：角色本体材质**任何时候都不能切到 Transparent 队列**。`HeroBodyFeedback` 在接上模型动画后
> 已停用「隐身淡出」（改由 X-Ray 剪影表现）；白盒时代的 `SetTransparent(true)` 会把
> `material.renderQueue` 设成 3000，而剪影绘制是按 `RenderQueueRange` 过滤角色的，
> 一旦离开 Opaque 队列剪影就整个消失（症状：蹲进草丛只看得到武器，看不到自己剪影）。

Phase 3 新增（挂载方式见各类注释；全部零美术资源，图元/贴图运行时生成）：
```
SkillAimPreviewRenderer  （每英雄一个）订阅 SkillTargetingChangedEvent；瞄准中每帧读
                         SkillTargetingController.CurrentTarget（只读），画射程圈/声波圈/视线染色
ShadowGhostPresenter     （场景一个）订阅 ShadowCommandQueued/Cleared/Toggled/CommandStarted/Finished
                         → 每英雄一组 ShadowGhostView（胶囊残影 + 虚线 + 落点环），池化复用
ShadowHud                （场景一个）订阅 ShadowModeToggledEvent → 战术暗角 + 顶部状态条
CommandFailureToast      （场景一个）订阅 CommandFailedEvent → 中下方失败提示（原因已翻中文）
CorpseHideFader          （场景一个）轮询 CorpseInteractable.IsHidden → 藏尸后下沉+缩小 1.6s 再关闭
内部基建：PresentationLines（虚线贴图/圆环/线段）、HudGfx（相机前 Quad/TextMesh/暗角贴图）、
         ShadowGhostView（单英雄幽灵视觉）、WhiteBoxVisuals（透明材质，Phase 1 已有）
```

---

## 5. 事件字段总表（定义于 `RTT.Core.Events`，不得引用 Gameplay/AI 类型）

```
HeroSwitchedEvent(Previous, Current)                      // HeroId
StanceChangedEvent(Hero, Previous, Current)               // StanceType
HeroArrivedEvent(Hero, Position)
HeroStealthChangedEvent(Hero, IsInBush, IsHidden)
HeroKilledEvent(Hero, Position, KillerGuardId)
HeroDamagedEvent(Hero, Position, Current, Max, AttackerGuardId)   // 受伤未死（2 点血制）

CommandStartedEvent(Hero, Skill, TargetPosition)          // Skill==None → 移动指令
CommandFinishedEvent(Hero, Status, LastPosition)
CommandFailedEvent(Hero, Skill, Reason, TargetPosition, TargetGuardId)

SoundEmittedEvent(Position, Radius, Type)
GuardAwarenessChangedEvent(GuardId, Previous, Current) + Normalized
GuardFiredEvent(GuardId, Victim, Position)                // AI 只广播开火，扣血在 Gameplay 的 HeroHealth
GuardStateChangedEvent(GuardId, Previous, Current)     // GuardStateType
GuardKilledEvent(GuardId, Position, Killer)            // Killer: HeroId

SkillCooldownUpdatedEvent(Hero, Skill, Remaining, Duration) + Normalized/IsReady
SkillTargetingChangedEvent(Hero, Skill, IsTargeting)

ShadowModeToggledEvent(Enabled, TimeScale)
PauseToggledEvent(IsPaused) | ToggleHelpEvent() | PauseMenuRequestedEvent(Action: Resume / Restart / Quit)
ShadowCommandQueuedEvent(Hero, Skill, TargetPosition, TargetGuardId, ReplacesExisting)
ShadowCommandClearedEvent(Hero, AllCleared)

Level:   ObjectiveUpdatedEvent(Stage, TargetGuardId, KillCount)          // 初始化与阶段推进各发一次
         LevelEndedEvent(Result, ElapsedSeconds, KillCount, WasZeroAlert, HasFallenHero, FallenHero)
           // ElapsedSeconds 用 unscaled 时间；WasZeroAlert = 整局无任何守卫进过 Alert（Phase 4）
```

---

## 6. Level（`RTT.Gameplay.Level`，Phase 4）

```
ExtractionZone      : IsArmed | InsideCount | AreAllHeroesInside
                      SetArmed(bool)          // 未开启时 AreAllHeroesInside 恒为 false（"目标未死不能撤离"闸门）
  // 判定方式：每帧读双英雄 transform 做 BoxCollider 范围的 XZ 盒内判定，刻意不用 OnTriggerEnter
  //（英雄是 NavMeshAgent 驱动、无 Rigidbody，静态 Collider 平移不产生触发事件）。BoxCollider 仅作范围载体。
LevelTargetMarker   : GuardId | IsDead | IsResolved     // 挂在红衣目标守卫身上，Awake 里解析 IEnemyTarget
                      // 刻意不引用 GuardController：Gameplay 的 asmdef 不能引用 RTT.AI
LevelFlowController : Stage | HasEnded | TargetGuardId | RestartLevel()
  // 订阅 GuardKilledEvent（命中目标 → 阶段 2 + SetArmed(true)）、HeroKilledEvent（→ Defeat）、
  // GuardStateChangedEvent（记录 WasZeroAlert）；撤离阶段 Update 里读 AreAllHeroesInside → Victory。
  // 结算：广播 LevelEndedEvent 后 Time.timeScale = 0 冻结世界；Awake 里复位为 1 防跨场景残留。
  // RestartLevel() 由结算面板、暂停控制器调用；结算后由 LevelFlowController 处理 R。
PauseController（-90）: 瞄准和影子模式优先处理 Esc；常规游玩按 Esc 暂停，R 重开。
  // 暂停期间由 ResumePressed（程序集内）接收 Esc，LateUpdate 恢复原时间倍率和输入。

PlayerInput（Phase 4 增补）
  RestartPressed(R，不受锁影响) | IsLocked | SetInputLocked(bool)
  // 订阅 LevelEndedEvent → _locked = true；常规操作在读取侧门禁，
  // 这样结算发生在同帧中段时，本帧后续消费者也立刻读到空输入。
```

---

## 7. Presentation / UI（Phase 4，全部运行时构建 uGUI，零美术资产）

> 依赖：`Assets/Plugins/Demigiant/DOTween/`（1.2.825 预编译 DLL，asmdef 自动引用）。
> 三个 HUD 组件各自建 Canvas（Overlay + CanvasScaler 1920×1080），**不需要绑任何节点引用**；
> 找不到依赖组件时用 `FindObjectOfType` 兜底。

```
HeroSkillHud      : 左下角双英雄卡（选中高亮 / 站立蹲伏图标 / Q、E 技能槽 + Radial360 冷却遮罩 + 剩余秒数）
                  订阅 HeroSwitchedEvent / StanceChangedEvent / SkillCooldownUpdatedEvent / HeroDamagedEvent / LevelEndedEvent
                  SkillTargetingChangedEvent 驱动瞄准槽边框脉冲，UiSkillIcons 为两张卡共享四个技能和两个姿态图标
                  每帧读 HeroSkillCooldowns.GetRemaining 画进度（事件是节流的，只有开始/结束两个时刻）
ObjectiveHud      : 右上角目标栏（阶段文案 / 副提示 / 击杀数 / 影子模式 0.50x 徽标）
                  订阅 ObjectiveUpdatedEvent / GuardKilledEvent / ShadowModeToggledEvent / LevelEndedEvent
SettlementPanel   : 模态结算弹窗（胜负标题 / 耗时 / 击杀数 / 零警戒徽章 / 失败阵亡英雄 / 快速重试按钮）
                  订阅 LevelEndedEvent；按钮 → LevelFlowController.RestartLevel()
                  Awake 后 Canvas.enabled = false，弹窗前不渲染也不吃点击
ObjectiveWorldMarker : 红衣目标脚下红色呼吸光圈；阶段 2 自动隐藏
ControlsHintBar : H 折叠或展开，暂停或结算时隐藏
DebugOverlayHud : F3 开关，默认隐藏。每 0.25 秒按未缩放时间显示 FPS、平均帧耗、时间倍率、待命数、守卫四态与英雄姿态/隐身。
                  初始化读取场景快照，订阅 GuardStateChanged / GuardKilled / StanceChanged / HeroStealthChanged，按守卫 ID 去重。
PauseMenuPanel : 监听 PauseToggledEvent，按钮发布 PauseMenuRequestedEvent，由 PauseController 响应
OffscreenObjectiveIndicator : 屏外显示目标或撤离点方向，以及当前英雄到该点的水平直线距离；进入画面或结算后隐藏
ExtractionHighlight  : 撤离区贴地绿环（半径取自 ExtractionZone 的 BoxCollider），阶段 2 亮起 + 呼吸
HeroHealthPips    : 卡片右上两枚心形（满血红 / 失去暗灰，同一张 UiSprites.Heart 染色），订阅 HeroDamagedEvent 刷新
内部基建：UiKit（Canvas/圆角面板/文字/按钮）、UiSprites（圆角 / 圆形 SDF + 心形隐函数 3×3 超采样，进程内共享）、
         HudTween（DOTween 封装，全部 SetUpdate(true) 不受 timeScale 影响）、HeroCardView（单卡视图，非 MonoBehaviour）
```

**UI 事件解绑约定**：每个组件持 `EventSubscription<T>` 字段，`OnDisable` 与 `OnDestroy` 各 Dispose 一次（幂等）；
`OnDestroy` 里还要 `Destroy` 自己创建的 Canvas、Material、LineRenderer，并 `RemoveListener` 按钮回调。

---

## 8. Presentation / Characters（Phase 4 动画驱动，Playables 建图，无 AnimatorController）

```
CharacterAnimationSetSO : Idle/Walk/Sprint/Crouch/Attack/ThrowAttack/RangedAttack/Carry/Die（AnimationClip）
                          WalkStrideSpeed | SprintStrideSpeed | CrouchStrideSpeed（m/s，1 倍速对应的前进速度）
                          IsUsable（至少要有 idle + die）
AnimationPlayableSet    : Build(Animator, SO) | IsValid | Length(Slot) | HasClip(Slot)
                          ClearTargets / SetTarget(Slot, w) / Apply(dt, fadeSpeed) / Restart(Slot)
                          Advance(Slot, dt, rate) -> bool 播完 | SetSpeed(Slot, k) | Dispose()
                          // Slot = Idle/Walk/Sprint/Crouch/Carry/Attack/Throw/Ranged/Die（顺序即混合器端口号）
CharacterAnimationDriver（abstract）  : IsDead | Playables
  [SerializeField] _set / _visual / _visualYawOffset / _groundOffset / _followSmoothTime / _yawDegreesPerSecond
  子类只实现 HorizontalSpeed（+ 可选 BaseSlot / IsSprinting），在 OnDriverAwake 里订阅事件，
  OnDriverDestroy 里退订（**不要自己写 Awake/OnDestroy**，会盖掉基类）。
  播放速度 = 实际速度 / 步幅速度（夹 0.55~1.9）；视觉根在 LateUpdate 做 SmoothDamp 跟随 + Y 轴朝向缓动。
  钩子 ApplyVisualOffset(dt)（.Pose.cs）：视觉根同步**之后**调，供子类叠加步态起伏；
  配套 OffsetVisualPosition / OffsetVisualRoll（只改 _visual，不碰逻辑根）。
  一次性动作 TriggerOneShot / 倒地 TriggerDeath 也在 .Pose.cs（基类本体守住行数上限）。
HeroAnimationDriver : 读 NavMeshAgent.velocity / HeroMotor.Stance / HeroCarryState.IsCarrying
  订阅 CommandStarted（记 Skill）→ CommandFinished(Succeeded)（播 Attack/Throw/Ranged）、
  CommandFailed（清 pending）、HeroKilledEvent（倒地定格）
  蹲伏 / 扛尸：素材的 crouch、holding-both 是**纯静态姿势**（实测 0 条曲线有变化），单靠它们移动就是滑行；
  所以用 GaitBob 做两件事——① 把 Walk 按 WalkBlend（蹲行 0.38 / 扛尸 0.42）叠一点给腿动作；
  ② 程序化 bob(0~3cm) + roll(±2.2°) 补落脚感，相位按 speed/stride/片段时长推进，速度 0 时归零。
GuardAnimationDriver : 读 GuardController.Agent.velocity（空则懒补一次解析）；Idle ↔ Walk 按速度混合；
  GuardFiredEvent 匹配 ID → TriggerOneShot(_attackPose, _attackRate) 播攻击（默认 Ranged=holding-right-shoot，
  可切 TwoHandedShot=Throw / MeleeSwing=Attack）；GuardKilledEvent 匹配 ID + 轮询 GuardController.IsDead 双通道倒地。
  _logAnimation 勾选后每次开火打一行日志（排查攻击没动作）。
  // 注意：攻击动作只在「扣扳机那一帧」播 0.2s；警戒前摇期间守卫保持待机，素材里没有 aim 动作
WeaponAttachment : 运行时把武器 SetParent 到骨骼（这套低模没有手部骨骼，只能挂 arm-right / arm-left），
  Attach() 会同步把武器整棵子树设成骨骼所在层（否则墙后剪影里武器会"漏出来"）；Detach() 还原父级与层。
  现场景里英雄武器（weapon-sword / weapon-bow）与守卫武器（weapon-shooter）都是**离线直接烘在 arm-right 下**的普通子物体
  （不再靠本组件运行时吸），缩放 1、旋转 identity；枪口是模型局部 +Z 端，identity 即朝前。
CharacterVisualSync （internal）：SmoothDamp 位置 + MoveTowardsAngle 朝向 + 保留模型轴向修正（只叠加 Y 轴）
Editor：Tools/RTT/角色动画/{1. 生成动画配置 (SO)，2. 挂接模型到英雄与守卫}
  // 1 从 FBX 子资产按 take 名填 SO，步幅取 HeroConfigSO/GuardConfigSO 的真实移速
  // 2 实例化低模 → 关白盒身体 MeshRenderer（保留 Collider）→ 挂驱动并接线，全程 Undo，可重复执行
ShadowGhostView      : 传入 SkinnedMeshRenderer 时用 BakeMesh 烘当前姿势做半透明剪影（CapturePose 在显形时调一次），
                       传 null 自动退回白盒胶囊

XRay（Phase 4 Task 4）
XRaySilhouetteFeature（ScriptableRendererFeature，装在 URP-Renderer.asset 的子资产）
  Settings: passEvent(默认 AfterRenderingTransparents) / occluderLayerMask(1<<6 | 1<<7 = Obstacle+Bush，草丛出剪影；遮挡图用 BlendOp Min 逐像素取最近遮挡物) /
            heroLayerMask(1<<11) / guardLayerMask(1<<12) /
            occluderDepthMaterial / heroSilhouetteMaterial / guardSilhouetteMaterial
  // 自带一张 R32_SFloat 的 RTHandle：只把 Obstacle 层刷成"视空间距离(米)"，清屏值 100000
  // 再画角色剪影 → Shader 采样该图，clip(viewDepth - occluderDepth - _DepthBias) 只留被挡像素
  // **完全不读硬件深度 / _CameraDepthTexture**：本工程 URP 14 在 DrawOpaqueObjects 之后会 Clear 深度，
  //   CopyDepth 拷到空深度，任何深度比较方案都不可靠（实测 Greater 全显示、Less 全不显示）
  DrawLayer: 过滤用**原材质**队列（角色/墙体都是 Opaque），overrideMaterial 换成剪影/深度材质
XRayLayers           : HeroName="XRayHero"(slot 11) / GuardName="XRayGuard"(slot 12) | Hero/Guard(层索引) | IsConfigured
                       // 仅用于剪影 Pass 的层筛选，不参与任何物理查询；模型常驻这两层（相机剔除掩码为 Everything）
XRaySilhouette.shader: 采样 _XRayOccluderDepthTex 做 clip；Blend SrcAlpha OneMinusSrcAlpha / ZWrite Off / ZTest Always
  属性：_BaseColor(含 A 通透度) / _RimColor / _RimPower / _RimStrength / _PulseSpeed / _PulseAmount / _DepthBias(米)
XRayOccluderDepth.shader: 只写视空间线性距离（-TransformWorldToView(ws).z），ZWrite On / ZTest LEqual
Editor：Tools/RTT/X-Ray/{1. 生成剪影材质（3 份），2. 一键接入}
  // 2 = 建层 → 角色模型固定到 11/12（旧 tagger 组件会被删掉）→ 在 URP-Renderer.asset 里
  //     建 XRaySilhouetteFeature 子资产并接好三份材质 / 层掩码 → 停用旧的 XRay Hero/Guard Render Objects
```

## 9. Presentation / Audio（Phase 4 Task 5）

```
AudioCueType（Data，13 个槽位，成员带中文 InspectorName）
  Assassinate / RangedKill / KnifeThrow / StoneImpact / GuardSuspicious / GuardAlert /
  ShadowOn / ShadowExecute / ShadowOff / HeroKilled / Victory / Defeat / HeroHurt；AudioCueTypes.Count = 13
  ⚠ 新槽位只能**追加到末尾**：枚举值已写进已有 AudioConfig.asset，插中间会让旧槽位错位
AudioConfigSO（Create 菜单：RTT/音频配置）
  MasterVolume
  AudioCueEntry{Cue, Clips[], Volume, PitchMin, PitchMax, SpatialBlend}（SpatialBlend 1 = 世界音，0 = UI）
  AudioCueThrottle{Cue, MinInterval, MaxConcurrent}
  TryGetEntry(cue, out entry) / GetMinInterval(cue) / GetMaxConcurrent(cue)
  EnsureCompleteEntries()：补空缺槽位并 SetDirty（已配置条目原样保留）；HasClips(cue)；SetClips(cue, clips)
  [ContextMenu「补全缺失的音效条目」] 与菜单 1 都走 EnsureCompleteEntries
Editor：Tools/RTT/音频/{1. 创建或补全音频配置 (Data/AudioConfig.asset)，
                        2. 按文件名自动填充 clip（只填空槽），3. 覆盖式重新填充，4. 定位音频文件夹}
  // 扫描 Assets/_Project/Audio 下全部 AudioClip，文件名归一化（去 _ - 空格、转小写）
  // 后含关键词即归类（暗杀/assassinate、石子/stone、同步执行/execute…），多变体全收进 Clips[]
  // 关键词表见 Assets/_Project/Audio/README.md
AmbientAudioPlayer（PresentationJuice）使用独立循环音源，留空 Clip 时禁用。
  ShadowModeToggledEvent 调整音量和音高，LevelEndedEvent 按未缩放时间淡出。

AudioEventPlayer（挂任意空物体 + 拖 AudioConfigSO）
  GuardKilledEvent            → Killer==Blade 播暗杀 / 否则播飞刀命中（用事件世界坐标）
  CommandStartedEvent(RangedKill) → 飞刀出手（英雄锚点）
  SoundEmittedEvent(StoneThrow)   → 石子落地；其余 SoundType 忽略（脚步该用循环声源）
  GuardStateChangedEvent      → Suspicious 起疑 / Alert 警戒（GuardId → VisionSensor 锚点）
  ShadowModeToggledEvent(true)    → 影子开启
  ShadowModeToggledEvent(false)   → **同帧有 CommandStartedEvent** ? 同步执行 : 手动关闭
                                    （同步执行没有独立事件，靠同帧下发计数区分，不改 Gameplay）
  LevelEndedEvent → 胜利 / 失败；HeroKilledEvent → 阵亡；HeroDamagedEvent → 受伤
  锚点：Awake 一次性 FindObjectsOfType<HeroUnit> / <VisionSensor>，Update 内零查找
  音量：entry.Volume × MasterVolume 逐条相乘，**不改 AudioListener.volume**（避免污染其它系统）
AudioSourcePool（构造即建 capacity 个子物体 + AudioSource，运行期零 new / 零 Destroy）
  TryPlay(cue, clip, volume, pitch, position, spatialBlend)；无空闲声源时抢占「最早结束」的那个
  CountActive(cue) 供并发上限判定；记账一律 Time.unscaledTime（影子模式 timeScale 0.35 下不会误判为"一直在响"）
CameraJuice（挂 CameraRig / Main Camera / 任意空物体都行：逐级兜底 本物体 → 子级 → Camera.main → FindObjectOfType，也可直接指定 _cameraOverride）
  击杀  → 沿本地 -Z 推近 0.35m（0.06s 进 / 0.2s 出）+ FOV -1.2° + 2.2° roll 微震（0.28s 衰减）
  阵亡  → 1.4 倍距离 + 3.2° 抖动；警戒 → 只轻抖 0.5° 不推近；结算 → 极轻
  受伤 → HurtShakeAngle 1.6° 轻抖（不推近，推近只留给击杀）
  位置写 localPosition 用「叠加」：Rig 每帧 Update 重写基础值，LateUpdate 加偏移不会跨帧累积
  旋转写 localRotation = _restRotation * shakeRot；FOV 用 _baseFieldOfView - kick × 驱动量
  所有补间 .SetUpdate(true)：结算 timeScale=0 / 影子模式 0.35 下依然走真实时间
```


### 编辑器关卡自检（RTT.EditorTools）

`LevelSelfCheckMenu.RunSilent() → LevelCheckResult` 输出 Console 汇总并返回 Errors、Warnings、Notes。菜单 1b 静默运行，菜单 1 另显示结果弹窗。
