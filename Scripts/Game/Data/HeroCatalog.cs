// 文件：HeroCatalog.cs
// 描述：英雄目录（《奥术防线》英雄池）+ 解锁规则 + 体型数据读取。
//       名字、定位与 Tools/aseprite_manifest.json 对齐；卡片上的一句话文案、「推荐」标记与解锁条件在这里维护。
//       解锁规则：英雄按数组顺序逐个解锁（UnlockOrder 1..12），条件只有两种进度量——
//         · UnlockRuns  已完成结算的局数（ProgressData.RunsFinished）
//         · UnlockWave  历史最高到达波数（ProgressData.MaxWaveReached）
//       只解锁灰须法师时（首次游玩），主菜单直接默认老头开局不弹选人（见 MainMenuPanel.OnStartPressed）；
//       解锁两位以上才会出现首发选人界面，候选与招募三选一都只从「已解锁」里抽，未解锁英雄不会出现在任何候选里。
//       体型不写死在 C# 里：运行时读 Resources/Art/Characters/hero_visual.json
//       （Tools/build_hero_visual.gd 量出来的 display_scale / foot_offset_y / center_offset_x）。

using System.Collections.Generic;
using Godot;
using TinyFramework;

/// <summary>英雄基础信息（展示 + 解锁）。</summary>
public sealed class HeroInfo
{
    public string Id;
    public string Name;        // 中文全名（如「灰须法师」）
    public string Role;        // 定位（如「后排 · 奥术输出」）
    public string Blurb;       // 卡片上的一句话说明
    public bool AttackIsRanged; // 普攻是否为远程：远程普攻能对空，近战普攻不能对空（只描述普攻；技能各自带对空标签，见 HeroUnit）
    public string AttackAnim;   // 普攻动作在 SpriteFrames 里的动画名（各素材命名不统一：atk / basic_attack / bow_attack…）
    public float AttackRange;   // 攻击距离：远程 = 普攻射程；近战 = 近战攻击范围（都从站位 x 向右量；每级 +1%）
    public int AttackMaxTargets; // 普攻一次最多伤害几个目标（远程暂 1；近战 1~3）
    public int BlockCount;      // 阻挡人数：同时最多挡几只地面怪（远程暂 1；近战 1~3：[PLACEHOLDER · 待验证]）
    public float Weight;        // 重量：对抗击退（实际击退 = 魔物基础击退 × 魔物重量 ÷ 英雄重量；越重被打退越少）[PLACEHOLDER · 待验证]
    public bool Recommended;   // 教学推荐位（灰须法师）
    public int UnlockOrder;    // 解锁顺序 1..12（1 = 初始英雄）
    public int UnlockWave;     // 历史最高到达波数达到此值解锁；0 = 不看波数
    public int UnlockRuns;     // 完成结算局数达到此值解锁；0 = 不看局数
    public float RespawnTime;  // 阵亡后原地重生倒计时（秒）基础值：每英雄不同（30~40 秒）；可被局外天赋减免，不设硬下限

    // —— 英雄差异化（N4，2026-12-24；数值来自 ArcaneHeroConfig，全部 [PLACEHOLDER · 待 autoplay 校准]）——
    public float BaseHp;       // 基础最大生命（Lv.1，未计局外天赋/装备/局内等级）；0 时退回 BattleTuning.HeroMaxHp
    public float AttackDamage; // 普攻每段基础伤害（Lv.1；连击按段计、齐射按箭计）；0 时退回 BattleTuning.HeroAttackDamage
    public float AttackInterval; // 普攻出手间隔（秒）；0 时退回 BattleTuning.HeroAttackInterval
    public string AttackKind;  // 普攻形态：bolt 追踪弹 / pierce 穿透箭 / volley 齐射 / frost 冰弹减速 / chain 连锁闪电 / heal 治疗弹 / melee 近战挥砍 / combo 近战连击 / wave 剑气
    public int AttackCount;    // 形态参数：穿透数 / 齐射箭数 / 连锁跳数 / 连击段数 / 剑气穿透数（其余填 1）
    public float AttackFalloff; // 后续段 / 跳 / 穿透的伤害倍率（1 = 不衰减）
    public float AttackSlow;   // 命中后目标移速倍率（1 = 不减速）
    public float AttackSlowTime; // 命中减速持续（秒）
    public float HealRatio;    // 治疗弹：治疗量 = 本次伤害 × 此值（0 = 不治疗）
    public string Line;        // 自动站位线（2026-12-26）：front = 上前线（更靠前、更早接触怪物）/ back = 站后排；留空按 AttackIsRanged 兜底（近战 front、远程 back）
}

