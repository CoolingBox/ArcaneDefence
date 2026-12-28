using TinyFramework;
public class EquipQualityConfig : BaseConfig
{
	/// <summary> 品质名 </summary>
	public string Quality;
	/// <summary> 主词条数值倍率 </summary>
	public float MainMult;
	/// <summary> 副词条数下限 </summary>
	public int SubAffixMin;
	/// <summary> 副词条数上限 </summary>
	public int SubAffixMax;
	/// <summary> 是否带特效 </summary>
	public bool HasSpecial;
}