// 文件：HeroSelectPanel.cs
// 描述：首发英雄选择界面——《奥术防线》已解锁两位以上英雄时，点「开始游戏」进入的第一屏（覆盖在主菜单之上）。
//       规则（设计文档 · 解锁版）：首次游玩只解锁灰须法师，不弹本界面、主菜单直接默认老头开局；
//       候选只从「已解锁英雄」里抽（HeroCatalog.RollStarterCandidates）：灰须法师固定第一位（推荐位），
//       其余已解锁英雄随机取至多 2 位；未解锁英雄不会出现在这里（也不会出现在局内招募三选一，见 RollRecruitCandidates）。
//       卡片横排（1~3 张按数量水平居中），每张：待机动画立绘（按 hero_visual.json 统一身高/居中）、名字、定位、一句话说明；
//       选中卡套主题强调色描边，其余压暗。操作：← → / A D 切换，Enter / Space / 点选中卡 出征，Esc / 返回按钮 回主菜单。
//       「出征」走 RunLauncher.Begin(heroId)：关掉菜单层并进入战斗场景（见 Scripts/Game/Battle/BattleScene.cs）。
//       样式全部走主题（Resources/Theme/<id>.tres，见 UIThemeManager），文字颜色取主题调色板。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public class HeroSelectPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;

    private const float CardW = 240f;
    private const float CardH = 276f;
    private const float CardGap = 24f;
    private const float CardY = 96f;
    private const float BackX = 96f;       // 左下「返回」按钮 x（与 3 张卡时的左边缘对齐）
    private const float GroundY = 140f;    // 卡片内立绘脚底所在的 y
    private const float BodyScale = 2.6f;  // 在 hero_visual 的统一身高（28）上再放大 2.6 倍 ≈ 73 逻辑像素高
    private const int CandidateCount = 3;  // 候选上限（三选一）

    private const string HintDefault = "← → 选择 · Enter 出征 · Esc 返回";

    private sealed class Card
    {
        public Panel Root;
        public AnimatedSprite2D Sprite;
        public Label Name;
        public Label Role;
        public Label Blurb;
        public Label Tag;
    }

    private Control _root;
    private Label _title;
    private Label _sub;
    private Label _hint;
    private Button _confirmButton;
    private Button _backButton;
    private Panel _selFrame;
    private readonly List<Card> _cards = new List<Card>();
    private readonly List<HeroInfo> _candidates = new List<HeroInfo>();
    private int _index;
    private bool _built;
    private string _message = "";

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        PickCandidates();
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
        if (_hint != null)
        {
            _hint.Text = HintDefault;
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            if (c.Sprite != null)
            {
                c.Sprite.Play();
            }
            // 说明标签开了自动换行，但建界面时根节点还没进场景树，Size 会被当时的最小宽度（整行文字宽）夹住；
            // 进树后再设一次，宽度才会落到卡片内、触发行换行。
            if (c.Blurb != null)
            {
                c.Blurb.Size = new Vector2(CardW - 32f, 48f);
            }
        }
        ApplyTheme();
    }

    /// <summary>
    /// 候选只从「已解锁英雄」里抽（HeroCatalog.RollStarterCandidates）：灰须法师固定首位，
    /// 其余已解锁英雄洗牌取至多 2 位；未解锁英雄不会出现在这里。
    /// （首次游玩只解锁了灰须法师，主菜单会直接跳过本界面默认老头开局，见 MainMenuPanel.OnStartPressed。）
    /// </summary>
    private void PickCandidates()
    {
        _candidates.Clear();
        _index = 0;

        ProgressData progress = SaveManager.Load<ProgressData>();
        List<HeroInfo> picks = HeroCatalog.RollStarterCandidates(progress, CandidateCount);
        for (int i = 0; i < picks.Count; i++)
        {
            _candidates.Add(picks[i]);
        }

        TinyLog.Info("HeroSelect", "候选：" + _candidates.Count + " 位（已解锁 " + HeroCatalog.Unlocked(progress).Count + " / " + HeroCatalog.All.Length + "）");
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        BuildBackdrop();
        BuildHeader();
        BuildCards();
        BuildButtons();
        BuildHint();
    }

    /// <summary>背景：与主菜单同一张像素化山谷图，再压一层深色遮罩，把注意力留给卡片。</summary>
    private void BuildBackdrop()
    {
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
        shade.Color = new Color(0.02f, 0.03f, 0.06f, 0.62f);
        shade.Position = Vector2.Zero;
        shade.Size = new Vector2(W, H);
        shade.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(shade);
    }

    private void BuildHeader()
    {
        Panel banner = new Panel();
        banner.ThemeTypeVariation = "HeaderBanner";
        banner.Position = new Vector2(280f, 12f);
        banner.Size = new Vector2(400f, 54f);
        banner.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(banner);

        _title = UIKit.MakeLabel("选择首发英雄", 36, "TitleLabel");
        UIKit.Place(_title, 12f, 2f, 376f, 48f, HorizontalAlignment.Center);
        banner.AddChild(_title);

        _sub = UIKit.MakeLabel("从已解锁的英雄里选一位，守住第一波", 12, "MutedLabel", null, null, false);
        UIKit.Place(_sub, 240f, 70f, 480f, 16f, HorizontalAlignment.Center);
        _root.AddChild(_sub);
    }

    private void BuildCards()
    {
        // 1~3 张卡按数量水平居中：x0 = (960 − 总宽) / 2
        int count = _candidates.Count;
        float totalW = count * CardW + (count - 1) * CardGap;
        float x0 = (W - totalW) * 0.5f;

        for (int i = 0; i < _candidates.Count; i++)
        {
            HeroInfo info = _candidates[i];
            Card card = new Card();

            Panel root = new Panel();
            root.Position = new Vector2(x0 + i * (CardW + CardGap), CardY);
            root.Size = new Vector2(CardW, CardH);
            root.ThemeTypeVariation = "CardPanel";
            root.MouseFilter = Control.MouseFilterEnum.Stop;
            root.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
            int idx = i;
            root.GuiInput += (InputEvent ev) => OnCardInput(idx, ev);
            _root.AddChild(root);
            card.Root = root;

            // 立绘：待机动画，原画朝左 → FlipH 朝右；foot_offset_y 乘上额外放大倍数才是新缩放下的脚底偏移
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
                // 立绘 FlipH 朝右后水平镜像，center_offset_x 的符号跟着反：body 中心 = 节点x - 偏移 → 节点x = 卡中心 + 偏移
                sprite.Position = new Vector2(CardW * 0.5f + visual.CenterOffsetX * BodyScale, GroundY - visual.FootOffsetY * BodyScale);
                sprite.Play(visual.IdleTag);
                root.AddChild(sprite);
                card.Sprite = sprite;
            }
            else
            {
                TinyLog.Warn("HeroSelect", "英雄动画资源缺失: " + framesPath);
            }

            // 推荐角标（只有灰须法师有）
            if (info.Recommended)
            {
                Label tag = UIKit.MakeLabel("推荐", 12, "", null, null, true);
                UIKit.Place(tag, 150f, 8f, 76f, 16f, HorizontalAlignment.Right);
                root.AddChild(tag);
                card.Tag = tag;
            }

            Label nameLabel = UIKit.MakeLabel(info.Name, 24, "", null, null, true);
            UIKit.Place(nameLabel, 8f, 148f, CardW - 16f, 32f, HorizontalAlignment.Center);
            root.AddChild(nameLabel);
            card.Name = nameLabel;

            Label role = UIKit.MakeLabel(info.Role, 12, "");
            UIKit.Place(role, 8f, 182f, CardW - 16f, 16f, HorizontalAlignment.Center);
            root.AddChild(role);
            card.Role = role;

            // 说明按字换行（中文无空格，用 Arbitrary）；先开换行再设 Size，否则 Size 会被单行宽度撑开
            Label blurb = UIKit.MakeLabel(info.Blurb, 12, "");
            UIKit.PlaceBlock(blurb, 16f, 204f, CardW - 32f, 56f, HorizontalAlignment.Center, true);
            root.AddChild(blurb);
            card.Blurb = blurb;

            _cards.Add(card);
        }

        // 选中描边层：放在所有卡片之上，随选中卡位置移动
        _selFrame = UIKit.MakeSelectionFrame();
        _root.AddChild(_selFrame);
    }

    private void BuildButtons()
    {
        _backButton = UIKit.MakeButton("返回", "");
        _backButton.Position = new Vector2(BackX, 404f);
        _backButton.Size = new Vector2(120f, 44f);
        _backButton.FocusMode = Control.FocusModeEnum.None;
        _backButton.Pressed += Back;
        _root.AddChild(_backButton);

        _confirmButton = UIKit.MakeButton("出征", "PrimaryButton");
        _confirmButton.Position = new Vector2(384f, 404f);
        _confirmButton.Size = new Vector2(192f, 44f);
        _confirmButton.FocusMode = Control.FocusModeEnum.None;
        _confirmButton.Pressed += Confirm;
        _root.AddChild(_confirmButton);
    }

    private void BuildHint()
    {
        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel");
        UIKit.Place(_hint, 200f, 470f, 560f, 16f, HorizontalAlignment.Center);
        _root.AddChild(_hint);
    }

    /// <summary>按当前主题刷新：换主题资源 + 按主题调色板给各文字上色（与主菜单/设置面板同一套做法）。</summary>
    public void ApplyTheme()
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
            _sub.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_hint != null)
        {
            // 提示行在面板外的深色背景上，不能用 info.Hint（medieval 的 Hint 是深棕，会看不见），用较亮的 info.Sub
            if (_message == "")
            {
                _hint.AddThemeColorOverride("font_color", info.Sub);
            }
            else
            {
                _hint.AddThemeColorOverride("font_color", info.Accent);
            }
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            c.Name.AddThemeColorOverride("font_color", info.Text);
            c.Role.AddThemeColorOverride("font_color", info.Title);
            c.Blurb.AddThemeColorOverride("font_color", info.Hint);
            if (c.Tag != null)
            {
                c.Tag.AddThemeColorOverride("font_color", info.Accent);
            }
        }
        UpdateSelectionVisual(info);
    }

    /// <summary>选中卡亮起 + 套强调色描边；未选中卡压暗一档。</summary>
    private void UpdateSelectionVisual(UIThemeInfo info)
    {
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            if (i == _index)
            {
                c.Root.Modulate = Colors.White;
            }
            else
            {
                c.Root.Modulate = new Color(0.72f, 0.74f, 0.80f);
            }
        }
        if (_selFrame == null || _cards.Count == 0)
        {
            return;
        }
        Card cur = _cards[_index];
        _selFrame.Position = cur.Root.Position;
        _selFrame.Size = cur.Root.Size;

        _selFrame.Theme = UIThemeManager.LoadTheme(info.Id);
        _selFrame.Visible = true;
    }

    private void OnCardInput(int idx, InputEvent ev)
    {
        InputEventMouseButton mb = ev as InputEventMouseButton;
        if (mb == null || !mb.Pressed || mb.ButtonIndex != MouseButton.Left)
        {
            return;
        }
        if (idx == _index)
        {
            Confirm();
            return;
        }
        Select(idx, true);
    }

    private void OnKey(Key key)
    {
        if (key == Key.Left || key == Key.A)
        {
            Select(_index - 1, true);
            return;
        }
        if (key == Key.Right || key == Key.D)
        {
            Select(_index + 1, true);
            return;
        }
        if (key == Key.Enter || key == Key.KpEnter || key == Key.Space)
        {
            Confirm();
            return;
        }
        if (key == Key.Escape)
        {
            Back();
        }
    }

    /// <summary>切换选中卡（左右循环）。</summary>
    private void Select(int idx, bool withSound)
    {
        if (_cards.Count == 0)
        {
            return;
        }
        int next = idx;
        if (next < 0)
        {
            next = _cards.Count - 1;
        }
        if (next >= _cards.Count)
        {
            next = 0;
        }
        if (next == _index)
        {
            return;
        }
        _index = next;
        if (withSound)
        {
            AudioManager.PlayUISFX("ui_click");
        }
        UpdateSelectionVisual(UIThemeManager.Current);
    }

    /// <summary>出征：交给 RunLauncher 开局——关掉本选人层，挂战斗场景进离屏画布（本面板随 ClosePanel 释放）。</summary>
    private void Confirm()
    {
        if (_candidates.Count == 0 || _index < 0 || _index >= _candidates.Count)
        {
            return;
        }
        HeroInfo chosen = _candidates[_index];
        AudioManager.PlayUISFX("ui_confirm");
        TinyLog.Info("HeroSelect", "首发英雄：" + chosen.Id + " " + chosen.Name);
        RunLauncher.Begin(chosen.Id);
    }

    /// <summary>返回主菜单：关掉选人层，把焦点还给主菜单的「开始游戏」。</summary>
    private void Back()
    {
        AudioManager.PlayUISFX("ui_cancel");
        TinyLog.Info("HeroSelect", "返回主菜单");
        ClosePanel<HeroSelectPanel>();
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.FocusStart();
        }
    }
}
