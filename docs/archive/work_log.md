# 工作日志归档（Work Log Archive）

> 本文件是 `.workbuddy/memory/` 下所有按日期记录的每日工作日志的**原文归档**。
> 归档时间：2026-12-08。内容未做任何删改，仅将各级标题降一级以便统一目录。
> 目的：把常驻上下文里"按日期流水账 + 已完成任务详情 + Bug 修复记录"移出 memory，只保留当前状态快照。
> 检索建议：需要回顾某个历史 Bug 的根因/修法时再打开本文件（不必常驻上下文）。

---

## 2026-12-04


### Git 远程仓库连接
- 项目原先未初始化 Git。已执行 `git init -b main` 并添加远程 `origin`：https://github.com/1192044077/RTT
- 当前无提交，17 项未跟踪；仓库缺少 Unity `.gitignore`，`Library/`、`Temp/`、`Logs/` 等生成目录会被纳入提交，需先补忽略规则。
- 本地未配置 `user.name` / `user.email`，提交前需要设置。
- 网络限制：代理返回 502、直连 GitHub 超时；匿名 WebFetch 该 URL 返回 404（仓库为私有）。因此暂时无法 fetch/push。

### Git 首个提交（用户确认后执行）
- 已设置项目级身份：`Nameless <1192044077@qq.com>`。
- 新增 `.gitignore`：忽略 Unity 生成目录（Library 532M、Temp、Logs、UserSettings 等）、本地工具缓存 `.codely-cli/`（373M）与 `.workbuddy/`、IDE/系统文件，以及压缩包/视频/PSD/FBX/字体/unitypackage 等大体积二进制类型；保留 Assets 下的 `.meta`。
- 首个提交：`2e55b40`，36 个文件、3244 行，最大文件仅 31 KB；工作区干净。
- `git push -u origin main` 仍因代理 502 失败，待网络恢复后由用户重新执行。

### 推送成功与 SourceTree 问题定位（23:52 后）
- 隐私处理：提交作者/提交者邮箱改为 `noreply@users.noreply.github.com`；扫描仓库内容无邮箱/令牌/本地路径等隐私信息。
- 根因 1：系统代理 `127.0.0.1:14857` 返回 502；根因 2：Git for Windows 默认 Schannel 在 TLS 握手时被重置。curl/OpenSSL 正常。
- 解决：项目级设置 `http.sslBackend=openssl`、`http.proxy=`（空），普通 `git push` 即可工作。
- 远程 `main` 原有初始化提交 `d17d7b2`（README/LICENSE）；本地提交已 rebase 到其上，最终 `00c1d5a` 推送成功，`main` 跟踪 `origin/main`，工作区干净。
- SourceTree 3.4.33：使用系统 Git `C:\Program Files\Git`，代理模式为 OperatingSystem（会踩 502）；其 DefaultEmail 原为 QQ 邮箱，已改为 GitHub noreply。

### 提交身份改为可计入 GitHub 贡献（23:56 后）
- 用户希望署名到 GitHub 账号以刷贡献。采用远程初始提交里的 GitHub 专属 noreply 邮箱：`76654109+1192044077@users.noreply.github.com`。
- 项目级 `user.email` 已改为该地址；SourceTree 的 `DefaultEmail` 也同步改为该地址。
- 用 `git commit --amend --reset-author` 改写提交，并 `git push --force-with-lease` 更新远程。最终 `7886a0a`，远程 HEAD 已同步，工作区干净。

---

## 2026-12-05


- 安装 AI Navigation 包：在 `Packages/manifest.json` 新增 `com.unity.ai.navigation: 1.1.7`（团结引擎镜像源，最低支持 Unity 2022.3，依赖 `com.unity.modules.ai` 已存在）。未改动业务代码；编辑器已打开，需等待 Package Manager 自动解析。
- 修复 UPM 下载 `com.unity.ai.navigation@1.1.7` 时 `Error: aborted`：根因是 `download-packages.unity.cn` CDN 太慢（~120 KB/s，编辑器 65s 超时）。改为手动下载并校验 SHA1 后放到 `Packages/com.unity.ai.navigation-1.1.7.tgz`，manifest 依赖改为 `file:com.unity.ai.navigation-1.1.7.tgz`，绕开慢 CDN。切回编辑器触发解析即可。

### Phase 1 - Task 1：Core 基础设施（已完成）

新增 6 个文件（均在 `Assets/_Project/Scripts/Core/`）：

- `GameLayers.cs` — 6 层名称常量 + 索引/LayerMask 静态缓存（`Ground=3/Obstacle=6/Bush=7/Hero=8/Enemy=9/Corpse=10`，已对照 TagManager 核实）+ 组合掩码 `UnitMask`/`OccluderMask`/`GroundClickMask` + Play 时层缺失自检。
- `Enums.cs` — `HeroId`(byte, Blade=0/Crow=1，无 None 以便直接当索引) / `StanceType` / `CommandStatus`(Idle,Running,Succeeded,Failed,Cancelled) + `IsFinished()` 扩展 + `HeroIds.Count`。
- `Events/EventBus.cs` — 静态门面：Subscribe/Unsubscribe/Publish(in)/GetSubscriberCount/ClearAll；`SubsystemRegistration` 时自动清空悬挂订阅。
- `Events/EventChannel.cs` — 每事件类型一个泛型静态通道（`where T : struct` + `Action<T>`），发布零查找/零装箱/零 GC；多播委托不可变故遍历中增删安全；`EventChannelRegistry` 负责统一清理。
- `Events/HeroEvents.cs` — `HeroSwitchedEvent` / `StanceChangedEvent` / `HeroArrivedEvent`。
- `Events/CommandEvents.cs` — `CommandStartedEvent` / `CommandFinishedEvent`。

命名空间约定：`RTT.Core` / `RTT.Core.Events`（后续 `RTT.Gameplay` / `RTT.AI` / `RTT.Presentation`）。未加 asmdef（用户选择暂不加）。事件结构体不引用 Gameplay 类型，保持 Core 零业务依赖。

- 修 `EventChannel.Contains` 的 CS0252：`list[i] == handler`（左侧静态类型是 `System.Delegate` 类，退化为引用比较，重复订阅漏检）改为 `list[i].Equals(handler)` 做 target+method 值比较。
- 新增 `Scripts/Core/RTT.Core.asmdef`（唯一 asmdef，references 空，autoReferenced true，rootNamespace `RTT.Core`），用于编译校验。

### Phase 1 - Task 2：两个 SO（已完成，待手建资产）

- `Scripts/Data/CameraConfigSO.cs` — 命名空间 `RTT.Data`。字段 `_panSpeed`(18,世界单位/秒) / `_zoomSensitivity`(2.5, 每格滚轮线性距离) / `_minDistance`(10) / `_maxDistance`(30) / `_defaultDistance`(18) / `_rotateSpeed`(90,度/秒) / `_pitchAngle`(55) / `_boundsMinXZ`(-25,-25) / `_boundsMaxXZ`(25,25)。提供只读属性、`BoundsXZ`(Rect, x/y 对应世界 x/z)、`ClampToBounds(Vector3)`、`OnValidate` 夹取。
- `Scripts/Data/HeroConfigSO.cs` — 字段 `_heroId` / `_walkSpeed` / `_crouchSpeed` / `_sprintSpeed` / `_turnAngularSpeed` / `_sprintNoiseRadius`；OnValidate 保证 crouch ≤ walk ≤ sprint。属性名用 `Id` 而非 `HeroId`，避免与枚举类型同名造成遮蔽。
- 待用户在 `Assets/_Project/Data/` 手建 3 个资产：DefaultCameraConfig、HeroConfig_Blade、HeroConfig_Crow。（已建完）

### EventBus 订阅句柄机制（Task 1 加固）

