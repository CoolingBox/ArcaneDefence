// 文件：Hooks/HookCatalog.cs
// 描述：Hooks 触发器「目录」—— 技能 / 商店货品（遗物 · 药剂 · 服务 · 诅咒遗物）/ 传说装备特效 到触发器的唯一映射表。
//       新增内容只改这里（或对应的 Excel 表字段，经 SkillCatalog 读进来后仍走这里映射成触发器），战斗侧代码不再按 id 写分支：
//         · 技能（28 个）：SkillDef.Effect → 钩子事件 + 动作 + 参数（slow_ring / burst / echo / ward / meteor）
//         · 商店货品（13 个）：ItemBought 钩子（购买当场生效，OneShot）+ 持续监听类（丰饶水晶 MonsterKilled / 血契 HeroJoined）
//         · 传说装备（3 个）：嗜血（MonsterKilled → HealSelfPct）、雷罚（HeroAttackHit → AreaDamage chain）、破界（纯属性，由 EquipBonuses 汇总，不走触发器）

using System.Collections.Generic;
using TinyFramework;

public static class HookCatalog
{
    public const string IdSkillPrefix = "skill:";
    public const string IdRelicPrefix = "relic:";
    public const string IdLegendPrefix = "legend:";

    // ============================ 技能 → 触发器 ============================

    /// <summary>把一条技能定义（ArcaneSkillConfig 行）映射成绑定到该英雄的触发器（0~1 条；未知 Effect 打 Warn 忽略）。</summary>
    public static List<HookTrigger> ForSkill(SkillDef def, HeroUnit hero)
    {
        List<HookTrigger> list = new List<HookTrigger>();
        if (def == null)
        {
            return list;
        }
        HookTrigger t = new HookTrigger();
        t.Id = IdSkillPrefix + def.Id;
        t.Text = def.Name;
        t.BoundHero = hero;

        if (def.Effect == SkillCatalog.EffectSlowRing)
        {
            // 霜环 / 永冻领域 / 静电场：每次普攻命中，以目标为心范围减速（必触发，不掷概率）
            t.Event = HookEvent.HeroAttackHit;
            t.Action = HookAction.SlowAround;
            t.P1 = def.FrostRadius;
            t.P2 = def.FrostSlow;
            t.P3 = def.FrostDuration;
        }
        else if (def.Effect == SkillCatalog.EffectBurst)
        {
            // 炎爆 / 各英雄爆发技：普攻命中时 FireChance 概率对目标周围范围造成 本次伤害 × FireDamageMul（吃技能增幅、可对空）
            t.Event = HookEvent.HeroAttackHit;
            t.Action = HookAction.AreaDamage;
            t.Chance = def.FireChance;
            t.P1 = def.FireRadius;
            t.P2 = def.FireDamageMul;
            t.P3 = 1f;   // 吃技能增幅
            t.P4 = 1f;   // 可对空
            t.Style = "fire";
        }
        else if (def.Effect == SkillCatalog.EffectEcho)
        {
            // 回响类：普攻出手时 EchoChance 概率追加一次同目标攻击（伤害 × EchoDamageMul）
            t.Event = HookEvent.HeroAttackCast;
            t.Action = HookAction.EchoAttack;
            t.Chance = def.EchoChance;
            t.P1 = def.EchoDamageMul;
        }
        else if (def.Effect == SkillCatalog.EffectWard)
        {
            // 护盾类：核心每受击一次，全体存活英雄 +WardShield（上限 WardShieldCap）
            t.Event = HookEvent.MonsterReachedCore;
            t.Action = HookAction.ShieldAll;
            t.P1 = def.WardShield;
            t.P2 = def.WardShieldCap;
        }
        else if (def.Effect == SkillCatalog.EffectMeteor)
        {
            // 陨星（终极技）：出手前接管本次普攻，改为范围落星（冷却 Cooldown 秒）
            t.Event = HookEvent.BeforeHeroAttack;
            t.Action = HookAction.MeteorStrike;
            t.Cooldown = def.Cooldown;
            t.P1 = def.MeteorRadius;
            t.P2 = def.MeteorDamageMul;
        }
        else
        {
            TinyLog.Warn("Hooks", "技能「" + def.Id + "」的 Effect=" + def.Effect + " 没有对应触发器，已忽略");
            return list;
        }
        list.Add(t);
        return list;
    }

