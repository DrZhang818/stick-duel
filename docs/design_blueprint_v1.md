# 《Ragdoll Duel》初版产品设计规格与技术蓝图（v0.1 MVP）

> [!NOTE]
> 本文档为独立开发初版设计蓝图，目标是先以最小成本跑通**“安卓局域网双人物理火柴人对战”**完整闭环，再按模块化方式持续扩展武器、地图与玩法。

---

## 1. 产品定位与 MVP 范围

### 1.1 基本信息
- **项目代号（建议仓库名）**：`ragdoll-duel`（可按喜好调整）
- **核心玩法**：2D 主动布娃娃（Active Ragdoll）物理武器对战 + 地形机关击杀
- **目标平台**：Android（主力运行端，横屏） + macOS/Windows Unity Editor（本地双开联机调试）
- **联机方式**：局域网（同 Wi-Fi / 手机个人热点），Host-Client 架构，**零云端服务器成本**
- **开发引擎**：Unity 2022.3 LTS 或 Unity 6（`2D URP` 模板） + **Mirror** 联机框架

### 1.2 v0.1 MVP 范围边界（严控首版工作量）

| 维度 | v0.1 必须完成（In Scope） | 后续版本迭代（Out of Scope） |
| :--- | :--- | :--- |
| **对战模式** | 局域网 1v1 无限回合积分对战、单机练习（玩家 vs 简易人机/木桩） | 2v2 混战、无尽生存波次、公网匹配排位 |
| **角色系统** | 物理主动布娃娃火柴人、2 种配色区分（红/蓝） | 换装商城、自定义皮肤与拖尾 |
| **武器数量** | **3 把**（覆盖近战、重击飞、远程弹道 3 类底层机制） | 20+ 武器图鉴、抓钩/传送门等复杂特种武器 |
| **地图数量** | **3 张**（覆盖静态深渊、物理吊桥/岩浆、弹跳/移动平台） | 玩家内置可视化地图编辑器、随机事件地图 |
| **局域网连接** | UDP 自动扫房 + 手动输入 IP 加入 + 选图/选武器准备 | 账号系统、好友列表、云存档、广告商业化 |

---

## 2. 核心玩法与数值规格

### 2.1 操控方案设计
Android 横屏的左右下方各放一个轮盘，尺寸与样式一致，两只拇指可以同时操作。

| 轮盘 | 手势 | 行为 |
| --- | --- | --- |
| 左 | 横向拖动 | 控制水平移动速度。 |
| 左 | 上划后按住 | 蓄力跳跃，松手时起跳，蓄力影响跳跃力度。 |
| 左 | 下划后按住 | 蓄力防御，松手时进入短暂防御，蓄力影响防御窗口。 |
| 右 | 拖动 | 控制持械手的目标方向，武器受关节和惯性约束。 |
| 右 | 快速双击 | 触发武器主动技能。双击时沿用最近一次手臂目标方向，定向技能以出招当时的物理朝向为准。 |

两个轮盘分别追踪各自的触点。技能的冷却和方向由核心玩法层处理，右轮盘可显示冷却进度。键鼠映射和手势在 Editor 中的验收方法见 [M1 核心手感原型计划](m1_core_feel_plan.md)。

### 2.2 火柴人物理骨架与战斗规则

1. **精简 2D 主动布娃娃骨架（9 刚体）**
   - 组成：`Head`（头）、`Torso`（躯干）、`UpperArm_L/R`、`LowerArm_L/R`、`Leg_L/R`、`Weapon`（武器独立刚体挂载于主手）。
   - 关节：全部使用 `HingeJoint2D` + 角度限位（Angle Limits），防止肢体反折鬼畜。
   - 主动平衡：角色在固定物理步执行限力移动、步态平衡及持械瞄准。支撑相和摆动相采用不同的脚底摩擦，髋部托举依据脚下地面高度生效。未防御的重击将驱动力与关节扭矩上限降到常态的 `20%`，持续 `0.3 s`。