- 新增 `Core/Events/EventSubscription.cs`：`EventSubscription<T> : IDisposable`（**可变 struct，勿声明 readonly 字段**），零分配，`Dispose()` 幂等；重复订阅被拒绝时返回 inactive 句柄，避免误删已有订阅。
- `EventBus.Subscribe<T>` 改为返回 `EventSubscription<T>`；`Unsubscribe` 保留为手动兜底。
- `EventChannel` 改为维护 `_snapshot`（Delegate[]）：**在订阅/退订时立即重建**，不在发布时惰性重建——保证 `Update` 中的 `Publish` 永不分配。发布路径统一走数组遍历（dev 与 release 一致）。
- 开发期失效检测：`#if UNITY_EDITOR || DEVELOPMENT_BUILD` 内检查 `handler.Target is UnityEngine.Object && == null`，命中则 `LogError` 并就地 Remove；Release 该分支被剔除。**不做 release 期静默跳过**（掩盖 bug、高频有 native 开销）。

### Phase 1 - Task 3：RTS 相机（已完成）

- 新增 `Scripts/Gameplay/Camera/RtsCameraController.cs`（193 行），命名空间 **`RTT.Gameplay.Cameras`**（复数：若用 `RTT.Gameplay.Camera` 会遮蔽 `UnityEngine.Camera` 类型名）。
- 层级：`CameraRig`（脚本，位置=地面聚焦点，localRotation=Euler(pitch,yaw,0)）→ `Main Camera`（localPosition=(0,0,-distance)，localRotation 被脚本强制 identity）。俯仰只由 Rig 承担，避免双重俯角。
- 方向数学：`forwardXZ=(sin yaw,0,cos yaw)`、`rightXZ=(cos yaw,0,-sin yaw)`；pitch 绕 X 轴不影响 XZ 基向量。对角输入 ClampMagnitude 归一。平移速度按 `PanSpeed * (distance/MinDistance)` 缩放。
- 零 GC：不用 Camera.main，Awake 里 `GetComponentInChildren<Camera>` 一次；Update 只用 GetKey/mouseScrollDelta/结构体数学/SmoothDamp；时间源 `Time.unscaledDeltaTime`。
- 缩放：target + `Mathf.SmoothDamp`（`_zoomSmoothTime` 新增字段，默认 0.12）。
- `CameraConfigSO` 改动：新增 `_zoomSmoothTime`，`_pitchAngle` 默认 55→45。**已有资产里 pitch 仍是 55，需用户手改 45**。
- 关键提醒（已告知用户）：Main Camera 的 Projection 必须是 Perspective，正交投影下 distance 变化不会改变视野。

### Phase 1 - Task 4：单点输入 + 双角色选择（已完成）

- 新增 `Scripts/Gameplay/Input/PlayerInput.cs`：`[DefaultExecutionOrder(-100)]` 每帧采样一次（键位唯一入口），对外只读属性 MoveAxis(已对角归一)/ZoomDelta/RotateAxis/SelectSlot/CyclePressed/PrimaryPressed/PointerRay。命名空间 **`RTT.Gameplay.Inputs`**（避免遮蔽 `UnityEngine.Input`）。
- 新增 `Scripts/Gameplay/Units/HeroUnit.cs`：持 HeroConfigSO，Awake 缓存 `GetComponentInChildren<Collider>`，暴露 Id/Config/HitCollider。
- 新增 `Scripts/Gameplay/Units/HeroSelectionManager.cs`：1/2 键按 HeroId 精确选中、Tab 按数组轮切、左键只打 `GameLayers.HeroMask`，**落空不清空选中**；点击命中用 Awake 缓存的 Collider 引用比对（Update 内无 GetComponent）；变化时只 `EventBus.Publish(HeroSwitchedEvent)` + Debug.Log；Start 里发一次 `Previous == Current` 的初始广播。
- `RtsCameraController` 改为读 `PlayerInput`（Awake 用 `FindObjectOfType<PlayerInput>()` 兜底），对角归一移入 PlayerInput。
- `docs/ARCHITECTURE.md` 目录树新增 `Gameplay/Input/`。
- 修数据 bug：`HeroConfig_Crow.asset` 的 `_heroId` 仍是 0（Blade），导致 `HeroSelectionManager` 重复 Id 校验报错。已把该资产改为 `_heroId: 1`，并把重复 Id 的报错信息补上资产名。
- 注意：团结引擎的 `.meta` GUID 是 base64，而场景 YAML 里是 32 位 hex，两者**不能直接字符串比对**，排查引用问题时不要靠 grep 对撞。

### 编辑器校验约定（低噪声）

- 新增 `Scripts/Editor/HeroConfigSOEditor.cs`（`RTT.EditorTools`，命名空间避开 `Editor` 类型遮蔽）：资产名与 `Id` 不匹配时在 Inspector 顶部显示黄色 HelpBox。
- 判定用 `name.IndexOf(idName, StringComparison.OrdinalIgnoreCase) >= 0`（包含语义），Crow_V2 / Crow_Test 均合法；不用 `string.Contains(string, StringComparison)`，该重载在 .NET Standard 2.0 兼容级别下不存在。
- **约定：Data 层不写 Debug 日志；校验提示一律走自定义 Inspector 的 HelpBox**，避免 Ctrl+D 复制资产时刷屏。

### Phase 1 - Task 5：ICommand + CommandExecutor（已完成）

- `Gameplay/Commands/ICommand.cs`：`Hero` / `Preview` / `CanExecute` / `Execute` / `Tick(float)->CommandStatus` / `Cancel`。
- 契约核心：**`Cancel()` = 终止并统一清理，成功/失败/被替换都会调用，必须幂等**（不另设 Cleanup，与规格措辞对齐）。`Tick` 不得返回 `Idle`。
- `Gameplay/Commands/CommandPreviewData.cs`：readonly struct，`HasTarget` / `ExecutorPosition` / `TargetPosition` + `None`。
- `Gameplay/Commands/CommandExecutor.cs`：`TryIssue(cmd)` **先 CanExecute 校验，通过后才 Cancel 旧指令**（无效指令不打断在途）。三条终止路径（Tick 终态 / 被替换 / OnDisable）统一走 `FinishCommand`；先 `_current = null` 再 `Cancel()` 防重入；Tick 后 `ReferenceEquals` 校验防指令自替换。事件只在执行器广播，指令保持纯净。OnDisable 静默清理不广播。
- `Editor/CommandExecutorTestMenu.cs`：自定义 Inspector 按钮 + `internal TestCommand`（仅编辑器程序集，不进打包），用于真实验证 Cancel 与清理成对。
- 注意：`CommandExecutor` 里不要加名为 `HeroId` 的属性（会与枚举同名遮蔽）。

### Phase 1 - Task 6：MoveCommand + HeroMotor + 右键下达（已完成）

- `Gameplay/Units/HeroMotor.cs`：封装 `NavMeshAgent`（`[RequireComponent]`）。`MoveTo(dest, sprint)` 只调 `SetDestination`（不先 ResetPath，避免顿挫）；`IsSprinting`/`StanceType` 状态在此；冲刺自动 `SetStance(Standing)` 并广播 `StanceChangedEvent`；`HasArrived` 的容差 = `stoppingDistance + 0.05`（**只用 5cm 会导致永远判定不到达**）；`EmitSprintNoise()` 为空实现，作为 Phase 2 `NoiseEvent` 广播点的预留；gizmo 画冲刺噪音半径 + 当前路径终点。
- `Gameplay/Commands/MoveCommand.cs`：实现 ICommand；抵达时发 `HeroArrivedEvent` 并返回 Succeeded；`Cancel()` → `motor.Stop()` 幂等。
- `Gameplay/Commands/MoveCommandIssuer.cs`：右键 → 只打 `GroundClickMask` → `NavMesh.SamplePosition` 吸附 0.5m → 双击判定（时间窗/距离来自 HeroConfigSO）→ 交给当前英雄的 executor。Awake 建 `Binding{Hero,Motor,Executor}[]` 缓存，Update 内零 GetComponent。
- `HeroConfigSO` 新增 `_doubleClickWindow`(0.3) / `_doubleClickMaxDistance`(0.5)；`PlayerInput` 新增 `SecondaryPressed`；`HeroSelectionManager` 新增只读 `Heroes` 视图供 Issuer 建缓存。
- 事件分工细化：生命周期事件（Started/Finished）归 CommandExecutor，业务语义事件（Arrived/未来 Noise）归具体指令。
- 退出 Play 报 `"Stop" can only be called on an active agent that has been placed on a NavMesh`：**NavMesh 在退出播放时先于组件 OnDisable 被回收**。已在 `HeroMotor` 加 `IsAgentOnNavMesh()`（存在 + isActiveAndEnabled + isOnNavMesh）守卫：`Stop()` 静默跳过、`MoveTo()` 一次性告警；`MoveCommand.CanExecute` 增加 `IsReadyToMove`，避免 agent 未就位时创建永远到不了终态的指令。
- 场景排查经验：解析 `*.scene` YAML 统计每个物体的 `m_Layer` 与组件 classID（64=MeshCollider、65=BoxCollider、136=CapsuleCollider、195=NavMeshAgent、114=MonoBehaviour、23=MeshRenderer、33=MeshFilter），比肉眼看 Inspector 可靠。曾据此发现：Issuer 物体没挂脚本、Plane 缺 MeshCollider、Hero_Blade 缺 CapsuleCollider。

