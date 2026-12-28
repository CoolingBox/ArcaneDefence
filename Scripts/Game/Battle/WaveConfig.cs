// 文件：WaveConfig.cs
// 描述：波次表配置（ArcaneWaveConfig）+ 读取入口（WaveTable）。
//       配置读自 Resources/Config/ArcaneWaveConfig.json（走 TinyFramework 的 ConfigManager）：
//         Id        波次序号（1 起）
//         Spawns    出怪顺序字符串：S=绿史莱姆 G=虚空幽灵(飞行) K=幽灵骷髅 H=重甲骑士(精英) B=雷特比约恩(Boss)
//                   2026-12-23 新增：A=蓝史莱姆 P=紫史莱姆 Y=黄史莱姆 R=红蘑菇 M=黄红蘑菇 O=矛哥布林 Z=维京僵尸 D=死亡史莱姆 J=恶魔兔(精英)
//         Interval  出怪间隔（秒）
//         Hp        当波基准血量（每种怪再乘 MonsterDef.HpMul）
//         Speed     当波基准移速（逻辑像素/秒；每种怪再乘 MonsterDef.SpeedMul）
//       文件缺失或为空时退回代码里的内置默认表（同 10 波），不阻挡开局。

using System.Collections.Generic;
using TinyFramework;

// 配置类 ArcaneWaveConfig 由 TinyTools 配置生成器按 Excel 表生成到 Scripts/Game/Config/Generate/ArcaneWaveConfig.cs（勿手写）。

public static class WaveTable
{
    private static List<ArcaneWaveConfig> _waves;

    /// <summary>全部波次（按配置表顺序；首次访问时加载）。</summary>
    public static List<ArcaneWaveConfig> Waves
    {
        get
        {
            if (_waves == null)
            {
                Load();
            }
            return _waves;
        }
    }

    private static void Load()
    {
        _waves = new List<ArcaneWaveConfig>();
        List<ArcaneWaveConfig> loaded = ConfigManager.GetAll<ArcaneWaveConfig>();
        if (loaded != null)
        {
            for (int i = 0; i < loaded.Count; i++)
            {
                if (loaded[i] != null && loaded[i].Spawns != null && loaded[i].Spawns != "")
                {
                    _waves.Add(loaded[i]);
                }
            }
        }
        if (_waves.Count == 0)
        {
            UseDefaults();
            TinyLog.Warn("Battle", "Resources/Config/ArcaneWaveConfig.json 不可用，波次表退回内置默认（" + _waves.Count + " 波）");
            return;
        }
        TinyLog.Info("Battle", "波次表已加载：共 " + _waves.Count + " 波");
    }

    private static void AddDefault(int id, string spawns, float interval, float hp, float speed)
    {
        ArcaneWaveConfig w = new ArcaneWaveConfig();
        w.Id = id;
        w.Spawns = spawns;
        w.Interval = interval;
        w.Hp = hp;
        w.Speed = speed;
        _waves.Add(w);
    }

    /// <summary>内置默认 10 波（与 Resources/Config/ArcaneWaveConfig.json 一致）：第 5 波重甲骑士、第 9 波恶魔兔、第 10 波 Boss；新怪从第 1 波起逐步登场。
    /// 2026-12-29 波次表 v8「每波更多怪」：每波怪数 5/6/7/8/11/12/13/14/16/15（合计 107，原 62）；出怪间隔 1.2 → 0.56 秒；
    /// 加量只加地面怪（飞行怪 G 保持每波 0/0/0/1/1/1/0/2/2/1 不变），前 4 波单人期只 +2 只、第 5 波起才翻倍；基准血量较 v7 ×0.92。</summary>
    private static void UseDefaults()
    {
        _waves.Clear();
        AddDefault(1, "SSSSA", 1.2f, 33f, 52f);
        AddDefault(2, "SSSAAR", 1.1f, 42f, 55f);
        AddDefault(3, "SSAMMRP", 1.0f, 53f, 58f);
        AddDefault(4, "GSSSMMOA", 0.9f, 66f, 60f);
        AddDefault(5, "GSSSSSKKOOH", 0.8f, 92f, 62f);
        AddDefault(6, "ZSGYSSSSAAYZ", 0.74f, 116f, 64f);
        AddDefault(7, "SSSSSSSKKKKDD", 0.7f, 140f, 66f);
        AddDefault(8, "GGSSYDSSSSSSYD", 0.66f, 166f, 68f);
        AddDefault(9, "GGSSSSSSSSKKKAAJ", 0.6f, 195f, 70f);
        AddDefault(10, "SGZSSBOSSZOSAOS", 0.56f, 230f, 72f);
    }
}
