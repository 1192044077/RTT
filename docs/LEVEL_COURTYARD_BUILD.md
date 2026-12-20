# LEVEL_COURTYARD_BUILD.md — 4 区庭院关卡搭建规范与调参基准

> 正式场景为 `Level_Courtyard_4Zone.scene`（4 区、10 名守卫）。原三区布局与坐标保留作搭建参考，验收以第 9 节及正式场景为准。

> 目标：从出生点到撤离点 **一镜到底 90–150 秒**，全程无寻路死角、无穿墙视野。
> 本文只讲「怎么摆、调多少」，不含代码改动。所有数值以当前工程实际字段为准。

---

## 1. 总图与坐标

地图可用范围 **50×50m**（`DefaultCameraConfig` 的 `boundsMinXZ(-25,-25) ~ boundsMaxXZ(25,25)`）。
下面所有坐标都是 **世界坐标 (X, 0, Z)**，Y 一律取地面高度（0）。

```
Z +8  ┌────────────────────┬──────────────────┬──────────────┐
      │                    │                  │              │
   +4 │   Bush_A01    G_A1 │       G_B1       │   G_C1 红衣★ │
      │                    │                  │              │
    0 │ Spawn ═══ 走廊 ══════════ 中庭 ══════════════ 撤离门 ●│
      │                    │                  │              │
   -4 │   Crate_A01   G_A2 │       G_B2       │   G_C2 巡逻  │
      │                    │                  │              │
 Z -8 └────────────────────┴──────────────────┴──────────────┘
     X -22              -9  -6              8  10           22
```

| 区 | X 范围 | Z 范围 | 尺寸 | 主路径长度 |
|---|---|---|---|---|
| 出生走廊 + A 区（入口） | −22 ~ −9 | −8 ~ 8 | 13 × 16m | 出生 → A 中心 ≈ 9m |
| A→B 走廊 | −9 ~ −6 | −2 ~ 2 | 3 × 4m | ≈ 7m |
| B 区（中庭） | −6 ~ 8 | −8 ~ 8 | 14 × 16m | 走廊 → B 中心 ≈ 7m |
| B→C 走廊 | 8 ~ 10 | −2 ~ 2 | 2 × 4m | ≈ 6m |
| C 区（内院） | 10 ~ 22 | −8 ~ 8 | 12 × 16m | 走廊 → 撤离门 ≈ 12m |

**走廊净宽必须 ≥ 3.5m**（两名英雄并行 + NavMeshAgent 半径 0.4 的余量）。所有门洞 4m 宽最稳。

### 关键距离校验（决定视野锥能不能"看得到但不至于一直看到"）

| 校验项 | 要求 | 说明 |
|---|---|---|
| 门洞宽度 | 4.0m | 3m 会在烘焙后留下 < 0.4m 的缝，出现"看着能过其实过不去" |
| 掩体到巡逻路的最小距离 | ≥ 3m | 小于 3m 时守卫贴脸走，蹲伏也会进 `BushPointBlankRange`（1.5m）失守 |
| 草丛中心到站岗守卫 | 5 ~ 7m | 蹲进草里即隐身（靠 IsHidden 标记），但要留出撤退距离，避免起身时贴脸 |
| 撤离区到 C 区护卫巡逻路 | ≥ 4m | 否则撤离全程被盯着 |
| 两守卫互保间距 | 6 ~ 9m | 各自的虚线锥（12.5m）必须覆盖对方站位 |

---

## 2. 场景对象层级规范