### Phase 1 - Task 7：姿态切换 + 草丛隐身（已完成）

- `Core/Events/HeroEvents.cs` 新增 `HeroStealthChangedEvent{Hero, IsInBush, IsHidden}`。
- `Gameplay/Units/HeroStealthState.cs`：`[RequireComponent(HeroUnit, HeroMotor, Rigidbody)]`，Awake 强制 RB `isKinematic=true` + `useGravity=false`（Trigger 事件必须有一方带 RB，默认 RB 会把英雄拽下去）；**用重叠计数而非 bool**（相邻草丛 Enter(B)/Exit(A) 顺序会误判）；`IsHidden = IsInBush && HeroMotor.Stance == Crouching`，姿态唯一真值在 HeroMotor；订阅 `StanceChangedEvent`（用 EventSubscription 句柄，OnDisable Dispose）触发重算；只在真实变化时广播 + 打一行日志；OnDisable 静默复位不广播。
- `Gameplay/Units/HeroStanceController.cs`：场景级，C 键 → 当前英雄 `motor.SetStance(取反)`；Awake 缓存 hero→motor 数组。
- `HeroMotor.SetStance`：冲刺中切蹲伏会先 `IsSprinting = false`（玩家意图优先）。
- `PlayerInput` 新增 `ToggleStancePressed`（KeyCode.C）。
- 场景现状：Bush 两个 BoxCollider 已 IsTrigger=1，英雄原无 Rigidbody（由 RequireComponent 自动补）。
- 问题：点草丛报"点击点附近没有 NavMesh" → 根因是**烘焙时把草丛网格算进了 NavMesh，草地处成了空洞**，与"未烘焙"无关。修法：给灌木加 `NavMeshModifier`(Ignore From Build) 或从 NavMeshSurface 的 Include Layers 里排除 Bush(7)，再 Bake。
- `MoveCommandIssuer` 的 NavMesh 采样半径已从 const 改为 `[SerializeField] _destinationSampleRadius`(0.5)，告警文案补上点击坐标与排查步骤。

### Phase 1 - Task 8：表现层闭环（已完成）

- `Scripts/Presentation/` 四个文件（共 517 行）：`WhiteBoxVisuals`（运行时造圆盘 + URP/内置透明材质切换 + 颜色读写）、`HeroSelectionFeedback`（选中光环，Awake 用 `FindObjectsOfType<HeroUnit>` 建 Id→Transform 表，LateUpdate 跟随位置，**光环不设为子物体**以免被蹲伏缩放压扁）、`HeroBodyFeedback`（蹲伏纵向缩放+变色、隐身半透明；指数插值 `1-exp(-speed*dt)`；材质用实例化 `.material` 防互相污染）、`MoveMarkerFeedback`（命令落点标记，单例复用 + 淡出）。
- 事件解绑：`OnEnable` 订阅、`OnDisable` Dispose、`OnDestroy` 再 Dispose（幂等），满足"OnDestroy 完整解绑"。
- 依赖方向已用 grep 验证：`Gameplay/Data/Core/AI` 对 `Presentation` **零引用**；Presentation 只读引用 `HeroUnit`（符合 ARCHITECTURE 单向依赖）。
- 透明材质要点：URP 需 `_Surface=1` + `_SURFACE_TYPE_TRANSPARENT` + renderQueue 3000 + Src/DstBlend/ZWrite；内置 Standard 需 `_Mode=3` + `_ALPHABLEND_ON`。只在状态边沿切换，不每帧改关键字。
- 待办：用户验收通过后把 `AGENTS.md` 的 `CURRENT_PHASE` 改为 `Phase 2`。
- 场景排查技巧（补充）：hex GUID 无法与 meta 的 base64 GUID 对撞，但可以按**序列化字段名**定位脚本归属（如 `_crouchScaleY`→HeroBodyFeedback、`_duration`→MoveMarkerFeedback、`_diameter`→光环/标记）。据此发现：`Feedback` 空物体上误挂了 HeroBodyFeedback（导致 "缺少 HeroUnit 或 MeshRenderer" 报错），且 HeroSelectionFeedback 尚未挂载。
- `HeroBodyFeedback` 已改为更宽容的查找（GetComponent → GetComponentInParent 找 HeroUnit；GetComponent → GetComponentInChildren(true) 找 MeshRenderer），报错信息带头物体名与修复指引。

### Phase 1 验收通过 → 切换 Phase 2

- 用户确认 Task 8 验证完毕，`AGENTS.md` 的 `CURRENT_PHASE` 已由 `Phase 1` 改为 `Phase 2`。
- 同步把 Phase 1 的架构快照、命名空间/事件/场景挂载约定写进 `MEMORY.md`，供新会话直接接手；建议用户在**同一工作区**开新对话以清理上下文（memory 文件会被自动携带）。
- Phase 1 交付清单：Core（GameLayers/Enums/EventBus/EventSubscription/6 个事件）、Data（CameraConfigSO/HeroConfigSO）、Gameplay（Input/Cameras/Units/Commands 共 9 个脚本）、Presentation（4 个）、Editor（2 个自定义 Inspector）。

---

## 2026-12-06


### Phase 2 - Task 1：核心事件与守卫配置（Core + Data）

新增/修改：
- `Scripts/Core/Enums.cs`：追加 `GuardStateType`（Patrol/Suspicious/Alert/Dead）、`SoundType`（Footstep/StoneThrow/Gunshot）；追加 `GuardIds.None = -1`、`GuardAwareness.Max = 100f` 与 `Normalize()`（量程是规格固定值，不进 SO）。
- `Scripts/Core/Events/SoundEvents.cs`（新）：`SoundEmittedEvent(Position, Radius, Type)`，刻意不带发声者身份。
- `Scripts/Core/Events/GuardEvents.cs`（新）：`GuardAwarenessChangedEvent`（带 `Normalized` 派生属性）、`GuardStateChangedEvent`、`GuardKilledEvent`。
- `Scripts/Core/Events/HeroEvents.cs`：追加 `HeroKilledEvent(Hero, Position, KillerGuardId)`。
- `Scripts/Data/GuardPerceptionConfigSO.cs`（新）：视野夹角/半角、实线 7m、虚线 14m、采样 36、警戒增长 60 /s、衰减 20 /s、草丛贴身 1.5m、听觉倍率 1.3、开火前摇 0.65s；OnValidate 夹取非法组合。
- `Data/DefaultGuardPerceptionConfig.asset`（新）：默认值资产，脚本引用 guid 与 `GuardPerceptionConfigSO.cs.meta` 一致。

