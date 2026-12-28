// 文件：Hooks/HookTrigger.cs
// 描述：一条触发器定义 + 运行时状态。由 HookCatalog 按「技能 / 商店货品 / 传说特效」构造，注册进 HookBus。
//       字段含义：
//         Id / Text       唯一标识（skill:<id> / relic:<id> / legend:<key>）与显示名（日志用）
//         Event / Action  监听哪个钩子事件、命中后执行哪个动作
//         Chance          触发概率（0~1；1 = 必触发；概率掷骰每次派发都做）
//         Cooldown        冷却秒数（0 = 无冷却；冷却按 HookBus.Now 时间轴，暂停时冻结）
//         P1..P4          动作参数（含义见 HookAction 各条注释）
//         Style           动作样式（目前仅 AreaDamage 用：fire / chain）
//         BoundHero       绑定英雄：技能 / 传说装备 = 该英雄；遗物 = null（战场级，任何英雄都生效）
//         OneShot         触发一次后自动注销（购买当场生效的货品）
//         ReadyAt         冷却结束时刻（HookBus.Now 时间轴）
//         Removed         已从总线注销（快照遍历时跳过）

/// <summary>一条触发器（定义 + 运行时状态）。</summary>
public sealed class HookTrigger
{
    public string Id = "";
    public string Text = "";
    public HookEvent Event;
    public HookAction Action;
    public float Chance = 1f;
    public float Cooldown;
    public float P1;
    public float P2;
    public float P3;
    public float P4;
    public string Style = "";
    public HeroUnit BoundHero;
    public bool OneShot;
    public double ReadyAt;
    public bool Removed;
}