    // ============================ 传说装备 → 触发器 ============================

    /// <summary>把一位英雄当前穿戴的传说特效 key 列表映射成绑定到该英雄的触发器（破界为纯属性，不产生触发器）。</summary>
    public static List<HookTrigger> ForLegendary(ICollection<string> keys, HeroUnit hero)
    {
        List<HookTrigger> list = new List<HookTrigger>();
        if (keys == null)
        {
            return list;
        }
        foreach (string key in keys)
        {
            if (key == EquipCatalog.LegendSiphon)
            {
                // 嗜血：击杀者击杀时回复自身最大生命 4%
                HookTrigger t = new HookTrigger();
                t.Id = IdLegendPrefix + key;
                t.Text = EquipCatalog.LegendaryName(key);
                t.BoundHero = hero;
                t.Event = HookEvent.MonsterKilled;
                t.Action = HookAction.HealSelfPct;
                t.P1 = BattleTuning.LegendSiphonHealPct;
                list.Add(t);
            }
            else if (key == EquipCatalog.LegendChain)
            {
                // 雷罚：普攻命中 20% 概率对目标周围 120 范围追加 35% 伤害（吃技能增幅、可对空）
                HookTrigger t = new HookTrigger();
                t.Id = IdLegendPrefix + key;
                t.Text = EquipCatalog.LegendaryName(key);
                t.BoundHero = hero;
                t.Event = HookEvent.HeroAttackHit;
                t.Action = HookAction.AreaDamage;
                t.Chance = BattleTuning.LegendChainChance;
                t.P1 = BattleTuning.LegendChainRadius;
                t.P2 = BattleTuning.LegendChainDamageMul;
                t.P3 = 1f;   // 吃技能增幅
                t.P4 = 1f;   // 可对空
                t.Style = "chain";
                list.Add(t);
            }
            // legend_crit「破界」：暴击率 +5% / 暴击伤害 +25% 是常驻属性，在 EquipCatalog.TotalBonuses 里直接叠加，不走事件触发器
        }
        return list;
    }

    // ============================ 商店货品 → 触发器 ============================

