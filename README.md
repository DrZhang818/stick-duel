# Stick Duel

Stick Duel 是一款正在开发的 2D 主动布娃娃（Active Ragdoll）火柴人对战游戏。玩家用双轮盘独立控制走位和武器，在物理碰撞中把握出手时机。游戏面向 Android 横屏，计划支持两台设备通过同一 Wi-Fi 或手机热点进行局域网 1v1，无需云端服务器。

## 当前状态

[Battle](Assets/_Game/Scenes/Battle.unity) 支持单人练习和同机双人对战。选好地图和两人的武器即可开局，回合自动重开并累计比分。三张地图、三种武器技能及动态镜头的实测见 [M2 进度](docs/m2_progress.md)。局域网对战与 Android 真机打磨分别安排在 M3 和 M4。

![Battle 选装界面](docs/previews/loadout.png)

## v0.1 玩法

- **双轮盘操控**　横屏左右各放一个同尺寸、同样式的轮盘。左轮盘横向控制移动，上划蓄力跳跃，下划蓄力防御；右轮盘拖动控制持械手方向，双击释放武器技能。
- **对战与练习**　局域网 1v1 和单机练习采用无限回合。胜者每回合加 1 分，比分累计，回合结算后自动开始下一回合。联机由 Host 权威演算，支持 UDP 自动发现房间和手动输入 IP 加入。
- **首发武器与地图**　光剑、重锤、能量弓，以及三张由 JSON 驱动的地图（断崖神殿、熔岩吊桥、弹跳工坊）。

## 技术栈与开发环境

- 本工程锁定 Unity 6.3 LTS `6000.3.30f1`，使用 2D URP 与 C#。
- macOS 或 Windows Unity Editor 用于调试。联机计划接入 Mirror，使用 KCP 传输和 UDP 房间发现。
- Android 打包阶段使用 Android Build Support，目标为横屏、IL2CPP 和 ARM64。

克隆仓库

```sh
git clone https://github.com/DrZhang818/stick-duel.git
cd stick-duel
```

在 Unity Hub 添加仓库根目录，打开 [Battle.unity](Assets/_Game/Scenes/Battle.unity) 并进入 Play Mode。选择竞技场、双方武器与模式，点击「开始对战」。`R` 重开当前回合，`Esc` 返回选装，新对战从 0 分开始。同机双人用键鼠，单人练习的对手为站桩目标。

[M1PhysicsLab.unity](Assets/_Game/Scenes/M1PhysicsLab.unity) 保留为固定平地调试场。该场景中 `Tab` 切换站桩与双控，双击仅显示技能请求。下文的 `Reset` 按钮仅在调试场显示，Battle 中对应的是「重开回合」。

### 双轮盘与键鼠

横屏时两个轮盘位于安全区下方，分别跟踪触点。手机端点底部的 `Reset` 重置。

- **左轮盘**　横推移动，向上或向下推到青色弧线对应的区域并保持，分别蓄力跳跃或防御。判定区为正上、正下各 ±50°，推杆距离至少为半径的 75%。从中心直推立即蓄力，从其他方向转入需连续停留 0.3 秒。金色进度环蓄满后自动执行一次，提前松手或滑出会取消。
- **右轮盘**　拖动瞄准，松手保留方向。在轮盘内同一位置快速轻点两次即可请求技能，边缘也有效。金色标记短暂显示请求时手臂的实际朝向。

Editor 中可用鼠标左键在任一轮盘模拟触摸。要同时操作两侧，可用键盘控制左侧、鼠标拖动右侧。

| 玩家 | 移动 | 蓄力跳跃 / 防御 | 持械方向 | 技能请求 |
| --- | --- | --- | --- | --- |
| P1 | `A` / `D` | 按住并松开 `W` / `S` | 在右轮盘内拖动 | 双击右轮盘内同一位置 |
| P2（双控） | `←` / `→` | 按住并松开 `↑` / `↓` | `IJKL` | 双击 `U` |

### 自动化测试