```
Level_Courtyard (空物体, 位置 0,0,0)
├── Environment                        // 静态几何，全部不参与运行时查找
│   ├── Ground                         Layer: Ground(3) | MeshRenderer + MeshCollider | NavMeshSurface 宿主
│   ├── Walls
│   │   ├── Wall_A_North / Wall_A_South / Wall_A_West / Wall_A_East_Door
│   │   ├── Wall_B_North / ... / Wall_C_East
│   │   └── (每面墙) Layer: Obstacle(6) | 只加 BoxCollider，不开 MeshCollider
│   ├── Props
│   │   ├── Prop_Lantern_01..04        Layer: Obstacle(6) | 灯笼柱：CapsuleCollider r=0.15 h=2.4
│   │   ├── Prop_Crate_01..06          Layer: Obstacle(6) | 木箱：BoxCollider 1.2×1.2×1.2
│   │   └── Prop_Barrel_01..02         Layer: Obstacle(6)
│   └── Bushes
│       ├── Bush_A01                   Layer: Bush(7) | 不透明网格(材质 Opaque) + 只挂 Trigger Collider
│       │                              // 只挡镜头（进去出剪影）+ 可走进去；不挡视线；烘焙排除 Bush 层
│       ├── Bush_B01 / Bush_C01
├── Zones                              // 纯标记，不挂任何脚本
│   ├── Zone_A (空物体, 位置 (-15,0,0))
│   ├── Zone_B (空物体, 位置 (1,0,0))
│   └── Zone_C (空物体, 位置 (16,0,0))
├── Guards
│   ├── Guard_A01_Static               GuardController + VisionSensor + HearingSensor + CorpseInteractable
│   ├── Guard_A02_Patrol               同上 + 路点 WP_A1~A2
│   ├── Guard_B01                      同上
│   ├── Guard_B02                      同上
│   ├── Guard_C01_Target_Red           同上 + LevelTargetMarker（红衣目标）
│   └── Guard_C02_Patrol               同上 + 路点 WP_C1~C3
├── Heroes
│   ├── Hero_Blade                     HeroUnit + HeroMotor + HeroStealthState + HeroHealth
│   │                                  + HeroSkillCooldowns + SkillTargetingController + CommandExecutor
│   └── Hero_Crow                      同上
├── Systems
│   ├── CameraRig ── Main Camera       RtsCameraController + AudioListener
│   ├── LevelFlowController            ExtractionZone / LevelTargetMarker 引用（留空自动查找）
│   ├── ExtractionZone                 BoxCollider 4×6，勾 Is Trigger
│   ├── ShadowMode                     ShadowModeManager
│   ├── PlayerInput
│   └── PresentationJuice              AudioEventPlayer(拖 AudioConfig) + CameraJuice
└── Presentation
    ├── HUD                            HeroSkillHud + ObjectiveHud + SettlementPanel + ObjectiveWorldMarker
    └── Feedback                       SoundPulseFeedback + GuardStatusPresenter + HeroSelectionFeedback + MoveMarkerFeedback
```

### 命名与摆放规则

1. **前缀固定**：`Wall_` / `Prop_` / `Bush_` / `Guard_` / `Hero_` / `WP_` / `Zone_`。看名字就知道该挂什么层。
2. **路点命名 `WP_<区><序号>`**，是守卫的子物体（`Guard_A02_Patrol/WP_A1`），移动它即移动路点。
3. **所有静态物体的 Transform 必须 Scale = 1**，尺寸靠 Mesh 本身或缩放后的 Collider 尺寸，避免 NavMesh 烘焙按缩放算半径出错。
4. **墙体 Pivot 在底边中心**，Y=0 贴地。埋地 5cm 可避免阴影接缝，但**不要**让 Collider 低于地面，否则 NavMesh 会在墙脚留缝。
5. **草丛（Bush）= 不透明 + 只挂 Trigger**：网格用不透明材质（URP Lit，`Surface Type = Opaque`），
   Collider 必须勾 `Is Trigger ✔`——否则人走不进去。尺寸建议 4×2×3m（高 2m 才能把站立的英雄整个遮住）。
   **材质必须 Opaque**：X-Ray 的遮挡 Pass 按原材质队列过滤，透明材质的草丛不会被写入遮挡深度，剪影就不会出现。
   草丛只作用于**视觉层**，不参与视线判定：
   - **剪影**：`XRaySilhouetteFeature.occluderLayerMask` = Obstacle(6) | Bush(7)，人进草丛自动出剪影；
   - **视线 / 飞刀 / 投石**：全部只看 `Obstacle`（`GameLayers.OccluderMask`），草丛一律不挡。
   隐身仍然靠蹲伏：`HeroStealthState` 判定「进草 + 蹲伏」后置 `IsHidden`，站立在草里照样会被发现。
6. **灯笼/木箱不要做成能翻越的矮墙**（高度 <0.4m 会被 NavMesh 当成可走面）。木箱 1.2m 高即可。

### Layer 对照（`GameLayers`）

| 层 | 索引 | 用在哪 | 注意 |
|---|---|---|---|
| Ground | 3 | 地面、台阶 | 唯一被烘焙为可行走面的层 |
| Obstacle | 6 | 墙、灯笼、木箱、桶 | X-Ray 遮挡图只刷这一层 |
| Bush | 7 | 不透明草丛（网格 + Trigger） | 参与 X-Ray 遮挡；**烘焙时排除**（否则草丛处是空洞点不进去） |
| Hero | 8 | 两名英雄 | 相机点击选取依赖它 |
| Enemy | 9 | 全部守卫 | |
| Corpse | 10 | 尸体运行时切过去 | 不用手动摆 |

---

## 3. 分区布置清单

### A 区（入口）：单人潜行 + 引诱 + 藏尸

| 对象 | 位置 | 朝向 | 说明 |
|---|---|---|---|
| Hero_Blade / Hero_Crow | (−20, 0, ±1.5) | +X | 出生点，背对入口 |
| Wall_A_West | X = −22，Z −8~8 | — | 封口 |
| Wall_A_East_Door | X = −9，Z −8~−2 与 2~8 | — | 中间留 4m 门洞 |
| Bush_A01 | (−17, 0, 5.5) | — | 4×3m，藏尸首选（离站岗守卫 6.5m） |
| Prop_Crate_01 | (−14, 0, −4.2) | — | 1.2m 高，A02 巡逻时的视线遮挡 |
| Prop_Lantern_01/02 | (−19, 0, −6) / (−11, 0, 6) | — | 纯装饰，同时充当窄掩体 |
| **Guard_A01_Static** | (−12, 0, 5.5) | yaw 200° | 站岗，视野扫向西南（门洞方向） |
| **Guard_A02_Patrol** | (−18, 0, −5) | 初始 +X | 路点 `WP_A1(−18,−5)` ↔ `WP_A2(−10,−5)`，往返 8m |

