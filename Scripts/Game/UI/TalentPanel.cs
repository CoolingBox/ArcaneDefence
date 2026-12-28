// 文件：TalentPanel.cs
// 描述：局外天赋面板（覆盖在主菜单上的模态层，入口：主菜单「天赋」按钮）。
//       两套天赋页共用一个 3 列 × 最多 4 行的卡片布局（全局·抉择 4 节点：+g_reroll 命运重骰），顶栏用 ◀ 页签 ▶ 翻页：
//         · 第 0 页「全局天赋」：防线 / 运营 / 抉择 三列（点数池 ProgressData.GlobalTalentPoints）
//         · 第 1..N 页「英雄天赋 · 某英雄」：每位已解锁英雄各一页，本命 / 战技 / 传承 三列（点数池 HeroTalentPoints[heroId]）
//       每张卡片：天赋名 / Lv.n/N / 每级说明（Desc）/ 当前 → 下级数值 / 状态（可升级 · 天赋点不足 · 已满级）。
//       点击卡片（或聚焦后 Enter）消耗 1 点升 1 级并立刻写回 ProgressData；点数不足 / 已满级只提示不扣点。
//       节点表来自 Resources/Config/ArcaneTalentConfig.json（TalentCatalog，Excel 生成）；Font / 配色走当前主题。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public class TalentPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;
    private const float PanelX = 60f;
    private const float PanelY = 16f;
    private const float PanelW = 840f;
    private const float PanelH = 508f;
    private const float ColX0 = 24f;
    private const float ColW = 256f;
    private const float ColGap = 12f;
    private const float HeadY = 48f;
    private const float CardY0 = 86f;
    private const float CardH = 90f;      // 单支最多 4 节点：4×90 + 3×5 = 375，底边 461 给底栏留间距
    private const float CardGap = 5f;
    private const string HintDefault = "点击卡片消耗 1 点升级 · 「洗点」返还本页已投点数 · ←▶ 翻页 · Esc 返回";

    private sealed class PageInfo
    {
        public string Page = "Global";
        public string HeroId = "";
        public string Title = "";
    }

    private sealed class CardRef
    {
        public TalentDef Def;
        public Button Button;
        public Label Name;
        public Label Level;
        public Label Desc;
        public Label Value;
        public Label Status;
    }

    private Control _root;
    private Control _cardsRoot;
    private Label _title;
    private Label _pageLabel;
    private Label _pointsLabel;
    private Label _hint;
    private Button _prevButton;
    private Button _nextButton;
    private Button _respecButton;
    private readonly List<PageInfo> _pages = new List<PageInfo>();
    private readonly List<CardRef> _cards = new List<CardRef>();
    private ProgressData _progress;
    private int _pageIndex;
    private bool _built;

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        Build();
        ApplyTheme();

        UIKeyRouter router = new UIKeyRouter();
        router.KeyPressed = OnKey;
        _root.AddChild(router);
    }

    public override void OnShow()
    {
        base.OnShow();
        _message = "";
        _progress = SaveManager.Load<ProgressData>();
        _progress.EnsureTalentFields();
        BuildPages();

        // 调试参数 --talent-page=N：直接翻到第 N 页（0=全局，1..=第 N 位已解锁英雄）
        _pageIndex = 0;
        string pageArg = UserArgValue("--talent-page=");
        if (pageArg != "")
        {
            int parsed;
            if (int.TryParse(pageArg, out parsed) && parsed >= 0 && parsed < _pages.Count)
            {
                _pageIndex = parsed;
            }
        }
        RebuildCards();
        RefreshCards();
        if (_hint != null)
        {
            _hint.Text = HintDefault;
        }
        if (_cards.Count > 0 && _cards[0].Button != null)
        {
            _cards[0].Button.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private static string UserArgValue(string prefix)
    {
        string[] args = OS.GetCmdlineUserArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith(prefix))
            {
                return args[i].Substring(prefix.Length);
            }
        }
        return "";
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        ColorRect overlay = new ColorRect();
        overlay.Color = new Color(0.02f, 0.03f, 0.06f, 0.66f);
        overlay.Position = Vector2.Zero;
        overlay.Size = new Vector2(W, H);
        overlay.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(overlay);

        Panel panel = new Panel();
        panel.Position = new Vector2(PanelX, PanelY);
        panel.Size = new Vector2(PanelW, PanelH);
        _root.AddChild(panel);

        _title = UIKit.MakeLabel("天赋", 36, "TitleLabel", null, null, true);
        UIKit.Place(_title, 28f, 10f, 120f, 44f, HorizontalAlignment.Left);
        panel.AddChild(_title);

        _prevButton = UIKit.MakeButton("◀", "");
        _prevButton.Position = new Vector2(150f, 14f);
        _prevButton.Size = new Vector2(48f, 36f);
        _prevButton.FocusMode = Control.FocusModeEnum.None;
        _prevButton.Pressed += delegate { SwitchPage(-1); };
        panel.AddChild(_prevButton);

        _pageLabel = UIKit.MakeLabel("全局天赋", 24, "TitleLabel", null, null, true);
        UIKit.Place(_pageLabel, 200f, 14f, 300f, 36f, HorizontalAlignment.Left);
        panel.AddChild(_pageLabel);

        _nextButton = UIKit.MakeButton("▶", "");
        _nextButton.Position = new Vector2(496f, 14f);
        _nextButton.Size = new Vector2(48f, 36f);
        _nextButton.FocusMode = Control.FocusModeEnum.None;
        _nextButton.Pressed += delegate { SwitchPage(1); };
        panel.AddChild(_nextButton);

        _pointsLabel = UIKit.MakeLabel("可用天赋点：0", 24, "TitleLabel", null, null, true);
        UIKit.Place(_pointsLabel, 540f, 14f, 272f, 36f, HorizontalAlignment.Right);
        panel.AddChild(_pointsLabel);

        _cardsRoot = new Control();
        _cardsRoot.Position = Vector2.Zero;
        _cardsRoot.Size = new Vector2(PanelW, PanelH);
        _cardsRoot.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.AddChild(_cardsRoot);

        // 洗点按钮：左下角，把当前页已投入的天赋点全部退回（不消耗任何资源）
        _respecButton = UIKit.MakeButton("洗点返还", "", 12);
        _respecButton.Position = new Vector2(24f, 470f);
        _respecButton.Size = new Vector2(128f, 30f);
        _respecButton.Pressed += OnRespecPressed;
        panel.AddChild(_respecButton);

        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel", null, null, false);
        UIKit.Place(_hint, 164f, 477f, PanelW - 188f, 16f, HorizontalAlignment.Center);
        panel.AddChild(_hint);
    }

    private string _message = "";

    public override void OnHide()
    {
        GameObject.Hide();
    }

    private void ApplyTheme()
    {
        UIThemeInfo info = UIThemeManager.Current;
        Theme theme = UIThemeManager.LoadTheme(info.Id);
        if (theme != null)
        {
            _root.Theme = theme;
        }
        if (_title != null)
        {
            _title.AddThemeColorOverride("font_color", info.Title);
        }
        if (_pageLabel != null)
        {
            _pageLabel.AddThemeColorOverride("font_color", info.Text);
        }
        if (_pointsLabel != null)
        {
            _pointsLabel.AddThemeColorOverride("font_color", info.Accent);
        }
        if (_hint != null)
        {
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
        PageInfo page = CurrentPage;
        int points = 0;
        if (page != null && _progress != null)
        {
            points = (int)TalentCatalog.SpendablePoints(_progress, page.Page, CurrentHeroId());
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            StyleCard(_cards[i], info, TalentCatalog.GetLevel(_progress, _cards[i].Def, CurrentHeroId()), points);
        }
    }

    private PageInfo CurrentPage
    {
        get
        {
            if (_pageIndex < 0 || _pageIndex >= _pages.Count)
            {
                return null;
            }
            return _pages[_pageIndex];
        }
    }

    private string CurrentHeroId()
    {
        PageInfo page = CurrentPage;
        if (page == null || page.Page != TalentCatalog.PageHero)
        {
            return "";
        }
        return page.HeroId;
    }

    /// <summary>页签列表：第 0 页全局天赋 + 每位已解锁英雄一页（按解锁顺序）。</summary>
    private void BuildPages()
    {
        _pages.Clear();
        PageInfo global = new PageInfo();
        global.Page = TalentCatalog.PageGlobal;
        global.Title = "全局天赋";
        _pages.Add(global);

        List<HeroInfo> unlocked = HeroCatalog.Unlocked(_progress);
        for (int i = 0; i < unlocked.Count; i++)
        {
            PageInfo page = new PageInfo();
            page.Page = TalentCatalog.PageHero;
            page.HeroId = unlocked[i].Id;
            page.Title = "英雄天赋 · " + unlocked[i].Name;
            _pages.Add(page);
        }
    }

    /// <summary>按当前页签重建 3 列（分支）× 每列节点卡片。</summary>
    private void RebuildCards()
    {
        _cards.Clear();
        if (_cardsRoot != null)
        {
            Godot.Collections.Array<Node> old = _cardsRoot.GetChildren();
            for (int i = 0; i < old.Count; i++)
            {
                old[i].QueueFree();
            }
        }
        PageInfo page = CurrentPage;
        if (page == null)
        {
            return;
        }
        UIThemeInfo info = UIThemeManager.Current;
        if (_pageLabel != null)
        {
            _pageLabel.Text = page.Title;
        }

        List<TalentDef> defs = TalentCatalog.ForPage(page.Page);
        List<string> branches = TalentCatalog.BranchesOf(page.Page);

        // 分支标题 + 每个分支下的行号
        for (int b = 0; b < branches.Count && b < 3; b++)
        {
            float x = ColX0 + b * (ColW + ColGap);
            Label head = UIKit.MakeLabel(branches[b], 24, "HeaderLabel", info.Title, null, false);
            UIKit.Place(head, x, HeadY, ColW, 28f, HorizontalAlignment.Center);
            _cardsRoot.AddChild(head);

            ColorRect rule = new ColorRect();
            rule.Color = new Color(info.Title.R, info.Title.G, info.Title.B, 0.42f);
            rule.Position = new Vector2(x + 8f, HeadY + 31f);
            rule.Size = new Vector2(ColW - 16f, 2f);
            rule.MouseFilter = Control.MouseFilterEnum.Ignore;
            _cardsRoot.AddChild(rule);
        }

        int[] rowInBranch = new int[branches.Count];
        for (int i = 0; i < defs.Count; i++)
        {
            TalentDef def = defs[i];
            int b = branches.IndexOf(def.Branch);
            if (b < 0)
            {
                b = 0;
            }
            int row = rowInBranch[b];
            rowInBranch[b] = row + 1;
            float x = ColX0 + b * (ColW + ColGap);
            float y = CardY0 + row * (CardH + CardGap);
            CardRef card = BuildCard(def, x, y);
            _cards.Add(card);
        }
    }

    private CardRef BuildCard(TalentDef def, float x, float y)
    {
        UIThemeInfo info = UIThemeManager.Current;
        CardRef card = new CardRef();
        card.Def = def;

        Button button = new Button();
        button.ThemeTypeVariation = "CardButton";
        button.Text = "";
        button.Position = new Vector2(x, y);
        button.Size = new Vector2(ColW, CardH);
        button.FocusMode = Control.FocusModeEnum.All;
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        TalentDef captured = def;
        button.Pressed += delegate { OnCardPressed(captured); };
        _cardsRoot.AddChild(button);
        card.Button = button;

        card.Name = UIKit.MakeLabel(def.Name, 24, "", info.Text, null, false);
        UIKit.PlaceBlock(card.Name, 12f, 3f, 142f, 28f, HorizontalAlignment.Left, false);
        button.AddChild(card.Name);

        card.Level = UIKit.MakeLabel("Lv.0/" + def.MaxLevel, 24, "", info.Title, null, false);
        UIKit.PlaceBlock(card.Level, 154f, 3f, ColW - 166f, 28f, HorizontalAlignment.Right, false);
        button.AddChild(card.Level);

        card.Desc = UIKit.MakeLabel(def.Desc, 12, "", info.Sub, null, false);
        UIKit.PlaceBlock(card.Desc, 12f, 36f, ColW - 24f, 17f, HorizontalAlignment.Left, false);
        button.AddChild(card.Desc);

        card.Value = UIKit.MakeLabel("", 12, "", info.Text, null, false);
        UIKit.PlaceBlock(card.Value, 12f, 51f, ColW - 24f, 17f, HorizontalAlignment.Left, false);
        button.AddChild(card.Value);

        card.Status = UIKit.MakeLabel("", 12, "", info.Sub, null, false);
        UIKit.PlaceBlock(card.Status, 12f, 66f, ColW - 24f, 17f, HorizontalAlignment.Left, false);
        button.AddChild(card.Status);
        return card;
    }

    /// <summary>按当前等级 / 点数刷新全部卡片与顶栏点数。</summary>
    private void RefreshCards()
    {
        PageInfo page = CurrentPage;
        if (page == null || _progress == null)
        {
            return;
        }
        UIThemeInfo info = UIThemeManager.Current;
        string heroId = CurrentHeroId();
        int points = (int)TalentCatalog.SpendablePoints(_progress, page.Page, heroId);
        if (_pointsLabel != null)
        {
            _pointsLabel.Text = "可用天赋点：" + points;
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            CardRef card = _cards[i];
            int lv = TalentCatalog.GetLevel(_progress, card.Def, heroId);
            card.Level.Text = "Lv." + lv + "/" + card.Def.MaxLevel;
            if (lv >= card.Def.MaxLevel)
            {
                card.Value.Text = "当前 " + TalentCatalog.FormatValue(card.Def, lv);
                card.Status.Text = "已满级";
            }
            else
            {
                card.Value.Text = "当前 " + TalentCatalog.FormatValue(card.Def, lv) + " → 下级 " + TalentCatalog.FormatValue(card.Def, lv + 1);
                if (points >= 1)
                {
                    card.Status.Text = "可升级（消耗 1 点）";
                }
                else
                {
                    card.Status.Text = "天赋点不足";
                }
            }
            StyleCard(card, info, lv, points);
        }
    }

    private static void StyleCard(CardRef card, UIThemeInfo info, int level, int points)
    {
        if (card == null)
        {
            return;
        }
        card.Name.AddThemeColorOverride("font_color", info.Text);
        card.Level.AddThemeColorOverride("font_color", info.Title);
        card.Desc.AddThemeColorOverride("font_color", info.Sub);
        if (level >= card.Def.MaxLevel)
        {
            card.Value.AddThemeColorOverride("font_color", info.Sub);
            card.Status.AddThemeColorOverride("font_color", info.Sub);
        }
        else if (points >= 1)
        {
            card.Value.AddThemeColorOverride("font_color", info.Text);
            card.Status.AddThemeColorOverride("font_color", info.Success);
        }
        else
        {
            card.Value.AddThemeColorOverride("font_color", info.Sub);
            card.Status.AddThemeColorOverride("font_color", info.Sub);
        }
    }

    private void OnCardPressed(TalentDef def)
    {
        PageInfo page = CurrentPage;
        if (page == null || _progress == null || def == null)
        {
            return;
        }
        string heroId = CurrentHeroId();
        int before = TalentCatalog.GetLevel(_progress, def, heroId);
        int newLevel;
        long left;
        if (!TalentCatalog.TryUpgrade(_progress, def, heroId, out newLevel, out left))
        {
            AudioManager.PlayUISFX("ui_cancel");
            if (before >= def.MaxLevel)
            {
                ShowMessage("已满级：" + def.Name, false);
            }
            else
            {
                ShowMessage("天赋点不足：升级「" + def.Name + "」需要 1 点", false);
            }
            RefreshCards();
            return;
        }

        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_confirm");
        string where = page.Page == TalentCatalog.PageHero ? "英雄 " + heroId : "全局";
        TinyLog.Info("Talent", "升级天赋：" + def.Name + "（" + def.Key + "）Lv." + before + " → " + newLevel
            + "，剩余点数 " + left + "（" + where + "）");
        ShowMessage("已升级：" + def.Name + " Lv." + newLevel + "/" + def.MaxLevel, true);
        RefreshCards();
    }

    private void ShowMessage(string text, bool ok)
    {
        _message = text;
        if (_hint == null)
        {
            return;
        }
        UIThemeInfo info = UIThemeManager.Current;
        _hint.Text = text;
        _hint.AddThemeColorOverride("font_color", ok ? info.Accent : info.Danger);
    }

    /// <summary>
    /// 洗点返还：把当前页（全局 / 当前英雄页）已投入的点数全部退回该页点数池，立刻存盘 + 刷新卡片。
    /// 只影响当前页；不消耗余烬 / 货币（洗点成本为 0，避免前期点错就卡死）。
    /// </summary>
    private void OnRespecPressed()
    {
        PageInfo page = CurrentPage;
        if (page == null || _progress == null)
        {
            return;
        }
        string heroId = page.Page == TalentCatalog.PageHero ? CurrentHeroId() : "";
        int nodes;
        long refund = TalentCatalog.Respec(_progress, page.Page, heroId, out nodes);
        if (refund <= 0)
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage("本页还没有已投入的天赋点", false);
            RefreshCards();
            return;
        }
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_confirm");
        string where = page.Page == TalentCatalog.PageHero ? ("英雄 " + heroId) : "全局";
        long left = TalentCatalog.SpendablePoints(_progress, page.Page, heroId);
        TinyLog.Info("Talent", "洗点：" + where + " 重置 " + nodes + " 个节点，返还 " + refund + " 点（可用 " + left + "）");
        ShowMessage("已洗点：" + nodes + " 个节点归零，返还 " + refund + " 点", true);
        RefreshCards();
    }

    private void SwitchPage(int delta)
    {
        if (_pages.Count == 0)
        {
            return;
        }
        int next = (_pageIndex + delta + _pages.Count) % _pages.Count;
        if (next == _pageIndex)
        {
            return;
        }
        _pageIndex = next;
        _message = "";
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Talent", "切换天赋页：" + _pages[_pageIndex].Title);
        if (_hint != null)
        {
            UIThemeInfo info = UIThemeManager.Current;
            _hint.Text = HintDefault;
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
        RebuildCards();
        RefreshCards();
        if (_cards.Count > 0 && _cards[0].Button != null)
        {
            _cards[0].Button.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void OnKey(Key key)
    {
        if (key == Key.Escape)
        {
            AudioManager.PlayUISFX("ui_close");
            ClosePanel<TalentPanel>();
            if (MainMenuPanel.Instance != null)
            {
                MainMenuPanel.Instance.FocusTalent();
            }
        }
    }
}
