// 文件：ProgressData.cs
// 描述：局外进度存档（user://ProgressData，走 TinyFramework 的 SaveManager）。
//       N1 前只存英雄解锁判定需要的两个数：
//         · MaxWaveReached  历史最高到达波数
//         · RunsFinished    已完成结算的局数（输赢都算）
//       N2 起再存两套天赋页的进度（节点表见 Resources/Config/ArcaneTalentConfig.json → TalentCatalog）：
//         · GlobalTalentPoints / GlobalTalents        全局天赋页：未用点数、各节点已投入等级（key → 等级）
//         · HeroTalentPoints / HeroTalents            英雄天赋页：每位英雄未用点数（heroId → 点数）、各节点等级（"heroId:key" → 等级）
//       旧存档没有这 4 个字段 → System.Text.Json 反序列化时保留字段默认值（new 出空表），不需要迁移脚本；
//       读写前仍调 EnsureTalentFields() 兜底 null（如手改过存档写出 "GlobalTalents": null）。
//       N3 起再存装备：NextEquipUid / Warehouse（全部装备实例，含已装备）/ Equipped（"heroId:slot" → uid 引用），
//       读写前调 EnsureEquipFields() 兜底 null 并校准 NextEquipUid。
//       「哪些英雄已解锁」不落盘，由 HeroCatalog.IsUnlocked 按当前解锁表推导，改解锁表后老存档自动按新规则重算。

using System.Collections.Generic;
using TinyFramework;

public class ProgressData : SaveData
{
    /// <summary>历史最高到达波数（到达即记，没过也算）。</summary>
    public long MaxWaveReached = 0;

    /// <summary>已完成结算的局数（失败也计 1 局）。</summary>
    public int RunsFinished = 0;

    /// <summary>全局天赋页：未使用点数（结算按到达波数发放，加点消耗）。</summary>
    public long GlobalTalentPoints = 0;

    /// <summary>全局天赋页：各节点已投入等级（天赋 key → 等级 0..3）。</summary>
    public Dictionary<string, int> GlobalTalents = new Dictionary<string, int>();

    /// <summary>英雄天赋页：每位英雄未使用点数（heroId → 点数）。</summary>
    public Dictionary<string, long> HeroTalentPoints = new Dictionary<string, long>();

    /// <summary>英雄天赋页：各节点已投入等级（"heroId:key" → 等级 0..3）。</summary>
    public Dictionary<string, int> HeroTalents = new Dictionary<string, int>();

    /// <summary>老存档 / 异常数据兜底：3 个字典字段为 null 时重新 new 空表（只在内存里补，下次 Save 写回）。</summary>
    public void EnsureTalentFields()
    {
        if (GlobalTalents == null)
        {
            GlobalTalents = new Dictionary<string, int>();
        }
        if (HeroTalentPoints == null)
        {
            HeroTalentPoints = new Dictionary<string, long>();
        }
        if (HeroTalents == null)
        {
            HeroTalents = new Dictionary<string, int>();
        }
    }

    // —— 装备（N3；词条/掉落表见 EquipCatalog）——
    // 全部装备实例（仓库里的 + 已装备的都在这一张表里）；Equipped 只存 "heroId:slot" → uid 引用，
    // 所以「已装备」不算单独一份，卸下 = 删引用、装备 = 改引用（旧件自动回到未装备状态）。
    /// <summary>下一件掉落装备的 uid（自增，不重用）。</summary>
    public long NextEquipUid = 1;

    /// <summary>精华（跨局货币，2026-12-26 装备深化）：分解装备 / 满仓自动分解获得；用于装备强化（ilvl+1）与重铸副词条。</summary>
    public long Essence = 0;

    /// <summary>全部装备（含已装备；上限 BattleTuning.EquipWarehouseCap 件，满则新掉落自动分解）。</summary>
    public List<EquipItem> Warehouse = new List<EquipItem>();

    /// <summary>已装备引用（"heroId:slot" → 装备 uid；slot：0 武器 / 1 护甲 / 2 饰品）。</summary>
    public Dictionary<string, long> Equipped = new Dictionary<string, long>();

    /// <summary>老存档兜底：装备 3 个字段为 null 时补空表；NextEquipUid 落后于现存最大 uid 时自动拨到 max+1。</summary>
    public void EnsureEquipFields()
    {
        if (Warehouse == null)
        {
            Warehouse = new List<EquipItem>();
        }
        if (Equipped == null)
        {
            Equipped = new Dictionary<string, long>();
        }
        if (Essence < 0)
        {
            Essence = 0;
        }
        long maxUid = 0;
        for (int i = 0; i < Warehouse.Count; i++)
        {
            EquipItem item = Warehouse[i];
            if (item != null && item.Uid > maxUid)
            {
                maxUid = item.Uid;
            }
        }
        if (NextEquipUid <= maxUid)
        {
            NextEquipUid = maxUid + 1;
        }
    }
}
