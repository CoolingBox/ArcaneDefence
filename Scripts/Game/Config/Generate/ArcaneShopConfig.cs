using TinyFramework;
public class ArcaneShopConfig : BaseConfig
{
	/// <summary> 货品 id（决定 ApplyEffect 分支，如 relic_prism / heal_potion） </summary>
	public string Key;
	/// <summary> 名称 </summary>
	public string Name;
	/// <summary> 类别（遗物 / 诅咒遗物 / 增强英雄 / 加强基地 / 回复；诅咒遗物每局限拿 1 件） </summary>
	public string Category;
	/// <summary> 说明（商店卡面文案） </summary>
	public string Desc;
	/// <summary> 价格（余烬） </summary>
	public int Price;
}