/// <summary>英雄的统一显示体型（来自 hero_visual.json）。</summary>
public sealed class HeroVisual
{
    public float DisplayScale = 1.0f;   // 让该英雄待机身高 = 目标身高（28 逻辑像素）的缩放
    public float FootOffsetY = 0f;      // 脚底相对画布中心的下移量（已乘显示缩放）
    public float CenterOffsetX = 0f;    // 身体水平中心相对画布中心的偏移（已乘显示缩放）
    public string IdleTag = "idle";
}

public static class HeroCatalog
{
    /// <summary>首发固定英雄：灰须法师（首次游玩默认开局，也是唯一初始解锁的英雄）。</summary>
    public const string StarterId = "ethereal_wizard";

    private const string VisualJsonPath = "res://Resources/Art/Characters/hero_visual.json";

    // 数组顺序 = 解锁顺序：灰须法师初始 → 首局结算给盾卫（新手最缺的前排）→ 之后每 2 波解锁一位
    // （3 / 5 / 7 / 10 / 12 / 14 / 16 / 18 / 20 / 22；第 10 波是第一个 Boss 波）→ 圣职缪丽尔放最后当长线目标。
    // 内置默认英雄表（ArcaneHeroConfig.json 不可用时的兜底；正常运行时以配置表为准）
    private static readonly HeroInfo[] DefaultHeroes = new HeroInfo[]
    {
        new HeroInfo
        {
            Id = "ethereal_wizard", Name = "灰须法师", Role = "后排 · 奥术输出",
            AttackIsRanged = true,
            AttackAnim = "atk2",
            AttackRange = 600f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 1.0f, Recommended = true,
            UnlockOrder = 1, UnlockWave = 0, UnlockRuns = 0,
            RespawnTime = 32.0f,
            BaseHp = 70f, AttackDamage = 12f, AttackInterval = 0.85f, AttackKind = "bolt",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "back",
            Blurb = "塔里最后的老法师。奥术飞弹清怪快，身板却脆。",
        },
        new HeroInfo
        {
            Id = "thorkell", Name = "盾卫索克尔", Role = "前排 · 坦克",
            AttackIsRanged = false,
            AttackAnim = "basic_attack",
            AttackRange = 170f, AttackMaxTargets = 1, BlockCount = 3,
            Weight = 4.0f,
            UnlockOrder = 2, UnlockWave = 0, UnlockRuns = 1,
            RespawnTime = 30.0f,
            BaseHp = 170f, AttackDamage = 23.25f, AttackInterval = 0.95f, AttackKind = "melee",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "举盾顶在最前，替后排挡下大半攻击。",
        },
        new HeroInfo
        {
            Id = "remi", Name = "游侠蕾米", Role = "后排 · 物理射手",
            AttackIsRanged = true,
            AttackAnim = "basic_atack",
            AttackRange = 680f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 0.9f,
            UnlockOrder = 3, UnlockWave = 3, UnlockRuns = 0,
            RespawnTime = 33.0f,
            BaseHp = 60f, AttackDamage = 11f, AttackInterval = 0.72f, AttackKind = "pierce",
            AttackCount = 2, AttackFalloff = 0.6f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "back",
            Blurb = "中速点射，稳扎稳打的物理远程。",
        },
        new HeroInfo
        {
            Id = "rin", Name = "剑舞者凛", Role = "近战 · 高速连击",
            AttackIsRanged = false,
            AttackAnim = "stabs",
            AttackRange = 150f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 1.5f,
            UnlockOrder = 4, UnlockWave = 5, UnlockRuns = 0,
            RespawnTime = 36.0f,
            BaseHp = 78f, AttackDamage = 7.5f, AttackInterval = 0.45f, AttackKind = "combo",
            AttackCount = 2, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "高速刺击连成一线，单体爆发可观。",
        },
        new HeroInfo
        {
            Id = "holy_berserker_knight", Name = "圣斧骑士", Role = "前排 · 重击/盾甲",
            AttackIsRanged = false,
            AttackAnim = "atk",
            AttackRange = 160f, AttackMaxTargets = 2, BlockCount = 2,
            Weight = 3.2f,
            UnlockOrder = 5, UnlockWave = 7, UnlockRuns = 0,
            RespawnTime = 34.0f,
            BaseHp = 120f, AttackDamage = 20.5f, AttackInterval = 1.05f, AttackKind = "melee",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "重斧劈砍，盾甲护身，攻守都不含糊。",
        },
        new HeroInfo
        {
            Id = "winter_queen", Name = "冰霜女王", Role = "后排 · 控场冰法",
            AttackIsRanged = true,
            AttackAnim = "attacks",
            AttackRange = 540f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 1.0f,
            UnlockOrder = 6, UnlockWave = 10, UnlockRuns = 0,
            RespawnTime = 38.0f,
            BaseHp = 66f, AttackDamage = 10f, AttackInterval = 0.9f, AttackKind = "frost",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 0.7f, AttackSlowTime = 1.2f, HealRatio = 0f,
            Line = "back",
            Blurb = "冰环减速成片敌人，替全队拖出输出时间。",
        },
        new HeroInfo
        {
            Id = "zara", Name = "长弓游侠扎拉", Role = "后排 · 多向箭雨",
            AttackIsRanged = true,
            AttackAnim = "bow_attack",
            AttackRange = 720f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 0.9f,
            UnlockOrder = 7, UnlockWave = 12, UnlockRuns = 0,
            RespawnTime = 34.0f,
            BaseHp = 58f, AttackDamage = 7f, AttackInterval = 0.8f, AttackKind = "volley",
            AttackCount = 2, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "back",
            Blurb = "多向箭雨覆盖高低，压制面很广。",
        },
        new HeroInfo
        {
            Id = "rem", Name = "魔剑士雷姆", Role = "前排 · 近战爆发",
            AttackIsRanged = false,
            AttackAnim = "double_slash",
            AttackRange = 160f, AttackMaxTargets = 1, BlockCount = 2,
            Weight = 2.2f,
            UnlockOrder = 8, UnlockWave = 14, UnlockRuns = 0,
            RespawnTime = 36.0f,
            BaseHp = 100f, AttackDamage = 11.75f, AttackInterval = 0.7f, AttackKind = "combo",
            AttackCount = 2, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "贴身连斩，越是近身越能打出爆发。",
        },
        new HeroInfo
        {
            Id = "aura", Name = "狂斧卫奥拉", Role = "前排 · 范围斩击",
            AttackIsRanged = false,
            AttackAnim = "atk",
            AttackRange = 180f, AttackMaxTargets = 3, BlockCount = 2,
            Weight = 2.6f,
            UnlockOrder = 9, UnlockWave = 16, UnlockRuns = 0,
            RespawnTime = 35.0f,
            BaseHp = 115f, AttackDamage = 16.5f, AttackInterval = 1f, AttackKind = "melee",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "大范围横扫，清一片杂兵的好手。",
        },
        new HeroInfo
        {
            Id = "drami", Name = "龙舞者德拉米", Role = "近战 · 剑气连舞",
            AttackIsRanged = false,
            AttackAnim = "atk",
            AttackRange = 180f, AttackMaxTargets = 2, BlockCount = 1,
            Weight = 2.4f,
            UnlockOrder = 10, UnlockWave = 18, UnlockRuns = 0,
            RespawnTime = 38.0f,
            BaseHp = 92f, AttackDamage = 8f, AttackInterval = 0.85f, AttackKind = "wave",
            AttackCount = 99, AttackFalloff = 0.5f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "front",
            Blurb = "龙角龙尾，巨剑起舞，挥出成排剑气。",
        },
        new HeroInfo
        {
            Id = "killren", Name = "蓝闪魔女基尔兰", Role = "后排 · 雷电爆发",
            AttackIsRanged = true,
            AttackAnim = "atk",
            AttackRange = 560f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 0.9f,
            UnlockOrder = 11, UnlockWave = 20, UnlockRuns = 0,
            RespawnTime = 40.0f,
            BaseHp = 55f, AttackDamage = 8f, AttackInterval = 1f, AttackKind = "chain",
            AttackCount = 2, AttackFalloff = 0.6f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0f,
            Line = "back",
            Blurb = "晶簇雷爆瞬间清场，脆而猛。",
        },
        new HeroInfo
        {
            Id = "muriel", Name = "圣职缪丽尔", Role = "后排 · 治疗/增益",
            AttackIsRanged = true,
            AttackAnim = "attack2",
            AttackRange = 480f, AttackMaxTargets = 1, BlockCount = 1,
            Weight = 1.1f,
            UnlockOrder = 12, UnlockWave = 22, UnlockRuns = 0,
            RespawnTime = 35.0f,
            BaseHp = 70f, AttackDamage = 11f, AttackInterval = 0.9f, AttackKind = "heal",
            AttackCount = 1, AttackFalloff = 1f, AttackSlow = 1f, AttackSlowTime = 0f, HealRatio = 0.9f,
            Line = "back",
            Blurb = "治疗与增益是本职，队伍血线靠她。",
        },
    };

