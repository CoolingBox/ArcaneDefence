// 文件：BattleAudio.cs
// 描述：战斗音效统一入口 —— 脚本里只写语义（出手 / 命中 / 死亡 / 技能），素材名、变体抽选与优先级都在这里集中。
//       素材来自 res 仓库（2026-12-23 第二版换用 D://Res//音效包）：
//         · BGM：魔王魂管弦（battle_theme = orchestra19 平缓 / battle_enrage_theme = orchestra11 速度快、更响；2026-12-23 白天轨由 orchestra12 换为 orchestra19）
//         · 出手 / 命中 / 技能：Shapeforms Arcane Activations（Arcane Magic：White Magic Cast、Arcane Magic Energy、Bright Metallic Taps、
//           Activation Short Sparkles、Magical Droplet Fall、Flutter Bright、Distortion Arc Short）+ Magic Heal & Buff（Buff_Fire / Buff_Defence）
//         · 近战 / 死亡 / 掉血：Medieval Fantasy 2 Weapons（Sword / CutFlesh / Hammer / Impact / BowShot / ArrowImpact）+ Ultimate Anime Combat（Body_Fall_Hit）
//         · 专属音效（2026-12-26）：箭矢 BowShot / ArrowImpact、连锁闪电 Distortion Arc Short 01 / Arcane Light Flash、剑气 Bright Airy Whoosh Short 01、圣光 UI Arcane Chime 01
//         · 核心受击：Arcane Activations Stone Interaction（Object Impact Thud）
//         · 入夜警示 / 胜负短乐：Medieval Fantasy 2 Stingers（Stinger_13 警示 / Stinger_11 胜利 / Stinger_5 失败）
//       ⚠️ 全部走居中播放（AudioManager.PlayBattleSFX）：离屏 SubViewport 与 AudioManager 主视口坐标不同，
//          暂不做 2D 空间定位；听感与音量平衡均为 [PLACEHOLDER · 待真人试听校准]。

using Godot;
using TinyFramework;

public static class BattleAudio
{
    // —— 变体池：同一事件多套素材随机抽一个，避免贴片感（AudioManager 另有 40ms 同名去重 + 并发预算）——
    private static readonly string[] CastArcaneNames = { "cast_arcane_0", "cast_arcane_1", "cast_arcane_2" };
    private static readonly string[] HitArcaneNames = { "hit_arcane_0", "hit_arcane_1", "hit_arcane_2" };
    private static readonly string[] SwingMeleeNames = { "swing_melee_0", "swing_melee_1" };
    private static readonly string[] HitMeleeNames = { "hit_melee_0", "hit_melee_1", "hit_melee_2" };
    private static readonly string[] ArrowCastNames = { "skill_arrow_0", "skill_arrow_1" };
    private static readonly string[] ArrowHitNames = { "arrow_hit_0", "arrow_hit_1" };
    private static readonly string[] MonsterDieNames = { "monster_die_0", "monster_die_1", "monster_die_2" };
    private static readonly string[] MonsterDieBigNames = { "monster_die_big" };
    private static readonly string[] HeroHurtNames = { "hero_hurt" };

