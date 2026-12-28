# 《奥术防线》ArcaneDefence

Godot 4.7.2（C# / .NET 8）做的横版塔防原型：12 位英雄守住 10 波魔物，局内三选一技能 / 招募、商店遗物、昼夜狂暴；局外双天赋、6 槽装备与英雄图鉴。

> 状态：**早期可玩原型 v0.1**。核心循环已闭环，数值仍在 autoplay 校准；美术 / 音频为占位素材（授权见文末）。

---

## 1. 环境要求

| 依赖 | 版本 / 说明 |
|---|---|
| Godot | **4.7.2 stable · .NET (Mono) 版**（`Godot_v4.7.2-stable_mono_win64`）。标准版无法加载 C# 脚本 |
| .NET SDK | **8.0**（工程 `TargetFramework=net8.0`） |
| 系统 | Windows（工程渲染器固定 D3D12 Forward+ + HDR 2D；其它平台需自行改渲染驱动） |

## 2. 快速开始

```bash
git clone https://github.com/CoolingBox/ArcaneDefence.git
cd ArcaneDefence

# 1) 编译 C#（应 0 错误 0 警告）
dotnet build ArcaneDefence.csproj -nologo -v q

# 2) 首次让 Godot 导入资源（生成 .godot/ 缓存，可随时重建）
"$GODOT" --headless --path . --import      # $GODOT 指 Godot .NET 版可执行文件

# 3) 运行
"$GODOT" --path .
```

也可以用 Godot 编辑器打开 `project.godot`（首次会自动导入 + 编译），按 **F5** 运行。主场景 `Resources/Scene/Game.tscn`，全局自动加载 `GameRoot`。