**注意平衡变化**：草丛不挡视线，隐身依旧只靠「蹲伏 + 进草」的 `IsHidden` 标记，
所以 A 区「引诱」仍是必需手段（把 A02 引开，再趁转身进草蹲下）。

**解法设计**：玩家从出生点沿南墙（Z≈−5）东进会被 A02 撞见；正确解法是
① 用鸦在 A 区北侧（约 (−16,0,3)）投石，落点选 (−11,0,2) 附近，把 A01 引离站岗位；
② 趁 A02 背身（朝 +X 走的那半程）用刃从草丛方向绕后暗杀；
③ 扛尸进 `Bush_A01` 藏好（尸体被看见会把警戒顶到 40 并进入调查）。
**A 区不允许"莽过去"**：A01 站岗视野覆盖门洞，硬闯必然触发 Alert。

### A→B 走廊

| 对象 | 位置 | 说明 |
|---|---|---|
| 走廊南北墙 | Z = ±2，X −9~−6 | 净宽 4m |
| Prop_Barrel_01 | (−7.5, 0, 1.2) | 半掩体，制造"贴墙推进"的走位 |

### B 区（中庭）：视野互保双守卫，专供影子双杀

| 对象 | 位置 | 朝向 | 说明 |
|---|---|---|---|
| **Guard_B01** | (−2, 0, 4.5) | yaw 135°（面朝东南） | 视野覆盖中庭中央 |
| **Guard_B02** | (4, 0, −4.5) | yaw 315°（面朝西北） | 与 B01 斜对角，锥体交叉覆盖中央 |
| Prop_Crate_02/03 | (−5.5, 0, 3.6) / (7, 0, 4) | — | 进出 B 区的贴墙掩体 |
| Bush_B01 | (1, 0, 6.5) | — | 影子模式的观察位/藏尸点 |
| 门洞 | X = −6 与 X = 8，Z −2~2 | — | 两个门都正对中央，进入即被至少一人看到 → 必须用影子模式 |

**互保校验**（摆完必须量一遍）：
- 两名守卫间距 = √(6² + 9²) ≈ **10.8m**，在各自虚线射程 12.5m 内 ✔
- 但**互相看不见对方**（各自锥体朝向斜对角，夹角 180°，互相在背后）→ 这是"互保"的关键：
  杀掉任何一个都会**被另一个看见尸体/消失**，所以必须**同一帧双杀**。
- 若想更硬核：把 `InvestigateLookSeconds` 提到 4.5s，让单杀后的调查期更长。

**解法设计**：进入 B 区前在门洞后用影子模式（`Time.timeScale = 0.35`）：
① 刃对 B01 下 **暗杀**（1.8m 内，需先走到掩体后）；
② 鸦对 B02 下 **飞刀**（10m 内 + 无遮挡，飞刀静音）；
③ `Enter` 同步执行 → 同一帧双死，无人看到过程。
单杀会被另一名守卫在 1 帧内看到尸体 → 触发 Alert → 影子模式强制退出。

### B→C 走廊

| 对象 | 位置 | 说明 |
|---|---|---|
| 走廊南北墙 | Z = ±2，X 8~10 | 净宽 4m |
| Prop_Lantern_03 | (10, 0, 2.2) | 门洞侧墙装饰 |

### C 区（内院）：红衣目标 + 巡逻护卫 + 撤离门

| 对象 | 位置 | 朝向 | 说明 |
|---|---|---|---|
| **Guard_C01_Target_Red** | (16, 0, 4) | yaw 225° | 红衣目标，挂 `LevelTargetMarker`，路点 `WP_C1(14,4)` ↔ `WP_C2(18,4)` |
| **Guard_C02_Patrol** | (16, 0, −4) | 初始 −X | 三点巡逻 `WP_C3(12,−4)` → `WP_C4(16,−6)` → `WP_C5(20,−4)` |
| **ExtractionZone** | (20, 0, 0) | — | 4×6m BoxCollider，`Is Trigger ✔`；地面放绿色光圈（`ExtractionHighlight` 自动生成） |
| Wall_C_East | X = 22 | — | 封口 |
| Bush_C01 | (13, 0, 6.5) | — | 观察/藏尸点，也是撤离前的最后掩护 |
| Prop_Crate_04/05 | (12.5, 0, 2) / (19, 0, −2) | — | 撤离路径两侧掩体 |

