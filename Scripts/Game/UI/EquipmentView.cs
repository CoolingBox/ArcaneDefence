// 文件：EquipmentView.cs
// 描述：装备界面（N3 / N3b：6 槽位 + 套装）——可同时挂在主菜单（EquipMenuPanel 包装）与战斗中（BattleScene.OpenEquipmentOverlay，商店暂停时打开）。
//       版面 960×540，面板 840×508 @ (60,16)：
//         · 顶栏：「装备」36px + ◀ 英雄名 ▶（已解锁英雄翻页）+ 右侧「仓库 N/60」；
//         · 左侧（x=24，宽 388）：2 列 × 3 行 = 6 张槽位卡（190×104，槽位顺序：武器/头盔、护甲/靴子、饰品/徽记）——
//           卡头 = 槽位名（+「· 星界套」等套装名，金色）+ 装备名（24px，按品质上色）+ 词条（12px 自动换行）；点已穿槽位 = 卸下；
//           卡下方 3 行套装进度（"星界套 2/3：攻击 +8% ✓ · 3件 陨星冷却 -12%"）+ 1~2 行「合计」加成汇总；
//         · 右侧（x=424，宽 392）：仓库分页列表（品质↓ / ilvl↓ / uid↓，每页 9 行、每行 392×38 两行字：
//           第 1 行 ★/◆ 标记 + 【套装名】+ 品质 槽位 L等级（按品质上色），第 2 行 词条）；
//           点一行 = 穿到当前英雄对应槽位（原主人 / 原槽位自动让位）；底部 ◀ 第 x/y 页 ▶ 与「返回」按钮；
//         · 每次装备 / 卸下立刻 SaveManager.Save(ProgressData)；Esc 或「返回」→ 回调 Closed（宿主自行销毁 / 关面板）。
//       装备深化（2026-12-26）：顶栏「一键最优」；顶栏右侧仓库数；左侧合计行前面显示「精华 N」；
//         仓库行尾小按钮「拆 N」（分解换精华）/「强 N」（花精华 ilvl+1，满级置灰「满」）/ 局内另有「售 N」（换余烬）；
//         已装备槽位卡右上角「铸 N」= 花精华重铸副词条（保留主词条 / 套装 / 传说特效）。
//       配色走当前主题；装备名按品质上色（EquipCatalog.QualityColor）。键盘：Esc 返回；按钮可 Tab 聚焦、Enter 触发。

