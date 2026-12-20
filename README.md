# RTT — 双英雄潜行即时战术 Demo（Unity / URP）

![Engine](https://img.shields.io/badge/Engine-Tuanjie%201.11.2%20(Unity%202022.3%20LTS)-black?logo=unity)
![Render](https://img.shields.io/badge/Render-URP%2014.2-blue)
![Language](https://img.shields.io/badge/Language-C%23-239120?logo=csharp)
![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?logo=windows)

> 一个 2–3 分钟可通关的垂直切片（Vertical Slice）：**双英雄潜行 + 影子模式指令队列 + 动态视野锥 + 4 态守卫 HFSM + 自定义 X-Ray 遮挡剪影**。
> 面向 Unity 客户端开发技术展示：**录屏可直观演示核心玩法，源码可现场走查架构与渲染实现**。

![投石引诱、草丛潜伏、影子双杀与双人撤离](docs/media/demo_preview.gif)

*在 Unity Play Mode 中分段录制。各段独立设置角色起点，部分动作慢放，结算统计仅对应最后一段。*

---

## 目录

- [下载试玩](#下载试玩)
- [操作方式与双英雄能力](#操作方式与双英雄能力)
- [玩法目标](#玩法目标)
- [技术栈](#技术栈)
- [架构设计](#架构设计)
- [核心技术实现与难点攻克](#核心技术实现与难点攻克)
- [工程与性能实践](#工程与性能实践)
- [从源码构建](#从源码构建)
- [文档索引](#文档索引)


---

## 下载试玩

已发布的 Windows x64 版本可在 [Releases](https://github.com/1192044077/RTT/releases) 下载。当前源码版本为 **v0.2.0**。请完整解压压缩包，保留 `RTT_Data` 与依赖库，运行 `RTT.exe`。

- **运行环境**：Windows 10 / 11（64 位）
- **部署方式**：绿色免安装，解压即玩，无额外运行时依赖
- **安全提示**：因个人项目未做代码签名，若 Windows SmartScreen 提示未知发布者，点击「更多信息 → 仍要运行」即可

---

## 操作方式与双英雄能力

### 基础操作

| 操作 | 按键 |
|---|---|
| 选择 / 切换英雄 | 鼠标左键点击角色 · `1` / `2` 直接选中 · `Tab` 轮切 |
| 镜头回中 | **双击 `1` / `2`** 平滑拉回对应英雄 |
| 移动 / 冲刺 | 鼠标右键点击地面（双击右键冲刺） |
| 站立 / 蹲伏 | `C`（移速降低、脚步静音、草丛内对非贴身视野隐身） |
| 技能 1 / 技能 2 | `Q` / `E` 进入瞄准态 → 左键确认，右键或 `Esc` 取消 |
| 影子模式 | `Shift` 开启/退出 · `Enter` 全队同步执行 · `Esc` 取消待命 |
| 相机控制 | `WASD` 平移 · 滚轮缩放 · 按住鼠标中键拖拽旋转 |
| 暂停 / 继续 | 常规游玩按 `Esc`，菜单可继续、重开或退出。瞄准时优先取消瞄准，影子模式下取消当前英雄的待命指令 |
| 操作提示 | `H` 折叠或展开底部快捷键 |
| 快速重开 | `R` |
| 技术诊断 | `F3` 切换左上角面板，查看帧率、平均帧耗、时间倍率、队列、守卫四态及英雄姿态与隐身 |

### 双英雄能力

| 英雄 | `Q` 技能 1 | `E` 技能 2 |
|---|---|---|
| **刃（Blade · 近战刺客）** | **近身暗杀**：静音秒杀目标 | **扛起 / 藏匿尸体**：拖拽并藏匿至草丛中 |
| **鸦（Crow · 远程干扰）** | **投掷石子**：制造声源引开守卫（落点自动吸附 NavMesh） | **远程飞刀**：需无遮挡视线；超射程直接判定失败，不自动寻路接近 |

---

## 玩法目标

- **关卡结构**：4 区庭院（A 入口 → B 瞭望区 → C 互保区 → D 内院与撤离点），配置 10 名站岗/巡逻守卫与 2 名可控英雄。
- **阶段 1（刺杀）**：击杀红衣目标守卫。目标存活期间，双人进入撤离区不会触发胜利。
- **阶段 2（撤离）**：目标死亡后，双英雄同时抵达撤离区即可通关，弹出结算面板（统计通关时间、击杀数、是否全程零警戒，支持一键重玩）。
- **失败条件**：每名英雄拥有 2 点生命（心形 HUD 显示，受击触发 0.8s 无敌帧防同帧秒杀）；任一英雄阵亡即判定失败，按 `R` 可快速重开。
- **影子模式**：按 `Shift` 为每名英雄预设 1 条待命指令，场景实时渲染幽灵残影与连线预览；按 `Enter` 全队同步执行。若期间任意守卫进入 `Alert` 状态，系统将自动退出影子模式并清空未执行队列。

---

## 技术栈

| 类别 | 选型与实现 |
|---|---|
| 引擎 | 团结引擎 Tuanjie 1.11.2（Unity 2022.3 LTS 内核） |
| 渲染 | URP 14.2.0-t1 · 自定义 `ScriptableRendererFeature` + HLSL Shader |
| 语言与工程 | C# · 基于 `asmdef` 强制分层（`RTT.Core` / `Data` / `Gameplay` / `AI` / `Presentation` / `Editor`） |
| 寻路 | `com.unity.ai.navigation` 1.1.7（`NavMeshSurface` / `NavMeshAgent`） |
| 动画 | Unity **Playables API**（`AnimationMixerPlayable` 纯代码建图，零 AnimatorController 依赖） |
| UI | 运行时代码构建 uGUI + DOTween 1.2.825（`SetUpdate(true)` 兼容 `timeScale=0`） |
| 音频 | 16 路 `AudioSource` 对象池 + `AudioConfigSO` 数据驱动 + `Time.unscaledTime` 生命周期记账 |
| 数据驱动 | 全量 `ScriptableObject` 配置（感知 / 技能 / 英雄 / 相机 / 动画 / 音频 / 影子模式） |
| 编辑器工具 | 一键关卡生成、墙体拼装、关卡自检、动画/音频/X-Ray 自动化配置与命令行打包 |

---

## 架构设计

### 单向依赖（asmdef 编译期强制约束）

```text
Core（零业务：EventBus / 接口契约 / Layer 常量 / 枚举）
  ▲
Data（仅依赖 Core：全部 ScriptableObject 数值配置）
  ▲
Gameplay  /  AI（仅依赖 Core + Data，同层严格隔离、互不引用）
  ▲
Presentation（只读订阅事件：动画 / UI / 视野 Mesh / X-Ray / 音效 / 镜头反馈）
```

- **同层解耦**：`Gameplay` 与 `AI` 互不引用，跨模块协作完全通过 `Core` 契约接口（`IStealthTarget`、`IEnemyTarget`、`IAssassinTarget`、`ICarryableCorpse`、`IGuardState`）与 `EventBus` 完成。
- **逻辑与表现分离**：逻辑层仅广播状态事件，表现层单向订阅并驱动动画、音效、HUD 与镜头反馈，绝不反向操控业务逻辑。
- **无上帝类（God Object）**：摒弃全局 `GameManager`，严格控制单个 C# 文件体量（≤ 250 行），保持高内聚、单一职责。

### 运行时核心模块

| 模块 | 关键类 | 职责 |
|---|---|---|
| 事件总线 | `EventBus` / `EventSubscription<T>` | 泛型 `struct` 事件发布订阅，零装箱分配，支持幂等 `Dispose` |
| 指令系统 | `ICommand` / `CommandExecutor` / `SkillCommandFactory` | 移动、暗杀、投石、飞刀、扛尸/放尸统一抽象，实时与影子模式共用执行管线 |
| 影子模式 | `ShadowModeManager` / `ShadowCommandQueue` / `ShadowSyncExecutor` | 待命队列管理、幽灵残影预览、全队同步触发与失效指令安全跳过 |
| 感知系统 | `VisionSensor` / `VisionRayFan` / `HearingSensor` / `StealthTargetRegistry` | 双区动态视野锥、遮挡裁剪、警戒值累积、防穿墙听觉传播校验 |
| 守卫 AI | `GuardStateMachine` / `PatrolState` / `SuspiciousState` / `AlertState` / `DeadState` | 4 态分层状态机 + `GuardLook` 朝向防穿帮策略 |
| 关卡流程 | `LevelFlowController` / `ExtractionZone` / `LevelTargetMarker` | 两阶段目标推进、撤离判定、胜负结算与状态重置 |
| 表现层 | `Presentation/Characters` / `UI` / `Audio` / `Rendering` | Playables 动画驱动、程序化 HUD、音效池、视野 Mesh、X-Ray 剪影、镜头 Juice |
| 编辑器工具 | `Editor/LevelBuilder` / `*SetupMenu` / `LevelSelfCheckMenu` | 一键生成 4 区庭院、重拼墙体、关卡自检、资源自动化配置 |

### 目录结构

```text
Assets/_Project/
├── Art/                  低模角色 / 武器 / 场景套件 / 贴图 / 材质
├── Audio/                脚步、投掷、警报、暗杀、胜负等音效
├── Data/                 ScriptableObject 资产（Default* 与 Courtyard_* 两套变体）
├── Prefabs/              英雄 / 守卫 / 道具 / 残影 / 场景模块
├── Scenes/               正式关卡 Level_Courtyard_4Zone（+ 白盒 SampleScene）
├── Settings/             URP Pipeline / Renderer 资产
├── Shaders/              VisionCone · XRaySilhouette · XRayOccluderDepth
└── Scripts/
    ├── Core/             EventBus、接口契约、Layer 常量、事件定义
    ├── Data/             ScriptableObject 数据定义
    ├── Gameplay/         Camera / Input / Commands / Units / Level
    ├── AI/               Perception / StateMachine
    ├── Presentation/     Characters / UI / Audio / Rendering / Feedback
    └── Editor/           LevelBuilder、SetupMenu、SelfCheck、BuildMenu
```

---

## 核心技术实现与难点攻克

### 1. 影子模式：一套指令，两种执行管线（Command Pattern）

所有玩家操作均统一封装为 `ICommand`（`CanExecute / Execute / Tick / Cancel / Preview`）：
- **实时模式**：`CommandExecutor.TryIssue()` 校验通过后取消旧指令并立即执行。
- **影子模式**：指令入队并生成幽灵残影与实时预览连线，按下 `Enter` 后统一派发至各英雄执行器。
- **4 类高频边界条件全覆盖**：
  1. **目标位移追踪**：指令持有目标引用而非静态坐标，执行时动态追踪；
  2. **双人锁同目标**：`Tick` 检测到目标 `IsDead` 后立即判定 `Failed` 终止动作，不空挥、不补刀，并自动退还技能冷却；
  3. **飞刀视线丢失**：下达瞬间校验射程与遮挡；执行中若丢失视线则进入 2s 重定位窗口，在射程内寻找可见且可站立的射击位，超时失败并退还冷却，严防穿墙判定；
  4. **警戒打断机制**：订阅 `GuardStateChangedEvent`，任一守卫进入 `Alert` 时自动退出影子模式、清空队列并恢复 `timeScale`。

### 2. 双区动态视野锥与防穿墙听觉传播

- **动态视野裁剪**：从守卫眼部高度发起扇形 `RaycastNonAlloc`（仅检测 `Obstacle` 层），以命中点动态构建贴地 Mesh（全程复用顶点/索引数组）；通过自定义 URP Shader 区分实线/虚线警戒区并随警戒值实时变色。
- **隐身与警戒逻辑**：警戒值 `0–100` 随距离非线性累积；蹲伏仅在虚线区隐身，草丛隐身由 `IsHidden` 状态判定，草丛本身不遮挡视线射线。
- **绕墙听觉校验**：利用 `NavMesh.CalculatePath` 计算声源到守卫的实际寻路长度，若路径无效或超过传播半径的 `1.3×` 则判定为被墙体隔绝，彻底杜绝「隔墙听声」；投石落点先经 `NavMesh.SamplePosition` 吸附，防止声源悬空导致感知失效。

### 3. 守卫 4 态分层状态机（HFSM）

将 `Patrol / Suspicious / Alert / Dead` 拆分为独立状态类（`Enter / Tick / Exit`），彻底消除 `Update` 中的巨型 `switch`：
- **Patrol**：支持可配置的巡逻路点、停留时长与观察转向；
- **Suspicious**：前往调查声源或尸体并环顾四周；`GuardLook` 仅在「目标点可见且与前进方向夹角 ≤ 75°」时注视目标，否则朝向寻路拐角，避免隔墙盯人的视觉穿帮；
- **Alert**：锁定目标并给予 0.5–0.8s 反应前摇后开火，每次命中扣除 1 点生命；
- **Dead**：停用 AI 与 `NavMeshAgent`，切换至 `Corpse` 层供刺客拖拽藏匿。

### 4. X-Ray 遮挡剪影：自建线性深度 RT + `BlendOp Min`

通过自定义 `ScriptableRendererFeature` 实现「墙体/草丛后角色透出青/红剪影」，解决了 URP 14 下的多项渲染管线难点：
- **独立深度捕获**：不依赖 URP 内置 `_CameraDepthTexture`（URP 14 在 `DrawOpaqueObjects` 后会 Clear 深度），改用独立 Pass 将遮挡物渲染至自建线性视空间深度 RT。
- **拆分 RT 分配**：规避 `RTHandleSystem.Alloc` 同时指定深度时强制降级为纯 Depth 缓冲的限制，将颜色 RT（`R32_SFloat`）与深度 RT（`D24_UNorm_S8_UInt`）拆分配对。
- **Reversed-Z 遮挡混合**：在 Reversed-Z 下放弃 `ZTest LEqual`（避免远处墙体覆盖近处草丛），改用 `ZWrite Off / ZTest Always / Blend One One + BlendOp Min` 逐像素取最近遮挡距离。
- **矩阵与队列对齐**：离屏 RT 渲染使用 `GL.GetGPUProjectionMatrix(proj, true)` 修正 Y 轴翻转，切回主相机时使用 `cameraData.GetGPUProjectionMatrix()`；角色材质始终保持 Opaque 队列，防止剪影 Pass 过滤丢失。
- **视觉与逻辑解耦**：遮挡掩码设为 `Obstacle | Bush`，使角色藏入草丛时也能透出剪影，而实际隐身判定仍由蹲伏状态驱动。

### 5. Playables 动画驱动（无 AnimatorController）

- **纯代码混合图**：移速 → 混合权重 → 播放倍率全由 `CharacterAnimationSetSO` 与代码实时映射，调整数值无需反复修改动画状态机连线。
- **单次动作精确控制**：攻击、死亡等单次动作通过手动 `SetTime` 推进并在尾帧锁定，杜绝默认循环导致的「死亡复活」穿帮。
- **程序化步态合成**：针对仅含静态 Pose 的蹲伏与扛尸素材，通过 `GaitBob` 将 Walk 片段按权重叠加，并辅以程序化上下起伏（Bob）与左右侧倾（Roll），速度归零时自动平滑复位。
- **视逻节点分离**：`CharacterVisualSync` 每帧同步世界位置与水平朝向（过滤根部俯仰），保证低模轴向修正与贴地表现稳定。

### 6. 表现层解耦与手感反馈（Juice）

- **程序化 UI**：HUD 图标（心形生命、技能图标等）由 `UiSprites` 和 `UiSkillIcons` 运行时程序化光栅化生成，HUD 全代码构建，零预制体依赖。
- **时序安全的镜头反馈**：`CameraJuice` 置于 `LateUpdate` 叠加（避免被相机控制器在 `Update` 中覆写本地坐标），FOV 冲击采用基准值减去 kick 值。
- **时间缩放免疫**：音效并发上限与最小间隔统一基于 `Time.unscaledTime` 记账，DOTween 补间全部挂载 `.SetUpdate(true)`，确保影子慢动作及结算 `timeScale=0` 期间视听反馈不卡死、不串音。
- **光影与可读性**：庭院使用冷色主光、五盏暖色通道灯和 URP 全局后处理。ACES、Bloom 与暗角配合地面视野锥和 X-Ray 剪影。红色屏外箭头指向暗杀目标，击杀后切换为绿色撤离指引，米数取当前英雄到目标的水平直线距离。
- **动作反馈**：投石显示抛物线，近战暗杀显示弧形刀光，飞刀命中时显示青白拖尾和闪环。三种特效复用渲染对象，跟随游戏时间缩放。环境音为可选项，未配置音频片段时保持静默。

---

## 工程与性能实践

在 Unity Test Runner 的 **EditMode** 页签运行 `RTT.Tests.EditMode`。15 个用例分别覆盖事件分发与退订、双英雄指令覆盖与消费、忽略高度差的距离计算。关卡配置可通过 `Tools/RTT/关卡/1b. 关卡自检（静默输出 Console）` 检查。

- **热路径零 GC**：`Update / LateUpdate` 严禁调用 `Find*`、`GetComponent*`、`Camera.main` 与 LINQ；物理查询全部使用 `NonAlloc` 接口，动态视野 Mesh 复用顶点/索引数组。
- **强类型物理层管理**：所有 Layer 统一收敛至 `GameLayers` 常量（`Ground / Obstacle / Bush / Hero / Enemy / Corpse / XRayHero / XRayGuard`），静态构造缓存 LayerMask，缺失配置在启动期直接报错拦截。
- **全链路编辑器工具链**：提供 `Tools/RTT/` 菜单覆盖关卡一键生成、重建、重拼墙体、关卡自检（自动校验层分配、组件齐套、NavMesh 连通性与守卫互保间距）、角色动画/音频/X-Ray 一键配置以及打包发布。
- **统一输入门禁与调试可视化**：输入读取收敛至 `PlayerInput` 单一入口，结算/动画锁输入由 `_locked` 统一接管；所有感知范围、巡逻路点与指令目标点均支持 `OnDrawGizmosSelected` 场景可视化。

---

## 从源码构建

### 环境要求

- 团结引擎 **Tuanjie 1.11.2**（Unity 2022.3 LTS 内核，内置 URP 14.2.0-t1）
- 主场景路径：`Assets/_Project/Scenes/Level_Courtyard_4Zone.scene`

### 编辑器内一键打包

点击菜单 **`Tools/RTT/发布/打包 Windows 64 位`**，脚本将自动把主场景写入 Build Settings、设置版本号 `0.2.0`，并将产物输出至：

```text
Build/Windows/RTT.exe
```

### 命令行自动化打包（CI / 批处理）

```bat
Tuanjie.exe -batchmode -nographics -projectPath . ^
  -executeMethod RTT.EditorTools.BuildMenu.BuildWindows64Batch -quit
```

> 发布 Release 时，将 `Build/Windows/` 下除 `RTT_BurstDebugInformation_DoNotShip` 外的全部文件打包为 `.zip` 即可。

---

## 文档索引

| 文档 | 说明 |
|---|---|
| `AGENTS.md` | 阶段门禁、架构红线与工程协作规范 |
| `docs/ARCHITECTURE.md` | 目录结构、单向依赖、设计模式与性能底线 |
| `docs/SYSTEM_SPEC.md` | 3C 手感、双英雄技能、感知系统、HFSM、影子模式与关卡流程 |
| `docs/API_CHEATSHEET.md` | 冻结接口、事件字段与 ScriptableObject 配置速查 |
| `docs/LEVEL_COURTYARD_BUILD.md` | 庭院关卡坐标、数值基准、资产清单与验收自查 |

> 每日开发归档日志与本地工作流缓存已通过 `.gitignore` 排除，保持代码库整洁。
