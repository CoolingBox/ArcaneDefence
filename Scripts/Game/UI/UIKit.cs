// 文件：UIKit.cs
// 描述：UI 共用小工具（《奥术防线》版）：像素字体装载、像素字标签、主题按钮、像素图标、血条与选中框。
//       界面样式与配色全部由主题资源（Resources/Theme/<id>.tres，见 UIThemeManager）决定：
//       控件按 ThemeTypeVariation（TitleLabel / MutedLabel / PrimaryButton / CardPanel / CardButton …）取样式，
//       UIKit 只负责把字体强制换成 ark-pixel、锁定 12 的倍数字号、像素过滤 Nearest。
//       小字规范：12px 文字默认不加黑投影（1px 投影会让 12px 像素字显糊），只在大标题或亮底浮字上显式传 shadow = true。

using Godot;
using TinyFramework;

public static class UIKit
{
    public const string MenuArtDir = "res://Resources/UI/MainMenu/";
    public const string IconDir = "res://Resources/UI/Icons/";

    /// <summary>中文像素字体（ark-pixel-12px）。</summary>
    public static Font GameFont { get; private set; }

    /// <summary>拉丁像素字体（Planes ValMore）。</summary>
    public static Font LatinFont { get; private set; }

    public static void Init()
    {
        GameFont = ResManager.Load<Font>("res://Resources/Fonts/ark-pixel-12px-monospaced-zh_cn.otf");
        LatinFont = ResManager.Load<Font>("res://Resources/Fonts/Planes_ValMore.ttf");

        if (GameFont == null)
        {
            SystemFont fallback = new SystemFont();
            fallback.FontNames = new string[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC" };
            GameFont = fallback;
            TinyLog.Warn("UI", "ark-pixel 字体没加载到，退回系统字体");
        }

        DisablePixelFontSmoothing(GameFont);
        DisablePixelFontSmoothing(LatinFont);

        ThemeDB.FallbackFont = GameFont;
        ThemeDB.FallbackFontSize = 24;
        TinyLog.Info("UI", "字体就绪：" + GameFont.GetFontName());
    }

    /// <summary>像素字不开抗锯齿 / 亚像素定位，否则 2 倍离屏画布上会糊边。</summary>
    private static void DisablePixelFontSmoothing(Font font)
    {
        FontFile file = font as FontFile;
        if (file == null)
        {
            return;
        }
        file.Antialiasing = TextServer.FontAntialiasing.None;
        file.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        file.Hinting = TextServer.Hinting.None;
    }

    /// <summary>读一张开始界面目录下的贴图（像素化背景）。</summary>
    public static Texture2D Art(string file)
    {
        return ResManager.Load<Texture2D>(MenuArtDir + file);
    }

    /// <summary>读 Resources/UI/Icons/ 下的像素图标（传 "icon_sword" 或带 .png 后缀均可）。</summary>
    public static Texture2D Icon(string name)
    {
        string file = name.EndsWith(".png") ? name : name + ".png";
        return ResourceLoader.Load<Texture2D>(IconDir + file);
    }

    /// <summary>像素图标控件（最近邻缩放、不吃鼠标事件）。</summary>
    public static TextureRect MakeIcon(string name, float size)
    {
        TextureRect icon = new TextureRect();
        icon.Texture = Icon(name);
        icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        icon.StretchMode = TextureRect.StretchModeEnum.Scale;
        icon.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        icon.MouseFilter = Control.MouseFilterEnum.Ignore;
        icon.Size = new Vector2(size, size);
        return icon;
    }

    /// <summary>像素文字标签：强制套 ark-pixel 字体；默认无黑投影保证 12px 小字锐利。</summary>
    public static Label MakeLabel(string text, int size, string variation = "", Color? color = null, Font font = null, bool shadow = false)
    {
        Label label = new Label();
        label.Text = text;
        if (variation != "")
        {
            label.ThemeTypeVariation = variation;
        }
        label.AddThemeFontOverride("font", font ?? GameFont);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeConstantOverride("outline_size", 0);
        if (color.HasValue)
        {
            label.AddThemeColorOverride("font_color", color.Value);
        }
        if (shadow)
        {
            label.AddThemeColorOverride("font_shadow_color", new Color(0.03f, 0.04f, 0.08f, 0.90f));
            label.AddThemeConstantOverride("shadow_offset_x", 2);
            label.AddThemeConstantOverride("shadow_offset_y", 2);
        }
        else
        {
            label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0f));
            label.AddThemeConstantOverride("shadow_offset_x", 0);
            label.AddThemeConstantOverride("shadow_offset_y", 0);
        }
        label.AddThemeConstantOverride("line_spacing", 2);
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        return label;
    }

    /// <summary>
    /// 把控件摆到指定矩形；标签默认水平/垂直居中并裁切超长文字。
    /// 标签用 Offset 直接赋框：避免未入树时 Size 被默认 24px 字号的缓存最小高度夹大、入树后框高缩不回来导致文字下移重叠。
    /// </summary>
    public static T Place<T>(T control, float x, float y, float w, float h,
        HorizontalAlignment align = HorizontalAlignment.Center) where T : Control
    {
        if (control is Label label)
        {
            label.HorizontalAlignment = align;
            label.VerticalAlignment = VerticalAlignment.Center;
            label.ClipText = true;
            control.OffsetLeft = x;
            control.OffsetTop = y;
            control.OffsetRight = x + w;
            control.OffsetBottom = y + h;
            return control;
        }
        control.Position = new Vector2(x, y);
        control.Size = new Vector2(w, h);
        return control;
    }

    /// <summary>顶部对齐的文字块（12px 多行/堆叠行专用，行距由 y 精确控制，不被最小行高撑位）。</summary>
    public static Label PlaceBlock(Label label, float x, float y, float w, float h,
        HorizontalAlignment align = HorizontalAlignment.Left, bool wrap = true)
    {
        label.AutowrapMode = wrap ? TextServer.AutowrapMode.Arbitrary : TextServer.AutowrapMode.Off;
        label.HorizontalAlignment = align;
        label.VerticalAlignment = VerticalAlignment.Top;
        label.ClipText = true;
        label.OffsetLeft = x;
        label.OffsetTop = y;
        label.OffsetRight = x + w;
        label.OffsetBottom = y + h;
        return label;
    }

    /// <summary>
    /// 主题按钮：variation 取主题变体名（"PrimaryButton" / "DangerButton" / "" 等）。
    /// fontSize 默认 24（标题级按钮），小号翻页/锁定按钮传 12。
    /// </summary>
    public static Button MakeButton(string text, string variation, int fontSize = 24)
    {
        Button button = new Button();
        button.Text = text;
        if (variation != "")
        {
            button.ThemeTypeVariation = variation;
        }
        button.FocusMode = Control.FocusModeEnum.All;
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        button.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        button.AddThemeFontOverride("font", GameFont);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeConstantOverride("outline_size", 0);
        return button;
    }

    /// <summary>
    /// 给按钮挂左侧图标并把「图标 + 间距 + 文字」整体居中；按钮尺寸或文字字号变化时自动重排。
    /// </summary>
    public static TextureRect AttachButtonIcon(Button button, string iconName, float iconSize = 24f)
    {
        TextureRect icon = MakeIcon(iconName, iconSize);
        icon.Name = "BtnIcon";
        button.AddChild(icon);
        LayoutIconButton(button, icon, iconSize);
        button.Resized += delegate
        {
            LayoutIconButton(button, icon, iconSize);
        };
        return icon;
    }

    private static void LayoutIconButton(Button button, TextureRect icon, float iconSize)
    {
        if (button == null || icon == null)
        {
            return;
        }
        int fontSize = button.GetThemeFontSize("font_size");
        if (fontSize <= 0)
        {
            fontSize = 24;
        }
        Vector2 textSize = GameFont.GetStringSize(button.Text, HorizontalAlignment.Left, -1f, fontSize);
        float gap = 8f;
        // 按钮文字本身居中绘制，图标紧贴文字左缘外侧，形成「图标 + 文字」居中组合
        float textLeft = (button.Size.X - textSize.X) * 0.5f;
        float iconX = textLeft - gap - iconSize;
        if (iconX < 14f)
        {
            iconX = 14f;
        }
        float y = (button.Size.Y - iconSize) * 0.5f;
        icon.Position = new Vector2(Mathf.Round(iconX), Mathf.Round(y));
    }

    /// <summary>主题进度条（默认用主题 ProgressBar 底槽 + 血条填充，不显示自带百分比字）。</summary>
    public static ProgressBar MakeProgressBar(float w, float h)
    {
        ProgressBar bar = new ProgressBar();
        bar.MinValue = 0.0;
        bar.MaxValue = 100.0;
        bar.Value = 100.0;
        bar.ShowPercentage = false;
        bar.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        bar.MouseFilter = Control.MouseFilterEnum.Ignore;
        bar.Size = new Vector2(w, h);
        return bar;
    }

    /// <summary>战术角标选中框（主题 SelectionFrame 变体，居中透明、不吃鼠标）。</summary>
    public static Panel MakeSelectionFrame()
    {
        Panel frame = new Panel();
        frame.ThemeTypeVariation = "SelectionFrame";
        frame.MouseFilter = Control.MouseFilterEnum.Ignore;
        frame.Visible = false;
        return frame;
    }
}
