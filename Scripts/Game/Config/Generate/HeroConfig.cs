using TinyFramework;
public class HeroConfig : BaseConfig
{
	/// <summary> 工程id(对齐HeroCatalog/aseprite_manifest) </summary>
	public string HeroKey;
	/// <summary> 中文名 </summary>
	public string Name;
	/// <summary> 建议槽位 Front/Back </summary>
	public string Slot;
	/// <summary> 伤害元素 Physical/Arcane/Ice/Thunder/Holy/Fire </summary>
	public string Element;
	/// <summary> 1级气血 </summary>
	public int Hp;
	/// <summary> 1级攻击 </summary>
	public float Atk;
	/// <summary> 攻击间隔(秒) </summary>
	public float AtkInterval;
	/// <summary> 射程(逻辑像素) </summary>
	public int RangePx;
	/// <summary> 护甲 </summary>
	public int Armor;
	/// <summary> 暴击率(0-1) </summary>
	public float CritRate;
	/// <summary> 暴击倍率 </summary>
	public float CritDmg;
	/// <summary> 每次攻击基础目标数 </summary>
	public int TargetCount;
	/// <summary> 副目标伤害比例(0-1) </summary>
	public float SplashRatio;
	/// <summary> 减速幅度(0-1) </summary>
	public float SlowPercent;
	/// <summary> 减速持续(秒) </summary>
	public float SlowTime;
	/// <summary> 单次治疗量 </summary>
	public int HealAmount;
	/// <summary> 治疗间隔(秒) </summary>
	public float HealInterval;
	/// <summary> 机制标记 </summary>
	public string Trait;
	/// <summary> 机制参数1 </summary>
	public float TraitValue1;
}