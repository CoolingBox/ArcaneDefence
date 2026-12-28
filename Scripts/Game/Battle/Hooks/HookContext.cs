// 文件：Hooks/HookContext.cs
// 描述：一次钩子派发携带的上下文（每次 Emit 新建一个，嵌套派发互不干扰）。

/// <summary>钩子上下文：事件 + 参与单位 + 数值。字段按事件按需填，未用到的保持默认值。</summary>
public sealed class HookContext
{
    public HookEvent Event;     // 本次派发的事件（Emit 时写入）
    public HeroUnit Hero;       // 主体英雄：击杀者 / 命中者 / 出手者 / 新上阵英雄 / 升级者；与英雄无关的事件为 null
    public Monster Target;      // 目标魔物：被命中的 / 被击杀的 / 漏过防线的
    public float Damage;        // 本次伤害数值（HeroAttackHit）
    public float CenterX;       // 范围效果中心 x（命中类默认取 Target 的 x，派发时快照，防目标后续被击杀失效）
    public string ItemId = "";  // 货品 id（ItemBought）/ 技能 id（SkillLearned）
    public int IntValue;        // 事件附带整数：波数 / 新等级 / 核心伤害
    public bool Handled;        // BeforeHeroAttack：本次攻击已被触发器接管（跳过普攻）
}