    private static HeroInfo[] _heroes;
    private static Dictionary<string, HeroVisual> _visuals;

    /// <summary>当前英雄表：优先读 Resources/Config/ArcaneHeroConfig.json（按 UnlockOrder 排），缺失时退回内置默认。</summary>
    private static HeroInfo[] GetHeroes()
    {
        if (_heroes != null)
        {
            return _heroes;
        }
        List<HeroInfo> loaded = LoadFromConfig();
        if (loaded.Count > 0)
        {
            _heroes = loaded.ToArray();
            TinyLog.Info("Hero", "英雄表已加载：" + _heroes.Length + " 位（Resources/Config/ArcaneHeroConfig.json）");
            return _heroes;
        }
        _heroes = DefaultHeroes;
        TinyLog.Warn("Hero", "ArcaneHeroConfig.json 不可用，英雄表退回内置默认（" + _heroes.Length + " 位）");
        return _heroes;
    }

    private static List<HeroInfo> LoadFromConfig()
    {
        List<HeroInfo> result = new List<HeroInfo>();
        List<ArcaneHeroConfig> loaded = ConfigManager.GetAll<ArcaneHeroConfig>();
        if (loaded == null)
        {
            return result;
        }
        for (int i = 0; i < loaded.Count; i++)
        {
            ArcaneHeroConfig cfg = loaded[i];
            if (cfg == null || cfg.Key == null || cfg.Key == "")
            {
                continue;
            }
            HeroInfo info = new HeroInfo();
            info.Id = cfg.Key;
            info.Name = cfg.Name;
            info.Role = cfg.Role;
            info.Blurb = cfg.Blurb;
            info.AttackIsRanged = cfg.AttackIsRanged;
            info.AttackAnim = cfg.AttackAnim;
            info.AttackRange = cfg.AttackRange;
            info.AttackMaxTargets = cfg.AttackMaxTargets;
            info.BlockCount = cfg.BlockCount;
            info.Weight = cfg.Weight;
            info.Recommended = cfg.Recommended;
            info.UnlockOrder = cfg.UnlockOrder;
            info.UnlockWave = cfg.UnlockWave;
            info.UnlockRuns = cfg.UnlockRuns;
            info.RespawnTime = cfg.RespawnTime;
            // 英雄差异化字段：表里留空（0 / 空串）时退回灰须法师基准值，不挡旧表
            info.BaseHp = cfg.BaseHp > 0f ? cfg.BaseHp : BattleTuning.HeroMaxHp;
            info.AttackDamage = cfg.AttackDamage > 0f ? cfg.AttackDamage : BattleTuning.HeroAttackDamage;
            info.AttackInterval = cfg.AttackInterval > 0f ? cfg.AttackInterval : BattleTuning.HeroAttackInterval;
            info.AttackKind = (cfg.AttackKind == null || cfg.AttackKind == "") ? "bolt" : cfg.AttackKind;
            info.AttackCount = cfg.AttackCount > 0 ? cfg.AttackCount : 1;
            info.AttackFalloff = cfg.AttackFalloff > 0f ? cfg.AttackFalloff : 1f;
            info.AttackSlow = cfg.AttackSlow > 0f ? cfg.AttackSlow : 1f;
            info.AttackSlowTime = cfg.AttackSlowTime > 0f ? cfg.AttackSlowTime : 0f;
            info.HealRatio = cfg.HealRatio > 0f ? cfg.HealRatio : 0f;
            // 自动站位线（2026-12-26）：表里填 front / back；留空按攻击方式兜底（近战 front、远程 back）
            string line = cfg.Line;
            if (line == "front")
            {
                info.Line = "front";
            }
            else if (line == "back")
            {
                info.Line = "back";
            }
            else
            {
                info.Line = info.AttackIsRanged ? "back" : "front";
            }
            result.Add(info);
        }
        // 按 UnlockOrder 升序（插入排序；表很小，改表行序不影响解锁顺序）
        for (int i = 1; i < result.Count; i++)
        {
            HeroInfo cur = result[i];
            int j = i - 1;
            while (j >= 0 && result[j].UnlockOrder > cur.UnlockOrder)
            {
                result[j + 1] = result[j];
                j--;
            }
            result[j + 1] = cur;
        }
        return result;
    }

