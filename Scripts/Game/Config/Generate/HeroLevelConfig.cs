using TinyFramework;
public class HeroLevelConfig : BaseConfig
{
	/// <summary> 升到下一级所需经验(满级为0) </summary>
	public int XpToNext;
	/// <summary> 主属性倍率=1.08^(L-1) </summary>
	public float AtkMult;
	/// <summary> 气血倍率=1.06^(L-1) </summary>
	public float HpMult;
	/// <summary> 射程倍率=1.01^(L-1) </summary>
	public float RangeMult;
	/// <summary> 累计三选一次数 </summary>
	public int PickCount;
	/// <summary> 本级是否触发三选一 </summary>
	public bool IsPickLevel;
}