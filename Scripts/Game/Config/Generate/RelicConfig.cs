using TinyFramework;
public class RelicConfig : BaseConfig
{
	/// <summary> 工程id </summary>
	public string RelicKey;
	/// <summary> 中文名 </summary>
	public string Name;
	/// <summary> 稀有度 Common/Uncommon/Rare/Epic/Legendary </summary>
	public string Rarity;
	/// <summary> 可否重复获取叠加 </summary>
	public bool Stackable;
	/// <summary> 最大叠加层数(不可叠加为1) </summary>
	public int MaxStack;
	/// <summary> 效果文案(占位,数值以效果表为准) </summary>
	public string Desc;
}