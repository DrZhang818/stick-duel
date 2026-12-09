# Stick Duel 项目约定

本文件适用于 `stick-duel/` 及其子目录，配合上级通用工程规范共同生效。实施前先阅读设计蓝图与当前阶段计划；若本文件与用户当轮明确要求冲突，以用户当轮要求为准。

## 协作方式

- 当前专注本项目；严格按里程碑（M1 → M2 → M3 → M4）和用户当轮边界推进，不提前实现后续阶段的地图、武器、联机或包装功能。
- 实施前先明确玩法契约、物理/网络边界、模块职责和验收条件；代码与抽象应匹配项目规模，不为了形式化引入无价值抽象。
- 涉及 Unity 场景、物理参数、联机同步或真机表现的完成声明，必须基于实际 Unity Editor 运行、双开联机或真机测试证据，不以代码存在或编译通过替代功能验收。
- 保留工作区中与当前任务无关的修改；获得提交授权后，只暂存本任务涉及的文件，不擅自提交、推送或覆盖他人改动。

## 计划与文档

- 设计规格与阶段文档统一放在 `docs/`（当前基线为 `docs/design_blueprint_v1.md`）；新文件按主题命名，不加日期前缀。
- 后续进入阶段开发时，每阶段只保留一份正式计划（包含 Goal、Architecture、Spec、验收条件、Tasks），实施开始后冻结计划，实测结果与进度统一记录在对应进度文档。
- `README.md` 始终如实反映仓库当前状态，不把尚未实现的功能写成已完成。

## 技术与架构约束

- **引擎与目标平台**：Unity 2022.3 LTS 或 Unity 6（`2D URP` 模板）、C#、Mirror（KCP 传输 + UDP 局域网发现）；主力运行端为 Android（横屏，IL2CPP + ARM64），调试端为 macOS / Windows Unity Editor。
- **操控方案（v0.1 锁定）**：Android 横屏使用左右两个同样大小和样式的轮盘。左轮盘横向控制移动，上划蓄力跳跃，下划蓄力防御；右轮盘拖动控制持械手方向，双击触发武器技能。Unity Editor 键鼠映射见 `docs/m1_core_feel_plan.md`。
- **对局规则（v0.1）**：同一场对战内回合持续循环。每回合胜者获得 `1` 分，平局双方保留原比分。比分跨回合累计，新开对战时归零，联机由 Host 结算。
- **分层与依赖方向**：
  - 表现与交互层（`UI/`、动态相机、视听反馈）依赖核心玩法层与网络事件，不反向把玩法判定写进 UI。
  - 核心玩法层（`Core/`、`Input/`、`Ragdoll/`、`Combat/`、`Map/`）由 Host 权威演算，通过统一 `IPlayerInput` 与配置数据层解耦。
  - 配置数据层（`ScriptableObjects/Weapons/`、`Resources/Maps/` JSON）保持数据驱动，不把具体武器数值或地图布局硬编码进流程控制代码。
  - 联机层（`Network/`）负责局域网发现、输入上传、状态快照与瞬时 RPC，不复制一份独立的伤害或对局规则。
- **物理与战斗刚性规则**：
  - 固定物理步长 `FixedDeltaTime = 0.02s`（`50Hz`）。
  - 严格配置 7 个 Physics2D Layer（`Terrain`、`Hazard`、`P1_Body`、`P1_Weapon`、`P2_Body`、`P2_Weapon`、`Projectile`）及蓝图 3.2 节碰撞分层矩阵，杜绝自伤与肢体互撞鬼畜。
  - 首次冲击伤害遵循最小相对速度 `2.5 m/s` 和同源冷却 `0.18 s`。武器可按配置单独启用持续接触伤害，分离时重置接触计时。两种伤害共用部位倍率（头 `1.5x`、躯干 `1.0x`、四肢 `0.7x`）。双方武器相撞触发拼刀反冲，血量保持原值。
  - 联机采用 Host 权威物理 + Client 表现插值（30Hz 精简快照，单人单帧控制在 `40 Bytes` 内，5s 无心跳自动判定断线），并始终保留手动输入 IP 直连入口。
- **代码风格与注释**：
  - 遵循根目录 `.editorconfig`（UTF-8、LF、4 空格缩进）。
  - C# 遵循常见 Unity 命名习惯：类型、方法与公开属性使用 `PascalCase`，私有字段使用 `_camelCase`（序列化字段使用 `camelCase`）。
  - 普通注释统一使用简体中文，解释设计意图、物理/网络约束与非显而易见的边界条件；必要的技术术语、Unity API 与代码标识符保留原文。
- **Unity 资产与版本控制**：
  - 严格遵守 `.gitignore` 与 `.gitattributes`，不提交 `Library/`、`Temp/`、`Obj/`、`Builds/`、`*.apk`、IDE 个人配置或任何敏感信息。
  - 新增、移动或删除 `Assets/` 下文件与目录时，必须同步维护对应的 `.meta` 文件。

## Commit Message 规范

采用与 Apache Kvrocks / MailAI 一致的 Conventional Commits 格式（英文小写祈使句 + scope）：

```text
chore(repo): initialize project directory skeleton and docs
feat(ragdoll): implement 9-body active ragdoll balance controller
feat(input): add dual-stick touch and keyboard input adapters
feat(combat): enforce velocity threshold and hit invulnerability window
feat(map): load JSON arena definitions via MapLoader
feat(net): sync compact ragdoll snapshots over Mirror KCP
fix(physics): prevent self-collision between weapon and torso layers
docs(blueprint): clarify dual-stick control and layer matrix rules
```

常用 scope：`repo`、`core`、`input`、`ragdoll`、`combat`、`map`、`net`、`ui`、`editor`、`docs`、`assets`。
