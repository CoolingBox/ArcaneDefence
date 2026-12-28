using TinyFramework;
public class MonsterConfig : BaseConfig
{
	/// <summary> 工程id(对齐aseprite_manifest) </summary>
	public string MonsterKey;
	/// <summary> 中文名 </summary>
	public string Name;
	/// <summary> 档位 Normal/Elite/Boss </summary>
	public string Tier;
	/// <summary> 第1波基准气血(波次内按1.075^(n-1)放大) </summary>
	public int HpAtWave1;
	/// <summary> 第1波基准攻击 </summary>
	public float AtkAtWave1;
	/// <summary> 攻击间隔(秒) </summary>
	public float AtkInterval;
	/// <summary> 移速(逻辑像素/秒) </summary>
	public float MoveSpeed;
	/// <summary> 护甲 </summary>
	public int Armor;
	/// <summary> 机制标记 </summary>
	public string Trait;
	/// <summary> 机制参数1 </summary>
	public float TraitValue1;
	/// <summary> 机制参数2 </summary>
	public float TraitValue2;
}