2. **伤害判定与防鬼畜规则**
   - **冲击速度阈值**：新接触点相对速度达到 `2.5 m/s` 才能触发冲击伤害。持续接触伤害由武器显式启用，按连续接触间隔结算。
   - **部位伤害倍率**：头部 `1.5x`、躯干 `1.0x`、四肢 `0.7x`。
   - **伤害计算公式**：
     $$\text{Damage} = \text{BaseDamage} \times \text{PartMultiplier} \times \text{Clamp}\left(\frac{v_{\text{rel}}}{v_{\text{ref}}}, 0.4, 1.5\right)$$
   - **同源冷却**：同一受击方对每把武器分别记录最近一次成功伤害。冲击使用 `0.18 s` 冷却，持续接触使用该武器的持续间隔。分离清除持续接触的累积时长。
   - **蓄力防御**：左轮盘下划蓄力，松手开启防御窗口。进入窗口的有效身体命中按配置降低伤害和击退，仍触发受击反馈与同源冷却。
   - **击退与拼刀**：命中身体施加沿挥舞方向的冲量（Impulse）；双方武器碰撞体相撞触发**拼刀**（双向反冲 + 火花粒子 + 金属音效，不扣血）。
   - **淘汰条件**：生命值（默认 `100 HP`）归零，或核心躯干触碰致命环境（深渊边界 / 岩浆）。死亡瞬间关闭全部肌肉平衡，切换为纯软布娃娃。

### 2.3 v0.1 首发武器规格（ScriptableObject 配置）

| 武器名称 | 类型 | 质量 / 挥速 | 基础伤害 | 击退系数 | 主动技能与冷却 | 验证的技术点 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **光剑（Light Blade）** | 均衡近战 | 轻 / 快 | 18 | 中 | **冲刺斩**（沿朝向短距突进，CD `5s`） | 基础近战挥舞、拖尾特效、突进冲量 |
| **重锤（War Hammer）** | 重型击飞 | 重 / 慢 | 26 | 极强 | **震地冲击**（大范围击飞冲击波，CD `6s`） | 重武器配重平衡、范围 AOE 击退 |
| **能量弓（Energy Bow）** | 远程弹道 | 轻 / 中 | 15（箭） | 弱 | **蓄力连射**（发射受重力影响的箭矢，CD `1.5s`） | 投射物生成、网络同步与销毁 |

首批 `.asset` 保存在 [`Assets/_Game/ScriptableObjects/Weapons/`](../Assets/_Game/ScriptableObjects/Weapons)。`WeaponConfig` 使用稳定武器 ID，配置质量（kg）、持械目标角速度（°/s）、基础伤害、参考命中速度（m/s）、击退冲量（N·s）和按技能类型读取的参数。质量、挥速、击退及技能细节使用可在 Inspector 调整的初值。 光剑启用持续接触灼烧，基础伤害 `6 HP`、间隔 `0.22 s`、击退冲量 `0.45 N·s`。灼烧应用部位与防御系数，并与冲击区分反馈。

### 2.4 v0.1 首发地图规格（数据驱动 JSON）

| 地图名称 | 核心布局 | 包含机关 | 验证的技术点 |
| :--- | :--- | :--- | :--- |
| **断崖神殿** | 中央平直主台 + 两侧小跳台 + 底部深渊 | 静态平台、斜坡、深渊秒杀线 | 基础地形碰撞、双人动态缩放相机 |
| **熔岩吊桥** | 左右两座高台 + 中间铁链悬索桥 | `HingeJoint2D` 物理吊桥、定时缓慢上涨的岩浆 | 动态物理机关、全局环境杀进度同步 |
| **弹跳工坊** | 上下双层浮台 + 两侧弹跳垫 | 弹性蹦床（施加固定向上冲量）、往返移动平台 | 运动学刚体平台（Kinematic）、弹射交互 |

---

## 3. 系统架构与核心模块设计

### 3.1 总体分层架构

项目按物理工程配置、输入、角色、战斗、对局编排、地图、表现和联机划分职责。输入通过统一协议进入角色，角色和战斗在固定物理步工作。场景编排接入输入与重置，表现读取玩法状态及公开事件。M3 的 Host 权威与同步流程见 §4。各模块的状态、接口、子功能与阶段分工见 [模块架构与双人分工](development_modules.md)。

### 3.2 Unity 2D 物理碰撞分层矩阵（Layer Collision Matrix）

为了避免自伤和骨架卡死，项目初始化时必须严格配置以下 7 个 Physics 2D Layer：