    /// <summary>
    /// 商店货品（ArcaneShopConfig 的 13 行）对应的触发器：
    ///   · Event = ItemBought → 购买当场生效（BattleScene.OnShopItemBought 注册后立刻 OneShot 注销）
    ///   · 其它事件 → 买下后常驻监听（丰饶水晶 MonsterKilled 每杀 +1 余烬；血契 HeroJoined 后招英雄吃诅咒）
    /// 每次调用都新建触发器实例（可反复安全调用，实例自带冷却 / 状态）。
    /// </summary>
    public static List<HookTrigger> ForShopItem(string itemId)
    {
        List<HookTrigger> list = new List<HookTrigger>();
        if (itemId == "relic_prism")
        {
            list.Add(MakeItemTrigger(itemId, "余烬棱镜", HookAction.BuffAllDamage, 0.20f));
        }
        else if (itemId == "relic_hourglass")
        {
            list.Add(MakeItemTrigger(itemId, "疾风沙漏", HookAction.BuffAllAttackSpeed, 0.15f));
        }
        else if (itemId == "relic_thorn")
        {
            list.Add(MakeItemTrigger(itemId, "荆棘徽记", HookAction.BuffAllDamageReduction, 0.15f));
        }
        else if (itemId == "relic_crystal")
        {
            // 丰饶水晶：买下后常驻监听「击杀」→ 余烬 +1
            HookTrigger t = new HookTrigger();
            t.Id = IdRelicPrefix + itemId;
            t.Text = "丰饶水晶";
            t.Event = HookEvent.MonsterKilled;
            t.Action = HookAction.GainEmber;
            t.P1 = 1f;
            list.Add(t);
        }
        else if (itemId == "potion_strength")
        {
            list.Add(MakeItemTrigger(itemId, "力量药剂", HookAction.BuffAllDamage, 0.15f));
        }
        else if (itemId == "potion_life")
        {
            list.Add(MakeItemTrigger(itemId, "生命药剂", HookAction.BuffAllMaxHp, 15f));
        }
        else if (itemId == "scroll_swift")
        {
            list.Add(MakeItemTrigger(itemId, "迅捷卷轴", HookAction.BuffAllAttackSpeed, 0.10f));
        }
        else if (itemId == "spring_rebirth")
        {
            list.Add(MakeItemTrigger(itemId, "复苏之泉", HookAction.ReduceAllRespawnTime, 5f));
        }
        else if (itemId == "core_fortify")
        {
            list.Add(MakeItemTrigger(itemId, "核心加固", HookAction.CoreAddMaxHp, 2f));
        }
        else if (itemId == "core_repair")
        {
            list.Add(MakeItemTrigger(itemId, "核心修补", HookAction.CoreRepair, 3f));
        }
        else if (itemId == "heal_potion")
        {
            HookTrigger t = MakeItemTrigger(itemId, "治疗药水", HookAction.HealAll, 40f);
            t.P2 = 1f;   // 吃全局天赋「回复强化」
            list.Add(t);
        }
        else if (itemId == "heal_bandage")
        {
            HookTrigger t = MakeItemTrigger(itemId, "急救绷带", HookAction.HealAll, 15f);
            t.P2 = 1f;   // 吃全局天赋「回复强化」
            list.Add(t);
        }
        else if (itemId == "curse_bloodpact")
        {
            // 血契秘石：三条购买当场生效（上阵上限 +1 / 全体英雄最大生命 ×0.75、伤害 ×0.90 / 离店额外三选一）
            //           + 一条常驻监听（之后新上阵英雄同样吃诅咒）
            HookTrigger expand = MakeItemTrigger(itemId, "血契秘石", HookAction.ExpandPartyLimit, 1f);
            expand.Id = IdRelicPrefix + itemId + ":expand";
            list.Add(expand);
            HookTrigger shrink = MakeItemTrigger(itemId, "血契秘石", HookAction.ShrinkAllHeroes, BattleTuning.CurseRelicHpMul);
            shrink.Id = IdRelicPrefix + itemId + ":curse";
            shrink.P2 = BattleTuning.CurseRelicDamageMul;
            list.Add(shrink);
            HookTrigger recruit = MakeItemTrigger(itemId, "血契秘石", HookAction.GrantExtraRecruit, 1f);
            recruit.Id = IdRelicPrefix + itemId + ":recruit";
            list.Add(recruit);
            HookTrigger lateJoin = new HookTrigger();
            lateJoin.Id = IdRelicPrefix + itemId + ":join";
            lateJoin.Text = "血契秘石";
            lateJoin.Event = HookEvent.HeroJoined;
            lateJoin.Action = HookAction.ShrinkHero;
            lateJoin.P1 = BattleTuning.CurseRelicHpMul;
            lateJoin.P2 = BattleTuning.CurseRelicDamageMul;
            list.Add(lateJoin);
        }
        else
        {
            TinyLog.Warn("Hooks", "商店货品「" + itemId + "」没有触发器定义，购买不产生效果");
        }
        return list;
    }

    /// <summary>购买当场生效的一条 ItemBought 触发器（OneShot 由 OnShopItemBought 统一标记）。</summary>
    private static HookTrigger MakeItemTrigger(string itemId, string text, HookAction action, float p1)
    {
        HookTrigger t = new HookTrigger();
        t.Id = IdRelicPrefix + itemId;
        t.Text = text;
        t.Event = HookEvent.ItemBought;
        t.Action = action;
        t.P1 = p1;
        return t;
    }
}
