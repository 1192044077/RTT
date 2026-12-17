# RTT — 双英雄潜行即时战术 Demo（Unity / URP）

> 一个 2–3 分钟可通关的 Vertical Slice：双英雄潜行 + 影子模式队列 + 动态视野锥 + 4 态守卫 HFSM + X-Ray 遮挡剪影。
> 项目面向 Unity 客户端开发面试展示：**录屏可演示玩法，代码可现场走查架构**。

---

## 目录

- [下载试玩](#下载试玩)
- [操作方式](#操作方式)
- [玩法目标](#玩法目标)
- [技术栈](#技术栈)
- [架构设计](#架构设计)
- [面试值得讲的技术点](#面试值得讲的技术点)
- [工程与性能实践](#工程与性能实践)
- [从源码构建](#从源码构建)
- [文档索引](#文档索引)
- [已知边界与后续计划](#已知边界与后续计划)

---

## 下载试玩

前往 [Releases](https://github.com/1192044077/RTT/releases) 下载最新 Windows x64 压缩包（`RTT-v0.1.0-Windows-x64.zip`），解压后直接运行 `RTT.exe`。

- 平台：Windows 10/11 64 位
- 无需安装，绿色免解压依赖
- 若 SmartScreen 提示未知发布者，选择「更多信息 → 仍要运行」即可（个人项目未做代码签名）

## 操作方式

| 操作 | 按键 |
|---|---|
| 选择 / 切换英雄 | 鼠标左键点击角色 · `1` / `2` 直接选中 · `Tab` 轮切 |
| 镜头回中 | **双击 `1` / `2`** 平滑拉回对应英雄 |
| 移动 | 鼠标右键点击地面（双击右键冲刺） |
| 站立 / 蹲伏 | `C`（蹲伏移速降低、脚步静音、草丛内对非贴身视野隐身） |
| 技能 1 / 技能 2 | `Q` / `E` 进入瞄准态 → 左键确认，右键或 `Esc` 取消 |
| 切换影子模式 | `Shift` |
| 同步执行影子指令 | `Enter` |
| 取消待命 / 退出瞄准 | `Esc` |
| 相机 | `WASD` 平移 · 滚轮缩放 · 按住鼠标中键拖拽旋转 |
| 重新开始 | `R` |

### 双英雄能力

| 英雄 | `Q` 技能 1 | `E` 技能 2 |
|---|---|---|
| **刃（Blade · 近战刺客）** | 近身暗杀（静音秒杀） | 扛起 / 藏匿尸体（靠近草丛可藏尸） |
| **鸦（Crow · 远程干扰）** | 投掷石子（制造声音引开守卫，落点自动吸附 NavMesh） | 远程飞刀（需无遮挡视线，超射程直接判定失败、不自动接近） |

## 玩法目标

- **关卡**：4 区庭院（A 入口 → B 中庭 → C 内院 → 撤离区），10 名站岗 / 巡逻守卫，2 名英雄。
- **阶段 1**：击杀红衣目标守卫。未击杀目标前，双人进撤离区不会胜利。
- **阶段 2**：目标死亡后，双英雄同时进入撤离区 → 弹出胜利结算面板（通关时间、击杀数、是否全程零警戒、重玩）。
- **失败条件**：每名英雄 2 点生命（心形 HUD 显示，0.8s 无敌帧防同帧双杀）；任一英雄生命归零 → 失败面板，`R` 一键重开。
- **影子模式**：按 `Shift` 进入后为英雄预设待命指令（每人 1 条），场景中出现幽灵残影与连线预览；按 `Enter` 全队同步执行。任意守卫进入 `Alert` 会自动退出影子模式并丢弃未执行指令。

---

## 技术栈

| 类别 | 选型 |
|---|---|
| 引擎 | 团结引擎 Tuanjie 1.11.2（Unity 2022.3 LTS 内核） |
| 渲染 | URP 14.2.0-t1 · 自定义 `ScriptableRendererFeature` + HLSL Shader |
| 语言 | C#（按功能拆 asmdef：`RTT.Core` / `Data` / `Gameplay` / `AI` / `Presentation` / `Editor`） |
| 寻路 | `com.unity.ai.navigation` 1.1.7（`NavMeshSurface` / `NavMeshAgent`） |
| 动画 | Unity **Playables API**（`AnimationMixerPlayable` 代码建图，不建 AnimatorController） |
| UI | 运行时构建 uGUI + DOTween 1.2.825（`SetUpdate(true)` 兼容 `timeScale=0`） |
| 音频 | `AudioSource` 16 路对象池 + `AudioConfigSO` 数据驱动 + `Time.unscaledTime` 记账 |
| 数据 | 全量 `ScriptableObject` 配置（守卫感知 / 技能 / 英雄 / 相机 / 动画 / 音频 / 影子模式） |
| 工具 | 编辑器一键关卡生成、墙体拼装、关卡自检、动画 / 音频 / X-Ray 配置菜单 |

---

## 架构设计

### 单向依赖（asmdef 编译期锁死）

```
Core（零业务：EventBus / 接口契约 / Layer / 枚举）
  ▲
Data（只依赖 Core：全部 ScriptableObject 数值配置）
  ▲
Gameplay  /  AI（只依赖 Core + Data，彼此不引用）
  ▲
Presentation（只监听事件：动画 / UI / 视野 Mesh / X-Ray / 音效 / 镜头反馈）
```

- **Gameplay 与 AI 互不引用**：跨层协作只通过 `Core` 契约接口（`IStealthTarget`、`IEnemyTarget`、`IAssassinTarget`、`ICarryableCorpse`、`IGuardState`）与 `EventBus` 事件。
- **Presentation 不反向驱动逻辑**：逻辑层通过事件广播状态变化，表现层只订阅事件做动画、音效、HUD、镜头反馈。
- **无上帝类**：没有全局 `GameManager`；单个 C# 文件尽量控制在 250 行以内，职责单一。

### 运行时模块

| 模块 | 关键类 | 职责 |
|---|---|---|
| 事件总线 | `EventBus` / `EventSubscription<T>` | 泛型 struct 事件发布订阅，零装箱分配，订阅可幂等 Dispose |
| 指令系统 | `ICommand` / `CommandExecutor` / `SkillCommandFactory` | 移动、暗杀、投石、飞刀、扛尸 / 放尸统一指令抽象；实时与影子模式共用执行路径 |
| 影子模式 | `ShadowModeManager` / `ShadowCommandQueue` / `ShadowSyncExecutor` | 待命队列、幽灵预览、同步执行与失效指令跳过 |
| 感知 | `VisionSensor` / `VisionRayFan` / `HearingSensor` / `StealthTargetRegistry` | 双区视野锥、遮挡裁剪、警戒值累积、听觉传播防穿墙校验 |
| 守卫 AI | `GuardStateMachine` / `PatrolState` / `SuspiciousState` / `AlertState` / `DeadState` | 4 态分层状态机 + `GuardLook` 朝向策略 |
| 关卡 | `LevelFlowController` / `ExtractionZone` / `LevelTargetMarker` | 两阶段目标推进、撤离判定、胜负结算、重开 |
| 表现 | `Presentation/Characters` / `UI` / `Audio` / `Rendering` | Playables 动画驱动、程序化 HUD、音效池、视野锥 Mesh、X-Ray 剪影、镜头 Juice |
| 编辑器工具 | `Editor/LevelBuilder` / `*SetupMenu` / `LevelSelfCheckMenu` | 一键生成 4 区庭院、重拼墙体、关卡自检、动画 / 音频 / X-Ray 一键配置 |

### 目录结构

```
Assets/_Project/
├── Art/                  低模角色 / 武器 / 场景套件 / 贴图 / 材质
├── Audio/                脚步、投掷、警报、暗杀、胜负等音效
├── Data/                 ScriptableObject 资产（Default* 与 Courtyard_* 两套变体）
├── Prefabs/              英雄 / 守卫 / 道具 / 残影 / 场景模块
├── Scenes/               正式关卡 Level_Courtyard_4Zone（+ 白盒 SampleScene）
├── Settings/             URP Pipeline / Renderer 资产
├── Shaders/              VisionCone · XRaySilhouette · XRayOccluderDepth
└── Scripts/
    ├── Core/             EventBus、接口、Layer、事件定义
    ├── Data/             SO 定义
    ├── Gameplay/         Camera / Input / Commands / Units / Level
    ├── AI/               Perception / StateMachine
    ├── Presentation/     Characters / UI / Audio / Rendering / Feedback
    └── Editor/           LevelBuilder、SetupMenu、SelfCheck、BuildMenu
```

---

## 面试值得讲的技术点

### 1. 影子模式：一套指令，两种执行模式（Command Pattern）

所有玩家动作（移动、暗杀、投石、飞刀、扛尸、放尸）都实现 `ICommand`（`CanExecute / Execute / Tick / Cancel / Preview`）。

- 实时模式：`CommandExecutor.TryIssue()` 先校验再取消旧指令，立刻执行。
- 影子模式：指令只入队并生成幽灵残影 + 实时预览连线，按 `Enter` 后统一推入各英雄执行器。
- **四个边界条件全部显式处理**（面试可深挖）：
  1. 目标在同步前移动：指令持有目标**引用**而非静态坐标，执行时动态追踪；
  2. 目标已被击杀（双人锁同一目标）：`Tick` 检测 `IsDead` 立即 `Failed`，不补刀、不空挥，并**退还技能冷却**；
  3. 飞刀视线丢失：下达瞬间校验射程与遮挡；执行中丢失视线进入 2s 重定位窗口，在射程内寻找可见且可站立的射击位，超时失败退冷却，**绝不穿墙结算**；
  4. 影子模式被守卫 `Alert` 打断：订阅 `GuardStateChangedEvent` 自动退出、清空队列、恢复 `timeScale`，不自动执行剩余指令。

### 2. 双区动态视野锥 + 听觉传播

- 视野不是简单 Overlap：从守卫眼睛高度向扇形采样 `RaycastNonAlloc`，只检测 `Obstacle` 层，命中点作为边界，**复用顶点 / 索引数组**构建贴地 Mesh，自定义 URP Shader 区分实线区与虚线区并按警戒值变色。
- 警戒值 `0–100` 随距离增速累积，满值进入 `Alert`；目标蹲伏只在虚线区隐身，草丛内隐身由 `IsHidden` 标记判定，**草丛不参与视线射线遮挡**。
- 听觉传播用 `NavMesh.CalculatePath` 估算绕墙路径长度：路径无效或超过传播半径 `1.3×` 视为被墙隔绝，避免「隔墙听声」；投石落点先 `NavMesh.SamplePosition` 吸附，防止声源悬空导致感知静默失效。

### 3. 守卫 4 态 HFSM

`Patrol / Suspicious / Alert / Dead` 各自为独立状态类（Enter / Tick / Exit），避免在 `Update` 里堆巨型 `switch`。

- 巡逻路点、停留、转向可配；
- `Suspicious` 调查声源或尸体，到达后环顾等待；`GuardLook` 只在「看得见落点且与前进方向夹角 ≤ 75°」时才盯落点，否则朝寻路拐角，避免隔墙盯人的穿帮；
- `Alert` 锁定目标、给 0.5–0.8s 反应前摇后开火，开火扣 1 点生命；
- `Dead` 停止 AI / NavMeshAgent，切 `Corpse` 层供拖拽藏尸。

### 4. X-Ray 遮挡剪影：自建线性深度 RT + `BlendOp Min`

低模美术下用自定义 `ScriptableRendererFeature` 实现「墙后角色透出青 / 红剪影」：

- **不依赖 URP 内置 `_CameraDepthTexture`**（URP 14 在 DrawOpaqueObjects 后 Clear 深度）→ 渲染遮挡层到自建线性视空间深度 RT。
- RT 分配有坑：`RTHandleSystem.Alloc` 带深度时强制成纯 Depth 无颜色缓冲 → 拆分颜色 RT（`R32_SFloat`）与深度 RT（`D24_UNorm_S8_UInt`）。
- Reversed-Z 下不能用 `ZTest LEqual` 叠遮挡图，否则更远的墙会覆盖更近的草 → 改为 `ZWrite Off / ZTest Always / Blend One One + BlendOp Min` 逐像素取最近遮挡距离。
- 离屏 RT 投影矩阵 Y 翻转对齐用 `GL.GetGPUProjectionMatrix(proj, true)`，切回用 `cameraData.GetGPUProjectionMatrix()`。
- 角色材质**任何时候不切 Transparent 队列**，否则剪影按不透明队列过滤时会整只消失。
- 草丛只挡镜头不挡视线：遮挡掩码 = `Obstacle | Bush` 让草里出剪影；隐身仍靠蹲伏状态。

### 5. Playables 动画驱动：不用 AnimatorController

- 速度 → 混合权重 → 播放倍数全部由 `CharacterAnimationSetSO` + 代码映射，改移速不需要重配动画状态机。
- 单次动作（攻击 / 死亡）手动 `SetTime` 推进并片尾钉住，避免默认循环导致「死亡复活」。
- 素材只有蹲伏 / 扛尸静态姿势 → `GaitBob` 把 Walk 片段按权重叠进静态姿势，再叠加程序化上下 bob 与左右 roll，速度为 0 自动归零。
- 视觉根与逻辑根解耦：`CharacterVisualSync` 每帧同步世界位置 / 朝向（忽略根俯仰），保证模型轴修正与贴地稳定。

### 6. 表现层解耦与「Juice」

- **零美术资源副作用**：HUD 图标（心形、技能图标等）用 `UiSprites` 程序化光栅化生成贴图，HUD 运行时构建，不依赖预制体。
- 镜头反馈 `CameraJuice` 必须放在 `LateUpdate` 叠加，因为相机控制器每帧 `Update` 会重写子相机本地坐标；FOV 用基础值减 kick。
- 音效记账统一用 `Time.unscaledTime`：影子慢动作与结算 `timeScale=0` 时，用缩放时间会让声源被误判成「永远在响」，并发上限与最小间隔全部失效。
- DOTween 所有 UI 补间 `.SetUpdate(true)`，避免 `timeScale=0` 卡死；只引入 1.2.825 核心包，不装多余 Modules。

### 7. 数据驱动 + 编辑器一键交付

- 数值全进 `ScriptableObject`（`GuardPerceptionConfigSO`、`SkillConfigSO`、`HeroConfigSO`、`CameraConfigSO`、`AudioConfigSO` 等），代码零魔法数字；关卡用 `Courtyard_*` 变体，保留 `Default*` 可回滚。
- 编辑器菜单覆盖全链路：`Tools/RTT/关卡/`（勾生命、自检、一键生成、重建、重拼墙体）、`角色动画/`、`音频/`、`X-Ray/`、`发布/`。
- 关卡自检自动校验：层分配、组件齐套、NavMesh 连通性、守卫互保间距。
- 发布打包 `BuildMenu` 支持编辑器菜单一键构建，也支持命令行 `-batchmode -executeMethod`。

### 8. 性能与工程红线

- `Update / LateUpdate` 零 GC：不使用 `Find*`、`GetComponent*`、`Camera.main`、LINQ；射线用 `NonAlloc`，Mesh 顶点数组复用。
- Physics Layer 统一 `GameLayers` 常量（`Ground / Obstacle / Bush / Hero / Enemy / Corpse / XRayHero / XRayGuard`），静态构造缓存 Mask，漏配层启动时直接报错。
- 所有感知范围、巡逻路点、指令目标点带 `OnDrawGizmosSelected` 可视化。
- 输入读取集中在 `PlayerInput` 唯一入口；结算 / 锁输入由 `PlayerInput._locked` 统一门禁。

---

## 从源码构建

### 环境

- 团结引擎 **Tuanjie 1.11.2**（Unity 2022.3 LTS 内核，含 URP 14.2.0-t1）
- 打开工程后确认主场景：`Assets/_Project/Scenes/Level_Courtyard_4Zone.scene`

### 编辑器内打包

点击菜单 **`Tools/RTT/发布/打包 Windows 64 位`**，产物输出到：

```
Build/Windows/RTT.exe
```

脚本会同步把主场景写入 Build Settings 并把版本号设为 `0.1.0`。

### 命令行打包

```
Tuanjie.exe -batchmode -nographics -projectPath . ^
  -executeMethod RTT.EditorTools.BuildMenu.BuildWindows64Batch -quit
```

### Release 压缩包

将 `Build/Windows/` 下除 `RTT_BurstDebugInformation_DoNotShip` 外的文件打成 zip 即可上传 GitHub Release。

---

## 文档索引

| 文档 | 内容 |
|---|---|
| `AGENTS.md` | 阶段门禁、架构红线、协作与上下文约束 |
| `docs/ARCHITECTURE.md` | 目录结构、单向依赖、设计模式与性能底线 |
| `docs/SYSTEM_SPEC.md` | 3C、双角色技能、感知、HFSM、影子模式、关卡流程 |
| `docs/API_CHEATSHEET.md` | 冻结接口、事件字段、SO 字段速查 |
| `docs/LEVEL_COURTYARD_BUILD.md` | 庭院关卡坐标、数值基准、资产清单与验收自查 |

> `docs/archive/`（每日日志归档）与 `.workbuddy/`（本机 AI 记忆）不入库。

## 已知边界与后续计划

- [ ] 英雄死亡表现动画（当前死亡直接锁输入走失败面板）
- [ ] 技能射程圈 / 准星指示（当前靠瞄准预览与连线）
- [ ] 实机跑通 A/B/C 多解法并校准通关计时到 90–150s
- [ ] 录屏前最终手感调优与难度参数微调