**解法设计**：
① 目标与护卫巡逻线相隔 8m，护卫的虚线锥（12.5m）会扫到目标位 → 先等护卫走到远端（`WP_C5`）；
② 刃暗杀红衣目标（静音）；或鸦在护卫远端时用飞刀点杀目标（需无遮挡）；
③ 目标死亡 → `ObjectiveUpdatedEvent` 阶段 2 → 撤离区亮绿环；
④ 双人跑向撤离区，**必须在护卫回头前离开**（约 6~8s 窗口）。

---

## 4. GuardPerceptionConfigSO 调参基准

**已落地**：新建 `Assets/_Project/Data/Courtyard_GuardPerception.asset`（保留 `DefaultGuardPerceptionConfig` 做对照），
10 名守卫的 `VisionSensor._config` 统一指向它。下表「建议」列即该资产当前的实际值。

| 字段 | 当前 | 建议 | 理由 |
|---|---|---|---|
| `_fieldAngle` | 70 | **65** | 70° 的侧后方太容易误扫到贴墙走位的玩家；65° 仍够覆盖门洞 |
| `_solidRange` | 7 | **6.5** | 实线区缩小 0.5m，让"擦着边过"成为可行操作 |
| `_dashedRange` | 14 | **12.5** | 全图缩 1.5m，走廊不再被两侧锥体同时罩死 |
| `_raySampleCount` | 36 | **32** | 65° 每 2° 一条，省 4 条射线/守卫 |
| `_awarenessGainPerSecond` | 60 | **50** | 60/s 意味着站立暴露 1.7s 必然 Alert，太急；50/s 给到 2s |
| `_awarenessDecayPerSecond` | 20 | **25** | 衰减快一点，玩家"闪一下"后能恢复潜行 |
| `_awarenessFarGainMultiplier` | 0.35 | **0.40** | 虚线边缘稍微敏感，避免玩家把远处锥体当摆设 |
| `_bushPointBlankRange` | 1.5 | **1.6** | 草丛判定放宽 0.1m，减少"蹲着却被贴脸发现"的挫败 |
| `_hearingPathLengthMultiplier` | 1.3 | **1.3** | 不动（防穿墙核心参数，禁止 < 1） |
| `_aimWindupSeconds` | 0.65 | **0.65** | 不动；2 血制下这 0.65s 就是玩家的反应窗口 |
| `_alertStandDownAwareness` | 25 | **25** | 不动 |
| `_investigateLookSeconds` | 3.5 | **3.5** | 不动；B 区单杀后想更硬核可提到 4.5 |
| `_investigateLookSweepDegrees` | 60 | **60** | 不动 |
| `_corpseAwareness` | 50 | **40** | 藏尸失败不至于一具尸体直接把全图拖进持久 Alert |

**覆盖能力自检表**（摆完用 Scene 视图的 `GuardPatrolSceneTool` 扇形逐项核对）：

| 检查 | 期望 |
|---|---|
| 出生点是否在任何锥体内 | **否**（否则开局就暴露） |
| A 区门洞是否被 A01 覆盖 | 是（强迫玩家先引诱） |
| B 区两个门洞是否有盲区 | 否（进 B 区必须用影子模式） |
| C 区撤离路径是否在 C02 巡逻锥内 | 阶段 2 时是（形成"抢时间"压力） |
| 每个草丛是否都有 ≥1 条安全接近路线 | 是 |

---

## 5. SkillConfigSO / HeroConfigSO / GuardConfigSO 调参基准

### SkillConfigSO

**已落地**：4 份 `Courtyard_Skill_*` 变体，原 `Skill_*` 保持不动；两个 `Courtyard_HeroConfig_*` 的 `_skills` 已改指向新变体。

| 资产 | 字段 | 当前 | 建议 | 理由 |
|---|---|---|---|---|
| `Skill_Blade_Assassinate` | `_castRange` | 1.8 | **1.8** | 手感阈值，别动 |
| | `_cooldownSeconds` | 4 | **6** | 一局要用 3 次（A、B、目标），6s 冷却逼玩家规划顺序 |
| | `_windupSeconds` | 0.25 | **0.25** | 保持"按下即杀"的干脆感 |
| `Skill_Blade_CarryCorpse` | `_carrySpeedMultiplier` | 0.55 | **0.60** | 拖尸距离约 8m，0.55（2.2m/s）太磨；0.6 提升到 2.4~2.7m/s |
| | `_castRange` | 1.5 | **1.5** | 不动 |
| `Skill_Crow_ThrowStone` | `_castRange` | 12 | **10** | 12m 会把守卫引得走太远，节奏松散；10m 刚好够从门洞勾人 |
| | `_noiseRadius` | 8 | **8** | 不动（8m 与虚线 12.5m 配合得当） |
| | `_cooldownSeconds` | 0.5 | **1.0** | 0.5s 可无脑连扔，1s 让"一次引诱成功"有价值 |
| `Skill_Crow_RangedKill` | `_castRange` | 10 | **9** | 与虚实线匹配，逼玩家靠近到掩体后 |
| | `_cooldownSeconds` | 12 | **10** | 一局会用 2 次（B 区、可选 C 区），10s 够轮转 |
| | `_windupSeconds` | 0.6 | **0.5** | 慢动作下 0.5s 已经很拖，再长会显得卡 |
| | `_requiresLineOfSight` | 1 | **1** | 必须保持 |

