# ARCHITECTURE.md — Mimimi-Style Stealth RTT Demo

## 1. 项目概览
- **类型**：3D 俯视角潜行即时战术（Stealth RTT）迷你关卡 Demo
- **目标**：1–2 周内完成 2–3 分钟可通关的 Vertical Slice，用于 Unity 客户端开发面试展示（录屏演示 + 现场代码走查）
- **核心技术亮点**：
  1. 双区动态视野锥（实时射线裁剪 Mesh + 自定义 URP Shader）与听觉传播
  2. 数据驱动的守卫分层状态机（HFSM）
  3. 基于指令模式（Command Pattern）的“影子模式”队列与同步执行
  4. 清晰解耦的事件通信与 ScriptableObject 配置体系

## 2. 技术栈与外部依赖
- **引擎**：Unity 2022.3 LTS 或 Unity 6（URP 管线）
- **语言**：C#
- **核心插件/包**：
  - 寻路：`com.unity.ai.navigation` (NavMeshSurface / NavMeshAgent)
  - 动效：`DOTween 1.2.825`（Free，预编译 DLL 置于 `Assets/Plugins/Demigiant/DOTween/`，随 asmdef 自动引用）。
    ⚠ 只用了核心 API（`DOTween.To` / `Sequence` / `SetUpdate`），未安装 UI/Physics 等 Modules；
    需要 `Image.DOFade` 之类扩展时再单独放 `DOTweenModuleUI.cs`。
    ⚠ 所有 UI 补间必须 `SetUpdate(true)`：结算时 `Time.timeScale = 0`，走缩放时间的补间会直接卡住。
  - 异步：`UniTask` 未引入（需要延迟/时序时用协程或按帧累加）
  - 输入：标准 `Input`（`PlayerInput` 是唯一读输入的地方）
- **美术资源**：免费 Low-Poly 场景包 + Mixamo Humanoid 动画重定向

## 3. 目录结构规范
所有自研代码与资产严格归档在 `Assets/_Project/` 下，与第三方插件隔离：

Assets/_Project/
├── Art/                  # 第三方低模、贴图、Mixamo 动画控制器
├── Audio/                # 脚步、投掷、警报、暗杀音效
├── Data/                 # ScriptableObject 实例（角色、技能、守卫、关卡配置）
├── Prefabs/              # 英雄、守卫、幽灵残影、声波特效、交互物
├── Scenes/               # MainMenu（可选）, Level_Courtyard（核心关卡）
├── Shaders/              # 视野锥 Shader、被遮挡轮廓透视（X-Ray）Shader
└── Scripts/
    ├── Core/             # 无业务依赖的基础设施（EventBus、接口、数学/空间工具）
    ├── Data/             # ScriptableObject 类定义
    ├── Gameplay/
    │   ├── Camera/       # 俯视角 RTS 相机控制（平移/缩放/旋转）
    │   ├── Input/        # 单点输入采样（键位映射唯一入口）
    │   ├── Units/        # 英雄基类、移动/蹲伏控制、技能组件、尸体交互
    │   ├── Commands/     # Command 接口、各类具体指令、ShadowModeManager
    │   └── Level/        # 关卡目标跟踪、撤离点判定、胜负流程
    ├── AI/
    │   ├── Perception/   # 视觉传感器、听觉传感器、警戒值计算
    │   └── StateMachine/ # 守卫 HFSM 基类与各具体状态
    ├── Presentation/     # 表现层（视野锥 Mesh 渲染、幽灵预览、UI、动画驱动、音效监听）
    │   ├── UI/           # Phase 4 战局 HUD 与结算面板（运行时构建 uGUI，零美术资产）
    │   └── Characters/   # Phase 4 动画驱动层（Playables 建图，无 AnimatorController）
    └── Editor/           # 自定义 Scene 可视化工具（巡逻路线绘制、视野预览）

## 4. 分层与依赖原则（严格执行）
依赖方向必须单向流动，禁止循环引用：

1. **Core 层**：零外部业务依赖。仅存放通用接口、轻量 `EventBus`、枚举与常量。
2. **Data 层**：仅依赖 `Core`。所有数值参数（射程、CD、视野角度、警戒速率、噪音半径）必须放入 `ScriptableObject`，禁止硬编码在 MonoBehaviour 中。
3. **Gameplay & AI 层（逻辑层）**：依赖 `Core` 与 `Data`。
   - 严禁直接引用 UI 脚本、音效管理器或具体 VFX 控制器。
   - 状态变化（如警戒值改变、守卫死亡、进入影子模式）一律通过 `EventBus` 或 C# `event` 对外广播。
4. **Presentation 层（表现层）**：监听逻辑层事件，负责驱动 Animator、更新 UI、渲染视野锥 Mesh、生成幽灵残影和播放音效。

## 5. 核心设计模式约定
- **Command Pattern**：所有玩家下达的动作（移动、暗杀、投石、远程击杀、藏尸）统一封装为 Command 对象，实时模式与影子模式共用同一套执行逻辑。
- **HFSM（分层状态机）**：守卫 AI 采用独立状态类（Enter / Tick / Exit），避免在 `Update` 中写巨型 `switch-case`。
- **EventBus / Observer**：跨模块通信（听觉广播、警戒联动、UI 刷新、关卡结算）全部事件化。
- **动画不建状态机**：角色动画走 `Playables`（`AnimationMixerPlayable` + 权重混合），**不生成 AnimatorController**。
  速度→权重→播放倍数的映射全是代码，天然避免把游戏判定塞进 `StateMachineBehaviour`；
  滑步补偿靠 `实际速度 / 步幅速度`（步幅来自 `CharacterAnimationSetSO`），改玩法移速不需要重配动画。

## 6. AI 协作编码守则（给 Cursor / Claude Code 的硬性约束）
- **禁止上帝类**：不要把视野计算、输入分发、UI 开关全塞进 `GameManager`。每个类保持单一职责，单个文件尽量控制在 250 行以内。
- **性能底线**：
  - 禁止在 `Update` / `FixedUpdate` 中调用 `Find`、`GetComponent`、`Camera.main` 或产生高频 GC 分配。
  - 射线检测优先复用预分配数组（`RaycastNonAlloc` / `OverlapSphereNonAlloc`）；视野 Mesh 顶点数组复用，避免每帧 `new Vector3[]`。
- **Physics Layer 约定**：
  - `Ground`：地面寻路与鼠标点击检测
  - `Obstacle`：遮挡视野与听觉的墙体/掩体
  - `Bush`：草丛（可隐藏蹲伏角色与尸体）
  - `Hero` / `Enemy` / `Corpse`：单位与交互射线检测
- **可调试性**：所有感知范围、巡逻路点、指令目标点必须提供清晰的 `OnDrawGizmosSelected` 可视化，方便排查与面试演示。