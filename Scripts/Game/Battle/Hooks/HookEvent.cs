// 文件：Hooks/HookEvent.cs
// 描述：战斗 Hooks 触发器系统的「钩子事件」枚举 —— 战斗里所有可被监听的时间点。
//       统一口径：任何技能 / 遗物 / 传说装备特效 = 「监听某个 HookEvent + 条件（概率 / 冷却） + 一个 HookAction 动作」，
//       定义全部集中在 HookCatalog，战斗侧只在对应时机 Emit，不再按 id / Effect 写 if。

/// <summary>钩子事件（触发时机）。命名不带 On 前缀；ctx 上携带该事件关心的上下文。</summary>
public enum HookEvent
{
    BattleStart,        // 战斗开始（Setup 末尾、首发英雄已上阵）
    WaveStarted,        // 一波开始出怪（ctx.IntValue = 波数，1 起）
    WaveCleared,        // 一波清场（ctx.IntValue = 刚清掉的波数，1 起）
    HeroJoined,         // 英雄上阵：首发 / 招募 / 血契额外招募（ctx.Hero = 新英雄）
    HeroAttackCast,     // 英雄普攻出手（出手动作已发生；回响类技能挂这里）
    HeroAttackHit,      // 普攻命中一个目标（ctx.Hero 攻击者 / ctx.Target 目标 / ctx.Damage 本次伤害 / ctx.CenterX 目标 x）
    BeforeHeroAttack,   // 出手前：允许触发器「接管」这次攻击（陨星：替代普攻；动作把 ctx.Handled 置 true）
    MonsterKilled,      // 魔物被击杀（ctx.Hero = 击杀者，可能为空；ctx.Target = 被击杀魔物）
    MonsterReachedCore, // 魔物摸到核心（ctx.Target = 漏过的魔物；ctx.IntValue = 原本要扣的核心耐久）
    HeroDied,           // 英雄阵亡（ctx.Hero）
    HeroRespawned,      // 英雄重生（ctx.Hero）
    HeroLevelUp,        // 英雄升级（ctx.Hero；ctx.IntValue = 新等级）
    SkillLearned,       // 英雄学会一个技能（ctx.Hero；ctx.ItemId = 技能 id）
    ItemBought,         // 商店买到一件货品（ctx.ItemId = 货品 id；购买当场生效的触发器结算完即注销）
}
