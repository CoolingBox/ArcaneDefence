using TinyFramework;
public class RelicEffectConfig : BaseConfig
{
	/// <summary> 所属遗物 RelicConfig.Id </summary>
	public int RelicId;
	/// <summary> 效果原语(见设计文档) </summary>
	public string EffectType;
	/// <summary> 参数A(倍率/点数,负值=惩罚) </summary>
	public float ParamA;
	/// <summary> 参数B(阈值/层数上限,无则0) </summary>
	public float ParamB;
	/// <summary> 作用目标 All/Physical/Arcane/Ice/Thunder/Holy/Fire </summary>
	public string Target;
}