### HeroConfigSO（`HeroConfig_Blade` / `HeroConfig_Crow`）

| 字段 | 当前 | 建议 | 理由 |
|---|---|---|---|
| `_walkSpeed` | 4.0 | **4.5** | 全程 55~65m 主路径，4.0m/s 光跑路就 15s+ |
| `_crouchSpeed` | 2.4 | **2.6** | 蹲行占比约 30%，提到 65% 站立速度 |
| `_sprintSpeed` | 6.5 | **7.0** | 撤离冲刺更好看，也给"抢窗口"手感 |
| `_turnAngularSpeed` | 720 | 720 | 不动 |
| `_doubleClickWindow` | 0.3 | 0.3 | 不动 |
| `_sprintNoiseRadius` | 6 | 6 | 不动（冲刺噪音是刻意惩罚） |
| `_maxHealth` | 2 | 2 | 不动 |

### GuardConfigSO（`DefaultGuardConfig`）

| 字段 | 当前 | 建议 | 理由 |
|---|---|---|---|
| `_moveSpeed` | 1.7 | **1.8** | 巡逻/调查快一点，玩家才有"不能干等"的压迫感 |
| `_turnSpeedDegrees` | 240 | 240 | 不动 |
| `_arriveTolerance` | 0.15 | 0.15 | 不动 |

### 相机（`DefaultCameraConfig`）

| 字段 | 当前 | 建议 | 理由 |
|---|---|---|---|
| `_defaultDistance` | 18 | **16** | 16 距离 + 45° 俯角 ≈ 上方 11m、地平可见 12m，刚好一屏一区 |
| `_minDistance` / `_maxDistance` | 10 / 30 | 10 / 26 | 上限收到 26，避免拉远后细节看不清 |
| `_boundsMinXZ` / `_boundsMaxXZ` | ±25 | **世界内侧 (-28,-18)~(20,18)** | 4 区庭院外墙内侧就是这个范围；填世界外侧会看到墙外空白 |
| `_edgeInset` | — | **2** | 聚焦点再往里收 2m，贴边时画面不露出地图外 |
| `_focusSmoothTime` | — | **0.18** | 双击 1 / 2 把镜头拉回英雄的平滑时长 |
| `_panSpeed` | 18 | 18 | 不动 |

---

## 6. NavMesh 烘焙参数

`NavMeshSurface` 挂在 `Environment/Ground` 上（或 `Level_Courtyard` 根，取决于现有配置）：

| 参数 | 值 | 说明 |
|---|---|---|
| Agent Radius | **0.4** | 英雄胶囊半径 0.4；< 0.4 会贴着墙走，> 0.5 会让 3m 走廊烘不出来 |
| Agent Height | 1.8 | |
| Max Slope | 45° | 台阶不高于 0.4m 时可直接走，高于此必须设成 Obstacle |
| Step Height | **0.4** | |
| **Include Layers** | Ground + Obstacle | Bush **必须排除**（排除 = 不作为障碍，草丛处仍要可走） |
| Min Region Area | 2 | 低于此的碎块会被丢掉，避免"视觉上能过但点不进去" |

**烘焙后必做的 3 个动作**：
1. Scene 视图开 Navigation 面板 → 目视检查：**四个区与连接通道连成一片蓝色**，没有孤岛；
2. 手动点一下每个草丛中心、每个门洞、撤离区中心 —— 点不进去就是死角，先补几何再调参；
3. `HeroMotor` / `GuardController` 都需要 `agent.isOnNavMesh`；如果 Console 出 `不在 NavMesh 上`，说明对象被摆到了烘焙范围外或墙里。

### 防穿墙自检（视野与听觉两条）

| 项目 | 检查方法 |
|---|---|
| 视野穿墙 | 站到墙后、让守卫在墙对面朝你方向巡逻：警戒值应保持 0。若上涨，检查墙体是否在 Obstacle 层、是否开了 `MeshCollider` 以外的碰撞体 |
| 听觉穿墙 | 在 A 区投石，B 区守卫不应有反应（`HearingSensor` 的 1.3× 路径校验） |
| 飞刀视线 | 隔墙点飞刀应报 `LineBlocked` 而不是"没有反应"；若直接命中，检查墙厚是否 < 0.3m 被射线漏过 |
| 尸体穿墙 | 尸体靠在墙外侧，墙内守卫不应看见；若看见，`CorpseInteractable` 的 Layer 或 Trigger 体积要复核 |

---

## 7. 清理清单（Phase 2 / 白盒遗留）

### 7.1 运行时调试日志（**这是最主要的一项**）