约定备忘：
- 守卫标识统一用 `int`（数量由关卡决定，不走枚举），`GuardIds.None = -1` 表示无 ID。
- **坑**：手写 `.cs.meta` 的 guid 必须是标准 32 位十六进制；仓库里那批 56 字符 base64（41 字节）是引擎自己生成的内部格式，手写会被判定 "does not have a valid GUID" 并忽略整个资产。正确做法见 MEMORY.md 约定。
- SO 只存玩法数值，不存运行时状态；警戒值当前值由感知组件持有。
- 尚未在 Editor 内验证编译（需切回 Unity 触发导入）。

### Phase 1 架构加固（6 项 Bug 修复，已完成并编译通过）

1. **asmdef 落地**：新增 `RTT.Data` / `RTT.Gameplay` / `RTT.Presentation` / `RTT.Editor` 四个 asmdef（meta 用 32 位 GUID）。编译产物核验：`RTT.Gameplay.dll` 只出现 Core+Data，`RTT.Data.dll` 只出现 Core，Presentation 只有 Core+Gameplay —— 依赖方向已被编译器锁死。`Assembly-CSharp.dll` 已消失（脚本全部迁入自定义程序集）。
2. **HeroMotor**：`HasArrived` 改 XZ 距离 + Y 宽松容差（`Mathf.Max(_agent.height, 1f)`）；新增 `IsPathUnreachable()`（排除 pathPending / isStopped，pathStatus != Complete 且速度≈0）；`EmitSprintNoise` 注释改用 `SoundEmittedEvent / SoundType.Footstep`。
3. **MoveCommand**：`Tick` 内先判到达（自 `Stop()` → Succeeded），再判不可达（0.2s 宽限 `PathFailGraceSeconds` 防首帧 pathStatus 陈旧 → `Stop()` → Failed）。
4. **Cancel 语义收窄**：`CommandExecutor.FinishCommand` 只在 `Cancelled` 时调 `Cancel()`；Succeeded/Failed 由指令自行收尾。`ICommand` 契约注释、`TestCommand` 日志同步更新。
5. **MoveCommandIssuer**：新增 `_lastClickHero`，双击冲刺要求「同一英雄 + 时间窗 + 位置窗」三者同时满足。
6. **Presentation 泄漏**：`HeroBodyFeedback` 用 `_isTransparent` 标记，显形淡入到 0.999 后才切回 Opaque，`OnDestroy` 销毁实例化材质；`HeroSelectionFeedback` 缓存 `_material` 并销毁 ring+material；`MoveMarkerFeedback` 销毁 marker+material。
7. **相机**：`HandlePan` 缩放倍率基准由 `MinDistance` 改为 `DefaultDistance`。

验证：`Editor.log` error CS = 0、warning CS = 0，五个程序集 13:44 全部重建，无 Missing Script 提示。

待办提醒：`Scripts/AI` 原本没有 asmdef（AI 脚本会落进 Assembly-CSharp、不受依赖约束），现已补 `RTT.AI.asmdef`（引用 Core + Data，guid `62cf261f4a25ea66e1363192d3e05eea`），后续 Perception / StateMachine 代码都归它管。

### Phase 2 - Task 2：双区视野传感器（已完成并编译通过）

新增：
- `Core/Perception/IStealthTarget.cs`：`FocusPosition`（胸口高度）、`IsHidden`、`IsCrouching`。放在 Core 是为了让 AI 不引用 Gameplay.HeroUnit。
- `Core/Perception/StealthTargetRegistry.cs`：定长数组 + 计数（`Capacity = 8`），Register/Unregister/Clear，`SubsystemRegistration` 重置；遍历零分配，不用 FindObjectsOfType。
- `AI/Perception/VisionRayFan.cs`：扇形采样器，`Vector3[]` 构造时一次分配；单射线用 `Physics.Raycast(out hit)`（非 RaycastNonAlloc，保证取最近命中且零分配）。
- `AI/Perception/VisionSensor.cs`：可见性判定顺序 距离→夹角→草丛→姿态→遮挡；警戒值 0–100，增速按 `Lerp(1, FarGainMultiplier, 距离/虚线距离)`；变化 ≥0.5 或跨 0 才发 `GuardAwarenessChangedEvent`；`GuardId` 由静态计数器在 Awake 分配（SubsystemRegistration 重置）。
- `AI/Perception/VisionGizmos.cs`：实线绿弧 + 虚线黄点划线 + 青射线截断点 + 红可见目标连线（拆出独立文件，让 VisionSensor < 250 行）。

修改：
- `Gameplay/Units/HeroStealthState.cs`：实现 `IStealthTarget`，`OnEnable` 注册 / `OnDisable` 注销；`FocusPosition = position + up * 1.0m`。
- `Data/GuardPerceptionConfigSO.cs` + 资产：新增 `_awarenessFarGainMultiplier`（默认 0.35，范围 0–1）。

验证：error CS = 0、warning CS = 0；`RTT.AI.dll` 只引用 Core + Data；`RTT.Core.dll` 含 `IStealthTarget`、`RTT.AI.dll` 含 `VisionSensor`。

注意：冲刺脚步噪音仍未广播（`HeroMotor.EmitSprintNoise()` 空体），听觉传感器属后续任务。

补充：`VisionSensor` 调试组新增 `_logAwareness` 开关（默认关）——每秒输出「目标数 / 最近目标距离 / 可见 / 警戒值」，可见性翻转时即时输出一行。之前验收说"Console 会打印警戒值"是错误说明，组件本身只发事件、不打日志。

### Phase 2 - Task 3：视野锥贴地 Mesh + Shader

- `Shaders/VisionCone.shader`：**内置管线**（UnityCG.cginc + CGPROGRAM），双区按片元到眼睛的水平距离分区；虚线区用世界空间斜纹 `frac((x+z)*scale)`；`Offset -1,-1` 防 Z-Fighting；`DisableBatching` 保证 `unity_ObjectToWorld` 不被合批改写。
- `Scripts/Presentation/VisionConeRenderer.cs`：原地更新扇形 Mesh（顶点数组/索引数组仅在初始化或采样数变化时分配），`SetVertices` + 手算 bounds，不调 RecalculateBounds/Normals；材质属性走 PropertyToID；用 `renderer.material` 实例避免多守卫串色；`OnDestroy` 销毁 mesh + 材质。
- `Art/VisionCone.mat`：引用新 Shader，绿/黄/红与透明度、斜纹密度均为可调属性。
- `RTT.Presentation.asmdef` 增加 `RTT.AI` 引用（要拿 VisionSensor）。Presentation → AI 是正向依赖，AI 未反向引用。

坑：最初按 URP 写 Shader，被编辑器判定 include 缺失——项目其实是内置管线。已改正，并记入 MEMORY.md。
待补：Dead 态关闭视野锥（等 HFSM 发布 `GuardStateChangedEvent` 后再订阅）。

### 渲染管线迁移：内置 → URP 14.2.0-t1（已完成）

- `Packages/manifest.json` 加 `com.unity.render-pipelines.universal: 14.2.0-t1`（Tuanjie 内置包；burst/mathematics 在线拉取）。
- `Scripts/Editor/UrpSetupMenu.cs`：
  - 菜单 `RTT/Setup/切换到 URP`：生成 `Assets/_Project/Settings/URP-Pipeline.asset` + `URP-Renderer.asset`，挂到 `GraphicsSettings.defaultRenderPipeline`，把 `Standard` 材质转 `URP/Lit`（`_Color→_BaseColor`、`_Glossiness→_Smoothness`）。
  - 菜单 `RTT/Setup/修复场景中的内建材质`：把场景里仍用引擎 `Default-Material` 的渲染器换成 `Art/WhiteBox.mat`（白色 URP/Lit）。**这一步必须有**——场景 15 个 MeshRenderer 里有 5 个用的内置材质，不换就一直是粉色。
- `RTT.Editor.asmdef` 增加 `Unity.RenderPipelines.Core.Runtime` / `Unity.RenderPipelines.Universal.Runtime`。
- `VisionCone.shader` 已换回 URP 版（Core.hlsl + `RenderPipeline=UniversalPipeline` + `LightMode=SRPDefaultUnlit`）。
- 教训：`Assets/_Project` 下的材质转换 ≠ 全场景材质转换，内置 `Default-Material` 是引擎资源，必须按渲染器替换。

