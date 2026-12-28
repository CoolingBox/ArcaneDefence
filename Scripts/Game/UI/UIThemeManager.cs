// 文件：UIThemeManager.cs
// 描述：界面主题表 + 当前主题读写。
//       主题资源在 Resources/Theme/<id>.tres：
//         magic       默认「奥术紫」（经典原版）：Magic.png 紫金框面板 + 紫/蓝原片按钮 + 同图集衍生变体
//         arcane      备选旗舰「星夜奥术」：深夜蓝金框面板 + 皇家紫主按钮 + 青蓝奥术点缀
//         magic       重制「奥术紫」：干净深紫底金边面板（去原图点阵噪纹）+ 亮紫按钮 / 蓝色悬停按钮
//         fantasy     D:/Res/UI Bundle 暗木金框（深色皮革面板 + 原木按钮配深棕墨字 + 深金框主按钮）
//         medieval    D:/Res/UI Bundle 木牌羊皮（蜂蜜棕木牌面板 + 浅木按钮配深棕墨字）
//         pixel_grid  用户提供的现成主题（深蓝灰 + 柠檬黄 + 亮绿主按钮，仅补齐变体不覆盖原样式）
//       玩家选择存进 SettingData.UITheme；命令行 --theme=<id> 可临时覆盖（截图核对用，不写存档）。
//       UIThemeInfo 各色字段须与 Resources/Theme/<id>.tres 内同名颜色保持一致：
//         Title 标题金 / Text 主文字 / Sub 次级数值 / Hint 弱提示与栏目标题（MutedLabel）/ Accent 奥术青强调 / Danger 危险 / Success 正向状态（已解锁、可升级）。

using Godot;
using TinyFramework;

public sealed class UIThemeInfo
{
    public string Id;
    public string Name;
    public string Note;
    public Color Title;
    public Color Text;
    public Color Hint;
    public Color Accent;
    public Color Danger;
    public Color Sub;
    public Color Success;
}

public static class UIThemeManager
{
    /// <summary>默认界面主题：星夜奥术（新玩家与无存档时的初始值）。</summary>
    public const string DefaultId = "magic";

    private static readonly UIThemeInfo[] Themes = new UIThemeInfo[]
    {
        new UIThemeInfo
        {
            Id = "magic", Name = "奥术紫", Note = "经典紫金框紫底面板 + 原版紫/蓝按钮（默认）",
            Title = new Color(0.965f, 0.824f, 0.494f), Text = new Color(0.969f, 0.945f, 1.0f),
            Hint = new Color(0.88f, 0.80f, 0.97f), Accent = new Color(0.561f, 0.847f, 1.0f),
            Danger = new Color(1.0f, 0.486f, 0.573f), Sub = new Color(0.94f, 0.88f, 1.0f),
            Success = new Color(0.42f, 0.90f, 0.66f),
        },
        new UIThemeInfo
        {
            Id = "arcane", Name = "星夜奥术", Note = "深夜蓝鎏金面板 · 皇家紫主按钮 · 青蓝奥术点缀",
            Title = new Color(0.949f, 0.816f, 0.518f), Text = new Color(0.949f, 0.957f, 0.988f),
            Hint = new Color(0.604f, 0.659f, 0.808f), Accent = new Color(0.498f, 0.847f, 1.0f),
            Danger = new Color(1.0f, 0.431f, 0.494f), Sub = new Color(0.737f, 0.784f, 0.910f),
            Success = new Color(0.40f, 0.89f, 0.64f),
        },
        new UIThemeInfo
        {
            Id = "fantasy", Name = "暗木金框", Note = "深色皮革面板 + 原木墨字按钮 + 深金框主按钮",
            Title = new Color(0.961f, 0.812f, 0.471f), Text = new Color(1.0f, 0.949f, 0.863f),
            Hint = new Color(0.847f, 0.769f, 0.627f), Accent = new Color(0.561f, 0.847f, 1.0f),
            Danger = new Color(1.0f, 0.486f, 0.439f), Sub = new Color(0.941f, 0.875f, 0.761f),
            Success = new Color(0.45f, 0.88f, 0.56f),
        },
        new UIThemeInfo
        {
            Id = "medieval", Name = "木牌羊皮", Note = "蜂蜜棕木牌面板 + 浅木墨字按钮",
            Title = new Color(1.0f, 0.878f, 0.541f), Text = new Color(1.0f, 0.961f, 0.886f),
            Hint = new Color(0.953f, 0.886f, 0.761f), Accent = new Color(0.604f, 0.894f, 1.0f),
            Danger = new Color(1.0f, 0.541f, 0.463f), Sub = new Color(1.0f, 0.918f, 0.796f),
            Success = new Color(0.55f, 0.92f, 0.52f),
        },
        new UIThemeInfo
        {
            Id = "pixel_grid", Name = "深蓝灰", Note = "深蓝灰底 + 柠檬黄主按钮",
            Title = new Color(1f, 0.824f, 0.290f), Text = new Color(0.918f, 0.949f, 1f),
            Hint = new Color(0.62f, 0.70f, 0.82f), Accent = new Color(1f, 0.824f, 0.290f),
            Danger = new Color(1f, 0.373f, 0.529f), Sub = new Color(0.74f, 0.80f, 0.90f),
            Success = new Color(0.62f, 0.96f, 0.62f),
        },
    };

    public static UIThemeInfo[] All
    {
        get { return Themes; }
    }

    public static UIThemeInfo Current
    {
        get
        {
            UIThemeInfo info = Find(ResolveId());
            if (info == null)
            {
                info = Find(DefaultId);
            }
            return info;
        }
    }

    private static string ResolveId()
    {
        string forced = ScanForced(OS.GetCmdlineArgs());
        if (forced == "")
        {
            forced = ScanForced(OS.GetCmdlineUserArgs());
        }
        if (forced != "" && Find(forced) != null)
        {
            return forced;
        }
        string saved = SettingManager.Data.UITheme;
        if (saved != null && Find(saved) != null)
        {
            return saved;
        }
        return DefaultId;
    }

    private static string ScanForced(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--theme="))
            {
                return args[i].Substring(8);
            }
        }
        return "";
    }

    public static UIThemeInfo Find(string id)
    {
        for (int i = 0; i < Themes.Length; i++)
        {
            if (Themes[i].Id == id)
            {
                return Themes[i];
            }
        }
        return null;
    }

    /// <summary>切换并写存档（设置面板选主题时调用）。</summary>
    public static void SetTheme(string id)
    {
        if (Find(id) == null)
        {
            return;
        }
        SettingManager.Data.UITheme = id;
        SaveManager.Save(SettingManager.Data);
    }

    /// <summary>按 id 读主题资源；读不到返回 null 并打日志。</summary>
    public static Theme LoadTheme(string id)
    {
        UIThemeInfo info = Find(id);
        if (info == null)
        {
            info = Find(DefaultId);
        }
        string path = "res://Resources/Theme/" + info.Id + ".tres";
        Theme theme = ResourceLoader.Load<Theme>(path) as Theme;
        if (theme == null)
        {
            TinyLog.Warn("UI", "主题资源加载失败: " + path);
        }
        return theme;
    }
}