`VisionSensor`、`HearingSensor`、`SkillTargetingController`、`ShadowModeManager`、`HeroSelectionManager`、`HeroStealthState`、`LevelFlowController`、`AlertState`、`GuardController` 里共有 **约 30 处 `Debug.Log`**（非 Warning），每次感知判定 / 每次技能操作都会往 Console 写一行。录屏时会：

- 每帧刷屏（`VisionSensor` 在状态切换时输出），淹没真正的报错；
- 编辑器下 Console 渲染是**真实开销**，低配机上影响帧率。

**已落地**：新增 `RTT.Core.GameLog.Verbose(...)`，带 `[Conditional("RTT_VERBOSE")]`——不定义该宏时**编译期直接消失**，
零运行时开销。已把 27 处高频 `Debug.Log` 换成它（`VisionSensor` / `HearingSensor` / `SkillTargetingController` /
`ShadowModeManager` / `LevelFlowController` / `GuardController` / `AlertState` / `HeroSelectionManager` /
`HeroStealthState` / `ThrowStoneCommand`）。排查时在 Player Settings 的 Scripting Define Symbols 加 `RTT_VERBOSE` 即可全部恢复。
`Debug.LogWarning` / `LogError` 一律保留。

### 7.2 脚本去向

| 脚本 | 结论 | 原因 |
|---|---|---|
| `Editor/CommandExecutorTestMenu.cs` | **保留** | 只存在于编辑器程序集，不进打包；是验证"指令被替换时 Cancel"的唯一入口 |
| `Editor/GuardPatrolSceneTool.cs` | **保留** | 本次任务正需要它画巡逻路线 + 视野扇形（Scene 视图免 Play 检查） |
| `Presentation/WhiteBoxVisuals.cs` | **待定** | 白盒时代的几何着色；若模型已挂上（Task 3 已做）则不再需要，但它也可能仍被 `Feedback` 里的对象引用 |
| `Presentation/GuardStatusPresenter.cs` | **降级，不删** | 头顶状态条 + 帧率友好的调试信息；建议只在 `#if UNITY_EDITOR` 或 Debug 开关下启用，录屏时关掉 |

### 7.3 场景内的临时对象

- `Guard_Static (1)`、`Obstacle (1..4)` 这类**带序号的重名对象**说明是复制出来的白盒件：改造时统一重命名为 `Wall_*` / `Prop_*`，否则层级会越改越乱。
- 每个守卫下的 `VisionCone` 子物体是 `VisionConeRenderer` 的渲染宿主，**不能删**。
- `Feedback` 下的 `SoundPulseFeedback` / `GuardStatusPresenter` / `HeroSelectionFeedback` / `MoveMarkerFeedback` 都要保留（对应音波圈、状态条、选中光环、移动标记）。

---

## 8. 时间预算（90–150s）

| 段落 | 内容 | 目标 | 上限 |
|---|---|---|---|
| ① 出生 → A 区观察位 | 沿南墙走位 9m | 5s | 8s |
| ② A 区引诱 + 绕后暗杀 | 投石 1 次 + 绕行 12m | 20s | 30s |
| ③ 藏尸 | 扛尸 8m 进草丛 | 8s | 12s |
| ④ A→B 走廊 | 7m，需等锥体扫过 | 6s | 10s |
| ⑤ B 区影子模式双杀 | 进模式 + 两条待命 + 同步 | 25s | 40s |
| ⑥ B→C 走廊 | 6m | 4s | 7s |
| ⑦ C 区等护卫走远 + 击杀目标 | 观察 8~12s + 暗杀 | 18s | 28s |
| ⑧ 双人撤离 | 12m + 进门判定 | 8s | 12s |
| **合计** | | **94s** | **147s** |

**节奏保险**：
- 若实测 < 90s：把 `Assassinate._cooldownSeconds` 提到 8s（迫使多等一轮），或把 B 区守卫间距拉到 11m（飞刀需要更靠前）。
- 若实测 > 150s：先看是不是 ②③ 超时（多半是投石距离 10m 引不到人，改回 11m），再看 C 区护卫巡逻周期是否太长（把 3 点巡逻缩成 2 点）。

---

## 9. 验收自查（逐项打勾）