### Phase 2 - Task 4：听觉传播与 NavMesh 防穿墙

- `AI/Perception/HearingSensor.cs`（新）：订阅 `SoundEmittedEvent`；XZ 直线距离粗筛 → `NavMesh.CalculatePath`（复用 `NavMeshPath`）→ 路径不完整视为隔绝 → 路径长 > `Radius × HearingPathLengthMultiplier` 视为绕路被墙阻隔；通过后记录 `LastHeardPosition/Type/Time`，`TryConsumeHeardSound` 供 HFSM 消费。无 Update，纯事件驱动。`path.corners` 每次访问会拷贝数组（每次有效声音一次小分配，已注释说明）。
- `HeroMotor.EmitSprintNoise()`：接通 `SoundEmittedEvent(位置, SprintNoiseRadius, Footstep)`，仅在冲刺起步发一次。
- `AI/Perception/HearingDebugEmitter.cs`（新，`#if UNITY_EDITOR`）：**不用 EditorApplication.update**——那条路径读 Input 只在编辑器前台/Game 视图有焦点时才生效，实测按 G 无反应。改为普通 MonoBehaviour 的 Update 采样，并用 `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` 自动创建 `[HearingDebugEmitter]` 对象（DontSave），无需手动挂。Play 后按 G 在鼠标地面点发 StoneThrow（半径 8m 调试常量）。
- 未新增事件（沿用 Task 1 的事件集合），听觉结果是传感器自身状态，由 HFSM 拉取。

### Phase 2 - Task 5：守卫 4 态 HFSM 框架 + Patrol/Idle

新增（`AI/StateMachine/`）：
- `IGuardState.cs`：`Enter/Tick/Exit`，`Tick` 返回"想进入的状态"（只报意图，由状态机执行切换）。
- `GuardWaypoint.cs`：`[Serializable] struct { Vector3 Position; float WaitSeconds; Vector3 LookEuler; }`；`LookEuler == 0` 表示朝向下一个路点。
- `GuardStateMachine.cs`：`IGuardState[4]` 按 `GuardStateType` 枚举索引查表，**无 switch**；`Enter/Exit/Tick`，切换时 `Exit → Enter` 并广播 `GuardStateChangedEvent`（首次进入不广播）。未注册状态报错但不崩溃。
- `GuardController.cs`：`[RequireComponent(NavMeshAgent)]`，持有 Agent/Vision/Hearing/`GuardConfigSO`；`agent.updateRotation=false`，朝向由 `ApplyTurning` 按 `TurnSpeedDegrees` 的 `MoveTowardsAngle` 平滑；提供 `MoveTo/Stop/HasArrived/IsPathUnreachable/FaceYaw/FaceTowards`；`InitialYaw` 在 Awake 记录；`GuardId` 从 VisionSensor 取。
- `PatrolState.cs`：0/1 个路点=站岗（每帧把目标朝向拉回 `InitialYaw`，警戒结束后会平滑转回）；2 个以上=**往返**巡逻（0→1→…→n-1→n-2→…→0，端点折返，非首尾闭环）；到点停留并转向 `LookEuler`/下一个路点；`IsPathUnreachable` 时跳过该点防卡死。

新增（`Data/`）：
- `GuardConfigSO.cs` + `DefaultGuardConfig.asset`：`MoveSpeed 1.7`、`TurnSpeedDegrees 240`、`ArriveTolerance 0.15`。

注意：删除 `HearingDebugHotkey.cs` 后有一次 CS2001 陈旧引用（Bee 的源文件列表），随后一次构建已成功，属瞬态；若再出现需让 Unity 重新生成工程文件。



### 修订：Patrol 改为往返 + 开局等待

- `PatrolState` 引入 `_direction`(+1/-1) 与 `_pendingNext`：`AdvanceIndex()` 只算"下一站索引"并按需翻转方向，`_index` 由 `BeginMoveTo` 写入。这样到达端点时先算出折返方向、再转身，不会朝错边。
- 往返序列：n=3 时 0→1→2→1→0→1…；n=2 时 0↔1；n=1 视作在单点驻守（站岗）。
- 开局等待：若守卫已站在路点 0 上，`Enter` 直接进入等待并计时路点 0 的 `WaitSeconds`；不在起点时先走过去，到位后仍按该时长停留。即"路点 0 的 WaitSeconds 兼作开局等待时间"，未新增字段。
- `GuardController` 的 Gizmos 连线改为不闭合（n-1 不再连回 0，避免画出真实不存在的捷径），起点用绿色大球标出。
- 到达路点后的节奏改为三段：**停留（保持抵达朝向、不转身）→ 转身（转向 `LookEuler`，未配置则转下一站方向，转到位或超 2s 才出发）→ 行进**。为此 `GuardController` 新增只读 `IsFacingYaw(yaw, tol)`；`PatrolState` 加 `_isTurning/_pendingLookYaw/_turnElapsed`，容差 5°、超时 2s（防 `TurnSpeedDegrees=0` 时死锁）。`LookEuler` 语义由"停留朝向"变为"出发前朝向"。

### Phase 2 - Task 6：Suspicious / Alert

- `Core/Perception/IStealthTarget.cs`：**新增 `HeroId Id { get; }`**（唯一跨层改动）。为的是 Alert 发 `HeroKilledEvent` 时能做身份归因；`HeroStealthState` 原本已有 `public HeroId Id`，无需改实现。
- `GuardPerceptionConfigSO` 新增 3 项（资产已同步 YAML 键）：`_alertStandDownAwareness=25`、`_investigateLookSeconds=3.5`、`_investigateLookSweepDegrees=60`。
- `GuardController` 新增：`Perception`（视觉→听觉回退）、`Awareness`、`CanEscalateToAlert`（含冷却 `_alertCooldownUntil`）、`SuppressAlert(seconds)`；Awake 注册 Suspicious/Alert 两状态。
- `PatrolState`：Tick 开头两条升级——`CanEscalateToAlert → Alert`、`Hearing.HasHeardSound → Suspicious`；`Enter` 改为 `FindNearestWaypoint` 续巡逻（开局仍是路点 0，初始等待不变）。
- `SuspiciousState`（新）：消费 `TryConsumeHeardSound` → `MoveTo` 声源 → 到达/不可达后以到达朝向为中心正弦张望（±60°、周期 2s、共 3.5s，峰值角速度约 188°/s < 240 上限）→ 回 Patrol；途中新声音直接换调查点。
- `AlertState`（新）：`Stop` → 每帧 `FaceTowards(目标胸口)` 瞄准，累计到 `AimWindupSeconds` 且目标仍可见 → `EventBus.Publish(HeroKilledEvent)` + 强制 `Debug.Log`（Phase 2 无死亡流程，这是唯一可见反馈）；目标丢失 0.35s 后前摇作废；警戒衰减到 `AlertStandDownAwareness` 才退场；开火/退场均 `SuppressAlert(2s)` 防抖动与重复开火。

### Bug 修复：两个守卫抢同一点互相卡死

根因：`GuardController.HasArrived` = 位置进入容差 **且** 速度归零。两个 NavMeshAgent 抢同一点会互相顶开，位置始终差一点、速度不归零 → 状态永久停在 `Moving`（`Suspicious` 不张望也不回巡逻，`Patrol` 卡在该路点）。`IsPathUnreachable` 救不到，因为路径本身可达。

