// 文件：BattleResult.cs
// 描述：战斗结算浮层（守完全部波次 / 基地被攻破时由 BattleScene.Finish 弹出）：
//       显示胜负标题、到达波数、本局统计（击杀 / 漏怪 / 核心 / 余烬）、进度存档结果（历史最高波数 / 已完成局数）、
//       新解锁英雄，以及本局获得 / 当前可用的局外天赋点（N2）；
//       两个按钮：再来一局（同首发英雄直接重开）、返回主菜单（Esc 也可返回）。
//       样式走当前主题（UIThemeManager），字号只用 12 的倍数；键盘焦点默认在「再来一局」（Enter 触发）。

using Godot;
using TinyFramework;

public partial class BattleResult : Control
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;

    private BattleScene _battle;
    private Button _replayButton;

    /// <summary>由 BattleScene 在 AddChild 之后调用：搭界面并聚焦「再来一局」。</summary>
    public void Open(BattleScene battle, bool victory, string title, string summaryLine, string detailLine, string progressLine, string unlockLine, string talentLine)
    {
        _battle = battle;
        Position = Vector2.Zero;
        Size = new Vector2(W, H);
        MouseFilter = MouseFilterEnum.Stop;

        UIThemeInfo info = UIThemeManager.Current;
        Theme theme = UIThemeManager.LoadTheme(info.Id);
        if (theme != null)
        {
            Theme = theme;
        }

        ColorRect dim = new ColorRect();
        dim.Color = new Color(0.02f, 0.03f, 0.06f, 0.74f);
        dim.Position = Vector2.Zero;
        dim.Size = new Vector2(W, H);
        dim.MouseFilter = MouseFilterEnum.Stop;
        AddChild(dim);

        Panel panel = new Panel();
        panel.Position = new Vector2(120f, 78f);
        panel.Size = new Vector2(720f, 380f);
        AddChild(panel);

        Color titleColor = info.Title;
        if (!victory)
        {
            titleColor = new Color(1.0f, 0.55f, 0.36f);
        }
        Label titleLabel = UIKit.MakeLabel(title, 36, "TitleLabel", titleColor, null, true);
        UIKit.Place(titleLabel, 20f, 16f, 680f, 46f, HorizontalAlignment.Center);
        panel.AddChild(titleLabel);

        Label summary = UIKit.MakeLabel(summaryLine, 24, "TitleLabel", info.Text, null, true);
        UIKit.Place(summary, 20f, 62f, 680f, 30f, HorizontalAlignment.Center);
        panel.AddChild(summary);

        Label detail = UIKit.MakeLabel(detailLine, 24, "TitleLabel", info.Text, null, true);
        UIKit.Place(detail, 20f, 94f, 680f, 30f, HorizontalAlignment.Center);
        panel.AddChild(detail);

        Label progress = UIKit.MakeLabel(progressLine, 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(progress, 20f, 126f, 680f, 18f, HorizontalAlignment.Center);
        panel.AddChild(progress);

        // 新解锁提示：有解锁用亮绿，没有用次要色
        Color unlockColor = info.Sub;
        if (unlockLine.StartsWith("新解锁"))
        {
            unlockColor = new Color(0.58f, 0.94f, 0.62f);
        }
        Label unlock = UIKit.MakeLabel(unlockLine, 24, "TitleLabel", unlockColor, null, true);
        UIKit.Place(unlock, 20f, 146f, 680f, 32f, HorizontalAlignment.Center);
        panel.AddChild(unlock);

        // 天赋点（N2）：亮强调色，与解锁行区分
        Label talent = UIKit.MakeLabel(talentLine, 24, "TitleLabel", info.Accent, null, true);
        UIKit.Place(talent, 20f, 180f, 680f, 30f, HorizontalAlignment.Center);
        panel.AddChild(talent);

        _replayButton = UIKit.MakeButton("再来一局", "PrimaryButton");
        _replayButton.Position = new Vector2(170f, 228f);
        _replayButton.Size = new Vector2(180f, 46f);
        _replayButton.Pressed += OnReplayPressed;
        panel.AddChild(_replayButton);

        Button menuButton = UIKit.MakeButton("返回主菜单", "");
        menuButton.Position = new Vector2(370f, 228f);
        menuButton.Size = new Vector2(180f, 46f);
        menuButton.Pressed += OnMenuPressed;
        panel.AddChild(menuButton);

        Label hint = UIKit.MakeLabel("Enter 再来一局 · Esc 返回主菜单", 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(hint, 20f, 300f, 680f, 18f, HorizontalAlignment.Center);
        panel.AddChild(hint);

        if (_replayButton != null)
        {
            _replayButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void OnReplayPressed()
    {
        if (_battle != null && IsInstanceValid(_battle))
        {
            _battle.ReplayRun();
        }
    }

    private void OnMenuPressed()
    {
        if (_battle != null && IsInstanceValid(_battle))
        {
            _battle.BackToMenu();
        }
    }
}