- [ ] 跑过 `Tools > RTT > 关卡 > 1b. 关卡自检（静默输出 Console）`，错误和警告均为 0（层分配 / 组件齐套 / NavMesh 连通 / 关卡引用）
- [ ] NavMesh 四个区与连接通道连成一片，无孤岛、无碎块
- [ ] 出生点不在任何视野锥内；A/B/C/D 每个门洞点得进去
- [ ] 草丛未参与烘焙（`Include Layers` 未勾 Bush），且草丛中心点可以走进去
- [ ] 全部墙体/木箱/灯笼在 Obstacle 层，地面在 Ground 层，草丛在 Bush 层
- [ ] 10 名守卫都挂了 VisionSensor + HearingSensor + GuardController + CorpseInteractable
- [ ] 2 名英雄都挂了 HeroHealth（`Tools > RTT > 关卡 > 0.` 一键挂载）
- [ ] `LevelTargetMarker` 挂在红衣守卫上，`LevelFlowController` 两个引用已连
- [ ] `ExtractionZone` 在 Ignore Raycast 层，BoxCollider 勾了 Is Trigger，位置覆盖撤离门
- [ ] 隔墙投石，另一区守卫无反应（听觉防穿墙）
- [ ] 隔墙站位，守卫警戒值保持 0（视野防穿墙）
- [ ] 站着进草丛会被发现；蹲下后警戒值才停止上涨（隐身靠蹲伏，不靠草丛挡视线）
- [ ] 草丛内能看到自己人的青蓝剪影（X-Ray 遮挡掩码含 Bush）
- [ ] 跑通一遍：A 引诱藏尸 → B 绕过瞭望守卫 → C 影子双杀 → D 击杀目标 → 双人撤离 → 胜利面板
- [ ] 通关计时落在 90–150s

---

## 10. 已落地的资产与更换清单

`Assets/_Project/Data/` 下新增 9 份 `Courtyard_*` 变体，**原 `Default*` / `Skill_*` / `HeroConfig_*` 全部保持不动**，随时可回滚。

| 新资产 | 相对原资产的变化 |
|---|---|
| `Courtyard_GuardPerception` | 65° / 6.5 / 12.5 / 32 采样 / 增速 50 / 衰减 25 / 远距倍率 0.40 / 贴脸 1.6 / 尸体警戒 40 |
| `Courtyard_GuardConfig` | 巡逻移速 1.7 → 1.8 |
| `Courtyard_CameraConfig` | 默认距离 18 → 16，上限 30 → 26，边界改为世界内侧 (-28,-18)~(20,18)，`_edgeInset` 2，`_focusSmoothTime` 0.18 |
| `Courtyard_Skill_Blade_Assassinate` | 冷却 4 → 6 |
| `Courtyard_Skill_Blade_CarryCorpse` | 拖尸移速倍率 0.55 → 0.60 |
| `Courtyard_Skill_Crow_ThrowStone` | 射程 12 → 10，冷却 0.5 → 1.0 |
| `Courtyard_Skill_Crow_RangedKill` | 射程 10 → 9，冷却 12 → 10，前摇 0.6 → 0.5 |
| `Courtyard_HeroConfig_Blade` | 走 4.5 / 蹲 2.6 / 冲 7.0，`_skills` 指向两份 Courtyard 刃技能 |
| `Courtyard_HeroConfig_Crow` | 同上速度，`_skills` 指向两份 Courtyard 鸦技能 |

### 场景里要换的引用（共 6 处字段）

| 组件 | 字段 | 换成 |
|---|---|---|
| `VisionSensor`（10 名守卫） | `_config` | `Courtyard_GuardPerception` |
| `GuardController`（10 名守卫） | `_config` | `Courtyard_GuardConfig` |
| `RtsCameraController`（CameraRig） | `_config` | `Courtyard_CameraConfig` |
| `HeroUnit`（Hero_Blade） | `_config` | `Courtyard_HeroConfig_Blade` |
| `HeroUnit`（Hero_Crow） | `_config` | `Courtyard_HeroConfig_Crow` |

> 换错了不会报错，只会表现为"手感不对"——改完跑一遍 `Tools > RTT > 关卡 > 1. 关卡自检`，
> 它会报出"守卫用的感知配置与其他守卫不一致"，正好兜住这个失误。

### 回滚

把上面 6 处字段指回 `Default*` / `Skill_*` / `HeroConfig_*` 即可，无需删资产（`Courtyard_*` 留着当另一套档位，
以后做"困难模式"可以直接换）。

### 道具美术替换（已落地）

白盒立方体已换成 `Assets/_Project/Prefabs/` 下的模型预制体，位置沿用原 `BoxSpec` 坐标：

| 原白盒 | 换成 | 层 | 备注 |
|---|---|---|---|
| `Prop_Crate_*`（6 个） | `Chest.prefab`（chest.fbx，scale 2.5） | Obstacle(6) | 碰撞体按渲染包围盒补 `BoxCollider` ≈1.25×1.13×1.25m |
| `Prop_Barrel_*`（3 个） | `Barrel.prefab`（barrel.fbx，scale 2.5） | Obstacle(6) | 同上 ≈1.3×1.19×1.3m |
| `Prop_Lantern_*`（8 个） | `Pillar.prefab`（template-detail.fbx，scale 1） | Obstacle(6) | **暖光点光源随灯柱一起删除**；柱高 4.23m、footprint 1.79m，比原灯笼宽很多 |
| `Bush_*`（4 个） | `Bush.prefab`（grass-large.fbx，scale 7/10/7） | Bush(7) | 自带 BoxCollider；不进 NavMesh、不挡视线（只挡镜头做剪影） |