    public static HeroInfo[] All
    {
        get { return GetHeroes(); }
    }

    public static HeroInfo Find(string id)
    {
        HeroInfo[] all = GetHeroes();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Id == id)
            {
                return all[i];
            }
        }
        return null;
    }

    /// <summary>按解锁条件判断某位英雄是否已解锁（推导式：改解锁表后老存档自动按新规则重算，不单独存已解锁列表）。</summary>
    public static bool IsUnlocked(HeroInfo hero, ProgressData progress)
    {
        if (hero == null || progress == null)
        {
            return false;
        }
        if (hero.UnlockRuns > 0 && progress.RunsFinished < hero.UnlockRuns)
        {
            return false;
        }
        if (hero.UnlockWave > 0 && progress.MaxWaveReached < hero.UnlockWave)
        {
            return false;
        }
        return true;
    }

    /// <summary>当前已解锁的英雄（按解锁顺序）。</summary>
    public static List<HeroInfo> Unlocked(ProgressData progress)
    {
        List<HeroInfo> list = new List<HeroInfo>();
        HeroInfo[] all = GetHeroes();
        for (int i = 0; i < all.Length; i++)
        {
            if (IsUnlocked(all[i], progress))
            {
                list.Add(all[i]);
            }
        }
        return list;
    }

    /// <summary>解锁条件的展示文案（给后续英雄图鉴 / 解锁提示用）。</summary>
    public static string UnlockText(HeroInfo hero)
    {
        if (hero == null)
        {
            return "";
        }
        if (hero.UnlockRuns > 0 && hero.UnlockWave > 0)
        {
            return "完成 " + hero.UnlockRuns + " 局且最高到达第 " + hero.UnlockWave + " 波解锁";
        }
        if (hero.UnlockRuns > 0)
        {
            if (hero.UnlockRuns <= 1)
            {
                return "完成首局后解锁";
            }
            return "累计完成 " + hero.UnlockRuns + " 局后解锁";
        }
        if (hero.UnlockWave > 0)
        {
            return "最高到达第 " + hero.UnlockWave + " 波解锁";
        }
        return "初始已解锁";
    }

    /// <summary>
    /// 首发选人候选：只从「已解锁」里抽。灰须法师固定首位，其余已解锁英雄洗牌后取至多 maxCount-1 位。
    /// 未解锁英雄不会出现在返回列表里。
    /// </summary>
    public static List<HeroInfo> RollStarterCandidates(ProgressData progress, int maxCount)
    {
        List<HeroInfo> unlocked = Unlocked(progress);
        List<HeroInfo> result = new List<HeroInfo>();
        List<HeroInfo> rest = new List<HeroInfo>();
        for (int i = 0; i < unlocked.Count; i++)
        {
            if (unlocked[i].Id == StarterId)
            {
                result.Add(unlocked[i]);
            }
            else
            {
                rest.Add(unlocked[i]);
            }
        }

        // Fisher-Yates 洗牌（不用 LINQ OrderBy 随机，方便审查）
        for (int i = rest.Count - 1; i > 0; i--)
        {
            int j = (int)(GD.Randi() % (uint)(i + 1));
            HeroInfo tmp = rest[i];
            rest[i] = rest[j];
            rest[j] = tmp;
        }
        for (int i = 0; i < rest.Count && result.Count < maxCount; i++)
        {
            result.Add(rest[i]);
        }

        // 兜底：进度数据异常导致一位都没解锁时，至少给回灰须法师，不把界面晾空
        if (result.Count == 0)
        {
            HeroInfo fallback = Find(StarterId);
            if (fallback != null)
            {
                result.Add(fallback);
            }
        }
        return result;
    }

    /// <summary>
    /// 局内招募三选一候选（第 4 / 8 波用）：从「已解锁」且「不在当前阵容 ownedIds 里」的英雄随机抽 count 位。
    /// 未解锁英雄与已上阵英雄都不会出现在候选里；不足 count 位时有多少给多少。
    /// </summary>
    public static List<HeroInfo> RollRecruitCandidates(ProgressData progress, ICollection<string> ownedIds, int count)
    {
        List<HeroInfo> unlocked = Unlocked(progress);
        List<HeroInfo> pool = new List<HeroInfo>();
        for (int i = 0; i < unlocked.Count; i++)
        {
            bool owned = false;
            if (ownedIds != null && ownedIds.Contains(unlocked[i].Id))
            {
                owned = true;
            }
            if (!owned)
            {
                pool.Add(unlocked[i]);
            }
        }
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = (int)(GD.Randi() % (uint)(i + 1));
            HeroInfo tmp = pool[i];
            pool[i] = pool[j];
            pool[j] = tmp;
        }
        List<HeroInfo> result = new List<HeroInfo>();
        for (int i = 0; i < pool.Count && result.Count < count; i++)
        {
            result.Add(pool[i]);
        }
        return result;
    }

    /// <summary>取某位英雄的显示体型；json 里没有或文件读不到时退回 1.0 / 0（不挡界面）。</summary>
    public static HeroVisual Visual(string id)
    {
        if (_visuals == null)
        {
            LoadVisuals();
        }
        HeroVisual v;
        if (_visuals.TryGetValue(id, out v))
        {
            return v;
        }
        return new HeroVisual();
    }

    private static void LoadVisuals()
    {
        _visuals = new Dictionary<string, HeroVisual>();

        if (!FileAccess.FileExists(VisualJsonPath))
        {
            TinyLog.Warn("Hero", "缺 hero_visual.json，英雄按原始大小显示: " + VisualJsonPath);
            return;
        }

        string text = FileAccess.GetFileAsString(VisualJsonPath);
        Json json = new Json();
        Error err = json.Parse(text);
        if (err != Error.Ok)
        {
            TinyLog.Warn("Hero", "hero_visual.json 解析失败(" + err.ToString() + ")，英雄按原始大小显示");
            return;
        }

        Variant data = json.Data;
        if (data.VariantType != Variant.Type.Dictionary)
        {
            return;
        }
        Godot.Collections.Dictionary root = data.AsGodotDictionary();
        Variant heroesVar;
        if (!root.TryGetValue("heroes", out heroesVar) || heroesVar.VariantType != Variant.Type.Dictionary)
        {
            return;
        }
        Godot.Collections.Dictionary map = heroesVar.AsGodotDictionary();
        foreach (Variant key in map.Keys)
        {
            string id = key.AsString();
            Variant rowVar = map[key];
            if (rowVar.VariantType != Variant.Type.Dictionary)
            {
                continue;
            }
            Godot.Collections.Dictionary row = rowVar.AsGodotDictionary();
            HeroVisual v = new HeroVisual();
            Variant tmp;
            if (row.TryGetValue("display_scale", out tmp))
            {
                v.DisplayScale = tmp.AsSingle();
            }
            if (row.TryGetValue("foot_offset_y", out tmp))
            {
                v.FootOffsetY = tmp.AsSingle();
            }
            if (row.TryGetValue("center_offset_x", out tmp))
            {
                v.CenterOffsetX = tmp.AsSingle();
            }
            if (row.TryGetValue("idle_tag", out tmp))
            {
                v.IdleTag = tmp.AsString();
            }
            _visuals[id] = v;
        }
        TinyLog.Info("Hero", "英雄体型表就绪：" + _visuals.Count + " 位");
    }
}