using System;
using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class EquipmentView : Control
{
    private const float W = 960f;
    private const float H = 540f;
    private const float PanelX = 60f;
    private const float PanelY = 16f;
    private const float PanelW = 840f;
    private const float PanelH = 508f;
    private const float LeftX = 24f;
    private const float LeftW = 388f;
    private const float CardW = 190f;
    private const float CardH = 98f;
    private const float CardGapX = 8f;
    private const float CardGapY = 8f;
    private const float CardY0 = 76f;
    private const float ListX = 424f;
    private const float ListW = 392f;
    private const float RowH = 38f;
    private const float RowPitch = 40f;
    private const float RowY0 = 76f;
    private const int PageSize = 9;
    private const string HintDefault = "点仓库装备 · 点已装备槽位卸下 · 「拆」换精华 ·「强」升 ilvl · 槽位卡「铸」重铸副词条 · 一键最优 · Esc 返回";

    private ProgressData _progress;
    private bool _inBattle;
    private Action _closed;
    private Func<EquipItem, int> _sellPrice;      // 非 null = 出售模式（局内商店打开时）：每行行尾「售 N」换余烬
    private Action<EquipItem, int> _sold;     // 出售成功回调（BattleScene 加余烬 / 刷 HUD）
    private bool _closeRequested;
    private string _message = "";

    private Label _title;
    private Label _heroLabel;
    private Label _countLabel;
    private Label _hint;
    private Label _summary;
    private Label _pageLabel;
    private Label _emptyLabel;
    private Control _slotsRoot;
    private Control _rowsRoot;
    private readonly List<Label> _setLabels = new List<Label>();
    private Button _prevHeroButton;
    private Button _nextHeroButton;
    private Button _prevPageButton;
    private Button _nextPageButton;
    private Button _backButton;
    private Button _bestButton;
    private readonly List<string> _heroIds = new List<string>();
    private readonly List<EquipItem> _sorted = new List<EquipItem>();
    private int _heroIndex;
    private int _page;

    /// <summary>由宿主（EquipMenuPanel / BattleScene）在 AddChild 之后调用。startHeroId 为默认翻到的英雄（空 = 第一位已解锁）。</summary>
    public void Setup(ProgressData progress, bool inBattle, string startHeroId, Action closed, Func<EquipItem, int> sellPrice = null, Action<EquipItem, int> sold = null)
    {
        _progress = progress ?? new ProgressData();
        _progress.EnsureTalentFields();
        _progress.EnsureEquipFields();
        _inBattle = inBattle;
        _closed = closed;
        _sellPrice = sellPrice;
        _sold = sold;
        Position = Vector2.Zero;
        Size = new Vector2(W, H);
        MouseFilter = MouseFilterEnum.Stop;

        BuildHeroList(startHeroId);
        Build();
        ApplyTheme();
        RefreshAll();
        // OnBind 阶段面板还没进场景树：自动换行标签的宽度会被最小宽度夹住，进树后再重建一次
        Callable.From(RefreshAll).CallDeferred();
    }

    /// <summary>请求关闭（Esc / 返回按钮 / 战斗层 Esc 兜底调用）；只触发一次 Closed 回调，自身销毁由宿主负责。</summary>
    public void RequestClose()
    {
        if (_closeRequested)
        {
            return;
        }
        _closeRequested = true;
        AudioManager.PlayUISFX("ui_close");
        if (_closed != null)
        {
            Action cb = _closed;
            _closed = null;
            cb();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        InputEventKey key = @event as InputEventKey;
        if (key == null || !key.Pressed || key.Echo)
        {
            return;
        }
        if (key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            RequestClose();
        }
    }

    private void BuildHeroList(string startHeroId)
    {
        _heroIds.Clear();
        List<HeroInfo> unlocked = HeroCatalog.Unlocked(_progress);
        for (int i = 0; i < unlocked.Count; i++)
        {
            _heroIds.Add(unlocked[i].Id);
        }
        _heroIndex = 0;
        if (!string.IsNullOrEmpty(startHeroId))
        {
            int idx = _heroIds.IndexOf(startHeroId);
            if (idx >= 0)
            {
                _heroIndex = idx;
            }
        }
    }

    private string CurrentHeroId
    {
        get
        {
            if (_heroIndex < 0 || _heroIndex >= _heroIds.Count)
            {
                return "";
            }
            return _heroIds[_heroIndex];
        }
    }

    /// <summary>底部提示行文案：出售模式多一句「售 N」说明。</summary>
    private string HintText()
    {
        if (_sellPrice != null)
        {
            return "点仓库装备 · 「拆」换精华 ·「强」升 ilvl ·「售」换余烬 · 槽位卡「铸」重铸 · 一键最优 · Esc 返回";
        }
        return HintDefault;
    }

    private static string HeroDisplay(string heroId)
    {
        HeroInfo info = HeroCatalog.Find(heroId);
        return info != null ? info.Name : heroId;
    }

    // ============================ 搭界面 ============================

    private void Build()
    {
        ColorRect overlay = new ColorRect();
        overlay.Color = new Color(0.02f, 0.03f, 0.06f, 0.66f);
        overlay.Position = Vector2.Zero;
        overlay.Size = new Vector2(W, H);
        overlay.MouseFilter = MouseFilterEnum.Stop;
        AddChild(overlay);

        Panel panel = new Panel();
        panel.Position = new Vector2(PanelX, PanelY);
        panel.Size = new Vector2(PanelW, PanelH);
        AddChild(panel);

        _title = UIKit.MakeLabel("装备", 36, "TitleLabel", null, null, true);
        UIKit.Place(_title, 28f, 10f, 120f, 44f, HorizontalAlignment.Left);
        panel.AddChild(_title);

        _prevHeroButton = UIKit.MakeButton("◀", "");
        _prevHeroButton.Position = new Vector2(150f, 14f);
        _prevHeroButton.Size = new Vector2(48f, 36f);
        _prevHeroButton.FocusMode = Control.FocusModeEnum.None;
        _prevHeroButton.Pressed += delegate { SwitchHero(-1); };
        panel.AddChild(_prevHeroButton);

        _heroLabel = UIKit.MakeLabel("", 24, "TitleLabel", null, null, true);
        UIKit.Place(_heroLabel, 200f, 14f, 228f, 36f, HorizontalAlignment.Left);
        panel.AddChild(_heroLabel);

        _nextHeroButton = UIKit.MakeButton("▶", "");
        _nextHeroButton.Position = new Vector2(430f, 14f);
        _nextHeroButton.Size = new Vector2(48f, 36f);
        _nextHeroButton.FocusMode = Control.FocusModeEnum.None;
        _nextHeroButton.Pressed += delegate { SwitchHero(1); };
        panel.AddChild(_nextHeroButton);

        _bestButton = UIKit.MakeButton("一键最优", "", 12);
        _bestButton.Position = new Vector2(484f, 14f);
        _bestButton.Size = new Vector2(92f, 36f);
        _bestButton.Pressed += delegate { OnBestPressed(); };
        panel.AddChild(_bestButton);

        _countLabel = UIKit.MakeLabel("仓库 0/60", 24, "TitleLabel", null, null, true);
        UIKit.Place(_countLabel, 584f, 14f, 228f, 36f, HorizontalAlignment.Right);
        panel.AddChild(_countLabel);

        Label leftHead = UIKit.MakeLabel("已装备（点击卸下）", 12, "HeaderLabel", null, null, false);
        UIKit.Place(leftHead, LeftX, 54f, LeftW, 16f, HorizontalAlignment.Left);
        panel.AddChild(leftHead);

        _slotsRoot = new Control();
        _slotsRoot.Position = new Vector2(LeftX, CardY0);
        _slotsRoot.Size = new Vector2(LeftW, CardH * 3 + CardGapY * 2);
        _slotsRoot.MouseFilter = MouseFilterEnum.Ignore;
        panel.AddChild(_slotsRoot);

        // 套装进度 3 行（每套一行，排在 6 张槽位卡下方 8px 处）
        for (int i = 0; i < 3; i++)
        {
            Label setLine = UIKit.MakeLabel("", 12, "MutedLabel", null, null, false);
            UIKit.Place(setLine, LeftX, 394f + i * 14f, LeftW, 14f, HorizontalAlignment.Left);
            panel.AddChild(setLine);
            _setLabels.Add(setLine);
        }

        _summary = UIKit.MakeLabel("", 12, "MutedLabel", null, null, false);
        UIKit.PlaceBlock(_summary, LeftX, 438f, LeftW, 30f, HorizontalAlignment.Left, true);
        panel.AddChild(_summary);

        Label rightHead = UIKit.MakeLabel("仓库（点击装备到当前英雄 · ★当前 ◆他人）", 12, "HeaderLabel", null, null, false);
        UIKit.Place(rightHead, ListX, 54f, ListW, 16f, HorizontalAlignment.Left);
        panel.AddChild(rightHead);

        _rowsRoot = new Control();
        _rowsRoot.Position = new Vector2(ListX, RowY0);
        _rowsRoot.Size = new Vector2(ListW, RowPitch * PageSize);
        _rowsRoot.MouseFilter = MouseFilterEnum.Ignore;
        panel.AddChild(_rowsRoot);

        _emptyLabel = UIKit.MakeLabel("仓库空：清波 30% / 精英 2 件精良+ / Boss 3 件稀有+", 12, "MutedLabel", null, null, true);
        UIKit.Place(_emptyLabel, ListX, 180f, ListW, 18f, HorizontalAlignment.Center);
        _emptyLabel.Visible = false;
        panel.AddChild(_emptyLabel);

        _prevPageButton = UIKit.MakeButton("◀", "");
        _prevPageButton.Position = new Vector2(ListX, 444f);
        _prevPageButton.Size = new Vector2(48f, 34f);
        _prevPageButton.Pressed += delegate { SwitchPage(-1); };
        panel.AddChild(_prevPageButton);

        _pageLabel = UIKit.MakeLabel("", 12, "MutedLabel", null, null, false);
        UIKit.Place(_pageLabel, ListX + 54f, 446f, 152f, 30f, HorizontalAlignment.Left);
        panel.AddChild(_pageLabel);

        _nextPageButton = UIKit.MakeButton("▶", "");
        _nextPageButton.Position = new Vector2(ListX + 212f, 444f);
        _nextPageButton.Size = new Vector2(48f, 34f);
        _nextPageButton.Pressed += delegate { SwitchPage(1); };
        panel.AddChild(_nextPageButton);

        _backButton = UIKit.MakeButton("返回", "PrimaryButton");
        _backButton.Position = new Vector2(694f, 442f);
        _backButton.Size = new Vector2(122f, 38f);
        _backButton.Pressed += delegate { RequestClose(); };
        panel.AddChild(_backButton);

        ColorRect footRule = new ColorRect();
        footRule.Color = new Color(1f, 0.88f, 0.6f, 0.18f);
        footRule.Position = new Vector2(LeftX, 484f);
        footRule.Size = new Vector2(PanelW - LeftX * 2f, 1f);
        footRule.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.AddChild(footRule);

        _hint = UIKit.MakeLabel(HintDefault, 12, "MutedLabel", null, null, false);
        UIKit.Place(_hint, 24f, 490f, PanelW - 48f, 16f, HorizontalAlignment.Center);
        panel.AddChild(_hint);
    }

    private void ApplyTheme()
    {
        UIThemeInfo info = UIThemeManager.Current;
        Theme theme = UIThemeManager.LoadTheme(info.Id);
        if (theme != null)
        {
            Theme = theme;
        }
        if (_title != null)
        {
            _title.AddThemeColorOverride("font_color", info.Title);
        }
        if (_heroLabel != null)
        {
            _heroLabel.AddThemeColorOverride("font_color", info.Text);
        }
        if (_countLabel != null)
        {
            _countLabel.AddThemeColorOverride("font_color", info.Accent);
        }
        if (_summary != null)
        {
            _summary.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_pageLabel != null)
        {
            _pageLabel.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_emptyLabel != null)
        {
            _emptyLabel.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_hint != null && _message == "")
        {
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
    }

    // ============================ 刷新 ============================

    private void RefreshAll()
    {
        if (_progress == null)
        {
            return;
        }
        UIThemeInfo info = UIThemeManager.Current;
        string heroId = CurrentHeroId;
        if (_heroLabel != null)
        {
            if (heroId == "")
            {
                _heroLabel.Text = "（没有已解锁英雄）";
            }
            else
            {
                _heroLabel.Text = HeroDisplay(heroId) + (_heroIds.Count > 1 ? "（" + (_heroIndex + 1) + "/" + _heroIds.Count + "）" : "");
            }
        }
        if (_countLabel != null)
        {
            _countLabel.Text = "仓库 " + _progress.Warehouse.Count + "/" + BattleTuning.EquipWarehouseCap;
        }
        RebuildSlots(info, heroId);
        RefreshSetLines(info, heroId);
        RebuildRows(info, heroId);

        if (_summary != null)
        {
            EquipBonuses b = EquipCatalog.TotalBonuses(_progress, heroId);
            _summary.Text = "精华 " + _progress.Essence + " ｜ 合计（含套装）— " + EquipCatalog.DescribeBonuses(b);
            _summary.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_hint != null && _message == "")
        {
            _hint.Text = HintText();
            _hint.AddThemeColorOverride("font_color", info.Sub);
        }
    }

    /// <summary>左列 2×3 六张槽位卡：卡头（槽位 + 套装名）/ 装备名（品质色）/ 词条（自动换行）。</summary>
    private void RebuildSlots(UIThemeInfo info, string heroId)
    {
        if (_slotsRoot == null)
        {
            return;
        }
        Godot.Collections.Array<Node> old = _slotsRoot.GetChildren();
        for (int i = 0; i < old.Count; i++)
        {
            old[i].QueueFree();
        }
        for (int slot = 0; slot < EquipCatalog.SlotCount; slot++)
        {
            EquipItem item = EquipCatalog.EquippedItem(_progress, heroId, slot);
            int col = slot % 2;
            int row = slot / 2;
            Button button = new Button();
            button.ThemeTypeVariation = "CardButton";
            button.Text = "";
            button.Position = new Vector2(col * (CardW + CardGapX), row * (CardH + CardGapY));
            button.Size = new Vector2(CardW, CardH);
            button.FocusMode = Control.FocusModeEnum.All;
            button.MouseDefaultCursorShape = CursorShape.PointingHand;
            int s = slot;
            button.Pressed += delegate { OnSlotPressed(s); };
            _slotsRoot.AddChild(button);

            string setName = item != null ? EquipCatalog.SetNameOf(item) : "";
            string headText = EquipCatalog.SlotName(slot) + (setName != "" ? " · " + setName : "");
            Label head = UIKit.MakeLabel(headText, 12, "MutedLabel", setName != "" ? info.Accent : info.Hint, null, false);
            head.ClipText = true;
            UIKit.PlaceBlock(head, 10f, 5f, item != null ? CardW - 62f : CardW - 20f, 17f, HorizontalAlignment.Left, false);
            button.AddChild(head);

            if (item != null)
            {
                // 重铸副词条（花精华）：保留主词条 / 品质 / ilvl / 套装 / 传说特效
                int rerollCost = EquipCatalog.RerollCost(item);
                Button reroll = UIKit.MakeButton("铸" + rerollCost, "", 12);
                reroll.Position = new Vector2(CardW - 52f, 4f);
                reroll.Size = new Vector2(46f, 20f);
                reroll.FocusMode = Control.FocusModeEnum.None;
                EquipItem capturedReroll = item;
                int capturedRerollCost = rerollCost;
                reroll.Pressed += delegate { OnRerollPressed(capturedReroll, capturedRerollCost); };
                button.AddChild(reroll);
            }

            string nameText = item != null ? item.Name + " L" + item.Ilvl : "空";
            Color nameColor = item != null ? EquipCatalog.QualityColor(item.Quality) : info.Hint;
            Label itemName = UIKit.MakeLabel(nameText, 24, "", nameColor, null, false);
            itemName.ClipText = true;
            UIKit.Place(itemName, 10f, 22f, CardW - 20f, 27f, HorizontalAlignment.Left);
            button.AddChild(itemName);

            string statsText = item != null ? EquipCatalog.DescribeItemStats(item) : "点右侧仓库一件" + EquipCatalog.SlotName(slot) + "穿上";
            Label stats = UIKit.MakeLabel(statsText, 12, "MutedLabel", item != null ? info.Sub : info.Hint, null, false);
            // 换行必须在设 Size 之前打开：否则 Label 最小尺寸=整行文字宽，Size 被夹大，之后再开换行也不重排
            UIKit.PlaceBlock(stats, 10f, 51f, CardW - 20f, 42f, HorizontalAlignment.Left, true);
            button.AddChild(stats);
        }
    }

    /// <summary>套装进度 3 行：已激活（≥2 件）用强调色，否则次要色。</summary>
    private void RefreshSetLines(UIThemeInfo info, string heroId)
    {
        List<EquipSetDef> sets = EquipCatalog.EquipSets;
        for (int i = 0; i < _setLabels.Count; i++)
        {
            Label label = _setLabels[i];
            if (label == null)
            {
                continue;
            }
            if (i >= sets.Count)
            {
                label.Text = "";
                continue;
            }
            int count = EquipCatalog.SetCount(_progress, heroId, sets[i]);
            label.Text = EquipCatalog.SetProgressLine(sets[i], count);
            label.AddThemeColorOverride("font_color", count >= 2 ? info.Accent : info.Sub);
        }
    }

    private int PageCount
    {
        get
        {
            if (_sorted.Count <= 0)
            {
                return 1;
            }
            return (_sorted.Count + PageSize - 1) / PageSize;
        }
    }

    private void RebuildRows(UIThemeInfo info, string heroId)
    {
        // 排序：品质降序 → ilvl 降序 → uid 降序（新掉的、品质高的排前）
        _sorted.Clear();
        for (int i = 0; i < _progress.Warehouse.Count; i++)
        {
            EquipItem item = _progress.Warehouse[i];
            if (item != null)
            {
                _sorted.Add(item);
            }
        }
        _sorted.Sort(delegate (EquipItem a, EquipItem b)
        {
            if (a.Quality != b.Quality)
            {
                return b.Quality.CompareTo(a.Quality);
            }
            if (a.Ilvl != b.Ilvl)
            {
                return b.Ilvl.CompareTo(a.Ilvl);
            }
            return b.Uid.CompareTo(a.Uid);
        });
        int pageCount = PageCount;
        if (_page >= pageCount)
        {
            _page = pageCount - 1;
        }
        if (_page < 0)
        {
            _page = 0;
        }

        if (_rowsRoot != null)
        {
            Godot.Collections.Array<Node> old = _rowsRoot.GetChildren();
            for (int i = 0; i < old.Count; i++)
            {
                old[i].QueueFree();
            }
        }
        if (_emptyLabel != null)
        {
            _emptyLabel.Visible = _sorted.Count == 0;
        }
        int start = _page * PageSize;
        for (int i = 0; i < PageSize; i++)
        {
            int idx = start + i;
            if (idx >= _sorted.Count)
            {
                break;
            }
            EquipItem item = _sorted[idx];
            Button row = new Button();
            row.ThemeTypeVariation = "CardButton";
            row.Text = "";
            row.Position = new Vector2(0f, i * RowPitch);
            row.Size = new Vector2(ListW, RowH);
            row.FocusMode = Control.FocusModeEnum.All;
            row.MouseDefaultCursorShape = CursorShape.PointingHand;
            EquipItem captured = item;
            row.Pressed += delegate { OnRowPressed(captured); };
            _rowsRoot.AddChild(row);

            int sellPrice = _sellPrice != null ? _sellPrice(item) : 0;
            int dismantleValue = EquipCatalog.DismantleValue(item);
            int upgradeCost = EquipCatalog.UpgradeCost(item);
            bool maxed = upgradeCost <= 0;
            int btnCount = 2 + (sellPrice > 0 ? 1 : 0);
            float btnW = 46f;
            float btnGap = 4f;
            float btnAreaW = btnCount * btnW + (btnCount - 1) * btnGap;
            float btnX = ListW - 6f - btnAreaW;
            float textW = btnX - 10f - 4f;
            Label line1 = UIKit.MakeLabel(RowLine1(item, heroId), 12, "", EquipCatalog.QualityColor(item.Quality), null, false);
            line1.ClipText = true;
            UIKit.PlaceBlock(line1, 10f, 2f, textW, 17f, HorizontalAlignment.Left, false);
            row.AddChild(line1);

            Label line2 = UIKit.MakeLabel(EquipCatalog.DescribeItemStats(item), 12, "MutedLabel", info.Sub, null, false);
            line2.ClipText = true;
            UIKit.PlaceBlock(line2, 10f, 19f, textW, 17f, HorizontalAlignment.Left, false);
            row.AddChild(line2);

            // 行尾按钮组（从左到右）：拆 N（换精华）/ 强 N（升 ilvl，满级置灰「满」）/ 售 N（仅局内，换余烬）
            Button dismantle = UIKit.MakeButton("拆" + dismantleValue, "", 12);
            dismantle.Position = new Vector2(btnX, 6f);
            dismantle.Size = new Vector2(btnW, 26f);
            dismantle.FocusMode = Control.FocusModeEnum.None;
            EquipItem capturedDismantle = item;
            dismantle.Pressed += delegate { OnDismantlePressed(capturedDismantle); };
            row.AddChild(dismantle);

            Button upgrade = UIKit.MakeButton(maxed ? "满" : "强" + upgradeCost, "", 12);
            upgrade.Position = new Vector2(btnX + btnW + btnGap, 6f);
            upgrade.Size = new Vector2(btnW, 26f);
            upgrade.FocusMode = Control.FocusModeEnum.None;
            upgrade.Disabled = maxed;
            EquipItem capturedUpgrade = item;
            upgrade.Pressed += delegate { OnUpgradePressed(capturedUpgrade); };
            row.AddChild(upgrade);

            if (sellPrice > 0)
            {
                // 出售按钮：行尾「售 N」把该件装备永久换成 N 余烬（已装备的也能卖，自动卸下）
                Button sell = UIKit.MakeButton("售" + sellPrice, "", 12);
                sell.Position = new Vector2(btnX + (btnW + btnGap) * 2f, 6f);
                sell.Size = new Vector2(btnW, 26f);
                sell.FocusMode = Control.FocusModeEnum.None;
                EquipItem capturedSell = item;
                int capturedPrice = sellPrice;
                sell.Pressed += delegate { OnSellPressed(capturedSell, capturedPrice); };
                row.AddChild(sell);
            }
        }

        if (_pageLabel != null)
        {
            _pageLabel.Text = "第 " + (_page + 1) + " / " + pageCount + " 页（共 " + _sorted.Count + " 件）";
            _pageLabel.AddThemeColorOverride("font_color", info.Sub);
        }
        if (_prevPageButton != null)
        {
            _prevPageButton.Disabled = pageCount <= 1;
        }
        if (_nextPageButton != null)
        {
            _nextPageButton.Disabled = pageCount <= 1;
        }
    }

    private string RowLine1(EquipItem item, string heroId)
    {
        string owner = EquipCatalog.EquippedHeroOf(_progress, item.Uid);
        string mark = "  ";
        if (owner != "" && owner == heroId)
        {
            mark = "★ ";
        }
        else if (owner != "")
        {
            mark = "◆ ";
        }
        string setName = EquipCatalog.SetNameOf(item);
        string setPart = setName != "" ? "【" + setName + "】" : "";
        return mark + setPart + item.Name + " L" + item.Ilvl;
    }

    // ============================ 操作 ============================

    private void SwitchHero(int delta)
    {
        if (_heroIds.Count <= 1)
        {
            return;
        }
        _heroIndex = (_heroIndex + delta + _heroIds.Count) % _heroIds.Count;
        _page = 0;
        _message = "";
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Equip", "切换装备页：英雄 " + CurrentHeroId + "（" + (_heroIndex + 1) + "/" + _heroIds.Count + "）");
        RefreshAll();
    }

    private void SwitchPage(int delta)
    {
        int pageCount = PageCount;
        if (pageCount <= 1)
        {
            return;
        }
        _page = (_page + delta + pageCount) % pageCount;
        AudioManager.PlayUISFX("ui_click");
        RefreshAll();
    }

    private void OnSlotPressed(int slot)
    {
        string heroId = CurrentHeroId;
        if (heroId == "")
        {
            return;
        }
        EquipItem item = EquipCatalog.EquippedItem(_progress, heroId, slot);
        if (item == null)
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage("该槽位还是空的：从右侧仓库点一件" + EquipCatalog.SlotName(slot) + "穿上", false);
            return;
        }
        EquipCatalog.Unequip(_progress, heroId, slot);
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Equip", "卸下：" + EquipCatalog.DescribeItem(item) + "（" + HeroDisplay(heroId) + " · " + EquipCatalog.SlotName(slot) + "）");
        ShowMessage("已卸下：" + item.Name + "（回到仓库）", true);
        RefreshAll();
    }

    private void OnRowPressed(EquipItem item)
    {
        string heroId = CurrentHeroId;
        if (heroId == "" || item == null)
        {
            return;
        }
        string owner = EquipCatalog.EquippedHeroOf(_progress, item.Uid);
        if (owner == heroId)
        {
            EquipCatalog.Unequip(_progress, heroId, item.Slot);
            SaveManager.Save(_progress);
            AudioManager.PlayUISFX("ui_click");
            TinyLog.Info("Equip", "卸下：" + EquipCatalog.DescribeItem(item) + "（" + HeroDisplay(heroId) + "）");
            ShowMessage("已卸下：" + item.Name, true);
            RefreshAll();
            return;
        }
        EquipCatalog.Equip(_progress, heroId, item);
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_equip");
        string from = owner != "" ? "（从 " + HeroDisplay(owner) + " 移来）" : "";
        TinyLog.Info("Equip", "装备：" + EquipCatalog.DescribeItem(item) + " → " + HeroDisplay(heroId) + " · " + EquipCatalog.SlotName(item.Slot) + from);
        ShowMessage("已装备：" + item.Name + " → " + HeroDisplay(heroId) + " · " + EquipCatalog.SlotName(item.Slot) + from, true);
        RefreshAll();
    }

    /// <summary>出售：从仓库永久移除（含卸下引用）→ 存盘 → 回调宿主加余烬 → 刷新列表。</summary>
    private void OnSellPressed(EquipItem item, int price)
    {
        if (item == null || price <= 0)
        {
            return;
        }
        string owner = EquipCatalog.EquippedHeroOf(_progress, item.Uid);
        if (!EquipCatalog.RemoveItem(_progress, item))
        {
            return;
        }
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_confirm");
        string from = owner != "" ? "（从 " + HeroDisplay(owner) + " 卸下）" : "";
        TinyLog.Info("Equip", "出售：" + EquipCatalog.DescribeItem(item) + from + " → +" + price + " 余烬");
        if (_sold != null)
        {
            _sold(item, price);
        }
        ShowMessage("已出售：" + item.Name + from + " → +" + price + " 余烬", true);
        RefreshAll();
    }

    /// <summary>分解：仓库装备永久移除（含卸下）→ 按品质/ilvl 折精华入账 → 存盘刷新。</summary>
    private void OnDismantlePressed(EquipItem item)
    {
        if (item == null)
        {
            return;
        }
        string owner = EquipCatalog.EquippedHeroOf(_progress, item.Uid);
        string desc = EquipCatalog.DescribeItem(item);
        int gain = EquipCatalog.Dismantle(_progress, item);
        if (gain <= 0)
        {
            return;
        }
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_equip");
        string from = owner != "" ? "（从 " + HeroDisplay(owner) + " 卸下）" : "";
        TinyLog.Info("Equip", "分解：" + desc + from + " → +" + gain + " 精华（现有 " + _progress.Essence + "）");
        ShowMessage("已分解：" + item.Name + from + " → +" + gain + " 精华（现有 " + _progress.Essence + "）", true);
        RefreshAll();
    }

    /// <summary>强化：花精华把 ilvl +1（上限 10），主词条 / 副词条同步按曲线重算。</summary>
    private void OnUpgradePressed(EquipItem item)
    {
        if (item == null)
        {
            return;
        }
        int cost = EquipCatalog.UpgradeCost(item);
        if (cost <= 0)
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage("已满级（ilvl " + EquipCatalog.MaxItemLevel + "）", false);
            return;
        }
        if (_progress.Essence < cost)
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage("精华不足：强化需要 " + cost + "（现有 " + _progress.Essence + "）", false);
            return;
        }
        if (!EquipCatalog.Upgrade(_progress, item))
        {
            return;
        }
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_upgrade");
        TinyLog.Info("Equip", "强化：" + EquipCatalog.DescribeItem(item) + " → ilvl " + item.Ilvl + "（花 " + cost + " 精华，剩 " + _progress.Essence + "）");
        ShowMessage("已强化：" + item.Name + " → L" + item.Ilvl + "（-" + cost + " 精华，现有 " + _progress.Essence + "）", true);
        RefreshAll();
    }

    /// <summary>重铸：花精华重随已装备件的副词条（保留主词条 / 品质 / ilvl / 套装 / 传说特效）。</summary>
    private void OnRerollPressed(EquipItem item, int cost)
    {
        if (item == null)
        {
            return;
        }
        if (_progress.Essence < cost)
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage("精华不足：重铸需要 " + cost + "（现有 " + _progress.Essence + "）", false);
            return;
        }
        if (!EquipCatalog.RerollSubs(_progress, item))
        {
            return;
        }
        SaveManager.Save(_progress);
        AudioManager.PlayUISFX("ui_upgrade");
        TinyLog.Info("Equip", "重铸：" + EquipCatalog.DescribeItem(item) + "（花 " + cost + " 精华，剩 " + _progress.Essence + "）");
        ShowMessage("已重铸：" + item.Name + " → " + EquipCatalog.DescribeItemStats(item), true);
        RefreshAll();
    }

    /// <summary>一键最优：给当前英雄每个槽位挑仓库里（未被别的英雄穿着的）评分最高的一件，只换更好的。</summary>
    private void OnBestPressed()
    {
        string heroId = CurrentHeroId;
        if (heroId == "")
        {
            return;
        }
        int changed = EquipCatalog.AutoEquipBest(_progress, heroId);
        if (changed > 0)
        {
            SaveManager.Save(_progress);
            AudioManager.PlayUISFX("ui_upgrade");
            TinyLog.Info("Equip", "一键最优：" + HeroDisplay(heroId) + " 换上 " + changed + " 件 → " + EquipCatalog.DescribeBonuses(EquipCatalog.TotalBonuses(_progress, heroId)));
            ShowMessage("一键最优：已为 " + HeroDisplay(heroId) + " 换上 " + changed + " 件装备", true);
        }
        else
        {
            AudioManager.PlayUISFX("ui_cancel");
            ShowMessage(HeroDisplay(heroId) + " 当前已是最优（仓库没有更好的可换）", false);
        }
        RefreshAll();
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
}