[Stick Duel CI](https://github.com/DrZhang818/stick-duel/actions/workflows/ci.yml) 在推送到 `main`、提交 PR 或手动触发时检查 Unity 资源与 GUID、解析 JSON 和程序集定义，用 .NET 10 运行与 Unity 共用的手势测试。可在仓库根目录复现。

```sh
python3 .github/ci/check_assets.py
dotnet test .github/ci/Input.Tests.csproj --configuration Release
```

场景、物理和完整输入接线由本地 Unity Editor 验证。在 Unity 的 **Window → General → Test Runner** 选择 **PlayMode**，运行 `StickDuel.M1.PlayModeTests`。其中包含 M1 回归和 Battle 场景测试。

## 目录结构

```text
stick-duel/
├── AGENTS.md                      # 项目工程约定
├── LICENSE
├── README.md
├── docs/
│   ├── design_blueprint_v1.md      # v0.1 设计蓝图
│   ├── m1_core_feel_plan.md        # M1 计划与 Editor 验收条件
│   ├── m1_progress.md              # M1 实测记录
│   ├── m2_arenas_and_weapons_plan.md
│   ├── m2_progress.md
│   └── development_modules.md     # 模块架构、职责与双人分工
├── Packages/                      # Unity 依赖与版本锁定
├── ProjectSettings/               # Editor、URP 与 Physics2D 配置
└── Assets/
    ├── Plugins/
    │   └── Android/               # Android 插件与权限
    └── _Game/
        ├── Scenes/                # 场景
        ├── Scripts/
        │   ├── Core/              # 场景编排、控制模式与重置
        │   ├── Input/             # 触屏双轮盘、键鼠与统一输入协议
        │   ├── Ragdoll/           # 骨架、地面支撑、步态与关节驱动
        │   ├── Combat/            # 武器接触、灼烧、命中与生命值
        │   ├── Map/               # 地图数据、机关与地形生成
        │   ├── Network/           # M3 局域网发现与权威同步
        │   ├── UI/                # 选装界面、跟随镜头、HUD 与视听反馈
        │   └── Editor/            # Unity Editor 配置和校验工具
        ├── ScriptableObjects/
        │   └── Weapons/           # 武器配置
        ├── Prefabs/
        │   ├── Characters/
        │   ├── Weapons/
        │   └── MapElements/
        └── Resources/
            └── Maps/              # JSON 地图数据
```

## 配置数据

| 内容 | 修改位置 |
| --- | --- |
| 三把武器的伤害、质量、挥速与技能参数 | [`Assets/_Game/ScriptableObjects/Weapons/`](Assets/_Game/ScriptableObjects/Weapons) |
| 三张地图的出生点、淘汰线、平台与机关参数 | [`Assets/_Game/Resources/Maps/`](Assets/_Game/Resources/Maps) |

武器配置由 `WeaponConfig` 提供给战斗层。地图可通过 `MapData.TryLoad` 按 ID 读取和校验，由 `MapLoader` 在每轮重新生成地形和机关。地图解析依赖 Unity 内置的 `com.unity.modules.jsonserialize` 模块。

## 画面与音频

Battle 的背景、标志和武器图标位于 `Assets/_Game/Scenery/`。战斗效果由 `CombatFeedback` 驱动，`DuelAudio` 合成短音效。界面使用 [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc) 裁剪出的 Duel UI 字体，见 [SIL OFL 1.1](docs/duel_ui_font_license.txt)。增加中文文案时需同步补齐字形。

## 开发路线

| 里程碑 | 目标 |
| --- | --- |
| M1 · 核心手感原型 | 11 刚体角色（含双膝和武器）、双轮盘操控、蓄力跳跃和防御、光剑命中及基础反馈，在 Editor 中验证。 |
| M2 · 地图与武器 | 用现有 JSON 配置生成三张地图，实现三把武器的主动技能和动态双人镜头。 |
| M3 · 局域网对战 | 接入 Mirror，支持 UDP 扫房和 IP 直连，以 30 Hz 同步精简骨架快照，验证连续回合与累计比分。 |
| M4 · Android 打包与打磨 | 导出 ARM64 IL2CPP APK，调优触控、声音和特效，在两台 Android 设备上以热点联机验证 60 FPS 目标。 |

## 项目文档

- [v0.1 设计蓝图](docs/design_blueprint_v1.md)
- [M1 核心手感原型计划](docs/m1_core_feel_plan.md)
- [M1 进度与实测](docs/m1_progress.md)
- [M2 地图、武器与本地对战计划](docs/m2_arenas_and_weapons_plan.md)
- [M2 进度与实测](docs/m2_progress.md)
- [模块架构、功能清单与双人分工](docs/development_modules.md)
- [项目工程约定](AGENTS.md)

## 许可证

项目代码采用 MIT 许可证。[LICENSE](LICENSE)
