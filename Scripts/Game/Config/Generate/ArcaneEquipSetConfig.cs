using TinyFramework;
public class ArcaneEquipSetConfig : BaseConfig
{
	/// <summary> 套装 id（存进 EquipItem.SetKey；如 astral） </summary>
	public string Key;
	/// <summary> 套装名（界面显示，如 星界套） </summary>
	public string Name;
	/// <summary> 套装包含的槽位下标（竖线分隔，0武器 1头盔 2护甲 3靴子 4饰品 5徽记；恰好 3 件） </summary>
	public string Slots;
	/// <summary> 2 件效果：词条 key（沿用 ArcaneEquipConfig 的 key，如 sub_atk） </summary>
	public string Bonus2Key;
	/// <summary> 2 件效果数值（百分点，8 = +8%） </summary>
	public float Bonus2Value;
	/// <summary> 3 件效果：词条 key </summary>
	public string Bonus3Key;
	/// <summary> 3 件效果数值（百分点） </summary>
	public float Bonus3Value;
}