| Layer | Terrain | Hazard | P1_Body | P1_Weapon | P2_Body | P2_Weapon | Projectile |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Terrain（墙体/平台）** | - | - | 碰 | 碰 | 碰 | 碰 | 碰 |
| **Hazard（岩浆/深渊）** | - | - | 触发 | - | 触发 | - | - |
| **P1_Body（玩家1骨架）** | 碰 | 触发 | **不碰** | **不碰** | 碰 | 碰 | 碰（敌方） |
| **P1_Weapon（玩家1武器）** | 碰 | - | **不碰** | **不碰** | 碰 | 碰（拼刀） | 碰 |
| **P2_Body（玩家2骨架）** | 碰 | 触发 | 碰 | 碰 | **不碰** | **不碰** | 碰（敌方） |
| **P2_Weapon（玩家2武器）** | 碰 | - | 碰 | 碰（拼刀） | **不碰** | **不碰** | 碰 |
| **Projectile（箭矢等）** | 碰 | - | 碰（敌方） | 碰 | 碰（敌方） | 碰 | - |

### 3.3 对局状态机（MatchManager）

每次开战双方从 `0` 分开始。同一场对战持续开新回合，由 Host 在回合结束时给唯一胜者加 `1` 分。同一物理步内双方都被淘汰时判平局，比分保持原值。回合重置角色、武器与机关状态，保留累计比分。玩家退出、断线或房主结束时终止这场对战。

```mermaid
stateDiagram-v2
    [*] --> MainMenu
    MainMenu --> Lobby : 进入局域网大厅
    MainMenu --> LoadingMap : 进入单机练习
    Lobby --> LoadingMap : 双方准备就绪并选定地图
    LoadingMap --> Countdown : 地图与角色生成完毕
    Countdown --> Fighting : 3-2-1 倒计时结束
    Fighting --> RoundEnd : 出现淘汰，结算本回合
    RoundEnd --> LoadingMap : 显示累计比分，自动开始下一回合
    Fighting --> Lobby : 退出联机、断线或房主结束
    RoundEnd --> Lobby : 退出联机、断线或房主结束
    Fighting --> MainMenu : 退出单机练习
    RoundEnd --> MainMenu : 退出单机练习
```

### 3.4 地图数据 JSON 规范（`MapData`）

三张地图配置位于 [`Assets/_Game/Resources/Maps/`](../Assets/_Game/Resources/Maps)。文件名与 `mapId` 相同。`MapData.TryLoad` 按 ID 读取并校验配置，`MapLoader` 负责用配置生成地形和机关。Host 与 Client 按同一份地图 ID 各自构建静态地形，动态机关由 Host 同步。

地图顶层包含 `mapId`、`displayName`、`gravityScale`、`killY`、`cameraBounds`、`spawnPoints` 和 `elements`。出生点用 `playerIndex` 区分玩家 0 和 1，位置在相机边界内且高于淘汰线。坐标和尺寸使用 Unity 世界单位，`rot` 使用度。

| `elements[].type` | 字段与含义 |
| --- | --- |
| `StaticPlatform` | 中心 `x/y`、宽高 `w/h`、旋转 `rot`。 |
| `MovingPlatform` | 静态平台字段，另加终点 `endX/endY` 和往返速度 `speed`。 |
| `BouncePad` | 静态平台字段，另加向上冲量 `launchImpulse`。 |
| `RopeBridge` | 水平锚点 `startX/endX`、桥面中心高度 `y`、桥段厚度 `h`、桥段数 `segments`。 |
| `RisingLava` | 覆盖相机横向范围，顶面由 `startY` 上升到 `maxY`，`riseSpeed` 为每秒位移，`delay` 为开始延迟秒数。 |

---

## 4. 安卓局域网联机通信规格（Mirror Host-Client）

### 4.1 职责划分与同步策略
- **权威端（Host 手机）**：以固定物理步长 `50Hz`（`FixedDeltaTime = 0.02s`）运行所有物理、攻击判定、血量与机关逻辑。
- **表现端（Client 手机）**：本地关闭物理伤害判定与布娃娃自主演算（将同步骨架设为受控/插值驱动），只上传操作输入并平滑渲染 Host 发来的状态。

```mermaid
sequenceDiagram
    participant C as Client (加入方手机)
    participant H as Host (房主手机 / 权威物理)

    Note over C,H: 1. 房间发现阶段 (UDP 47777)
    H-->>C: 局域网广播房间名、IP 与端口(7777)
    C->>H: 发起 KCP 连接 (自动发现或手动输入 IP)
    H-->>C: 连接成功，同步大厅选图/武器状态

    Note over C,H: 2. 对战同步阶段 (30Hz 同步)
    loop 每帧 / 固定间隔
        C->>H: 双轮盘方向与跳跃、防御、技能请求
        H->>H: 合并双方输入 -> 50Hz Physics2D 演算 -> 碰撞与扣血判定
        H-->>C: State Snapshot: 双方骨架坐标/角度 + 武器状态 + 动态机关
    end

    Note over C,H: 3. 瞬时事件触发
    H-->>C: ClientRpc: OnHit(pos, dmg, isHeadshot) -> 播放顿帧/火花/音效
    H-->>C: ClientRpc: OnRoundEnd(winnerId, p1Score, p2Score) -> 显示回合结果及累计比分
```