三处修复：
1. `GuardController.UpdateStallWatch()` + `IsStalled`：`MoveTo` 记录目标并重置计时；每帧比较到目标的平方距离，缩短 4%（≈距离 2%）即重置，**连续 0.8s 没有更靠近**判定停滞。`Suspicious`/`Patrol` 的到达判断改为 `HasArrived || IsPathUnreachable || IsStalled`（Patrol 用 `HasArrived || IsStalled`）。判据不看速度/绝对距离，对"互推"和"卡墙角"都有效。
2. `SuspiciousState.Scatter()`：调查点按 `GuardId` 黄金角错开站位（半径 0.7–1.2m），再用 `NavMesh.SamplePosition` 采回可行走点（采出 3m 外则退回声源）。同一 G 声源不再让多个守卫瞄同一个坐标。
3. `GuardController.Awake` 设 `_agent.avoidancePriority = 30 + GetInstanceID()%41`：用实例 ID 而非 GuardId，避开 `VisionSensor.Awake` 与 `GuardController.Awake` 的执行顺序依赖。

### 修复：站岗守卫调查完不回原位

- `GuardController` 新增 `InitialPosition`（Awake 记录）。
- `PatrolState` 的 `count <= 1` 分支不再只是 `Stop + FaceYaw`：`Enter` 时先判 `HasArrived(home)`，否则 `MoveTo(home)`；`Tick` 里在回家路上 `FaceTowards(home)`（避免提前把头拧回初始朝向，变成倒着走），到位后 `Stop + FaceYaw(InitialYaw)`。
- `HomePosition(owner)`：配 1 个路点时用该路点，0 个路点时用 `InitialPosition`。

### 优化：看到英雄就把视野锥转过去

- `GuardController.Update` 在 `_machine.Tick` 之后调用 `FaceVisibleTarget()`：`_vision.HasVisibleTarget` 时 `FaceTowards(目标胸口)`。放在 Tick 之后是有意为之——**覆盖**状态刚设的朝向（巡逻方向 / 停留朝向 / 张望摆动都让位），目标丢失后下一帧不再覆盖，状态自然把朝向设回去，所以状态里不用各写一遍。
- 副作用与处理：`PatrolState` 的"转身阶段"用 `IsFacingYaw(_pendingLookYaw)` 判断是否转到配置朝向，朝向被覆盖后永远不达标 → 会硬卡 2s 超时。已加 `lookOverridden` 条件：`Vision.HasVisibleTarget` 时跳过朝向判断直接出发。

### 优化（B 方案）：锁定即停步

- `PatrolState` / `SuspiciousState` 各加 `_watchingTarget` / `_resumeMoving`。Tick 开头（Patrol 在 Hearing 判断之后、Suspicious 在 `_hasPoint` 之后）：
  1. `IsWatchingTarget` 为真 → `SuspendForTarget`（首次进入时 `_resumeMoving = Agent.hasPath`，只有真的还在赶路才 `Stop()`），随后 return；
  2. 目标丢失且 `_watchingTarget` → `ResumeFromTarget`：Patrol 站岗回 `HomePosition`、巡逻回 `BeginMoveTo(_index)`；Suspicious 回 `MoveTo(_investigatePoint)`。
- 用 `Agent.hasPath` 而不是 `!_isWaiting && !_isTurning` 判断"是否在移动"：覆盖停留/转身/站岗静止三种情况，且对站岗回家路同样成立。
- 删掉上一版加的 `lookOverridden` 条件——暂停分支在 Tick 最前拦截，有可见目标时根本进不了转身分支，两套机制不会打架。
- 效果：看到英雄 → 停步盯住（朝向由 `GuardController.FaceVisibleTarget` 覆盖成以他为中心）→ 警戒稳定上涨 → Alert；看不见 → 恢复原巡逻/调查动作。

### Phase 2 - Task 7：Dead 状态、尸体与发现联动

新增（`AI/Perception/`）：`ICorpseTarget`（Position/IsHidden/IsInvestigated/MarkInvestigated）、`CorpseRegistry`（定长 8，与 StealthTargetRegistry 同构）、`CorpseInteractable`（活着不注册，`EnableCorpse()` 才进名册；`MarkHidden()`/`MarkInvestigated()`）、`CorpseDebugHotkeys`（`#if UNITY_EDITOR`，K 击杀悬停守卫、H 藏尸，`RaycastAll` 不限层）。
新增（`AI/StateMachine/DeadState.cs`）：`Enter → owner.ApplyDeath()`，Tick 恒返回 Dead。
修改：
- `GuardController`：`Kill(HeroId)` → `_machine.ForceTransition(Dead)`；`ApplyDeath()` 一次性 Stop/禁 agent/禁视觉听觉/切 Corpse 层/绕 X 轴 90° 倒地/EnableCorpse/发 `GuardKilledEvent`；`RequestInvestigation`/`TryConsumeInvestigateRequest` 通道；注册 DeadState；Update 与 OnEnable 都加 `_isDead` 短路。
- `GuardStateMachine`：新增 `ForceTransition()`（复用 Exit→Enter 与事件广播）。
- `VisionSensor`：`FindVisibleCorpse()`，判定距离→夹角→遮挡，跳过 `IsHidden || IsInvestigated`；暴露 `HasVisibleCorpse/VisibleCorpse`。
- `PatrolState`：看到尸体 → `MarkInvestigated()` + `RequestInvestigation()` → 返回 Suspicious。
- `SuspiciousState.Enter`：先取调查请求，再取声音线索。
- `VisionConeRenderer`：Update 开头查 `_sensor.isActiveAndEnabled`，false 则 `MeshRenderer.enabled=false`（bool 防重复）。
待办：`CorpseInteractable` 需手动挂到两个守卫物体上（否则 `_corpse` 为 null，尸体不注册）。美术资源到位后把"绕 X 轴 90°"换成倒地动画/变灰材质。

### 优化：发现尸体变黄 + 调查期间维持警戒

- `GuardPerceptionConfigSO` 新增 `_corpseAwareness = 50`（0–99）：发现尸体后抬到并维持的警戒水平，视野锥据此变黄。
- `VisionSensor` 新增 `_awarenessFloor` + `SetAwarenessFloor(float)`：下限机制（而非直接改值），解除后按配置速率自然衰减；设置时若当前值更低会立即抬升并广播 `GuardAwarenessChangedEvent`，避免表现层等下一帧。`UpdateAwareness` 在可见/衰减两支之后统一兜底 `_awareness >= _awarenessFloor`。
- `SuspiciousState`：`_corpseInvestigation` 标记本次是否由尸体请求触发；Enter 时 `RaiseAwarenessForCorpse` 设 floor，Exit 时清 0。声音触发的调查不设 floor（保持原行为）。

### 优先级调整：尸体覆盖声音线索

- `PatrolState.Tick` 顺序改为：**警戒满 → 英雄暂停/恢复 → 尸体 → 声音 → 巡逻**。尸体是"证据"，优先于来路不明的动静。
- `SuspiciousState.Tick` 增加途中改道：`Vision.HasVisibleCorpse` 时调 `SwitchToCorpse`（MarkInvestigated + 抬警戒下限 + 换调查点），位置在 `TryTakeSound` 之前，因此声音线索不会把正在查看尸体的守卫拉走。已调查过的尸体不会出现在 `HasVisibleCorpse`（`FindVisibleCorpse` 跳过 `IsInvestigated`），所以不会每帧重复改道。
- 若守卫先去查尸体再回巡逻，残留的 `HearingSensor._hasHeard` 仍会让它下一轮去查声音点——顺序符合"先证据后声音"。

### Phase 2 - Task 8：表现层 + Scene 工具

新增：
- `Presentation/GuardStatusPresenter.cs`：订阅 `GuardStateChangedEvent` + `GuardAwarenessChangedEvent`；每个 `VisionSensor` 头顶 2.2m 建 `TextMesh`（`Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`，Arial 已废弃）+ 两条 `LineRenderer` 进度条；共用一份 `Sprites/Default` 材质，颜色走 startColor/endColor；`LateUpdate` 里 billboard 到主相机；Patrol/Dead 隐藏，Suspicious 黄 `?`，Alert 红 `!`。字符串只在状态切换时写。
- `Presentation/SoundPulseFeedback.cs`：订阅 `SoundEmittedEvent`，4 个 `LineRenderer`（loop、24 段）对象池，0.8s 内半径线性扩散 + alpha 淡出；颜色按 `SoundType` 区分（脚步青白 / 石子黄 / 枪声红）。运行中零分配。
- `Editor/GuardPatrolSceneTool.cs`：`[InitializeOnLoad]` + `SceneView.duringSceneGui`，仅非 Play 时绘制；路点圆盘 + 相邻连线（不闭合）+ 中点方向箭头 + 停留时长标签；站岗画站位与初始朝向；按 SO 画实线/虚线视野扇形（未选中也可见）。守卫列表 0.5s 缓存刷新。
修改：`RTT.Editor.asmdef` references 增加 `RTT.AI`。
待办：验收通过后把 `AGENTS.md` 的 `CURRENT_PHASE` 改为 Phase 3。

