# 音频素材来源与授权（Resources/Audio）

> 2026-12-23 第二版：BGM 来自魔王魂（白天轨已由 orchestra12 换成 orchestra19）；战斗 SFX 全部换用本机 `D:\Res\音效包\` 专题包（第一版 Kenney / 魔王魂 SE / 仙剑2 占位段已移除，5 条 `ui_*` 与 `menu_theme` 未动）。正式发行前逐包核对 EULA 与署名要求。

## BGM

| 工程文件 | 来源 | 署名 / 条款 |
|---|---|---|
| `BGM/menu_theme.wav` | 既有素材（2026-12-19 接入，本次未动） | 见原记录 |
| `BGM/battle_theme.mp3` | 魔王魂 Maou Damashii · `音乐/魔王魂/maou_bgm_orchestra/maou_bgm_orchestra19.mp3` | 免费商用（署名「音楽：魔王魂」）；禁止 Content ID 登记 / AI 训练 |
| `BGM/battle_enrage_theme.mp3` | 魔王魂 · `音乐/魔王魂/maou_bgm_orchestra/maou_bgm_orchestra11.mp3` | 同上 |

## SFX（`Resources/Audio/SFX`，25 条战斗音 + 2026-12-26 专属 & UI 10 条）

| 工程文件 | 来源（`D:\Res\音效包\`） | 包 / 条款 |
|---|---|---|
| `cast_arcane_0..2.wav` | Shapeforms Arcane Activations / Arcane Magic：`White Magic Cast 04.wav`、`Arcane Magic Energy.wav`、`White Magic Cast 02.wav` | 已购音效库（随包 `Arcane Activations Thanks and Info.pdf`；发行前核对 EULA 署名/再分发条款） |
| `hit_arcane_0..2.wav` | 同包：`Bright Metallic Taps.wav`、`Activation Short Sparkles.wav`、`Magical Droplet Fall.wav` | 同上 |
| `skill_frost.wav` | 同包：`Flutter Bright.wav` | 同上 |
| `skill_echo.wav` | 同包：`Distortion Arc Short 02.wav` | 同上 |
| `core_hit.wav` | 同包 Stone Interaction：`Object Impact Thud.wav` | 同上 |
| `skill_fire.wav` | Magic Heal & Buff Sounds Pack：`Buff_Fire_04.wav` | 包内未见授权文件 → 发行前确认归属 |
| `skill_meteor.wav` | 同包：`Buff_Fire_08.wav` | 同上 |
| `skill_ward.wav` | 同包：`Buff_Defence_04.wav` | 同上 |
| `swing_melee_0..1.mp3` | Medieval Fantasy 2 SFX Pack / Weapons：`Sword1.mp3`、`Sword3.mp3` | 包内未见授权文件 → 发行前确认归属 |
| `hit_melee_0..2.mp3` | 同包 Weapons：`CutFlesh1.mp3`、`CutFlesh2.mp3`、`CutFlesh3.mp3` | 同上 |
| `monster_die_big.mp3` | 同包 Weapons：`Hammer1.mp3` | 同上 |
| `hero_hurt.mp3` | 同包 Weapons：`Impact4.mp3` | 同上 |
| `monster_die_0..2.wav` | Ultimate Anime Combat Sounds Pack：`Body_Fall_Hit_01.wav`、`02`、`03` | 包内未见授权文件 → 发行前确认归属 |
| `enrage_warning.mp3` | Medieval Fantasy 2 / Stingers：`Stinger_13.mp3` | 同上 |
| `victory.mp3` | 同包 Stingers：`Stinger_11.mp3` | 同上 |
| `defeat.mp3` | 同包 Stingers：`Stinger_5.mp3` | 同上 |
| `skill_arrow_0..1.mp3` | Medieval Fantasy 2 / Weapons：`BowShot1.mp3`、`BowShot2.mp3`（2026-12-26 专属） | 同上（包内未见授权文件 → 发行前确认归属） |
| `arrow_hit_0..1.mp3` | 同包 Weapons：`ArrowImpact1.mp3`、`ArrowImpact2.mp3`（2026-12-26 专属） | 同上 |
| `skill_chain.wav` | Shapeforms Arcane Activations / Arcane Magic：`Distortion Arc Short 01.wav`（2026-12-26 连锁闪电） | 同上（Arcane Activations 随包 PDF） |
| `skill_chain_hit.wav` | 同包 Arcane Magic：`Arcane Light Flash.wav`（2026-12-26 连锁命中） | 同上 |
| `skill_wave.wav` | 同包 Risers Transitions Whooshes：`Bright Airy Whoosh Short 01.wav`（2026-12-26 龙舞者剑气） | 同上 |
| `skill_holy.wav` | 同包 Arcane UI：`UI Arcane Chime 01.wav`（2026-12-26 圣光治疗弹；取短促风铃避免高频叠音） | 同上 |
| `ui_equip.wav` | 同包 Arcane UI：`UI Item Select 01.wav`（2026-12-26 换装 / 分解） | 同上 |
| `ui_upgrade.wav` | 同包 Arcane UI：`UI Arcane Chime 02.wav`（2026-12-26 强化 / 重铸 / 一键最优） | 同上 |
| `ui_cancel / ui_click / ui_close / ui_confirm / ui_open.wav` | 既有素材（本次未动；可换 Arcane Activations / Arcane UI） | 见原记录 |

## `D:\Res\音效包\` 清点（2026-12-23）

| 包 | 条数 | 结构 | 本轮用途 |
|---|---|---|---|
| arcaneactivationsmagicsoundlibrary（Shapeforms Arcane Activations） | 278 wav + 1 pdf | Arcane Magic 145 / Arcane UI 61 / Stone Interaction 32 / Risers Transitions Whooshes 28 / Ambience 12 | 出手 / 命中 / 回响 / 霜环 / 核心受击 |
| magichealandbuffssoundspack | 170 wav | Buff_Attack / Defence / Fire / Heal / Ice / Cast_Heal / General_Whoosh / Shimmer… | 炎爆 / 陨星 / 护身符文 |
| medievalfantasy2sfxpack | 365 mp3 | Animals / Inventory / Misc / Steps / Stingers / Voices / Weapons | 近战 / 重击 / 掉血 / 警示 / 胜负短乐 |
| ultimateanimecombatsoundspack | 265 wav | Punch / Whoosh / Body_Fall / Retro_Stinger… | 普通魔物倒地 |
| activationuihudsfx | 1168 wav | HUD / 通知 / 按钮 / Counter 等 13 类 | 未用（可换 UI） |
| 1000videogamesoundeffects | 1106 wav | 8 类（Blip / Explosion / Hit-Hurt / Laser…） | 未用 |
| classicworkshoptoolindustrysfx | 859 mp3 | Package 1~5 | 未用 |
| retrorpgsoundsbundle | 410 wav | EchoEffect / NoEffect（Arcane_Magic_Spell / Damage / Enemy_Defeat…） | 未用 |
| retrogame_weaponsandfighting | 100×3 格式 | HD WAV / HQ MP3 / SD WAV | 未用 |

授权提示：仅 Arcane Activations 随包带说明 PDF（购买版，未含明确授权摘要），其余专题包在目录内未见 license/readme；**全部按「发行前核对」管理**，不得默认视为 CC0。


## 2026-12-26 音频补全（第三版追加）

- 目的：补 4 条英雄专属普攻音效（箭矢 / 连锁闪电 / 剑气 / 圣光治疗）与 2 条装备 UI 音效。
- 全部取自 `D://Res//音效包//` 既有专题包（未引入新来源）；均走 `AudioManager.PlayBattleSFX`（居中）/ `PlayUISFX`。
- `skill_holy` 取 `UI Arcane Chime 01.wav`（0.73s）而不是 Cast_Heal（2.4s+）：治疗弹每 0.9s 一发，长尾会叠音。
- `skill_wave` 1.49s / `skill_chain` 1.15s 仍略长于 1.0s 出手间隔，真人试听若觉得糊可换更短素材或在 BattleAudio 降优先级（当前 Hit / Ambient）。
