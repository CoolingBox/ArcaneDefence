using TinyFramework;
public class ArcaneSkillConfig : BaseConfig
{
	/// <summary> 技能 id（frost_ring / fire_burst / spell_echo / ward_rune / meteor） </summary>
	public string Key;
	/// <summary> 名称 </summary>
	public string Name;
	/// <summary> 类型（控制 / 爆发 / 回响 / 防护 / 终极） </summary>
	public string Kind;
	/// <summary> 说明（三选一卡面文案） </summary>
	public string Desc;
	/// <summary> 对空标签：该技能能否打飞行怪（与英雄普攻类型无关） </summary>
	public bool CanHitAir;
	/// <summary> 可出现的等级（1 起；陨星 9） </summary>
	public int MinLevel;
	/// <summary> 前置：需先学会的其它技能数（陨星 2） </summary>
	public int NeedOwnedSkills;
	/// <summary> 是否终极技（需前置） </summary>
	public bool Ultimate;
	/// <summary> 霜环术：半径（逻辑像素） </summary>
	public float FrostRadius;
	/// <summary> 霜环术：减速后移速倍率（0.65 = 移速 -35%） </summary>
	public float FrostSlow;
	/// <summary> 霜环术：减速持续（秒） </summary>
	public float FrostDuration;
	/// <summary> 炎爆：触发概率（0.25 = 25%） </summary>
	public float FireChance;
	/// <summary> 炎爆：半径（逻辑像素） </summary>
	public float FireRadius;
	/// <summary> 炎爆：伤害 = 本次普攻 × 此值 </summary>
	public float FireDamageMul;
	/// <summary> 法术回响：追加概率（0.30 = 30%） </summary>
	public float EchoChance;
	/// <summary> 法术回响：追加飞弹伤害 = 普攻 × 此值 </summary>
	public float EchoDamageMul;
	/// <summary> 护身符文：核心每受击一次，全体存活英雄获得护盾点数 </summary>
	public float WardShield;
	/// <summary> 护身符文：护盾上限 </summary>
	public float WardShieldCap;
	/// <summary> 陨星：冷却（秒） </summary>
	public float Cooldown;
	/// <summary> 陨星：半径（逻辑像素） </summary>
	public float MeteorRadius;
	/// <summary> 陨星：伤害 = 普攻 × 此值 </summary>
	public float MeteorDamageMul;
	/// <summary> 所属英雄 id（* = 通用池，所有英雄可抽；heroId = 仅该英雄专属池） </summary>
	public string Owner;
	/// <summary> 效果类型：slow_ring 命中减速环 / burst 命中概率范围爆发 / echo 出手概率追加一次攻击 / ward 核心受击全体护盾 / meteor 普攻改为范围陨星 </summary>
	public string Effect;
}