### 修复：站视野里没有问号、直接跳到感叹号

根因不是渲染，是**显隐判据写错了**。B 方案（锁定即停步）里 `PatrolState` 看到英雄后停在 **Patrol** 状态盯人，只让 `VisionSensor` 涨警戒值；涨满 100 才进 Alert。整个过程从未进入 `Suspicious`，而 `GuardStatusPresenter.Refresh` 当时写死"只有 Suspicious/Alert 显示"，于是问号被整段跳过。

修法（表现层单点，不动 AI）：
- `Refresh` 的可见性改为「`!Dead && (Alert || Suspicious || Awareness > 0.5)`」——符号代表"是否已起疑"而非状态枚举。
- `OnAwarenessChanged` 去掉 `State == Patrol` 的早退（只排除 Dead），否则巡逻盯人期间的警戒事件全被丢弃，进度条不会动。
- 顺带好处：Alert 退场后警戒从 25 衰到 0 的几秒里仍是黄色 `?`，形成自然的"余悸"过渡。

### Phase 2 收尾：CURRENT_PHASE 切换为 Phase 3

- 头顶标识显隐修好后用户确认通过，`AGENTS.md` 的 `CURRENT_PHASE` 已从 `Phase 2` 改为 `Phase 3`。
- Phase 2 交付内容（Task 1–8 全部落地并验证）：事件与感知 SO、双区视野传感器（36 射线零 GC）、视野锥贴地 Mesh + VisionCone Shader（**URP 版**，项目已从内置管线迁到 URP 14.2.0-t1）、听觉 NavMesh 防穿墙、4 态 HFSM（Patrol 往返+开局等待+停留/转身分段、Suspicious 张望、Alert 前摇 0.65s、Dead）、尸体发现联动、头顶 `?/!` 与进度条、声波圆环、Scene 巡逻工具。
- 遗留与已知取舍（明天可能要动）：
  - `TextMesh` 用的内建 GUI/Text Shader 在 URP 下目前**正常**（已验证问号与感叹号都显示），若后续换字体再评估。
  - Alert 开火后 `SuppressAlert(2s)` 是 Phase 2 临时防重复开火，Phase 3 接英雄死亡流程后应移除。
  - 守卫死亡倒地只是绕 X 轴 90°，无美术素材；`CorpseInteractable` 必须手动挂到守卫物体上（否则尸体不注册）。
  - 视野锥的 Dead 关闭走的是 `VisionConeRenderer` 查 `_sensor.isActiveAndEnabled`，不是订阅 `GuardStateChangedEvent`。

### Phase 2 收尾修复（5 项）

1. `Editor/GuardPatrolSceneTool.cs`：新增 `s_sensors[]` 与 `s_guards[]` 同索引缓存（0.5s 刷新块内 `guard.GetComponent<VisionSensor>()`），`DrawVision(guard, sensor)` 不再读 `guard.Vision`（Edit Mode 下 Awake 不跑、恒为 null）；站岗朝向改读 `Mathf.Repeat(guard.transform.eulerAngles.y, 360f)`，旋转时即时跟随。
2. `Presentation/VisionConeRenderer.cs`：`Update` → `LateUpdate`，保证与 `VisionSensor.Update`（采样）和 `GuardController.Update`（写转身）同帧，消除锥体慢一帧的拖影。
3. `Presentation/GuardStatusPresenter.cs`：`_viewCamera` 在 `Awake` 缓存一次 `Camera.main`，`LateUpdate` 不再调用（热路径红线）。
4. `AI/StateMachine/GuardController.cs`：`Awake` 缓存 `GetComponentsInChildren<Collider>(true)`，`ApplyDeath` 把根节点 + 所有碰撞体所在物体一并切 `GameLayers.Corpse`（当前白盒碰撞体在根节点，换模后才会体现差别）。
5. `AI/Perception/HearingSensor.cs`：`_pathCorners = new Vector3[32]` + `path.GetCornersNonAlloc` 替代 `path.corners`，消除每次听见声音的数组分配。

**关键坑（已核实引擎 XML 文档）**：`NavMeshPath.GetCornersNonAlloc` 返回值是「路径角点总数（含起终点）」，不是写入数组的数量，角点超出缓冲时会大于数组长度 → 必须 `Mathf.Min(count, _pathCorners.Length)` 夹上界，否则遍历越界。
验证：`error CS 0 / warning CS 0`，`RTT.AI/Editor/Presentation.dll` 于 11:56:29-30 重建；`RTT.AI.dll` 内含 `GetCornersNonAlloc`；场景中 2 个守卫的 GuardController 与 VisionSensor **同物体**（fileID 1742857586 / 1908448300），Scene 工具可全部绘制。

---

## 2026-12-07


### Phase 2 收尾核查：G/K/H 调试热键
- `AI/Perception/HearingDebugEmitter.cs`（G）、`AI/Perception/CorpseDebugHotkeys.cs`（K/H）均为独立 MonoBehaviour + `RuntimeInitializeOnLoadMethod` 自建 DontSave 对象，整文件 `#if UNITY_EDITOR`，未挂场景、未被 PlayerInput 引用。技能上线后删文件即可彻底移除。
- 全仓 KeyCode 扫描确认 G/K/H 仅存在于这两个文件。

### Phase 3 Task 1：Core 事件 + Data 配置（已交付，待 Editor 编译验证）
- `Core/Enums.cs` 追加 `SkillType`（**含 None=0**，供非技能指令的失败事件使用）、`CommandFailReason`（None/NoTarget/InvalidTarget/TargetDead/OutOfRange/OnCooldown/LineOfSightBlocked/PathNotFound/HeroUnavailable）。
- 新增 `Core/Events/ShadowEvents.cs`：`ShadowModeToggledEvent`、`ShadowCommandQueuedEvent`（带 ReplacesExisting / HasUnitTarget）、`ShadowCommandClearedEvent`（AllCleared）。
- 新增 `Core/Events/SkillEvents.cs`：`SkillCooldownUpdatedEvent`（Normalized/IsReady）、`SkillTargetingChangedEvent`。
- `Core/Events/CommandEvents.cs` 追加 `CommandFailedEvent`（含"压根没开始"的失败，区别于 CommandFinishedEvent）。
- 新增 `Data/SkillConfigSO.cs`（6 字段：类型/射程/CD/前摇/声响半径/是否需要视线）、`Data/ShadowModeConfigSO.cs`（TimeScale，默认 0.5）。
- `Data/HeroConfigSO.cs` 加 `SkillConfigSO[] _skills` + `Skills`（空数组单例）+ `TryGetSkill()`，未改任何已公开接口。
- 资产已按 YAML 直写：`Data/Skill_{Blade_Assassinate,Blade_CarryCorpse,Crow_ThrowStone,Crow_RangedKill}.asset` + `Data/DefaultShadowModeConfig.asset`，并写入 `HeroConfig_Blade/Crow.asset` 的 `_skills`。

#### 键位决策（用户已确认，Task 2 落地）
- 技能 1/2 用 **Q / E**，相机旋转改为 **中键拖拽**；WASD 平移不变。规格 §1.2 的 Q/W 与 §1.1 的 Q/E 旋转冲突，以此方案解决 —— **需同步 docs/SYSTEM_SPEC.md**。