    /// <summary>远程普攻 / 法术回响起手：奥术飞弹发射（cast_arcane）。</summary>
    public static void CastArcane()
    {
        PlayVariant(CastArcaneNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>奥术飞弹命中（hit_arcane，优先度 Hit）。</summary>
    public static void HitArcane()
    {
        PlayVariant(HitArcaneNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>箭矢出手（游侠蕾米穿透箭 / 长弓扎拉齐射）：bow_shot 变体（2026-12-26 专属音效）。</summary>
    public static void CastArrow()
    {
        PlayVariant(ArrowCastNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>箭矢命中（arrow_hit 变体）。</summary>
    public static void HitArrow()
    {
        PlayVariant(ArrowHitNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>连锁闪电出手（蓝闪魔女 / 雷罚）：skill_chain（2026-12-26）。</summary>
    public static void CastLightning()
    {
        AudioManager.PlayBattleSFX("skill_chain", AudioManager.SfxPriority.Hit);
    }

    /// <summary>连锁闪电命中：skill_chain_hit（2026-12-26）。</summary>
    public static void HitLightning()
    {
        AudioManager.PlayBattleSFX("skill_chain_hit", AudioManager.SfxPriority.Hit);
    }

    /// <summary>龙舞者剑气出手：skill_wave（2026-12-26）。</summary>
    public static void CastWave()
    {
        AudioManager.PlayBattleSFX("skill_wave", AudioManager.SfxPriority.Hit);
    }

    /// <summary>圣职缪丽尔圣光治疗弹出手：skill_holy（2026-12-26）。</summary>
    public static void CastHoly()
    {
        AudioManager.PlayBattleSFX("skill_holy", AudioManager.SfxPriority.Ambient);
    }

    /// <summary>传说特效「雷罚」触发音：skill_chain（高频技能，Ambient 让位）。</summary>
    public static void SkillChain()
    {
        AudioManager.PlayBattleSFX("skill_chain", AudioManager.SfxPriority.Ambient);
    }

    /// <summary>近战普攻挥砍出手（swing_melee）。</summary>
    public static void SwingMelee()
    {
        PlayVariant(SwingMeleeNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>近战命中一只目标（hit_melee）。</summary>
    public static void HitMelee()
    {
        PlayVariant(HitMeleeNames, AudioManager.SfxPriority.Hit);
    }

    /// <summary>魔物死亡：普通用 monster_die 变体，精英 / Boss 用 monster_die_big（优先度 Death）。</summary>
    public static void MonsterDie(bool big)
    {
        if (big)
        {
            PlayVariant(MonsterDieBigNames, AudioManager.SfxPriority.Death);
            return;
        }
        PlayVariant(MonsterDieNames, AudioManager.SfxPriority.Death);
    }

    /// <summary>英雄实际掉血（护盾全吸收不播）：hero_hurt，优先度 Event，避免被小怪命中声淹没。</summary>
    public static void HeroHurt()
    {
        PlayVariant(HeroHurtNames, AudioManager.SfxPriority.Event);
    }

    /// <summary>核心被撞掉耐久（没被漏怪护盾豁免时）：core_hit。</summary>
    public static void CoreHit()
    {
        AudioManager.PlayEventSFX("core_hit");
    }

    /// <summary>霜环术触发（每次普攻命中都触发，优先度压到 Ambient，混战里可被预算丢弃）。</summary>
    public static void SkillFrost()
    {
        AudioManager.PlayBattleSFX("skill_frost", AudioManager.SfxPriority.Ambient);
    }

    /// <summary>炎爆触发（25% 概率）：skill_fire。</summary>
    public static void SkillFire()
    {
        AudioManager.PlayBattleSFX("skill_fire", AudioManager.SfxPriority.Crit);
    }

    /// <summary>法术回响追加飞弹：skill_echo。</summary>
    public static void SkillEcho()
    {
        AudioManager.PlayBattleSFX("skill_echo", AudioManager.SfxPriority.Hit);
    }

    /// <summary>护身符文：核心受击给全体存活英雄加盾（全屏事件，优先度 Event）。</summary>
    public static void SkillWard()
    {
        AudioManager.PlayEventSFX("skill_ward");
    }

    /// <summary>陨星落点：skill_meteor，优先度 Event。</summary>
    public static void SkillMeteor()
    {
        AudioManager.PlayBattleSFX("skill_meteor", AudioManager.SfxPriority.Event);
    }

    /// <summary>入夜 / 魔物狂暴警示（enrage_warning）+ BGM 切到 battle_enrage_theme。</summary>
    public static void EnrageWarning()
    {
        AudioManager.PlayEventSFX("enrage_warning");
    }

    /// <summary>通关短乐（victory）。</summary>
    public static void Victory()
    {
        AudioManager.PlayEventSFX("victory");
    }

    /// <summary>失守短乐（defeat）。</summary>
    public static void Defeat()
    {
        AudioManager.PlayEventSFX("defeat");
    }

    private static void PlayVariant(string[] names, AudioManager.SfxPriority priority)
    {
        if (names == null || names.Length == 0)
        {
            return;
        }
        int index = (int)(GD.Randf() * names.Length);
        if (index < 0)
        {
            index = 0;
        }
        if (index >= names.Length)
        {
            index = names.Length - 1;
        }
        AudioManager.PlayBattleSFX(names[index], priority);
    }
}
