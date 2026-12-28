using TinyFramework;
public class ArcaneWaveConfig : BaseConfig
{
	/// <summary> 出怪顺序字符串：S=绿史莱姆 G=虚空幽灵(飞行) K=幽灵骷髅 H=重甲骑士(精英) B=雷特比约恩(Boss)；2026-12-23 新增 A=蓝史莱姆 P=紫史莱姆 Y=黄史莱姆 R=红蘑菇 M=黄红蘑菇 O=矛哥布林 Z=维京僵尸 D=死亡史莱姆 J=恶魔兔(精英) </summary>
	public string Spawns;
	/// <summary> 出怪间隔（秒） </summary>
	public float Interval;
	/// <summary> 当波基准血量（各怪再乘 MonsterDef.HpMul） </summary>
	public float Hp;
	/// <summary> 当波基准移速（各怪再乘 MonsterDef.SpeedMul） </summary>
	public float Speed;
}