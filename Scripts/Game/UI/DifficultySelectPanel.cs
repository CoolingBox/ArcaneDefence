// 文件：DifficultySelectPanel.cs
// 描述：开局难度选择面板（2026-12-23，覆盖在主菜单之上的模态层）。
//       主菜单「开始游戏」先进入本面板（RunDifficultyCatalog：轻松 / 普通 / 困难 / 噩梦，只改怪物最大生命倍率，
//       经验 / 余烬 / 装备掉落 / 解锁条件不变）；选定后：首次游玩（只解锁灰须法师）直接出征，
//       已解锁两位以上则接着进首发英雄选择 HeroSelectPanel，再由 RunLauncher.Begin 带 RunLauncher.Difficulty 开局。
//       交互：← → / A D 切换难度，Enter / Space / 点选中卡 出征，Esc / 返回按钮 回主菜单。
//       样式走当前主题（UIThemeManager），配色与英雄选择面板一致；字号只用 24 / 12。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public class DifficultySelectPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;
    private const float CardW = 214f;
    private const float CardH = 214f;
    private const float CardGap = 22f;
    private const float CardY = 112f;
    private const string HintDefault = "← → 选择难度 · Enter 出征 · Esc 返回";

    private sealed class Card
    {
        public Panel Root;
        public Label Name;
        public Label Value;
        public Label Sub;
        public Label Blurb;
        public Label Tag;
    }

    private Control _root;
    private Label _title;
    private Label _sub;
    private Label _hint;
    private Panel _selFrame;
    private Button _confirmButton;
    private Button _backButton;
    private Label _nightNote;
    private readonly List<Card> _cards = new List<Card>();
    private int _index;
    private bool _built;

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        RunDifficultyInfo pre = RunLauncher.Difficulty;
        _index = 0;
        for (int i = 0; i < RunDifficultyCatalog.All.Length; i++)
        {
            if (pre != null && RunDifficultyCatalog.All[i].Id == pre.Id)
            {
                _index = i;
                break;
            }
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
        // 说明标签开了自动换行，但建界面时根节点还没进场景树，Size 会被当时的最小宽度（整行文字宽）夹住；
        // 进树后再设一次，宽度才会落到卡片内、触发行换行（与 HeroSelectPanel 同一处理）。
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            if (c.Blurb != null)
            {
                c.Blurb.Size = new Vector2(CardW - 32f, 60f);
            }
        }
        ApplyTheme();
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        // 背景：与主菜单 / 选人界面同一张像素化山谷图，再压一层深色遮罩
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

        Panel banner = new Panel();
        banner.ThemeTypeVariation = "HeaderBanner";
        banner.Position = new Vector2(330f, 12f);
        banner.Size = new Vector2(300f, 52f);
        banner.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(banner);

        _title = UIKit.MakeLabel("选择难度", 36, "TitleLabel");
        UIKit.Place(_title, 12f, 2f, 276f, 46f, HorizontalAlignment.Center);
        banner.AddChild(_title);

        _sub = UIKit.MakeLabel("难度只改怪物最大生命；经验、余烬、掉落与解锁不变", 12, "MutedLabel", null, null, false);
        UIKit.Place(_sub, 160f, 68f, 640f, 16f, HorizontalAlignment.Center);
        _root.AddChild(_sub);

        RunDifficultyInfo[] list = RunDifficultyCatalog.All;
        float totalW = list.Length * CardW + (list.Length - 1) * CardGap;
        float x0 = (W - totalW) * 0.5f;

        for (int i = 0; i < list.Length; i++)
        {
            RunDifficultyInfo info = list[i];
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

            if (info.Recommended)
            {
                Label tag = UIKit.MakeLabel("推荐", 12, "", null, null, true);
                UIKit.Place(tag, CardW - 74f, 10f, 58f, 16f, HorizontalAlignment.Right);
                root.AddChild(tag);
                card.Tag = tag;
            }

            Label nameLabel = UIKit.MakeLabel(info.Name, 24, "", null, null, true);
            UIKit.Place(nameLabel, 8f, 32f, CardW - 16f, 32f, HorizontalAlignment.Center);
            root.AddChild(nameLabel);
            card.Name = nameLabel;

            Label valueLabel = UIKit.MakeLabel("×" + info.MonsterHpMul.ToString("0.00"), 24, "", null, null, true);
            UIKit.Place(valueLabel, 8f, 72f, CardW - 16f, 32f, HorizontalAlignment.Center);
            root.AddChild(valueLabel);
            card.Value = valueLabel;

            Label sub = UIKit.MakeLabel("怪物最大生命倍率", 12, "", null, null, true);
            UIKit.Place(sub, 8f, 108f, CardW - 16f, 16f, HorizontalAlignment.Center);
            root.AddChild(sub);
            card.Sub = sub;

            Label blurb = UIKit.MakeLabel(info.Blurb, 12, "");
            UIKit.PlaceBlock(blurb, 16f, 138f, CardW - 32f, 60f, HorizontalAlignment.Center, true);
            root.AddChild(blurb);
            card.Blurb = blurb;

            _cards.Add(card);
        }

        // 选中描边层：放在所有卡片之上，随选中卡移动
        _selFrame = UIKit.MakeSelectionFrame();
        _root.AddChild(_selFrame);

        // 机制说明：狂暴模式 = 夜晚（不是独立难度）；入夜双方同时狂暴，可随昼夜循环重复到来
        _nightNote = UIKit.MakeLabel("入夜进入狂暴模式：怪更多更快更凶 · 英雄也更快 / 多弹 / 多目标", 12, "MutedLabel", null, null, false);
        UIKit.Place(_nightNote, 130f, 354f, 700f, 16f, HorizontalAlignment.Center);
        _root.AddChild(_nightNote);

        _backButton = UIKit.MakeButton("返回", "");
        _backButton.Position = new Vector2(96f, 404f);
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

        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel", null, null, false);
        UIKit.Place(_hint, 200f, 470f, 560f, 16f, HorizontalAlignment.Center);
        _root.AddChild(_hint);
    }

    /// <summary>按当前主题刷新：换主题资源 + 按主题调色板给各文字上色。</summary>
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
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_nightNote != null)
        {
            _nightNote.AddThemeColorOverride("font_color", info.Sub);
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            Card c = _cards[i];
            c.Name.AddThemeColorOverride("font_color", info.Text);
            c.Value.AddThemeColorOverride("font_color", info.Title);
            c.Sub.AddThemeColorOverride("font_color", info.Sub);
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

    /// <summary>出征：写入 RunLauncher.Difficulty；首次游玩直接以灰须法师开局，已解锁多位则转首发英雄选择。</summary>
    private void Confirm()
    {
        RunDifficultyInfo[] list = RunDifficultyCatalog.All;
        if (_index < 0 || _index >= list.Length)
        {
            return;
        }
        RunDifficultyInfo choice = list[_index];
        RunLauncher.Difficulty = choice;
        AudioManager.PlayUISFX("ui_confirm");
        TinyLog.Info("Difficulty", "开局难度：" + choice.Name + "（怪物最大生命 ×" + choice.MonsterHpMul.ToString("0.00") + "）");

        ProgressData progress = SaveManager.Load<ProgressData>();
        int unlocked = HeroCatalog.Unlocked(progress).Count;
        ClosePanel<DifficultySelectPanel>();
        if (unlocked <= 1)
        {
            TinyLog.Info("Difficulty", "首次游玩：直接以 " + HeroCatalog.StarterId + " 开局");
            RunLauncher.Begin(HeroCatalog.StarterId);
            return;
        }
        UIManager.ShowPanel<HeroSelectPanel>();
    }

    /// <summary>返回主菜单：关掉本面板，把焦点还给主菜单的「开始游戏」。</summary>
    private void Back()
    {
        AudioManager.PlayUISFX("ui_cancel");
        TinyLog.Info("Difficulty", "返回主菜单（未选难度）");
        ClosePanel<DifficultySelectPanel>();
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.FocusStart();
        }
    }
}