#### 环境注意
- 该引擎（团结 1.11.2）的 `.meta` guid 有两种并存格式：手上验证可用的是 **32 位十六进制**（DefaultGuardPerceptionConfig、VisionCone.mat、Phase 2 全部脚本），另有引擎自动生成的 56 字符 base64。新增资产继续沿用 32 位十六进制即可。
- 本环境禁止调用 csc，无法本地编译校验；改动需在 Editor 里触发导入后看 Console。

### Phase 3 Task 2：技能瞄准 + 冷却（已交付，场景待手动挂载）
- 文档先行：`docs/SYSTEM_SPEC.md` §1.1 相机改「中键拖拽」、新增技能操作段（Q/E 瞄准、左键确认、右键/Esc 取消、切人自动退出）；§1.2 表头改 Q/E；§4.2 补 Esc 优先级。
- 新增 `Core/IEnemyTarget.cs`（GuardId / IsDead）：Gameplay 的 asmdef 只引用 Core+Data，不能碰 RTT.AI；`GuardController` 已声明实现（成员本就存在）。`Core/Enums.cs` 加 `SkillTypes.Count = 5`。
- 输入：`PlayerInput` 的 `RotateAxis` 已删除 → `RotateDragDelta`（中键拖拽像素差）+ `SkillSlotPressed`(Q=0/E=1) + `CancelPressed`(Esc)。`CameraConfigSO._rotateSpeed` 换成 `_dragRotateDegreesPerPixel=0.25`，资产同步。
- `Gameplay/Units/HeroSkillCooldowns.cs`：按 (int)SkillType 索引的定长数组，开始/结束冷却各广播一次事件（不逐帧）。
- `Gameplay/Units/SkillTargetContext.cs`：`SkillTargetKind`、`SkillTargetContext`、静态 `SkillTargetingState`（IsActive + 本帧指针消费标记，按 Time.frameCount 自过期）。
- `Gameplay/Units/SkillTargetResolver.cs`：RaycastNonAlloc（预分配 8）+ 优先级 单位>尸体>草丛>地面 + Obstacle 遮挡过滤 + 按 collider 缓存 IEnemyTarget（避免帧内 GetComponent）。Trigger 用 Collide（草丛是 Trigger）。
- `Gameplay/Units/SkillTargetingController.cs`：`[DefaultExecutionOrder(-50)]`，Q/E 校验冷却→进入瞄准、左键确认→起 CD + 抛 `TargetConfirmed`（Task 3 接指令）、右键/Esc 取消、订阅 HeroSwitchedEvent 自动退出。
- 让路改动：`MoveCommandIssuer`、`HeroSelectionManager` 在 `SkillTargetingState.IsActive || IsPointerConsumedThisFrame` 时直接 return，否则右键取消瞄准会顺手派移动。
- **设计取舍**：任务要求「按 W」但键位已定为 Q/E（W 是相机平移），按 Q/E 实现；确认目标即起 CD（因本阶段没有指令接管），Task 3 指令接管后把起点搬进 Execute；瞄准暂不区分技能合法目标类型（Task 3 由 CanExecute 收紧）。
- 待办：场景里给两个英雄各挂 `HeroSkillCooldowns` + `SkillTargetingController`（引用可留空，Awake 自解析）。


---

## 2026-12-08


### 修复：GameLayers 在 MonoBehaviour 构造期被触发导致 NameToLayer 异常

#### 现象
Play 时抛：
```
UnityException: NameToLayer is not allowed to be called from a MonoBehaviour constructor (or instance field initializer)
RTT.Core.GameLayers..cctor() (GameLayers.cs:70)
RTT.Gameplay.Units.SkillTargetResolver..ctor()
RTT.Gameplay.Units.SkillTargetingController..ctor()
```

#### 根因
`SkillTargetingController` 用字段初始化器 `private readonly SkillTargetResolver _resolver = new SkillTargetResolver();`，
而 `SkillTargetResolver` 的构造函数里读了 `GameLayers.GroundMask` 等 → 触发 `GameLayers` 静态构造 →
cctor 里调 `LayerMask.NameToLayer`。Unity 禁止在 MonoBehaviour 构造/字段初始化器期间调用该 API。

Phase 1/2 一直没爆，是因为此前所有 `GameLayers` 访问点都在 Awake/Update/回调里；这是第一次在**构造期**碰它。

#### 修复
- `SkillTargetResolver`：构造函数清空（只保留 `_hits` 数组分配，纯托管合法）；新增 `Initialize()` 解析 `_mask` / `_targetLayerMask`；
  `_mask`、`_targetLayerMask` 由 `readonly` 改为普通字段。
- `SkillTargetingController.Awake()`：在 `HasValidMask` 自检之前调用 `_resolver.Initialize();`。

#### 教训（写进习惯）
- **任何 `GameLayers.*` 访问都必须在 Awake 及之后**；纯 C# 辅助类的构造函数里绝对不能碰。
- 若将来还有"字段初始化器 new 一个会读 GameLayers 的类"，同样会炸；统一改成显式 `Initialize()` 由宿主在 Awake 调用。
- `SkillTargetingState` 静态类只读 `Time.frameCount`（属性 getter），不受此限制。

### SkillTargetingChangedEvent 暂无订阅者
- 全仓只有定义 + Publish，没有 Subscribe；`EventBus.Publish` 不打印任何东西，所以退出瞄准原本是静默的（用户误以为切人没生效）。
- 已在 `StopTargeting(bool consumePointer, string reason = null)` 里补显式 `Debug.Log`，并带退出原因：
  切换英雄 / 玩家取消 / 确认目标 / 切换技能 / 组件禁用 / 非当前操控英雄。
- 表现层（射程圈、准星）接入时应订阅该事件；届时可决定是否保留这条调试日志。
- 射程圈"游玩中可见"属表现层，需新建 `Presentation/SkillRangeIndicator`（LineRenderer 圆环，订阅
  `SkillTargetingChangedEvent`），排在技能指令任务之后，避免 Gameplay 直接引用表现层。

### Phase 3 - Task 3 完成（刃：暗杀 + 藏尸）

#### 跨程序集解法（关键）
`RTT.Gameplay` 只引用 Core + Data，不能碰 `RTT.AI` 的 `GuardController` / `CorpseInteractable`。新增两个 Core 契约：
- `Core/IAssassinTarget : IEnemyTarget`：`Position` + `Kill(HeroId)`；`GuardController` 实现。
- `Core/ICarryableCorpse`：`Position` / `IsHidden` / `Transform` / `MarkHidden` / `SetCarried`；`CorpseInteractable` 实现。
指令通过 `SkillTargetContext.TargetCollider.GetComponentInParent<T>()` 反查接口，全程不引用 AI 类型。

#### 结构
- `HeroCarryState`（挂英雄）：搬运态跨指令存在；背后锚点跟随、移速倍率、强制站立。
- `AssassinateCommand`：0.2s 节流重寻路追守卫 → 进 CastRange 停步 → 前摇 → `Kill`；前摇中被拉出 1.5×射程则重新追。
- `CarryCorpseCommand`（拾取）→ `HeroCarryState.BeginCarry`；`DropCorpseCommand`（放下）→ `DropAt`。
- `SkillCommandFactory`：技能 + 目标 → 指令，集中目标类型校验与失败原因。
- 冷却从 `SkillTargetingController` 搬进各指令 `Execute`。
- 目标过滤：暗杀只认 Enemy；空手藏尸只认 Corpse；扛尸时只认 Bush/Ground。

#### 用户确认的规则
- **扛着的尸体仍留在 `CorpseRegistry`**（守卫能发现，搬运有风险），只关非 Trigger 碰撞体。
- **搬运强制站立**；按 C = 原地放下（在草丛内则隐藏）+ 蹲伏。
- 放下键用 **E**（不是 W，W 是相机平移）。

#### 已知超标
- `SkillTargetingController` 337 行、`HeroMotor` 260 行，超 250 软红线；后续可把目标策略与 Gizmos 拆出。



---

