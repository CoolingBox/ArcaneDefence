using TinyFramework;
public class ArcaneEquipDropConfig : BaseConfig
{
	/// <summary> 来源：Normal（波次串不含 H/B）/ Elite（含 H）/ Boss（含 B） </summary>
	public string Source;
	/// <summary> 清场后触发掉落的概率（普通 0.30；精英 / Boss 必掉 1.0） </summary>
	public float Chance;
	/// <summary> 保底品质名（与 EquipQualityConfig.Quality 对应；低于此品质权重按 0 处理） </summary>
	public string MinQuality;
	/// <summary> 触发时掉几件（普通 1 / 精英 2 / Boss 3；6 槽时代提高供给） </summary>
	public int Count;
	/// <summary> 每件成为套装件的概率（普通 0.20 / 精英 0.35 / Boss 0.50） </summary>
	public float SetChance;
	/// <summary> 普通品质权重 </summary>
	public int WCommon;
	/// <summary> 精良品质权重 </summary>
	public int WUncommon;
	/// <summary> 稀有品质权重 </summary>
	public int WRare;
	/// <summary> 史诗品质权重 </summary>
	public int WEpic;
	/// <summary> 传说品质权重 </summary>
	public int WLegend;
}