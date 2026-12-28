// 文件：RunLauncher.cs
// 描述：一局开局的统一入口。首次游玩默认老头开局、选人界面点「出征」，最终都走这里：
//       关掉菜单层（设置/选人/主菜单），把战斗场景挂进离屏画布最底层（UI 永远盖在世界之上）并开始。
//       离开战斗（Esc）由 BattleScene 负责回主菜单。
//       本局首发英雄记在 StarterHeroId，供后续结算 / 英雄天赋 / 解锁判定读取。

using TinyFramework;

public static class RunLauncher
{
    /// <summary>本局首发英雄 id；开局前为空串。</summary>
    public static string StarterHeroId = "";

    /// <summary>本局难度（DifficultySelectPanel 选定、RunLauncher.Begin 写入 BattleScene；再来一局沿用）。
    /// 默认普通 ×1.00；只影响怪物最大生命，经验 / 余烬 / 掉落 / 解锁不变。</summary>
    public static RunDifficultyInfo Difficulty = RunDifficultyCatalog.Normal;

    public static void Begin(string heroId)
    {
        StarterHeroId = heroId;
        HeroInfo hero = HeroCatalog.Find(heroId);
        string name = heroId;
        if (hero != null)
        {
            name = hero.Name;
        }
        RunDifficultyInfo difficulty = Difficulty;
        if (difficulty == null)
        {
            difficulty = RunDifficultyCatalog.Normal;
            Difficulty = difficulty;
        }
        TinyLog.Info("Run", "开局：首发 " + name + "（" + heroId + "）· 难度 " + difficulty.Name
            + "（怪物最大生命 ×" + difficulty.MonsterHpMul.ToString("0.00") + "）");

        UIManager.ClosePanel<SettingsPanel>();
        UIManager.ClosePanel<HeroSelectPanel>();
        UIManager.ClosePanel<MainMenuPanel>();

        if (GameRoot.Instance == null)
        {
            TinyLog.Error("Run", "GameRoot 不存在，战斗场景无法挂载");
            return;
        }
        BattleScene scene = GameRoot.Instance.AttachWorld(new BattleScene());
        if (scene == null)
        {
            TinyLog.Error("Run", "离屏画布未就绪，战斗场景无法挂载");
            return;
        }
        scene.Setup(heroId);
    }
}
