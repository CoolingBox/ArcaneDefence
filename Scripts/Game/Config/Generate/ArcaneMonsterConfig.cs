using TinyFramework;
public class ArcaneMonsterConfig : BaseConfig
{
	/// <summary> 素材目录名（monster/<Key>/<Key>_frames.tres） </summary>
	public string Key;
	/// <summary> 怪种枚举名（SlimeGreen / VoidGhost / Skeleton / HeavyKnight / Wretchbjorn） </summary>
	public string Kind;
	/// <summary> 中文名 </summary>
	public string Name;
	/// <summary> 是否飞行（不被阻挡、不咬英雄，直飞核心） </summary>
	public bool Flying;
	/// <summary> 原画缩放（× BattleTuning.WorldScale=3） </summary>
	public float BaseScale;
	/// <summary> 源像素：画布中心 → 身体中心 x </summary>
	public float CenterOffsetX;
	/// <summary> 源像素：画布中心 → 身体中心 y </summary>
	public float CenterOffsetY;
	/// <summary> 源像素：画布中心 → 脚底 y（地面怪贴地） </summary>
	public float FootOffsetY;
	/// <summary> 逻辑像素：飞行怪身体中心离地高度 </summary>
	public float HoverHeight;
	/// <summary> 飞行浮动幅度（逻辑像素） </summary>
	public float BobAmp;
	/// <summary> 浮动角速度（弧度/秒） </summary>
	public float BobSpeed;
	/// <summary> 移动动画名 </summary>
	public string MoveAnim;
	/// <summary> 攻击动画名（空 = 不攻击） </summary>
	public string AttackAnim;
	/// <summary> 受击动画名 </summary>
	public string HurtAnim;
	/// <summary> 死亡动画名 </summary>
	public string DeathAnim;
	/// <summary> 每次近战咬的伤害 </summary>
	public float AttackDamage;
	/// <summary> 攻击间隔（秒） </summary>
	public float AttackInterval;
	/// <summary> 停下后第一口的前摇（秒） </summary>
	public float FirstAttackDelay;
	/// <summary> 血量 = 当波基准 × 此值 </summary>
	public float HpMul;
	/// <summary> 移速 = 当波基准 × 此值 </summary>
	public float SpeedMul;
	/// <summary> 抵达基地线扣几点核心耐久（Boss 5） </summary>
	public int CoreDamage;
	/// <summary> 死亡动画时长（秒） </summary>
	public float DeathTime;
	/// <summary> 击杀经验 = 当波基准经验 × 此值 </summary>
	public float XpMul;
	/// <summary> 基础击退（对重量 1 英雄的击退像素；0 = 不击退） </summary>
	public float Knockback;
	/// <summary> 重量（击退折算的分母项；越重打退英雄越远） </summary>
	public float Weight;
	/// <summary> 是否精英（日志标注） </summary>
	public bool Elite;
	/// <summary> 是否 Boss（日志标注） </summary>
	public bool Boss;
}