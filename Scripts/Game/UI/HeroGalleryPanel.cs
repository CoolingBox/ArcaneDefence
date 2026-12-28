// 文件：HeroGalleryPanel.cs
// 描述：英雄图鉴（N4 · 主菜单「图鉴」入口）：把 12 位英雄全部列出来，展示解锁状态与解锁条件（HeroCatalog.UnlockText）。
//       版面 960×540：背景沿用主菜单山谷图 + 压暗遮罩；标题「英雄图鉴」+ 副标（已解锁 N / 12）；
//       4 列 × 3 行共 12 张卡（214×124）：左侧待机立绘（未解锁压成暗色剪影）+ 名字（24px）+ 定位 + 状态行
//       （已解锁显示「已解锁」，未解锁显示 `UnlockText`，如「历史最高到达第 12 波解锁」）；
//       点卡片 / ←→↑↓ 选中 → 底部提示行显示介绍（已解锁：一句话说明；未解锁：解锁条件 + 当前进度对照）；
//       Esc / 「返回」回主菜单并把焦点还给「图鉴」按钮。样式走当前主题。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public class HeroGalleryPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;

    private const float CardW = 214f;
    private const float CardH = 116f;
    private const float CardGapX = 12f;
    private const float CardGapY = 8f;
    private const float GridX0 = 34f;
    private const float GridY0 = 84f;
    private const int Columns = 4;
    private const float PortraitW = 58f;       // 左下肖像井尺寸（内层 ClipContents 裁切，武器不会伸进文字列）
    private const float PortraitH = 62f;
    private const float BodyScale = 1.55f;     // 统一身高 28 → 约 43 逻辑像素
    private const float PortraitFootY = 53f;   // 肖像井内脚底 y
    private const string HintDefault = "点卡片 / ←→↑↓ 查看 · Esc 返回";

    private sealed class Card
    {
        public Button Root;
        public AnimatedSprite2D Sprite;
        public Label Name;
        public Label Role;
        public Label Status;
        public HeroInfo Info;
        public bool Unlocked;
    }

    private Control _root;
    private Label _title;
    private Label _sub;
    private Label _hint;
    private Panel _selFrame;
    private Button _backButton;
    private readonly List<Card> _cards = new List<Card>();
    private ProgressData _progress;
    private int _index;
    private bool _built;

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        _progress = SaveManager.Load<ProgressData>();
        if (_progress != null)
        {
            _progress.EnsureTalentFields();
        }
        Build();
        ApplyTheme();

        UIKeyRouter router = new UIKeyRouter();
        router.KeyPressed = OnKey;
        _root.AddChild(router);
    }

    public override void OnShow()
    {
        base.OnShow();
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Sprite != null)
            {
                _cards[i].Sprite.Play();
            }
        }
        ApplyTheme();
        Select(_index, false, false);
    }

    // ============================ 搭界面 ============================

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        TextureRect backdrop = new TextureRect();
        backdrop.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        backdrop.StretchMode = TextureRect.StretchModeEnum.Scale;
        backdrop.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        backdrop.MouseFilter = Control.MouseFilterEnum.Ignore;
        backdrop.Texture = UIKit.Art("backdrop.png");
        backdrop.Position = Vector2.Zero;
        backdrop.Size = new Vector2(W, H);
        _root.AddChild(backdrop);

        ColorRect shade = new ColorRect();
        shade.Color = new Color(0.02f, 0.03f, 0.06f, 0.68f);
        shade.Position = Vector2.Zero;
        shade.Size = new Vector2(W, H);
        shade.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(shade);

        Panel banner = new Panel();
        banner.ThemeTypeVariation = "HeaderBanner";
        banner.Position = new Vector2(290f, 6f);
        banner.Size = new Vector2(380f, 70f);
        banner.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(banner);

        _title = UIKit.MakeLabel("英雄图鉴", 36, "TitleLabel");
        UIKit.Place(_title, 12f, 0f, 356f, 44f, HorizontalAlignment.Center);
        banner.AddChild(_title);

        _sub = UIKit.MakeLabel("", 12, "MutedLabel", null, null, false);
        UIKit.PlaceBlock(_sub, 12f, 46f, 356f, 18f, HorizontalAlignment.Center, false);
        banner.AddChild(_sub);

        BuildCards();
        BuildFooter();
    }

    private int UnlockedCount()
    {
        HeroInfo[] all = HeroCatalog.All;
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (HeroCatalog.IsUnlocked(all[i], _progress))
            {
                n++;
            }
        }
        return n;
    }

    private void BuildCards()
    {
        HeroInfo[] all = HeroCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            HeroInfo info = all[i];
            bool unlocked = HeroCatalog.IsUnlocked(info, _progress);
            Card card = new Card();
            card.Info = info;
            card.Unlocked = unlocked;

            int col = i % Columns;
            int row = i / Columns;
            Button root = UIKit.MakeButton("", "CardButton");
            root.Position = new Vector2(GridX0 + col * (CardW + CardGapX), GridY0 + row * (CardH + CardGapY));
            root.Size = new Vector2(CardW, CardH);
            root.FocusMode = Control.FocusModeEnum.None;
            root.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            int idx = i;
            root.Pressed += delegate { Select(idx, true, true); };
            _root.AddChild(root);
            card.Root = root;

            // 左下肖像井：深色凹槽底 + ClipContents 裁切，立绘严格限制在 58×62 框内
            Panel well = new Panel();
            well.ThemeTypeVariation = "CardPanel";
            well.Position = new Vector2(12f, 40f);
            well.Size = new Vector2(PortraitW, PortraitH);
            well.MouseFilter = Control.MouseFilterEnum.Ignore;
            root.AddChild(well);

            Control clip = new Control();
            clip.Position = Vector2.Zero;
            clip.Size = new Vector2(PortraitW, PortraitH);
            clip.ClipContents = true;
            clip.MouseFilter = Control.MouseFilterEnum.Ignore;
            well.AddChild(clip);

            string framesPath = "res://Resources/Art/Characters/hero/" + info.Id + "/" + info.Id + "_frames.tres";
            SpriteFrames frames = ResourceLoader.Load<SpriteFrames>(framesPath);
            if (frames != null)
            {
                HeroVisual visual = HeroCatalog.Visual(info.Id);
                AnimatedSprite2D sprite = new AnimatedSprite2D();
                sprite.SpriteFrames = frames;
                sprite.Animation = visual.IdleTag;
                sprite.Centered = true;
                sprite.FlipH = true;
                sprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
                sprite.Scale = new Vector2(visual.DisplayScale * BodyScale, visual.DisplayScale * BodyScale);
                float cx = PortraitW * 0.5f + visual.CenterOffsetX * BodyScale;
                float cy = PortraitFootY - visual.FootOffsetY * BodyScale;
                sprite.Position = new Vector2(cx, cy);
                sprite.Play(visual.IdleTag);
                if (!unlocked)
                {
                    sprite.Modulate = new Color(0.22f, 0.25f, 0.34f, 0.95f);
                }
                clip.AddChild(sprite);
                card.Sprite = sprite;
            }

            Label name = UIKit.MakeLabel(info.Name, 24, "", null, null, false);
            name.ClipText = true;
            UIKit.Place(name, 12f, 6f, CardW - 24f, 28f, HorizontalAlignment.Left);
            root.AddChild(name);
            card.Name = name;

            Label role = UIKit.MakeLabel(info.Role, 12, "", null, null, false);
            UIKit.PlaceBlock(role, 80f, 42f, CardW - 92f, 18f, HorizontalAlignment.Left, false);
            root.AddChild(role);
            card.Role = role;

            string statusText = unlocked ? "已解锁" : HeroCatalog.UnlockText(info);
            Label status = UIKit.MakeLabel(statusText, 12, "", null, null, false);
            UIKit.PlaceBlock(status, 80f, 62f, CardW - 92f, 42f, HorizontalAlignment.Left, true);
            root.AddChild(status);
            card.Status = status;

            _cards.Add(card);
        }

        // 战术角标选中框（盖在所有卡片之上，随选中卡移动）
        _selFrame = UIKit.MakeSelectionFrame();
        _root.AddChild(_selFrame);
    }

    private void BuildFooter()
    {
        _backButton = UIKit.MakeButton("返回", "", 24);
        _backButton.Position = new Vector2(34f, 468f);
        _backButton.Size = new Vector2(120f, 38f);
        _backButton.FocusMode = Control.FocusModeEnum.None;
        _backButton.Pressed += Back;
        _root.AddChild(_backButton);

        PanelContainer bar = new PanelContainer();
        bar.ThemeTypeVariation = "ToolbarPanel";
        bar.Position = new Vector2(166f, 468f);
        bar.Size = new Vector2(760f, 38f);
        bar.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(bar);

        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel", null, null, false);
        _hint.HorizontalAlignment = HorizontalAlignment.Left;
        _hint.VerticalAlignment = VerticalAlignment.Center;
        _hint.ClipText = true;
        bar.AddChild(_hint);
    }

    // ============================ 主题 / 选中 ============================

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
        if (_sub != null)
        {
            _sub.Text = "已解锁 " + UnlockedCount() + " / " + _cards.Count + " · 点击卡片查看介绍与解锁条件";
            _sub.AddThemeColorOverride("font_color", info.Sub);
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            c.Name.AddThemeColorOverride("font_color", c.Unlocked ? info.Text : info.Sub);
            c.Role.AddThemeColorOverride("font_color", c.Unlocked ? info.Accent : info.Hint);
            c.Status.AddThemeColorOverride("font_color", c.Unlocked ? info.Success : info.Sub);
        }
        if (_hint != null)
        {
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
        UpdateSelFrame(info);
    }

    private void UpdateSelFrame(UIThemeInfo info)
    {
        if (_selFrame == null || _cards.Count == 0 || _index < 0 || _index >= _cards.Count)
        {
            return;
        }
        Card cur = _cards[_index];
        _selFrame.Position = cur.Root.Position;
        _selFrame.Size = cur.Root.Size;
        _selFrame.Theme = UIThemeManager.LoadTheme(info.Id);
        _selFrame.Visible = true;
    }

    // ============================ 选择 / 详情 ============================

    private void Select(int idx, bool click, bool updateDetail)
    {
        if (_cards.Count == 0)
        {
            return;
        }
        if (idx < 0)
        {
            idx = _cards.Count - 1;
        }
        if (idx >= _cards.Count)
        {
            idx = 0;
        }
        _index = idx;
        if (click)
        {
            AudioManager.PlayUISFX("ui_click");
        }
        UIThemeInfo info = UIThemeManager.Current;
        UpdateSelFrame(info);
        if (updateDetail)
        {
            ShowDetail();
        }
    }

    /// <summary>底部提示行：已解锁显示定位 + 一句话说明；未解锁显示解锁条件 + 当前进度对照。</summary>
    private void ShowDetail()
    {
        if (_hint == null || _index < 0 || _index >= _cards.Count)
        {
            return;
        }
        Card c = _cards[_index];
        HeroInfo hero = c.Info;
        string text;
        if (c.Unlocked)
        {
            text = hero.Name + " · " + hero.Role + " —— " + hero.Blurb;
        }
        else
        {
            string cur = "";
            if (_progress != null)
            {
                cur = "（当前：最高第 " + _progress.MaxWaveReached + " 波 · 已完成 " + _progress.RunsFinished + " 局）";
            }
            text = hero.Name + " · " + hero.Role + " —— 解锁条件：" + HeroCatalog.UnlockText(hero) + cur;
        }
        _hint.Text = text;
        _hint.AddThemeColorOverride("font_color", c.Unlocked ? UIThemeManager.Current.Accent : UIThemeManager.Current.Sub);
    }

    // ============================ 输入 ============================

    private void OnKey(Key key)
    {
        if (key == Key.Left || key == Key.A)
        {
            Select(_index - 1, true, true);
            return;
        }
        if (key == Key.Right || key == Key.D)
        {
            Select(_index + 1, true, true);
            return;
        }
        if (key == Key.Up || key == Key.W)
        {
            Select(_index - Columns >= 0 ? _index - Columns : _index - Columns + _cards.Count, true, true);
            return;
        }
        if (key == Key.Down || key == Key.S)
        {
            Select((_index + Columns) % _cards.Count, true, true);
            return;
        }
        if (key == Key.Escape)
        {
            Back();
        }
    }

    private void Back()
    {
        AudioManager.PlayUISFX("ui_cancel");
        TinyLog.Info("Gallery", "关闭英雄图鉴");
        ClosePanel<HeroGalleryPanel>();
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.FocusGallery();
        }
    }
}
