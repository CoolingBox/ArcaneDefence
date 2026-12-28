// 文件：Hooks/HookAction.cs
// 描述：Hooks 触发器系统的「动作」枚举 —— 触发器命中后要做什么。
//       参数统一走 HookTrigger.P1~P4（含义逐条写在注释里），由 BattleScene.ExecuteHookAction 执行。
//       新增动作只需：这里加一项 + ExecuteHookAction 加一个 case + HookCatalog 里挂到某个事件上。

/// <summary>触发器动作（参数 P1~P4 的含义见每项注释）。</summary>
public enum HookAction
{
    // ============================ 命中 / 出手类（技能、传说装备） ============================

    /// <summary>范围减速：以 ctx.CenterX 为心。P1 = 半径；P2 = 减速后移速倍率；P3 = 持续秒数。（霜环术 / 永冻领域 / 静电场）</summary>
    SlowAround,

    /// <summary>范围伤害：以 ctx.CenterX 为心。P1 = 半径；P2 = 伤害倍率（× ctx.Damage）；P3 = 1 时吃技能增幅（SkillPowerMul）；P4 = 1 时可对空。
    /// Style = "fire" 炎爆系 / "chain" 雷罚系（决定特效配色、音效、跳字样式与日志措辞）。</summary>
    AreaDamage,

    /// <summary>追加一次攻击：P1 = 伤害倍率（× 普攻）。近战即时命中并再触发命中钩子；远程补一枚飞弹。（回响类技能）</summary>
    EchoAttack,

    /// <summary>陨星：替代本次普攻，对 ctx.Target 周围 P1 范围造成 普攻 × P2 × 技能增幅 的伤害；
    /// 冷却 = 触发器 Cooldown × 英雄陨星冷却倍率（天赋 / 装备），执行后把 ctx.Handled 置 true。</summary>
    MeteorStrike,

    /// <summary>全体存活英雄加护盾：+P1（上限 P2）。（护身符文等 ward 类技能）</summary>
    ShieldAll,

    /// <summary>触发者（ctx.Hero）回复最大生命 × P1。（传说「嗜血」）</summary>
    HealSelfPct,

    // ============================ 商店货品类（ItemBought / 持续监听） ============================

    /// <summary>全体在场英雄伤害 +P1。（余烬棱镜 0.20 / 力量药剂 0.15）</summary>
    BuffAllDamage,

    /// <summary>全体在场英雄攻速 +P1。（疾风沙漏 0.15 / 迅捷卷轴 0.10）</summary>
    BuffAllAttackSpeed,

    /// <summary>全体在场英雄受到的伤害 -P1。（荆棘徽记 0.15）</summary>
    BuffAllDamageReduction,

    /// <summary>全体在场英雄最大生命 +P1，并回复等量生命。（生命药剂 15）</summary>
    BuffAllMaxHp,

    /// <summary>全体在场英雄重生时间 -P1 秒。（复苏之泉 5）</summary>
    ReduceAllRespawnTime,

    /// <summary>核心耐久上限 +P1，并回复 P1 点。（核心加固 2）</summary>
    CoreAddMaxHp,

    /// <summary>核心回复 P1 点耐久。（核心修补 3）</summary>
    CoreRepair,

    /// <summary>全体存活英雄回复 P1 点生命；P2 = 1 时吃全局天赋「回复强化」。（治疗药水 40 / 急救绷带 15）</summary>
    HealAll,

    /// <summary>余烬 +P1。（丰饶水晶：击杀时 +1）</summary>
    GainEmber,

    /// <summary>上阵英雄上限 +P1（并标记本局已拿诅咒遗物）。（血契秘石）</summary>
    ExpandPartyLimit,

    /// <summary>全体存活英雄：最大生命 ×P1、伤害 ×P2。（血契诅咒：0.75 / 0.90）</summary>
    ShrinkAllHeroes,

    /// <summary>离店后立刻弹一次额外三选一招募。（血契秘石）</summary>
    GrantExtraRecruit,

    /// <summary>单个英雄（ctx.Hero，HeroJoined 用）：最大生命 ×P1、伤害 ×P2。（血契：后招英雄同吃诅咒）</summary>
    ShrinkHero,
}
