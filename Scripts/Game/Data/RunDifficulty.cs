// 文件：RunDifficulty.cs
// 描述：开局难度表（《奥术防线》由难度面板 DifficultySelectPanel 选定，RunLauncher.Difficulty 带入本局）。
//       难度目前只调「怪物最大生命倍率」：经验、余烬、装备掉落与解锁条件都不变（与旧设置里的怪物血量倍率同一语义，
//       2026-12-23 从 SettingData 挪到开局选择——它是每局玩法选择，不是界面偏好）。
//       数值 [PLACEHOLDER · 待 autoplay / 真人验证]：结构照搬旧设置区间 50%~200%，取 4 档离散值。

public sealed class RunDifficultyInfo
{
    public string Id;          // 存档 / 命令行 id（轻松 easy / 普通 normal / 困难 hard / 噩梦 nightmare）
    public string Name;        // 中文名（难度面板与结算显示）
    public float MonsterHpMul; // 怪物最大生命倍率（只乘 Monster.Setup 的 _maxHp；经验 / 掉落不变）
    public string Blurb;       // 一句话说明（难度面板卡面）
    public bool Recommended;   // 推荐档（普通）
}

public static class RunDifficultyCatalog
{
    private static readonly RunDifficultyInfo[] AllList = new RunDifficultyInfo[]
    {
        new RunDifficultyInfo
        {
            Id = "easy", Name = "轻松", MonsterHpMul = 0.75f,
            Blurb = "怪物生命降至 75%。先熟悉站位、技能与装备。",
            Recommended = false,
        },
        new RunDifficultyInfo
        {
            Id = "normal", Name = "普通", MonsterHpMul = 1.00f,
            Blurb = "标准体验。怪物生命保持基准值。",
            Recommended = true,
        },
        new RunDifficultyInfo
        {
            Id = "hard", Name = "困难", MonsterHpMul = 1.50f,
            Blurb = "怪物生命 +50%。阵型、技能与装备都要跟上。",
            Recommended = false,
        },
        new RunDifficultyInfo
        {
            Id = "nightmare", Name = "噩梦", MonsterHpMul = 2.00f,
            Blurb = "怪物生命 ×2。为成型阵容准备的硬仗。",
            Recommended = false,
        },
    };

    /// <summary>全部难度（面板顺序：轻松 → 普通 → 困难 → 噩梦）。</summary>
    public static RunDifficultyInfo[] All
    {
        get { return AllList; }
    }

    /// <summary>默认难度（普通 ×1.00）：未选择 / 调试兜底。</summary>
    public static RunDifficultyInfo Normal
    {
        get { return AllList[1]; }
    }

    /// <summary>按 id 查难度（找不到返回 null）。</summary>
    public static RunDifficultyInfo Find(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }
        for (int i = 0; i < AllList.Length; i++)
        {
            if (AllList[i].Id == id)
            {
                return AllList[i];
            }
        }
        return null;
    }
}
