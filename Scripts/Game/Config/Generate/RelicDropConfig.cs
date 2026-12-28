using TinyFramework;
public class RelicDropConfig : BaseConfig
{
	/// <summary> 来源 Normal/Elite/Boss </summary>
	public string Source;
	/// <summary> 是否保底触发 </summary>
	public bool Guaranteed;
	/// <summary> 三选一候选数(非保底为1) </summary>
	public int ChoiceCount;
	/// <summary> 普通权重 </summary>
	public int WCommon;
	/// <summary> 精良权重 </summary>
	public int WUncommon;
	/// <summary> 稀有权重 </summary>
	public int WRare;
	/// <summary> 史诗权重 </summary>
	public int WEpic;
	/// <summary> 传说权重 </summary>
	public int WLegend;
}