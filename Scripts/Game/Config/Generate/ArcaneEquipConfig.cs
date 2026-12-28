using TinyFramework;
public class ArcaneEquipConfig : BaseConfig
{
	/// <summary> 词条 id（主词条 main_* 按槽位固定；副词条 sub_* 随机抽） </summary>
	public string Key;
	/// <summary> 类型：MainWeapon / MainHelm / MainArmor / MainBoots / MainTrinket / MainEmblem（槽位主词条）/ Sub（副词条池） </summary>
	public string Kind;
	/// <summary> 词条名（界面显示，如 攻击 / 生命 / 攻速） </summary>
	public string Name;
	/// <summary> 词条说明（X 为数值；界面拼成「攻击 +11.9%」或「护甲 +3.3」） </summary>
	public string Desc;
	/// <summary> ilvl 1 时的基础值（百分比词条=百分点 4=4%；护甲=固定减伤点数） </summary>
	public float BaseValue;
	/// <summary> 每 +1 物品等级增加的百分点 </summary>
	public float PerIlvl;
	/// <summary> 副词条抽取权重（主词条填 0） </summary>
	public float Weight;
	/// <summary> 1 = 增益（+X%）/ -1 = 减免类（-X%） </summary>
	public int Sign;
}