- 名字按"位置后缀"统一：`Chest_2A` / `Barrel_4A` / `Pillar_3B` / `Bush_2A`。
  `Pillar_1B` 是手工替换的那根（原来被预制体自带名字显示成 `Pillar_1A`，重名才改名）。
- `Prop_Rockery_2A` / `Prop_Pillar_3A` 是规格表里的**白盒假石与方柱**，不属于这四类，保持立方体。
- 替换后必须**重烘 NavMesh**（新障碍物有碰撞体），并跑一次 `关卡/1. 关卡自检`。
- ⚠️ `Tools/RTT/关卡/2. 一键生成` / `3. 重建` 仍然是白盒版本，重跑会把道具打回立方体、墙体打回方盒。
  重跑后按顺序补两刀：`4. 重拼墙体` → 按本节表格重新拖道具预制体（或等建造器改成直接生成预制体）。

### 墙体美术（template 套件，已落地）

墙体全部换成 `Art/3d/Scene/template-wall*.fbx` 的模组件，**每段墙的 BoxCollider 原样保留**（NavMesh / 视线 / 自检的真值），
只替换子物体。一键重拼：`Tools/RTT/关卡/4. 重拼墙体（template 套件）`（`CourtyardWallDresser`）。

| 用途 | 部件 | 处理 |
|---|---|---|
| 主体 | `template-wall`（4×4.15×2m） | 按段长等比拉长；厚度压到 0.6、高度压到 3.0，与碰撞盒一致 |
| 壁柱 | `template-wall-detail-a` | 内部隔墙每 3 个模组换一个，带中置壁柱 |
| 短墙 / 补齐 | `template-wall-half`（2×4.15×1.8m） | 段长 < 3.2m 时用它当基准 |
| 外墙 | `template-wall-top`（4×4.5×0.62m） | 只给 4 面 `Wall_Outer_*`，原生厚度就≈0.6、几乎不压扁 |
| 墙端柱 | `template-wall-corner`（1×4.05×1m） | 墙端顶不到别的墙时放一根，压成 1.0×3.0×0.6，**往墙里收半个**，不往门洞里伸 |
| — | `template-wall-stairs` | 未使用：4.5m 高的三角斜撑，院内没有合适落点（要用可以放外墙外侧当扶壁） |

要点：
- 模型枢轴在**底面**，放置高度必须用碰撞盒的 `center.y - size.y/2`，直接用碰撞盒中心会让整排墙浮空 1.5m。
- 模组只做视觉：模型自带碰撞体一律删掉，整棵子树归 `Obstacle(6)`（挡视线 + X-Ray 遮挡）。
- 高度不按原模型的 4.15/4.5m 而是压到 **3.0m**：45° 镜头下墙高每多 1m 就多遮住身后 1m 地面，4.15m 会把 3.4m 宽的走廊整条遮死。
- 当前产出：28 段 → 86 个模组 + 56 根转角柱（转角柱数量随墙体连接关系变化，门洞两侧才会出现）。

### 地面美术（template-floor 套件，已落地）

外墙内侧净空 48×36m（X −28~20，Z −18~18）正好是 **12 列 × 9 行** 的 4m 模组，
全部换 `Art/3d/Scene/template-floor*.fbx`，挂在 `Environment/Floor`（父级 Y = +0.02，避免与 `Ground` 白盒面 Z-fighting）：

| 用途 | 部件 | 数量 | 说明 |
|---|---|---|---|
| 基底 | `template-floor`（4×4 平面，Y=0） | 68 | 铺满其余格位 |
| 石板簇 | `template-floor-detail` / `template-floor-detail-a`（4×4，凸起 0.1m） | 19 / 21 | 4 区中心各一块 2×2 广场、两条南北走廊 + 两条东西门洞走廊、每区 4 块散点；按 (列+行) 奇偶交替两种变体，并按格位做 90° 旋转 |

**为什么不动 NavMesh**：
- 模组整棵子树放 **Default(0) 层**、**无任何 Collider**，不挂 `Ground` 下面（`Ground` 有非均匀缩放 5.4×1×4.2，挂子物体会被拉扁）。
- `NavMeshSurface`（在 `Ground` 上）`layerMask = Ground|Obstacle(72)` + `useGeometry = RenderMeshes`，Default 层不进烘焙；即使以后重烘也是零影响。
- `Ground` 本身的 MeshRenderer / MeshCollider / NavMeshSurface / 层(3) / Transform 全部原样保留（`GroundClickMask` 点地、技能射线命中 `Ground` 平面不变）。
- `Ground` 的 MeshRenderer 材质从 `WhiteBox` 换成 `Materials/FloorBackdrop.mat`（URP Lit，底色取基底贴图均值 `#BC7553`），只是让墙外那圈曝光的地面不露白边，与烘焙无关。
- ⚠️ `Tools/RTT/关卡/2. 一键生成` / `3. 重建` 会清空 `Environment` 子物体，重跑后 `Floor` 会被删掉，需要手动补回（或后续把地面拼装做成独立菜单）。


