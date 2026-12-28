// 文件：BattleScene.Hooks.cs
// 描述：战斗 Hooks 触发器系统接线（partial BattleScene）：总线归属、商店购买入口、各动作执行。
//       技能 / 遗物 / 传说装备的「定义」都在 Hooks/HookCatalog，这里只负责「动作落地」（改属性、结算范围伤害、加护盾等），
//       所有动作都是原结算逻辑的原样搬迁，数值不变。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class BattleScene
{
    private HookBus _hooks;

    /// <summary>本局 Hooks 触发器总线（技能 / 遗物 / 传说装备的事件监听都挂在这里）。</summary>
    public HookBus Hooks
    {
        get { return _hooks; }
    }

    /// <summary>建立总线（BattleScene.Setup 最开头调用，必须早于首发英雄 Setup 里的装备刷新挂传说触发器）。</summary>
    private void InitHooks()
    {
        _hooks = new HookBus(this);
    }

    /// <summary>
    /// 商店货品购买入口（BattleShop.OnBuy 调）：按 HookCatalog 注册该货品的触发器并立刻派发 ItemBought。
    ///   · ItemBought 触发器 = 购买当场生效，标记 OneShot，结算完自动注销；
    ///   · 其它事件的触发器（丰饶水晶的 MonsterKilled / 血契的 HeroJoined）= 常驻监听，保留到本局结束。
    /// </summary>
    public void OnShopItemBought(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || _hooks == null)
        {
            return;
        }
        List<HookTrigger> triggers = HookCatalog.ForShopItem(itemId);
        for (int i = 0; i < triggers.Count; i++)
        {
            HookTrigger t = triggers[i];
            if (t.Event == HookEvent.ItemBought)
            {
                t.OneShot = true;
            }
            _hooks.Register(t);
        }
        HookContext ctx = new HookContext();
        ctx.ItemId = itemId;
        _hooks.Emit(HookEvent.ItemBought, ctx);
    }

    /// <summary>动作执行器（HookBus 命中触发器后回调）。参数含义见 HookAction 各条注释。</summary>
    public void ExecuteHookAction(HookTrigger t, HookContext ctx)
    {
        if (t == null || ctx == null)
        {
            return;
        }
        switch (t.Action)
        {
            case HookAction.SlowAround:
                DoHookSlowAround(t, ctx);
                break;
            case HookAction.AreaDamage:
                DoHookAreaDamage(t, ctx);
                break;
            case HookAction.EchoAttack:
                DoHookEchoAttack(t, ctx);
                break;
            case HookAction.MeteorStrike:
                DoHookMeteorStrike(t, ctx);
                break;
            case HookAction.ShieldAll:
                DoHookShieldAll(t);
                break;
            case HookAction.HealSelfPct:
                DoHookHealSelfPct(t, ctx);
                break;
            case HookAction.BuffAllDamage:
                ForEachHeroBuffDamage(t.P1);
                break;
            case HookAction.BuffAllAttackSpeed:
                ForEachHeroBuffAttackSpeed(t.P1);
                break;
            case HookAction.BuffAllDamageReduction:
                ForEachHeroBuffDamageReduction(t.P1);
                break;
            case HookAction.BuffAllMaxHp:
                ForEachHeroAddMaxHp(t.P1);
                break;
            case HookAction.ReduceAllRespawnTime:
                ForEachHeroReduceRespawn(t.P1);
                break;
            case HookAction.CoreAddMaxHp:
                if (_core != null)
                {
                    _core.AddMaxHp((int)t.P1, (int)t.P1);
                }
                break;
            case HookAction.CoreRepair:
                if (_core != null)
                {
                    _core.Repair((int)t.P1);
                }
                break;
            case HookAction.HealAll:
                DoHookHealAll(t);
                break;
            case HookAction.GainEmber:
                _embers += (int)t.P1;
                UpdateHud();
                break;
            case HookAction.ExpandPartyLimit:
                DoHookExpandPartyLimit(t);
                break;
            case HookAction.ShrinkAllHeroes:
                DoHookShrinkAllHeroes(t);
                break;
            case HookAction.GrantExtraRecruit:
                _curseRecruitPending = true;
                TinyLog.Info("Battle", "诅咒遗物「" + t.Text + "」：离开商店后触发额外三选一招募");
                break;
            case HookAction.ShrinkHero:
                DoHookShrinkHero(t, ctx);
                break;
            default:
                TinyLog.Warn("Hooks", "未实现的动作 " + t.Action + "（触发器 " + t.Id + "）");
                break;
        }
    }

    // ============================ 命中 / 出手类动作 ============================

    /// <summary>范围减速（霜环 / 永冻领域 / 静电场）：目标 x 为心 P1 半径内移速 ×P2，持续 P3 秒。</summary>
    private void DoHookSlowAround(HookTrigger t, HookContext ctx)
    {
        SpawnFx(new Vector2(ctx.CenterX, BattleTuning.GroundY - 28f), t.P1, new Color(0.55f, 0.86f, 1.0f), 0.58f, FxKind.Frost);
        BattleAudio.SkillFrost();
        SlowAround(ctx.CenterX, t.P1, t.P2, t.P3);
    }

    /// <summary>范围伤害（炎爆系 Style=fire / 雷罚 Style=chain）：P1 半径内 每只 ctx.Damage × P2（P3=1 吃技能增幅）。</summary>
    private void DoHookAreaDamage(HookTrigger t, HookContext ctx)
    {
        HeroUnit hero = ctx.Hero;
        if (hero == null)
        {
            return;
        }
        float dmg = ctx.Damage * t.P2;
        if (t.P3 > 0.5f)
        {
            dmg *= hero.SkillPowerMul;
        }
        bool canHitAir = t.P4 > 0.5f;
        if (t.Style == "chain")
        {
            // 雷罚：蓝白连锁色、连锁跳字、连锁音效
            SpawnFx(new Vector2(ctx.CenterX, BattleTuning.GroundY - 30f), t.P1, new Color(0.62f, 0.80f, 1.25f), 0.34f);
            BattleAudio.SkillChain();
            int chainHits = DamageAround(ctx.CenterX, t.P1, dmg, hero, canHitAir, DamageStyle.Chain);
            TinyLog.Info("Battle", t.Text + "：" + hero.HeroName + " 触发，命中 " + chainHits + " 只，每只 " + dmg.ToString("0.#") + " 伤害");
        }
        else
        {
            // 炎爆 / 各英雄爆发技：橙色火环、火焰跳字、炎爆音效
            SpawnFx(new Vector2(ctx.CenterX, BattleTuning.GroundY - 30f), t.P1, new Color(1.0f, 0.56f, 0.22f), 0.42f, FxKind.Fire);
            BattleAudio.SkillFire();
            int hits = DamageAround(ctx.CenterX, t.P1, dmg, hero, canHitAir, DamageStyle.Fire);
            TinyLog.Info("Battle", t.Text + "：" + hero.HeroName + " 引爆，命中 " + hits + " 只，每只 " + dmg.ToString("0.#") + " 伤害");
        }
    }

    /// <summary>
    /// 回响类：追加一次同目标攻击（伤害 = 普攻 × P1）。
    /// 远程补一枚飞弹（命中后走 OnBasicAttackHit 再触发命中钩子）；近战即时命中并同样触发命中钩子。
    /// 目标取英雄本次出手的主目标（EchoTarget）；主目标空 / 已死就现找，打死后也把下一个目标写回，供后续回响触发器接着打。
    /// </summary>
    private void DoHookEchoAttack(HookTrigger t, HookContext ctx)
    {
        HeroUnit hero = ctx.Hero;
        if (hero == null || !hero.IsAlive)
        {
            return;
        }
        Monster target = hero.EchoTarget;
        if (target == null || !IsInstanceValid(target) || target.IsDead)
        {
            target = FindTargetFor(hero, hero.BasicAttackCanHitAir);
        }
        if (target == null)
        {
            hero.EchoTarget = null;
            return;
        }
        hero.EchoTarget = target;
        if (hero.IsMelee)
        {
            bool crit;
            float dmg = hero.ApplyCrit(hero.DamageAgainst(target) * t.P1 * hero.SkillPowerMul, out crit);
            target.TakeDamage(dmg, hero, DamageStyle.Normal, crit);
            BattleAudio.HitMelee();
            OnBasicAttackHit(hero, target, dmg);
        }
        else
        {
            SpawnMissile(hero, target, t.P1 * hero.SkillPowerMul);
        }
        BattleAudio.SkillEcho();
        if (target.IsDead)
        {
            hero.EchoTarget = FindTargetFor(hero, hero.BasicAttackCanHitAir);
        }
    }

    /// <summary>陨星：替代本次普攻，对目标周围 P1 范围造成 普攻 × P2 × 技能增幅 的伤害；冷却 = 触发器 Cooldown × 英雄陨星冷却倍率。</summary>
    private void DoHookMeteorStrike(HookTrigger t, HookContext ctx)
    {
        HeroUnit hero = ctx.Hero;
        if (hero == null || ctx.Target == null || !IsInstanceValid(ctx.Target))
        {
            return;
        }
        float dmg = hero.DamageAgainst(ctx.Target) * t.P2 * hero.SkillPowerMul;
        CastMeteor(hero, ctx.Target, dmg, t.P1);
        t.ReadyAt = _hooks.Now + t.Cooldown * hero.MeteorCooldownMul;
        ctx.Handled = true;
    }

    /// <summary>护盾类技能：核心受击时全体存活英雄 +P1 护盾（上限 P2）。</summary>
    private void DoHookShieldAll(HookTrigger t)
    {
        for (int h = 0; h < _heroes.Count; h++)
        {
            if (_heroes[h] != null && _heroes[h].IsAlive)
            {
                _heroes[h].AddShield(t.P1, t.P2);
            }
        }
        BattleAudio.SkillWard();
        TinyLog.Info("Battle", t.Text + "：核心受击，全体存活英雄 +" + t.P1 + " 护盾（上限 " + t.P2 + "）");
    }

    /// <summary>嗜血：击杀者（ctx.Hero）回复自身最大生命 × P1。</summary>
    private void DoHookHealSelfPct(HookTrigger t, HookContext ctx)
    {
        HeroUnit hero = ctx.Hero;
        if (hero == null || !hero.IsAlive)
        {
            return;
        }
        hero.Heal(hero.MaxHp * t.P1);
    }

    // ============================ 商店货品类动作 ============================

    private void ForEachHeroBuffDamage(float percent)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].AddDamagePercent(percent);
        }
    }

    private void ForEachHeroBuffAttackSpeed(float percent)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].AddAttackSpeedPercent(percent);
        }
    }

    private void ForEachHeroBuffDamageReduction(float percent)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].AddDamageTakenReduction(percent);
        }
    }

    private void ForEachHeroAddMaxHp(float amount)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].AddMaxHp(amount, true);
        }
    }

    private void ForEachHeroReduceRespawn(float seconds)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].ReduceRespawnTime(seconds);
        }
    }

    /// <summary>回复类货品：全体存活英雄回复 P1 点；P2 = 1 时吃全局天赋「回复强化」。查不到血量的英雄（理论上没有）按满血处理跳过。</summary>
    private void DoHookHealAll(HookTrigger t)
    {
        float healMul = 1f;
        if (t.P2 > 0.5f)
        {
            healMul = 1f + GlobalTalentValue("g_heal_boost");
        }
        for (int i = 0; i < _heroes.Count; i++)
        {
            _heroes[i].Heal(t.P1 * healMul);
        }
    }

    /// <summary>血契秘石：上阵上限 +1（3 → 4，限 1 件），并标记本局已拿诅咒遗物（商店不再出第二件）。</summary>
    private void DoHookExpandPartyLimit(HookTrigger t)
    {
        _curseRelicOwned = true;
        _maxHeroes = Mathf.Min(BattleTuning.MaxHeroes + 1, _maxHeroes + (int)t.P1);
        TinyLog.Info("Battle", "诅咒遗物「" + t.Text + "」：上阵上限 +" + (int)t.P1 + "（当前 " + _heroes.Count + "/" + _maxHeroes + "）");
        UpdateHud();
    }

    /// <summary>血契秘石诅咒：现有全体英雄最大生命 ×P1、伤害 ×P2。</summary>
    private void DoHookShrinkAllHeroes(HookTrigger t)
    {
        for (int i = 0; i < _heroes.Count; i++)
        {
            if (_heroes[i] != null && IsInstanceValid(_heroes[i]))
            {
                _heroes[i].ShrinkMaxHp(t.P1);
                _heroes[i].ShrinkDamage(t.P2);
            }
        }
        TinyLog.Info("Battle", "诅咒遗物「" + t.Text + "」：全体英雄最大生命 ×" + t.P1.ToString("0.00") + "（"
            + Mathf.RoundToInt((t.P1 - 1f) * 100f) + "%）/ 伤害 ×" + t.P2.ToString("0.00") + "（" + Mathf.RoundToInt((t.P2 - 1f) * 100f) + "%）");
    }

    /// <summary>血契秘石：之后新上阵的英雄同吃诅咒（HeroJoined 钩子，ctx.Hero = 新英雄）。</summary>
    private void DoHookShrinkHero(HookTrigger t, HookContext ctx)
    {
        HeroUnit hero = ctx.Hero;
        if (hero == null || !IsInstanceValid(hero))
        {
            return;
        }
        hero.ShrinkMaxHp(t.P1);
        hero.ShrinkDamage(t.P2);
        TinyLog.Info("Battle", "诅咒遗物「" + t.Text + "」：新上阵英雄 " + hero.HeroName + " 同样最大生命 ×" + t.P1.ToString("0.00")
            + "、伤害 ×" + t.P2.ToString("0.00"));
    }
}
