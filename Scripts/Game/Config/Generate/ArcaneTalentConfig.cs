using TinyFramework;
public class ArcaneTalentConfig : BaseConfig
{
	/// <summary> 天赋 id（全局 g_* / 英雄 h_*；代码按 Key 结算效果） </summary>
	public string Key;
	/// <summary> 页签：Global=全局天赋页 / Hero=英雄天赋页（每英雄各一页，节点共用） </summary>
	public string Page;
	/// <summary> 分支（全局：防线 / 运营 / 抉择；英雄：本命 / 战技 / 传承） </summary>
	public string Branch;
	/// <summary> 天赋名（卡片标题） </summary>
	public string Name;
	/// <summary> 效果说明（每级，卡片副标题；≤ 18 个汉字） </summary>
	public string Desc;
	/// <summary> 最高等级（每级消耗 1 点） </summary>
	public int MaxLevel;
	/// <summary> 每级数值（绝对值；百分比用 0.06 = 6%） </summary>
	public float ValuePerLevel;
	/// <summary> 是否百分比显示（true → 显示为 +6%；false → +1点 / +2余烬） </summary>
	public bool IsPercent;
	/// <summary> 非百分比时的单位后缀（点 / 次 / 余烬；空串=无单位） </summary>
	public string Suffix;
	/// <summary> 显示与结算方向（1=增益为正 / -1=减免类，显示为 -4%） </summary>
	public int Sign;
}