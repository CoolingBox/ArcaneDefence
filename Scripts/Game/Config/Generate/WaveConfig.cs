using TinyFramework;
public class WaveConfig : BaseConfig
{
	/// <summary> 类型 Normal/Elite/Boss </summary>
	public string WaveType;
	/// <summary> 波次总有效血预算=400×1.10^(n-1) </summary>
	public int BudgetEhp;
	/// <summary> 当波普通怪单体气血=100×1.075^(n-1) </summary>
	public int UnitHp;
	/// <summary> 普通怪数量 </summary>
	public int SpawnCount;
	/// <summary> 精英id(无则None) </summary>
	public string EliteKey;
	/// <summary> Boss id(无则None) </summary>
	public string BossKey;
	/// <summary> 普通怪候选池，竖线分隔 </summary>
	public string[] MonsterPool;
	/// <summary> 出怪间隔(秒) </summary>
	public float SpawnInterval;
}