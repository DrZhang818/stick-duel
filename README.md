# Stick Duel

Stick Duel 是一款正在开发的 2D 主动布娃娃（Active Ragdoll）火柴人对战游戏。玩家用双轮盘独立控制走位和武器，在物理碰撞中把握出手时机。游戏面向 Android 横屏，计划支持两台设备通过同一 Wi-Fi 或手机热点进行局域网 1v1，无需云端服务器。

## 当前状态

仓库已有目录骨架、Git 和编辑器配置、工程约定、v0.1 设计蓝图、M1 实施计划和双人开发分工。**当前处于 M1 实施前，Unity 工程尚未初始化。** 游戏场景、角色与战斗、地图、联机和 Android 安装包均在路线图中。

## v0.1 玩法

- **双轮盘操控**　横屏左右各放一个同尺寸、同样式的轮盘。左轮盘横向控制移动，上划蓄力跳跃，下划蓄力防御；右轮盘拖动控制持械手方向，双击释放武器技能。
- **对战与练习**　局域网 1v1（三局两胜）和单机练习。联机采用 Host 权威物理，支持 UDP 自动发现房间和手动输入 IP 加入。
- **首发武器与地图**　规划光剑、重锤、能量弓，以及三张由 JSON 驱动的地图（断崖神殿、熔岩吊桥、弹跳工坊）。

## 技术栈与开发环境

- Unity 2022.3 LTS 或 Unity 6，使用 2D URP 模板与 C#。
- macOS 或 Windows Unity Editor 用于调试。联机计划接入 Mirror，使用 KCP 传输和 UDP 房间发现。
- Android 打包阶段使用 Android Build Support，目标为横屏、IL2CPP 和 ARM64。

克隆仓库

```sh
git clone https://github.com/DrZhang818/stick-duel.git
cd stick-duel
```

## 目录结构

```text
stick-duel/
├── AGENTS.md                      # 项目工程约定
├── LICENSE
├── README.md
├── docs/
│   ├── design_blueprint_v1.md      # v0.1 设计蓝图
│   ├── m1_core_feel_plan.md        # M1 计划与 Editor 验收条件
│   └── development_modules.md     # 双人开发分工
└── Assets/
    ├── Plugins/
    │   └── Android/               # Android 插件与权限
    └── _Game/
        ├── Scenes/                # 场景
        ├── Scripts/
        │   ├── Core/              # 对局流程、通用配置
        │   ├── Input/             # 双轮盘、键鼠与统一输入接口
        │   ├── Ragdoll/           # 角色骨架、主动平衡、肢体碰撞
        │   ├── Combat/            # 武器、伤害、生命值与命中规则
        │   ├── Map/               # 地图加载、平台与机关
        │   ├── Network/           # 局域网发现、输入与状态同步
        │   ├── UI/                # 轮盘、大厅、HUD 与结算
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

## 原型素材

首批素材用于本地 M1 试玩，从本地压缩包取用。下表记录本地工作区中的素材路径。克隆公开仓库后可用几何图形和本地音效占位。素材的场景引用和 Editor 导入验证随工程初始化进行。

| 用途 | 文件 |
| --- | --- |
| 测试光剑外观 | `Assets/_Game/Art/Weapons/PrototypeLightBlade.png` |
| 挥砍、命中、拼刀、防御 | `Assets/_Game/Audio/Combat/` 下的 `BladeSwing.wav`、`BladeHit.wav`、`BladeClash.wav` 和 `GuardActivate.wav` |

## 开发路线

| 里程碑 | 目标 |
| --- | --- |
| M1 · 核心手感原型 | 九刚体角色、双轮盘操控、蓄力跳跃和防御、光剑命中及基础反馈，在 Editor 中验证。 |
| M2 · 地图与武器 | 地图加载器、三张 JSON 地图、三把首发武器及其主动技能、动态双人镜头。 |
| M3 · 局域网对战 | 接入 Mirror，支持 UDP 扫房和 IP 直连，以 30 Hz 同步精简骨架快照，跑通三局两胜。 |
| M4 · Android 打包与打磨 | 导出 ARM64 IL2CPP APK，调优触控、声音和特效，在两台 Android 设备上以热点联机验证 60 FPS 目标。 |

## 项目文档

- [v0.1 设计蓝图](docs/design_blueprint_v1.md)
- [M1 核心手感原型计划](docs/m1_core_feel_plan.md)
- [双人开发分工](docs/development_modules.md)
- [项目工程约定](AGENTS.md)

## 许可证

项目代码采用 MIT 许可证。[LICENSE](LICENSE)
