# Project Rules — Stealth RTT Demo (Unity / C#)

## 0. Current Development State
- **CURRENT_PHASE**: `Phase 3` (可选值：`Phase 1` / `Phase 2` / `Phase 3` / `Phase 4`)
- **严格阶段门禁**：你只能实现 `CURRENT_PHASE` 范围内的功能。禁止提前编写后续阶段的逻辑、占位空壳或“顺手优化”未要求的功能。

## 1. Source of Truth（强制先读文档）
在设计或修改任何代码前，必须先查阅并严格遵循以下两份规范：
- `docs/ARCHITECTURE.md`（目录结构、单向依赖、设计模式与性能红线）
- `docs/SYSTEM_SPEC.md`（双角色技能、感知、4态 HFSM、影子模式与关卡需求）

若用户当前指令与文档存在冲突，**先暂停并指出冲突点，询问是否更新文档**，严禁擅自修改架构边界。

## 2. Phase Scope Boundaries（阶段边界锁定）
- **Phase 1（白盒架构与 3C）**：基础设施（EventBus、Layer 常量）、俯视角相机、双角色切换、NavMesh 移动/蹲伏、Command 基础接口与移动指令。*禁止写 AI 视野、状态机、影子模式和正式 UI。*
- **Phase 2（感知与 AI 闭环）**：双区动态视野锥（射线 + 贴地 Mesh + URP Shader）、听觉传播（含 NavMesh 防穿墙校验）、守卫 4 态 HFSM、藏尸与警戒逻辑。*禁止写影子模式队列。*
- **Phase 3（影子模式与技能）**：`ShadowModeManager`、幽灵残影与连线预览、一键同步执行、刃/鸦全部主动技能及 Spec 中定义的 4 项边界条件处理。
- **Phase 4（美术替换与关卡交付）**：低模与 Mixamo Humanoid 动画接入、3 区庭院关卡流程与胜负结算 UI、X-Ray 遮挡透视、音效接入与录屏前手感调优。

## 3. Architecture & Dependency Guardrails（架构红线）
- **目录隔离**：所有新建脚本与资产必须放在 `Assets/_Project/` 对应子目录下，禁止污染根目录或第三方插件目录。
- **严格单向依赖**：
  - `Core` → 零业务依赖。
  - `Data` → 仅依赖 `Core`；所有数值参数必须走 `ScriptableObject`，禁止在 MonoBehaviour 中硬编码魔法数字。
  - `Gameplay` / `AI` → 仅依赖 `Core` 与 `Data`；**严禁直接引用 UI、Audio、VFX 或 Animator 表现层组件**，状态变更一律通过 `EventBus` 或 C# `event` 广播。
  - `Presentation` → 仅监听逻辑层事件，负责动画、UI、视野 Mesh、幽灵预览与音效。
- **禁止上帝类**：严禁创建包揽全局逻辑的 `GameManager`。保持单一职责，单个 C# 文件尽量不超过 250 行；超出时先提议拆分方案。
- **禁止越权架构变更**：不得擅自引入未约定的第三方框架（如 Zenject/VContainer、重型行为树插件等），除非用户明确要求。

## 4. Unity C# Performance & Code Hygiene
- **Update 零 GC 红线**：禁止在 `Update` / `FixedUpdate` / `LateUpdate` 中调用 `Find*`、`GetComponent*`、`Camera.main`、LINQ 或频繁 `new` 数组/集合。
- **物理与渲染复用**：
  - 射线与范围检测优先使用预分配缓冲区的 `NonAlloc` API。
  - 动态视野锥 Mesh 必须复用 `Vector3[]` / `int[]` 数组，禁止每帧重新分配。
- **Physics Layer 规范**：统一通过 `Core` 中的常量引用 `Ground`、`Obstacle`、`Bush`、`Hero`、`Enemy`、`Corpse`，禁止在业务代码中散落硬编码字符串或 Layer 编号。
- **调试可视化**：所有感知范围、路点、指令目标点必须附带 `OnDrawGizmosSelected`，便于 Scene 视图排查与面试展示。

## 5. AI Collaboration Workflow（每次交互必须遵守）
1. **Plan First（先对齐再写码）**：接到任务后，先用简短列表说明：
   - 准备新增或修改的文件路径
   - 每个类的核心职责与对外事件/接口
   - 需要用户在 Unity Editor 中手动完成的配合项（如新建 Layer、烘焙 NavMesh、创建 SO 资产、挂接引用）
   等待用户回复确认后，再输出或修改代码。
2. **最小化改动**：每次只完成当前一个小任务，禁止顺手重构无关文件或重命名已有公开接口。
3. **显式处理边界**：实现涉及目标引用、协程/异步或状态切换的代码时，必须显式检查 `null`、目标存活状态与取消清理逻辑（`Cancel` / `OnDestroy` 解绑事件）。
4. **文档同步**：如果用户明确批准了接口或玩法变更，主动提示同步更新 `docs/SYSTEM_SPEC.md`。

## 6. Context & Token Discipline（上下文与读取约束）

- **禁止全仓扫描**：未获明确许可，禁止使用全局搜索遍历 `Assets/` 下的所有脚本，禁止读取 `docs/archive/`、`.meta`、`.unity`、`.prefab` 及非当前任务目录。
- **只看接口，不看旧实现**：开发新阶段功能时，默认假设前序阶段的实现均正常工作。如需联动旧模块，优先只读取接口定义、事件签名或 ScriptableObject 配置类（速查入口：`docs/API_CHEATSHEET.md`，命中即停，不要顺势读实现），除非报错指向旧代码，否则不要读取其内部实现。
- **Memory 写入规范**：严禁在 memory 中记录“今日完成了什么”或任何流水账。memory 仅作为“当前状态板”使用，更新时直接覆盖旧状态，总行数不得超过 80 行。
- **最小读取原则**：修改单个功能前，先列出你计划读取的文件清单（不超过 3-5 个），确认必要后再读取。