### 4.2 带宽与流畅度优化要点
- **极简输入包**：目标为每包约 `12–16 Bytes`，包含量化后的双轮盘方向和手势边沿。Host 按物理步计算蓄力时长与动作结果。
- **骨架精简同步**：只同步躯干坐标 `(x, y)` + 各关节局部旋转角（压缩为 `short` 定点角度），单人单帧快照控制在 `40 Bytes` 以内，30Hz 下总带宽不到 `3 KB/s`，局域网零压力。
- **安卓网络防坑**：
  - 权限配置：`INTERNET`、`ACCESS_WIFI_STATE`、`ACCESS_NETWORK_STATE`、`CHANGE_WIFI_MULTICAST_STATE`。
  - 必留**手动输入 IP** 入口（防部分安卓 ROM 拦截 UDP 广播或学校 Wi-Fi 隔离；热点直连时 IP 通常固定为 `192.168.43.1` 或 `192.168.137.1`）。
  - 断线检测：超时 `5s` 无心跳自动终止对局并提示退回大厅。

---

## 5. UI 页面流转规划

```mermaid
flowchart LR
    A["主界面 (MainMenu)"] --> B["局域网大厅 (创建/扫房/输IP)"]
    A --> E["单机练习选装"]
    B --> C["战前准备房 (选地图 / 选武器 / 准备)"]
    C --> D["对战界面 (HUD: 血条、比分、Ping、双轮盘)"]
    E --> D
    D --> F["回合结算 (本回合结果 / 累计比分)"]
    F --> D
    F --> B
```

---

## 6. 工程目录规范与开发里程碑

### 6.1 推荐工程结构
```text
Assets/_Game/
├── Scenes/
│   ├── MainMenu.unity
│   ├── Lobby.unity
│   └── Battle.unity
├── Scripts/
│   ├── Core/        # MatchManager, GameConstants, PoolManager
│   ├── Input/       # IPlayerInput, MobileJoystickInput, KeyboardInput
│   ├── Ragdoll/     # RagdollController, MuscleBalance, LimbCollision
│   ├── Combat/      # WeaponBase, MeleeWeapon, BowWeapon, HealthComponent
│   ├── Map/         # MapData, MapLoader, MovingPlatform, BouncePad, RisingLava
│   ├── Network/     # DuelNetworkManager, LanDiscovery, NetworkPlayerSync
        │   └── UI/          # LobbyUI, BattleHUD, VirtualJoystick, ResultModal
├── ScriptableObjects/
│   └── Weapons/     # LightBlade.asset, WarHammer.asset, EnergyBow.asset
├── Prefabs/
│   ├── Characters/
│   ├── Weapons/
│   └── MapElements/
└── Resources/
    └── Maps/        # classic_cliff.json, lava_bridge.json, bounce_arena.json
```

### 6.2 分阶段实施路线与验收标准

| 阶段 | 核心目标 | 验收标准（Definition of Done） |
| :--- | :--- | :--- |
| **M1：核心手感原型** | 主动布娃娃、双轮盘、蓄力跳跃与防御、木桩与本地双控、光剑攻击判定 | 角色能稳定站立行走，走位与挥武器可同时控制，蓄力有效且反馈明确，速度门槛与同源冷却生效 |
| **M2：地图与武器扩充** | 实现 `MapLoader`、三把武器的行为和技能、动态相机，消费首批地图与武器配置 | 切换 JSON 即可生成 3 张不同地图，吊桥、岩浆、蹦床生效，三把武器技能正常 |
| **M3：Mirror 局域网联机** | 接入 Mirror、UDP 扫房和 IP 直连，实现 Host-Client 状态同步及无限回合 | Mac 本地双开（Editor + 打包端）连续打多轮，回合自动重开，双方看到一致的累计比分，房主可结束对战 |
| **M4：安卓打包与真机打磨** | 导出 Android APK（IL2CPP + ARM64）+ 触屏摇杆适配 + 音效粒子 | 两台安卓手机通过个人热点成功发现房间并流畅联机，60 FPS 稳定运行 |