**存档位置**：`%APPDATA%\Godot\app_userdata\ArcaneDefence\`（`ProgressData` 进度、`SettingData` 设置）。删除对应文件即重置。做自动化/测试时建议用隔离的 `APPDATA`，别动正在玩的真实存档：

```bash
APPDATA=/tmp/ad-test "$GODOT" --headless --path . --fixed-fps 60 -- --demo=start --hero=ethereal_wizard --autoplay
```

## 3. 一局怎么玩

1. 主菜单「开始」→ **难度**（轻松 0.75 / 普通 1.00 / 困难 1.50 / 噩梦 2.00，只改怪血量）→ 已解锁 ≤1 位时直接以灰须法师开局，≥2 位进入**选人**。
2. 战斗为 10 波：第 5 / 9 波带精英重甲骑士、第 10 波 Boss 雷特比约恩（漏掉扣 5 耐久）；昼夜 160 秒循环，入夜后双方狂暴。
3. 英雄自动攻击、自行走位（近战前排、远程后排，按配置顺序分槽），玩家**不手动换人、不手动站位**。
4. 每 3 波清场进**商店**（遗物 / 增强英雄 / 加强基地 / 回复，可锁定、可刷新；含每局限 1 件的诅咒遗物「血契秘石」）；每 4 波清场**招募**三选一（≤3 人，血契后可 4 人）；英雄 3/6/9/12/15 级弹**技能三选一**（28 技能：通用 4 + 每英雄 2）。
5. 每波清场按来源掉**装备**（6 槽：武器 / 头盔 / 护甲 / 靴子 / 饰品 / 徽记；5 档品质，ilvl=波数），入仓库跨局保留；主菜单「装备」与局内商店「装备」可穿戴、分解成精华、强化、重铸、一键最优。
6. 结算写 `ProgressData`：历史最高波数 / 完成局数 → 解锁新英雄、发放全局与英雄天赋点。主菜单「天赋」（19 节点双页 + 洗点）、「图鉴」（12 英雄）；「设置」换主题（5 套）与音量。

### 12 位英雄与 `--hero=` id

| id | 名称 | 定位 | id | 名称 | 定位 |
|---|---|---|---|---|---|
| `ethereal_wizard` | 灰须法师（首发） | 后排奥术 | `zara` | 长弓游侠扎拉 | 后排多向箭雨 |
| `thorkell` | 盾卫索克尔 | 前排坦克 | `rem` | 魔剑士雷姆 | 前排近战爆发 |
| `remi` | 游侠蕾米 | 后排物理射手 | `aura` | 狂斧卫奥拉 | 前排范围斩击 |
| `rin` | 剑舞者凛 | 近战高速连击 | `drami` | 龙舞者德拉米 | 近战剑气连舞 |
| `holy_berserker_knight` | 圣斧骑士 | 前排重击 / 盾甲 | `killren` | 蓝闪魔女基尔兰 | 后排雷电爆发 |
| `winter_queen` | 冰霜女王 | 后排控场冰法 | `muriel` | 圣职缪丽尔 | 后排治疗 / 增益 |

## 4. 命令行调试参数

`--` 之后的用户参数与引擎参数都会被扫描；`--demo=* / --hero / --difficulty` 写在 `--` 前后都行。

| 参数 | 作用 |
|---|---|
| `--demo=start` | 直接触发「开始」（跳过主菜单） |
| `--demo=settings\|talent\|equip\|gallery\|heroselect\|difficulty` | 启动即打开对应面板（配 `--shot` 截图用） |
| `--hero=<id>` | 跳过解锁与选人，指定首发英雄（见上表） |
| `--difficulty=easy\|normal\|hard\|nightmare` | 跳过难度面板直接设定开局难度 |
| `--wave=N` | 直接从第 N 波开打（1..10，验证精英 / Boss） |
| `--night` | 天空从夜晚相位开始（验证狂暴模式） |
| `--autoplay` | 自动打一整局：自动买货、自动招募、自动选技能。**到结算浮层后不会自己退出**，脚本里用 `timeout` 或外部 kill；配合 `--fixed-fps 60` 可加速 |
| `--auto-shop` / `--auto-recruit` / `--auto-skill` | 只自动其中一类（`--autoplay` = 三者全开） |
| `--shot=<png 路径>` + `--shot-frames=N` | 启动 N 帧后截整屏并退出（自检；不要加 `--headless`） |
| `--theme=<id>` | 临时覆盖界面主题：`magic` 奥术紫（默认）/ `arcane` 星夜奥术 / `fantasy` 暗木金框 / `medieval` 木牌羊皮 / `pixel_grid` 深蓝灰 |
| `--render=1..4`、`--no-aa`、`--aa=off\|analytic\|fxaa\|smaa\|msaa` | 截图对比用：覆盖渲染倍率 / 关闭解析抗锯齿 / 指定 AA 档 |
| `--fx-showcase` | 特效展示模式（循环播战斗特效，不出怪） |

无头自动跑一局（约几秒到几十秒，停在结算，用 `timeout` 收尾）：

```bash
"$GODOT" --headless --path . --fixed-fps 60 -- --demo=start --hero=ethereal_wizard --autoplay
```

并行跑多局校准时：每个进程给**独立的 `APPDATA`**（存档隔离）；并行下偶发的单次 `ERROR` 多数是噪音，重跑可复现才算问题。

## 5. 数值配置：Excel 是唯一数值源

- 工作簿：`addons/TinyTools/ConfigGenerator/奥术防线-数值配置-v0.1.xlsx`（19 个 sheet，其中运行时用到 `ArcaneHero / ArcaneSkill / ArcaneMonster / ArcaneWave / ArcaneShop / ArcaneTalent / ArcaneEquip / ArcaneEquipSet / ArcaneEquipDrop / EquipQuality`，其余为历史表）。
- 表布局：**第 1 行字段名 / 第 2 行类型 / 第 3 行注释 / 第 4 行分隔 / 第 5 行起数据**。
- 改完表后重生成（二选一）：
  1. **编辑器**：项目设置 → 插件启用 `TinyTools`（若未启用）→ 右侧 TinyTools 停靠栏点「配置生成」；
  2. **无头 / 脚本**：临时在 `MainMenuPanel.OnBind` 里调 `ConfigGenerator.Generate()` 后 `System.Environment.Exit(0)` 退出（用完删掉这段临时代码）。
- 产物：`Scripts/Game/Config/Generate/*.cs`（强类型字段类）+ `Resources/Config/*.json`（数据）。两者都**入库**，也**都不要手改**；`ConfigGenerator.Generate()` 会重写工作簿里所有 sheet 的产物，属于预期。

## 6. 代码地图

```
Scripts/
  GameRoot.cs                 全局入口：渲染管线 / 离屏画布 / 输入转发 / --shot 截图
  Game/
    Battle/                   战斗
      BattleScene.cs          编排：波次、索敌、飞弹、掉落、结算、HUD
      BattleScene.Hooks.cs    Hooks 动作落地（partial BattleScene）
      Hooks/                  Hooks 触发器系统：HookEvent / HookAction / HookContext /
                              HookTrigger / HookBus / HookCatalog（唯一映射表）
      HeroUnit.cs             英雄：9 种普攻形态 / 技能 / 盾 / 等级 / 装备生效
      Monster.cs              魔物：移动、咬击、击退、减速、血条
      HeroProjectile.cs       飞弹（bolt / frost / holy / arrow / wave）
      BattleShop.cs           商店（锁定 / 刷新 / 血契秘石）
      BattleRecruit.cs        招募三选一      BattleSkillChoice.cs  技能三选一
      BattleAudio.cs / BattleFx.cs / FxPalette.cs / BattleSky.cs / BattleTuning.cs
      SkillCatalog.cs / WaveConfig.cs / MonsterCatalog.cs
    Data/                    数据与目录：HeroCatalog / EquipCatalog / TalentCatalog /
                              ProgressData / RunLauncher / RunDifficulty
    UI/                      面板：MainMenu / DifficultySelect / HeroSelect / Talent /
                              EquipmentView / EquipMenu / HeroGallery / Settings / UIKit
    Config/                  配置读取 + Generate/（TinyTools 生成的配置类，勿手改）
  TinyFramework/             自研小框架：UI 面板管线 / 配置 / 存档 / 设置 / 音频 / 事件 / 对象池
Resources/
  Art/ Audio/ Fonts/ Image/ Shaders/ Theme/ UI/ Scene/ Config/
  Audio/CREDITS.md           音效与 BGM 来源清单
addons/TinyTools/            TinyTools 插件（配置生成 / UI 代码生成）+ 数值 Excel
Tools/                       资产流水线：Aseprite 导出与覆盖层、精灵表、UI 切片、主题构建
docs/README.md               设计文档指针（设计文档本体不随仓库提交）
```

### Hooks 触发器系统（加技能 / 遗物 / 传说特效先看这里）

技能、商店货品（遗物 / 药剂 / 基地 / 诅咒遗物）、传说装备特效统一是 **`HookEvent + 条件（Chance / Cooldown / BoundHero）+ HookAction`**：

- **映射表**：`Scripts/Game/Battle/Hooks/HookCatalog.cs`（`ForSkill` / `ForShopItem` / `ForLegendary`）。
- **派发**：`HookBus.Emit`（快照遍历、绑定英雄存活校验、冷却、概率、嵌套深度 3、OneShot）。
- **动作落地**：`BattleScene.Hooks.cs` 的 `ExecuteHookAction`。
- 加**同类型**新技能只要改 Excel（`ArcaneSkillConfig.Effect` 取 `slow_ring / burst / echo / ward / meteor`）；加新 Effect / 新动作 / 新货品 / 新传说特效，改 `HookCatalog` + `ExecuteHookAction` 即可，战斗流程不用动。
- 14 个事件里已挂载 7 个（HeroAttackHit / HeroAttackCast / BeforeHeroAttack / MonsterKilled / MonsterReachedCore / HeroJoined / ItemBought），另 7 个（BattleStart / WaveStarted / WaveCleared / HeroDied / HeroRespawned / HeroLevelUp / SkillLearned）是预留扩展点。

## 7. 验证与自检清单

```bash
# 编译 + 导入
dotnet build ArcaneDefence.csproj -nologo -v q
"$GODOT" --headless --path . --import

# 无头冒烟：一局应出「战斗结束：…」且全日志 0 ERROR
"$GODOT" --headless --path . --fixed-fps 60 -- --demo=start --hero=thorkell --autoplay

# 截图自检（不要 --headless；默认 D3D12 Forward+ 渲染器，别加 --rendering-driver opengl3 校准颜色）
"$GODOT" --path . --fixed-fps 60 -- --demo=gallery --shot=preview/gallery.png --shot-frames=40
```

- UI 逻辑分辨率 960×540、全部 UI 挂在离屏 SubViewport + HDR 2D Glow；UI 字号只用 **12 的倍数**。
- 新面板必须有 `Resources/UI/<面板名>.tscn`（`UIManager.ShowPanel<T>` 依赖）。
- 数值校准用 autoplay 成组跑（每组 16 局起，方差约 ±12pp，32~48 局更稳）。

## 8. 设计文档

设计 / 数值 / 规范文档目前放在本地设计目录（`C:/Users/XJ/Desktop/奥术防线/`，**未随仓库提交**），清单见 `docs/README.md`：核心设计、英雄差异化、三选一刷新与诅咒遗物、装备深化、Hooks 触发器系统、UI 视觉与版式规范 v0.2、特效系统 v0.2、音频系统、狂暴模式、护甲系统、五日任务计划。若需要对外协作文档，可把这些 `.md` 拷入 `docs/` 一并提交。

## 9. 已知状态与限制

- 早期原型：**10 波**一局、12 位英雄里后 6 位解锁门槛按 12~22 波设计 → 当前 10 波下暂时无法解锁（下一步计划扩波次或压门槛）。
- 数值仍在调：血契 4 人局、个别英雄强度、装备精华/传说特效强度均为待验证占位。
- 无多语言、无云存档、无移动端 / 手柄适配；存档为本地 JSON。
- 工程以 Windows + D3D12 为默认目标，其它平台需要自行调整渲染与输入。

## 10. 授权与素材

- 代码目前**未附 LICENSE**（默认保留所有权利）；要开源分发请先补一个许可证文件。
- 美术与音频为外部素材包整理，来源见 `Resources/Audio/CREDITS.md` 及 `Tools/aseprite_manifest.json`；二次分发或商用前请先核对各素材包授权。
