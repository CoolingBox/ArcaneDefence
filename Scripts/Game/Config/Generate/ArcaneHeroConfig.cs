using TinyFramework;
public class ArcaneHeroConfig : BaseConfig
{
	/// <summary> 英雄 id（与美术目录 / 存档一致，如 ethereal_wizard） </summary>
	public string Key;
	/// <summary> 中文名 </summary>
	public string Name;
	/// <summary> 定位（选人卡副标题，如「后排 · 奥术输出」） </summary>
	public string Role;
	/// <summary> 选人卡一句话说明 </summary>
	public string Blurb;
	/// <summary> 普攻是否远程（true=远程普攻可对空；false=近战瞬发挥砍不可对空） </summary>
	public bool AttackIsRanged;
	/// <summary> 普攻动画名（SpriteFrames 里的动画，如 atk / basic_attack / stabs） </summary>
	public string AttackAnim;
	/// <summary> 攻击距离：远程=普攻射程 / 近战=近战攻击范围（逻辑像素，从站位 x 向右量） </summary>
	public float AttackRange;
	/// <summary> 伤害人数：普攻一次最多命中几只（远程 1；近战 1~3） </summary>
	public int AttackMaxTargets;
	/// <summary> 阻挡人数：同时最多挡几只地面怪（远程 1；近战 1~3） </summary>
	public int BlockCount;
	/// <summary> 重量：对抗击退（实际击退 = 魔物基础击退 × 魔物重量 ÷ 英雄重量） </summary>
	public float Weight;
	/// <summary> 教学推荐位（选人界面高亮，灰须法师 true） </summary>
	public bool Recommended;
	/// <summary> 解锁顺序（1 起；解锁条件按此顺序判断） </summary>
	public int UnlockOrder;
	/// <summary> 解锁条件：历史最高到达波数 ≥ 此值（0 = 不看此项） </summary>
	public int UnlockWave;
	/// <summary> 解锁条件：已完成结算局数 ≥ 此值（0 = 不看此项） </summary>
	public int UnlockRuns;
	/// <summary> 阵亡后原地重生倒计时（秒） </summary>
	public float RespawnTime;
	/// <summary> 基础最大生命（Lv.1，未计局外天赋/装备/局内等级） </summary>
	public float BaseHp;
	/// <summary> 普攻每段基础伤害（Lv.1；连击按段计、齐射按箭计） </summary>
	public float AttackDamage;
	/// <summary> 普攻出手间隔（秒） </summary>
	public float AttackInterval;
	/// <summary> 普攻形态：bolt 追踪弹 / pierce 穿透箭 / volley 齐射 / frost 冰弹减速 / chain 连锁闪电 / heal 治疗弹 / melee 近战挥砍 / combo 近战连击 / wave 剑气 </summary>
	public string AttackKind;
	/// <summary> 形态参数：穿透数 / 齐射箭数 / 连锁跳数 / 连击段数 / 剑气穿透数（bolt/frost/heal/melee 填 1） </summary>
	public int AttackCount;
	/// <summary> 后续段 / 跳 / 穿透的伤害倍率（1 = 不衰减；0.6 = 每多命中一个 ×0.6） </summary>
	public float AttackFalloff;
	/// <summary> 命中后目标移速倍率（1 = 不减速；0.75 = 减速 25%） </summary>
	public float AttackSlow;
	/// <summary> 命中减速持续（秒） </summary>
	public float AttackSlowTime;
	/// <summary> 治疗弹：治疗量 = 本次伤害 × 此值（0 = 不治疗） </summary>
	public float HealRatio;
	/// <summary> 自动站位线：front 上前线（更靠前、更早接触怪物）/ back 站后排；留空按 AttackIsRanged 兜底（近战 front、远程 back）。同线内按配置顺序（UnlockOrder，即本表行序）排：front 顺序靠前者更靠前，back 顺序靠前者更靠后 </summary>
	public string Line;
}