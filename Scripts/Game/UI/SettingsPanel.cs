// 文件：SettingsPanel.cs
// 描述：设置面板（覆盖在开始界面上的模态层，2026-12-23 改版）：
//       ① 界面主题：用「< 当前主题 >」左右按钮按 UIThemeManager.All 顺序循环切换（压缩原 2×2 按钮占用），
//          点一下即时套用并写 SettingData.UITheme，同时刷新本面板与主菜单；中行显示主题名，下方一句主题说明。
//       ② 音量：主音量 / 音乐 / 音效三条滑杆（0~100，步进 5），拖动即时调用 AudioManager.SetVolume / SetBGMVolume / SetSFXVolume
//          并写 SettingData（Volume / BGMVolume / SFXVolume）；右侧显示百分比。
//       ③ 战斗显示：只保留「怪物血条」显示 / 隐藏（SettingData.ShowMonsterHp，控制战斗内血条与血量数字）。
//          原「怪物血量倍率」是数值倍率（只乘怪物最大生命）、不是 UI 大小，已从设置移到开局难度选择（DifficultySelectPanel）。
//       面板 480×380（原 480×412），主题区从两行按钮压成一行。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public class SettingsPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;

    private Control _root;
    private Button _closeButton;
    private Button _themePrevButton;
    private Button _themeNextButton;
    private Label _themeValueLabel;
    private Label _themeNoteLabel;
    private HSlider _masterSlider;
    private HSlider _bgmSlider;
    private HSlider _sfxSlider;
    private Label _masterValueLabel;
    private Label _bgmValueLabel;
    private Label _sfxValueLabel;
    private Button _hpShowButton;
    private Button _hpHideButton;
    private bool _built;
    private readonly List<ColorRect> _dividers = new List<ColorRect>();

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);
        Build();
        UIKeyRouter router = new UIKeyRouter();
        router.KeyPressed = OnKey;
        _root.AddChild(router);
        ApplyTheme();
    }

    public override void OnShow()
    {
        base.OnShow();
        RefreshAll();
        if (_closeButton != null)
        {
            _closeButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void Build()
    {
        if (_built)
        {
            return;
        }
        _built = true;

        // 半透明遮罩：挡住并吃掉背后开始界面的点击
        ColorRect overlay = new ColorRect();
        overlay.Color = new Color(0.02f, 0.03f, 0.06f, 0.62f);
        overlay.Position = Vector2.Zero;
        overlay.Size = new Vector2(W, H);
        overlay.MouseFilter = Control.MouseFilterEnum.Stop;
        _root.AddChild(overlay);

        // 面板 500×404 居中：x=(960−500)/2=230，y=(540−404)/2=68
        Panel panel = new Panel();
        panel.Position = new Vector2(230f, 68f);
        panel.Size = new Vector2(500f, 404f);
        _root.AddChild(panel);

        Label title = UIKit.MakeLabel("设置", 24, "TitleLabel");
        UIKit.Place(title, 36f, 12f, 400f, 30f, HorizontalAlignment.Left);
        panel.AddChild(title);

        // ① 界面主题：◀ 主题名 ▶
        Label themeSection = UIKit.MakeLabel("界面主题", 12, "HeaderLabel");
        UIKit.Place(themeSection, 36f, 44f, 240f, 16f, HorizontalAlignment.Left);
        panel.AddChild(themeSection);

        _themePrevButton = UIKit.MakeButton("◀", "");
        _themePrevButton.Position = new Vector2(90f, 64f);
        _themePrevButton.Size = new Vector2(48f, 36f);
        _themePrevButton.Pressed += delegate { CycleTheme(-1); };
        panel.AddChild(_themePrevButton);

        _themeValueLabel = UIKit.MakeLabel("", 24, "TitleLabel");
        UIKit.Place(_themeValueLabel, 146f, 64f, 204f, 36f, HorizontalAlignment.Center);
        panel.AddChild(_themeValueLabel);

        _themeNextButton = UIKit.MakeButton("▶", "");
        _themeNextButton.Position = new Vector2(358f, 64f);
        _themeNextButton.Size = new Vector2(48f, 36f);
        _themeNextButton.Pressed += delegate { CycleTheme(1); };
        panel.AddChild(_themeNextButton);

        _themeNoteLabel = UIKit.MakeLabel("", 12, "MutedLabel");
        UIKit.Place(_themeNoteLabel, 36f, 102f, 428f, 16f, HorizontalAlignment.Center);
        panel.AddChild(_themeNoteLabel);

        AddDivider(panel, 126f);

        // ② 音量：主音量 / 音乐 / 音效
        Label volumeSection = UIKit.MakeLabel("音量", 12, "HeaderLabel");
        UIKit.Place(volumeSection, 36f, 134f, 240f, 16f, HorizontalAlignment.Left);
        panel.AddChild(volumeSection);

        _masterSlider = MakeVolumeRow(panel, "主音量", 156f, 0, out _masterValueLabel);
        _bgmSlider = MakeVolumeRow(panel, "音乐", 186f, 1, out _bgmValueLabel);
        _sfxSlider = MakeVolumeRow(panel, "音效", 216f, 2, out _sfxValueLabel);

        AddDivider(panel, 254f);

        // ③ 战斗显示
        Label displaySection = UIKit.MakeLabel("战斗显示", 12, "HeaderLabel");
        UIKit.Place(displaySection, 36f, 262f, 240f, 16f, HorizontalAlignment.Left);
        panel.AddChild(displaySection);

        Label barLabel = UIKit.MakeLabel("怪物血条", 12, "");
        UIKit.Place(barLabel, 36f, 284f, 160f, 36f, HorizontalAlignment.Left);
        panel.AddChild(barLabel);

        _hpShowButton = UIKit.MakeButton("显示", "");
        _hpShowButton.Position = new Vector2(246f, 284f);
        _hpShowButton.Size = new Vector2(94f, 36f);
        _hpShowButton.Pressed += delegate { SetMonsterHpBarVisible(true); };
        panel.AddChild(_hpShowButton);

        _hpHideButton = UIKit.MakeButton("隐藏", "");
        _hpHideButton.Position = new Vector2(348f, 284f);
        _hpHideButton.Size = new Vector2(94f, 36f);
        _hpHideButton.Pressed += delegate { SetMonsterHpBarVisible(false); };
        panel.AddChild(_hpHideButton);

        Label hint = UIKit.MakeLabel("血条只改战斗内显示；怪物血量倍率改由开局难度选择", 12, "MutedLabel");
        UIKit.Place(hint, 36f, 326f, 428f, 16f, HorizontalAlignment.Left);
        panel.AddChild(hint);

        _closeButton = UIKit.MakeButton("返回", "PrimaryButton", 24);
        _closeButton.Position = new Vector2(166f, 352f);
        _closeButton.Size = new Vector2(168f, 38f);
        _closeButton.Pressed += OnClosePressed;
        panel.AddChild(_closeButton);
    }

    private void AddDivider(Panel panel, float y)
    {
        ColorRect divider = new ColorRect();
        divider.Color = new Color(1f, 1f, 1f, 0.14f);
        divider.Position = new Vector2(36f, y);
        divider.Size = new Vector2(428f, 1f);
        divider.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.AddChild(divider);
        _dividers.Add(divider);
    }

    private void OnKey(Key key)
    {
        if (key == Key.Escape)
        {
            OnClosePressed();
        }
    }

    /// <summary>一行音量滑杆：标签 + HSlider（样式由当前主题提供）+ 百分比。</summary>
    private HSlider MakeVolumeRow(Panel panel, string labelText, float y, int which, out Label valueLabel)
    {
        Label label = UIKit.MakeLabel(labelText, 12, "");
        UIKit.Place(label, 36f, y, 68f, 30f, HorizontalAlignment.Left);
        panel.AddChild(label);

        HSlider slider = new HSlider();
        slider.MinValue = 0;
        slider.MaxValue = 100;
        slider.Step = 5;
        slider.Position = new Vector2(112f, y + 3f);
        slider.Size = new Vector2(252f, 24f);
        slider.FocusMode = Control.FocusModeEnum.All;
        slider.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        slider.Value = ReadVolume(which);
        slider.ValueChanged += delegate(double v) { OnVolumeChanged(which, v); };
        panel.AddChild(slider);

        Label value = UIKit.MakeLabel("", 12, "", null, null, false);
        UIKit.Place(value, 372f, y, 92f, 30f, HorizontalAlignment.Right);
        panel.AddChild(value);
        valueLabel = value;
        return slider;
    }

    /// <summary>当前主题：换 root.Theme、刷新主题行与滑块样式，并回调主菜单刷新配色。</summary>
    public void ApplyTheme()
    {
        UIThemeInfo info = UIThemeManager.Current;
        Theme theme = UIThemeManager.LoadTheme(info.Id);
        if (theme != null)
        {
            _root.Theme = theme;
        }
        RefreshThemeRow();
        ApplySliderStyles();
        for (int i = 0; i < _dividers.Count; i++)
        {
            _dividers[i].Color = new Color(info.Title.R, info.Title.G, info.Title.B, 0.24f);
        }
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.ApplyTheme();
        }
    }

    private void RefreshAll()
    {
        RefreshThemeRow();
        RefreshVolumeControls();
        RefreshMonsterControls();
    }

    private void RefreshThemeRow()
    {
        UIThemeInfo info = UIThemeManager.Current;
        if (_themeValueLabel != null)
        {
            _themeValueLabel.Text = info.Name;
            _themeValueLabel.AddThemeColorOverride("font_color", info.Title);
        }
        if (_themeNoteLabel != null)
        {
            _themeNoteLabel.Text = info.Note;
            _themeNoteLabel.AddThemeColorOverride("font_color", info.Sub);
        }
    }

    /// <summary>滑杆样式交由当前主题的 HSlider（像素轨道 + 菱形抓钮图标）负责，清掉旧的 StyleBoxFlat 覆盖。</summary>
    private void ApplySliderStyles()
    {
        HSlider[] sliders = { _masterSlider, _bgmSlider, _sfxSlider };
        for (int i = 0; i < sliders.Length; i++)
        {
            HSlider slider = sliders[i];
            if (slider == null)
            {
                continue;
            }
            slider.RemoveThemeStyleboxOverride("slider");
            slider.RemoveThemeStyleboxOverride("grabber_area");
            slider.RemoveThemeStyleboxOverride("grabber_area_highlight");
        }
    }

    private void RefreshVolumeControls()
    {
        if (_masterSlider != null)
        {
            _masterSlider.SetValueNoSignal(ReadVolume(0));
        }
        if (_bgmSlider != null)
        {
            _bgmSlider.SetValueNoSignal(ReadVolume(1));
        }
        if (_sfxSlider != null)
        {
            _sfxSlider.SetValueNoSignal(ReadVolume(2));
        }
        if (_masterValueLabel != null)
        {
            _masterValueLabel.Text = ReadVolume(0) + "%";
        }
        if (_bgmValueLabel != null)
        {
            _bgmValueLabel.Text = ReadVolume(1) + "%";
        }
        if (_sfxValueLabel != null)
        {
            _sfxValueLabel.Text = ReadVolume(2) + "%";
        }
    }

    private static int ReadVolume(int which)
    {
        SettingData data = SettingManager.Data;
        float v = data.Volume;
        if (which == 1)
        {
            v = data.BGMVolume;
        }
        else if (which == 2)
        {
            v = data.SFXVolume;
        }
        if (float.IsNaN(v) || float.IsInfinity(v))
        {
            return 0;
        }
        return Mathf.Clamp(Mathf.RoundToInt(v / 5f) * 5, 0, 100);
    }

    private void RefreshMonsterControls()
    {
        bool show = SettingManager.Data.ShowMonsterHp;
        _hpShowButton.ThemeTypeVariation = show ? "PrimaryButton" : "";
        _hpShowButton.Text = "显示";
        _hpHideButton.ThemeTypeVariation = show ? "" : "PrimaryButton";
        _hpHideButton.Text = "隐藏";
    }

    /// <summary>按 UIThemeManager.All 顺序循环切换主题（delta = -1 上一个 / +1 下一个）。</summary>
    private void CycleTheme(int delta)
    {
        UIThemeInfo[] themes = UIThemeManager.All;
        if (themes.Length == 0)
        {
            return;
        }
        string curId = UIThemeManager.Current.Id;
        int cur = 0;
        for (int i = 0; i < themes.Length; i++)
        {
            if (themes[i].Id == curId)
            {
                cur = i;
                break;
            }
        }
        int next = (cur + delta) % themes.Length;
        if (next < 0)
        {
            next += themes.Length;
        }
        string id = themes[next].Id;
        UIThemeManager.SetTheme(id);
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Settings", "切换界面主题：" + id + "（" + themes[next].Name + "）");
        ApplyTheme();
        RefreshAll();
    }

    private void OnVolumeChanged(int which, double raw)
    {
        int v = Mathf.Clamp(Mathf.RoundToInt((float)raw), 0, 100);
        SettingData data = SettingManager.Data;
        if (which == 0)
        {
            data.Volume = v;
            AudioManager.SetVolume(v);
            _masterValueLabel.Text = v + "%";
        }
        else if (which == 1)
        {
            data.BGMVolume = v;
            AudioManager.SetBGMVolume(v);
            _bgmValueLabel.Text = v + "%";
        }
        else
        {
            data.SFXVolume = v;
            AudioManager.SetSFXVolume(v);
            _sfxValueLabel.Text = v + "%";
        }
        SaveManager.Save(data);
        TinyLog.Info("Settings", "音量：主 " + ReadVolume(0) + "% / 音乐 " + ReadVolume(1) + "% / 音效 " + ReadVolume(2) + "%");
    }

    private void OnClosePressed()
    {
        AudioManager.PlayUISFX("ui_close");
        ClosePanel<SettingsPanel>();
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.FocusSettings();
        }
    }

    /// <summary>怪物血条显隐开关：写 SettingData 并存盘。</summary>
    private void SetMonsterHpBarVisible(bool show)
    {
        if (SettingManager.Data.ShowMonsterHp == show)
        {
            return;
        }
        SettingManager.Data.ShowMonsterHp = show;
        SaveManager.Save(SettingManager.Data);
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Settings", show ? "怪物血条：显示" : "怪物血条：隐藏");
        RefreshMonsterControls();
    }
}
