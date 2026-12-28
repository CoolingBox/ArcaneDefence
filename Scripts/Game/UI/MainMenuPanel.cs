// 文件：MainMenuPanel.cs
// 描述：开始界面（主菜单）——《奥术防线》进游戏看到的第一屏。
//       样式全部走主题：Resources/Theme/<id>.tres（pixel_grid / medieval / fantasy / magic，见 UIThemeManager）。
//       主题可被设置面板实时切换：设置面板改完主题后调 ApplyTheme()，这里换 root.Theme 并按新主题调色板给文字上色。
//       版面按 960×540 逻辑像素写死；开始按钮打开 HeroSelectPanel（首发英雄选择），「天赋」按钮打开 TalentPanel（局外双天赋页），
//       「装备」按钮打开 EquipMenuPanel（装备仓库 / 英雄三槽），「图鉴」按钮打开 HeroGalleryPanel（12 位英雄解锁状态与 UnlockText），设置按钮打开 SettingsPanel，退出有反馈提示。

using System;
using System.Collections.Generic;
using Godot;
using TinyFramework;

public class MainMenuPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;
    private const string HintDefault = "↑↓ 选择 · Enter 确认";

    /// <summary>当前打开的主菜单实例（设置面板切主题后回调它刷新）。</summary>
    public static MainMenuPanel Instance { get; private set; }

    private Control _root;
    private AnimatedSprite2D _mage;
    private Label _title;
    private Label _sub;
    private Label _name;
    private Label _hint;
    private Label _version;
    private PanelContainer _recordPlate;
    private Label _recordLabel;
    private Button _startButton;
    private Button _talentButton;
    private Button _equipButton;
    private Button _galleryButton;
    private Button _settingsButton;
    private Button _quitButton;
    private bool _built;
    private bool _demoStart;
    private bool _demoSettings;
    private bool _demoTalent;
    private bool _demoGallery;
    private bool _demoEquip;
    private bool _demoHeroSelect;
    private bool _demoDifficulty;
    private string _debugHero = "";     // 调试参数 --hero=<id>：跳过选人直接用指定英雄开局
    private string _debugDifficulty = ""; // 调试参数 --difficulty=<id>：跳过难度面板直接设定开局难度（自动化/验证用）
    private bool _quitting;

    // 调试参数 --demo=start 只触发一次（从战斗按 Esc 回主菜单时重建的面板不再自动开局）
    private static bool DemoStartUsed;

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        Instance = this;
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        // 调试参数：--demo=start / settings / talent / gallery / equip / heroselect / difficulty（配合 --shot 截图）
        // （"--" 之后的用户参数在 GetCmdlineUserArgs 里，两边都扫一遍）
        ScanArgs(OS.GetCmdlineArgs());
        ScanArgs(OS.GetCmdlineUserArgs());

        Build();
        ApplyTheme();
    }

    private void ScanArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg == "--demo=start" && !DemoStartUsed)
            {
                _demoStart = true;
            }
            if (arg == "--demo=settings")
            {
                _demoSettings = true;
            }
            if (arg == "--demo=talent")
            {
                _demoTalent = true;
            }
            if (arg == "--demo=gallery")
            {
                _demoGallery = true;
            }
            if (arg == "--demo=equip")
            {
                _demoEquip = true;
            }
            if (arg == "--demo=heroselect")
            {
                _demoHeroSelect = true;
            }
            if (arg == "--demo=difficulty")
            {
                _demoDifficulty = true;
            }
            if (arg.StartsWith("--hero="))
            {
                _debugHero = arg.Substring(7);
            }
            if (arg.StartsWith("--difficulty="))
            {
                _debugDifficulty = arg.Substring(13);
            }
        }
    }

    public override void OnShow()
    {
        base.OnShow();
        RefreshRecordChip();

        if (_mage != null)
        {
            _mage.Play("idle");
        }

        AudioManager.CrossfadeBGM("menu_theme", 0.6f);

        if (_startButton != null)
        {
            _startButton.CallDeferred(Control.MethodName.GrabFocus);
        }

        if (_demoStart)
        {
            _demoStart = false;
            DemoStartUsed = true;
            OnStartPressed();
        }
        if (_demoSettings)
        {
            _demoSettings = false;
            OnSettingsPressed();
        }
        if (_demoTalent)
        {
            _demoTalent = false;
            OnTalentPressed();
        }
        if (_demoGallery)
        {
            _demoGallery = false;
            OnGalleryPressed();
        }
        if (_demoEquip)
        {
            _demoEquip = false;
            OnEquipPressed();
        }
        if (_demoHeroSelect)
        {
            _demoHeroSelect = false;
            UIManager.ShowPanel<HeroSelectPanel>();
        }
        if (_demoDifficulty)
        {
            _demoDifficulty = false;
            UIManager.ShowPanel<DifficultySelectPanel>();
        }
    }

    /// <summary>按当前主题重刷：换主题资源 + 按主题调色板给文字上色（设置面板切换后回调）。</summary>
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
            _sub.AddThemeColorOverride("font_color", info.Accent);
        }
        if (_recordLabel != null)
        {
            _recordLabel.AddThemeColorOverride("font_color", info.Hint);
        }
        if (_name != null)
        {
            _name.AddThemeColorOverride("font_color", info.Text);
        }
        if (_version != null)
        {
            _version.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_hint != null)
        {
            _hint.Text = HintDefault;
            _hint.AddThemeColorOverride("font_color", info.Hint);
        }
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        BuildBackdrop();
        BuildMage();
        BuildTitle();
        BuildMenu();
        BuildFooter();
    }

    /// <summary>背景：320×180 像素化山谷图（压暗/暗角/下缘加深已烘进贴图），三倍最近邻铺满 960×540。</summary>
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
    }

    /// <summary>
    /// 老头法师待机立绘（ethereal_wizard 的 idle）：原画朝左，站左侧面向右边裂隙要 FlipH。
    /// 整数缩放 8：待机身体 18px → 144 逻辑像素高，像素块大小一致；脚底 498。
    /// 脚下名牌：PanelContainer + "ToolbarPanel" 变体（底色跟随主题）+ 12px 文字。
    /// </summary>
    private void BuildMage()
    {
        SpriteFrames frames = ResourceLoader.Load<SpriteFrames>(
            "res://Resources/Art/Characters/hero/ethereal_wizard/ethereal_wizard_frames.tres");
        if (frames == null)
        {
            TinyLog.Warn("Menu", "老头法师 SpriteFrames 没加载到，开始界面不显示立绘");
            return;
        }

        _mage = new AnimatedSprite2D();
        _mage.Name = "Mage";
        _mage.SpriteFrames = frames;
        _mage.Animation = "idle";
        _mage.Centered = true;
        _mage.FlipH = true;
        _mage.Scale = new Vector2(8f, 8f);
        _mage.Position = new Vector2(168f, 406f);
        _mage.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        _root.AddChild(_mage);

        PanelContainer plate = new PanelContainer();
        plate.ThemeTypeVariation = "ToolbarPanel";
        plate.Position = new Vector2(74f, 496f);
        plate.Size = new Vector2(188f, 30f);
        plate.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(plate);

        _name = UIKit.MakeLabel("灰须法师 · 奥德里克", 12, "MutedLabel");
        _name.HorizontalAlignment = HorizontalAlignment.Center;
        _name.VerticalAlignment = VerticalAlignment.Center;
        plate.AddChild(_name);

        // 右上战绩小牌（无对局记录时隐藏，OnShow 刷新）
        _recordPlate = new PanelContainer();
        _recordPlate.ThemeTypeVariation = "ToolbarPanel";
        _recordPlate.Position = new Vector2(656f, 20f);
        _recordPlate.Size = new Vector2(280f, 34f);
        _recordPlate.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(_recordPlate);

        _recordLabel = UIKit.MakeLabel("", 12, "MutedLabel");
        _recordLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _recordLabel.VerticalAlignment = VerticalAlignment.Center;
        _recordPlate.AddChild(_recordLabel);
    }

    private void RefreshRecordChip()
    {
        if (_recordPlate == null || _recordLabel == null)
        {
            return;
        }
        ProgressData progress = SaveManager.Load<ProgressData>();
        bool hasRecord = progress != null && (progress.MaxWaveReached > 0 || progress.RunsFinished > 0);
        if (hasRecord)
        {
            _recordLabel.Text = "最高第 " + progress.MaxWaveReached + " 波 · 完成 " + progress.RunsFinished + " 局";
        }
        _recordPlate.Visible = hasRecord;
    }

    /// <summary>标题牌匾：HeaderBanner 底板托住金色 60px 标题与 18px 拉丁副标，不再压天空或被面板遮挡。</summary>
    private void BuildTitle()
    {
        Panel plaque = new Panel();
        plaque.ThemeTypeVariation = "HeaderBanner";
        plaque.Position = new Vector2(360f, 16f);
        plaque.Size = new Vector2(400f, 102f);
        plaque.MouseFilter = Control.MouseFilterEnum.Ignore;
        _root.AddChild(plaque);

        _title = UIKit.MakeLabel("奥术防线", 60, "TitleLabel");
        UIKit.Place(_title, 16f, 0f, 368f, 68f, HorizontalAlignment.Center);
        plaque.AddChild(_title);

        _sub = UIKit.MakeLabel("ARCANE  DEFENCE", 18, "AccentLabel", null, UIKit.LatinFont);
        UIKit.Place(_sub, 16f, 70f, 368f, 22f, HorizontalAlignment.Center);
        plaque.AddChild(_sub);
    }

    /// <summary>菜单列与标题牌匾同轴（中心 x=560）：六个图标按钮 + 底部操作提示。</summary>
    private void BuildMenu()
    {
        Panel panel = new Panel();
        panel.Position = new Vector2(368f, 132f);
        panel.Size = new Vector2(384f, 368f);
        _root.AddChild(panel);

        _startButton = MakeMenuButton(panel, "开始游戏", "PrimaryButton", 20f, "icon_sword", OnStartPressed);
        _talentButton = MakeMenuButton(panel, "天赋", "", 73f, "icon_star", OnTalentPressed);
        _equipButton = MakeMenuButton(panel, "装备", "", 126f, "icon_shield", OnEquipPressed);
        _galleryButton = MakeMenuButton(panel, "图鉴", "", 179f, "icon_book", OnGalleryPressed);
        _settingsButton = MakeMenuButton(panel, "设置", "", 232f, "icon_gear", OnSettingsPressed);
        _quitButton = MakeMenuButton(panel, "退出游戏", "DangerButton", 285f, "icon_exit", OnQuitPressed);

        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel");
        UIKit.Place(_hint, 20f, 338f, 344f, 16f, HorizontalAlignment.Center);
        panel.AddChild(_hint);
    }

    private static Button MakeMenuButton(Panel parent, string text, string variation, float y, string iconName, Action onPressed)
    {
        Button button = UIKit.MakeButton(text, variation, 24);
        button.Position = new Vector2(56f, y);
        button.Size = new Vector2(272f, 44f);
        button.Pressed += onPressed;
        parent.AddChild(button);
        UIKit.AttachButtonIcon(button, iconName, 24f);
        return button;
    }

    private void BuildFooter()
    {
        _version = UIKit.MakeLabel("ARCANE DEFENCE · 原型 v0.1", 12, "MutedLabel");
        UIKit.Place(_version, 680f, 516f, 264f, 16f, HorizontalAlignment.Right);
        _root.AddChild(_version);
    }

    /// <summary>设置面板关闭后把焦点还给「设置」按钮。</summary>
    public void FocusSettings()
    {
        if (_settingsButton != null)
        {
            _settingsButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void ShowHint(string text, Color color)
    {
        _hint.Text = text;
        _hint.AddThemeColorOverride("font_color", color);
    }

    /// <summary>
    /// 开始游戏：先放掉主按钮焦点，免得底下的按钮继续吃 Enter。
    /// 正常流程先打开 DifficultySelectPanel 选开局难度（怪物最大生命倍率，原设置项已移到这里）；
    /// 首次游玩（只解锁灰须法师）选完难度直接以老头开局，已解锁两位以上转 HeroSelectPanel 选首发。
    /// 调试参数 --hero=<id> 跳过难度与选人；--difficulty=<id> 跳过难度面板直接设定难度（自动化/验证用）。
    /// </summary>
    private void OnStartPressed()
    {
        AudioManager.PlayUISFX("ui_confirm");
        if (_startButton != null)
        {
            _startButton.ReleaseFocus();
        }

        if (_debugDifficulty != "")
        {
            RunDifficultyInfo debugDiff = RunDifficultyCatalog.Find(_debugDifficulty);
            if (debugDiff == null)
            {
                debugDiff = RunDifficultyCatalog.Normal;
            }
            RunLauncher.Difficulty = debugDiff;
            TinyLog.Info("Menu", "调试参数 --difficulty=" + _debugDifficulty + " → 难度 " + debugDiff.Name
                + "（怪物最大生命 ×" + debugDiff.MonsterHpMul.ToString("0.00") + "）");
        }

        // 调试参数 --hero=<id>：跳过解锁与选人，直接以该英雄开局（验证近战/远程对空等用）
        if (_debugHero != "")
        {
            string heroId = _debugHero;
            _debugHero = "";
            if (_debugDifficulty == "")
            {
                RunLauncher.Difficulty = RunDifficultyCatalog.Normal;
            }
            TinyLog.Info("Menu", "调试参数 --hero=" + heroId + " → 直接以该英雄开局");
            RunLauncher.Begin(heroId);
            return;
        }

        ProgressData progress = SaveManager.Load<ProgressData>();
        int unlocked = HeroCatalog.Unlocked(progress).Count;
        if (_debugDifficulty != "")
        {
            // 自动化 / 验证：带 --difficulty 跳过难度面板
            if (unlocked <= 1)
            {
                TinyLog.Info("Menu", "开始游戏（调试难度）→ 首次开局，默认首发 " + HeroCatalog.StarterId);
                RunLauncher.Begin(HeroCatalog.StarterId);
                return;
            }
            UIManager.ShowPanel<HeroSelectPanel>();
            return;
        }
        TinyLog.Info("Menu", "开始游戏 → 选择难度");
        UIManager.ShowPanel<DifficultySelectPanel>();
    }

    /// <summary>从选人界面返回时，把焦点还给「开始游戏」。</summary>
    public void FocusStart()
    {
        if (_startButton != null)
        {
            _startButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>天赋：打开局外天赋面板（全局天赋页 + 每位已解锁英雄各一页）。</summary>
    private void OnTalentPressed()
    {
        AudioManager.PlayUISFX("ui_open");
        TinyLog.Info("Menu", "打开天赋面板");
        UIManager.ShowPanel<TalentPanel>();
    }

    /// <summary>从天赋面板返回时，把焦点还给「天赋」按钮。</summary>
    public void FocusTalent()
    {
        if (_talentButton != null)
        {
            _talentButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>装备：打开装备面板（仓库 + 每位已解锁英雄的三槽；不在战斗中时改装备只影响下一局）。</summary>
    private void OnEquipPressed()
    {
        AudioManager.PlayUISFX("ui_open");
        TinyLog.Info("Menu", "打开装备面板");
        UIManager.ShowPanel<EquipMenuPanel>();
    }

    /// <summary>从装备面板返回时，把焦点还给「装备」按钮。</summary>
    public void FocusEquip()
    {
        if (_equipButton != null)
        {
            _equipButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>图鉴：打开英雄图鉴（12 位英雄的解锁状态 / 解锁条件 / 简介）。</summary>
    private void OnGalleryPressed()
    {
        AudioManager.PlayUISFX("ui_open");
        TinyLog.Info("Menu", "打开英雄图鉴");
        UIManager.ShowPanel<HeroGalleryPanel>();
    }

    /// <summary>从英雄图鉴返回时，把焦点还给「图鉴」按钮。</summary>
    public void FocusGallery()
    {
        if (_galleryButton != null)
        {
            _galleryButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>设置：打开设置面板（目前里面是"界面主题"切换）。</summary>
    private void OnSettingsPressed()
    {
        AudioManager.PlayUISFX("ui_open");
        TinyLog.Info("Menu", "打开设置面板");
        UIManager.ShowPanel<SettingsPanel>();
    }

    /// <summary>退出游戏：播取消音，稍等一拍让声音出去再退。</summary>
    private void OnQuitPressed()
    {
        if (_quitting)
        {
            return;
        }
        _quitting = true;
        AudioManager.PlayUISFX("ui_cancel");
        TinyLog.Info("Menu", "退出游戏");
        ShowHint("正在退出……", UIThemeManager.Current.Danger);
        SceneTreeTimer timer = _root.GetTree().CreateTimer(0.3);
        timer.Timeout += QuitNow;
    }

    private void QuitNow()
    {
        _root.GetTree().Quit();
    }
}
