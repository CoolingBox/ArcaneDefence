// 文件：BattleSkillChoice.cs
// 描述：技能三选一浮层（英雄升到 3/6/9/12/15 级时弹出，弹出即暂停战斗，选完恢复）：
//       三张技能卡：类型标签 + 名字 + 说明（含「可对空 / 只护人」等对空标签）+「学习」按钮；
//       点「学习」或 Enter 后回调 BattleScene.OnSkillPicked(hero, skillId)：学会技能、关浮层、继续队列里的下一位升级英雄。
//       「刷新（剩 N）」按钮（2026-12-25，三选一刷新）：与招募三选一共用同一池本局刷新次数（局外全局天赋「命运重骰」），
//       重抽本英雄本级候选并重建卡片；未学天赋 / 次数用完 / 候选池不比现在多时置灰。
//       多个英雄同时升级时由 BattleScene 的队列依次弹出。样式走当前主题（UIThemeManager），字号只用 12 的倍数。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class BattleSkillChoice : Control
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;

    private const float PanelX = 120f;
    private const float PanelY = 68f;
    private const float PanelW = 720f;
    private const float PanelH = 404f;

    private const float CardW = 208f;
    private const float CardH = 252f;
    private const float CardGap = 18f;
    private const float CardY = 78f;

    private const float RerollW = 156f;     // 右下「刷新」按钮
    private const float RerollH = 30f;

    private BattleScene _battle;
    private HeroUnit _hero;
    private int _level;
    private Control _cardsRoot;
    private Button _rerollButton;
    private readonly List<SkillDef> _offers = new List<SkillDef>();
    private readonly List<Button> _pickButtons = new List<Button>();
    private bool _picked;

    /// <summary>由 BattleScene 在 AddChild 之后调用：搭三张技能卡、刷新按钮并聚焦第一张「学习」。</summary>
    public void Open(BattleScene battle, HeroUnit hero, int level, List<SkillDef> offers)
    {
        _battle = battle;
        _hero = hero;
        _level = level;
        _picked = false;
        _offers.Clear();
        _pickButtons.Clear();
        for (int i = 0; i < offers.Count; i++)
        {
            _offers.Add(offers[i]);
        }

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
        panel.Position = new Vector2(PanelX, PanelY);
        panel.Size = new Vector2(PanelW, PanelH);
        AddChild(panel);

        Label title = UIKit.MakeLabel("技能三选一", 36, "TitleLabel", info.Title, null, true);
        UIKit.Place(title, 20f, 8f, PanelW - 40f, 40f, HorizontalAlignment.Center);
        panel.AddChild(title);

        string heroName = "";
        if (hero != null)
        {
            heroName = hero.HeroName;
        }
        Label sub = UIKit.MakeLabel(heroName + " 升到 Lv." + level + " · 选一个技能（对空标签见卡片说明）", 12, "MutedLabel", info.Sub, null, true);
        UIKit.Place(sub, 20f, 50f, PanelW - 40f, 18f, HorizontalAlignment.Center);
        panel.AddChild(sub);

        // 技能卡容器：刷新时整块清空重建（标题 / 副标题 / 底部按钮不动）
        _cardsRoot = new Control();
        _cardsRoot.Position = Vector2.Zero;
        _cardsRoot.Size = new Vector2(PanelW, PanelH);
        _cardsRoot.MouseFilter = MouseFilterEnum.Ignore;
        panel.AddChild(_cardsRoot);
        RebuildCards();

        Label hint = UIKit.MakeLabel("点击「学习」或 ← → 选择 · Enter 确认", 12, "MutedLabel", info.Sub, null, true);
        UIKit.Place(hint, 20f, 372f, PanelW - 40f, 18f, HorizontalAlignment.Center);
        panel.AddChild(hint);

        _rerollButton = UIKit.MakeButton("刷新", "");
        _rerollButton.AddThemeFontSizeOverride("font_size", 12);
        _rerollButton.Position = new Vector2(PanelW - 176f, 364f);
        _rerollButton.Size = new Vector2(RerollW, RerollH);
        _rerollButton.Pressed += OnRerollPressed;
        panel.AddChild(_rerollButton);
        RefreshRerollButton();

        if (_pickButtons.Count > 0)
        {
            _pickButtons[0].CallDeferred(Control.MethodName.GrabFocus);
        }
        AudioManager.PlayUISFX("ui_open");
    }

    /// <summary>按当前 _offers 重建技能卡（首次打开与刷新重抽共用）。</summary>
    private void RebuildCards()
    {
        if (_cardsRoot == null)
        {
            return;
        }
        while (_cardsRoot.GetChildCount() > 0)
        {
            Node old = _cardsRoot.GetChild(0);
            _cardsRoot.RemoveChild(old);
            old.QueueFree();
        }
        _pickButtons.Clear();
        UIThemeInfo info = UIThemeManager.Current;
        int count = _offers.Count;
        float totalW = count * CardW + (count - 1) * CardGap;
        float x0 = (PanelW - totalW) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            BuildCard(_cardsRoot, _offers[i], x0 + i * (CardW + CardGap), CardY, info);
        }
    }

    private void BuildCard(Control parent, SkillDef def, float x, float y, UIThemeInfo info)
    {
        Panel card = new Panel();
        card.ThemeTypeVariation = "CardPanel";
        card.Position = new Vector2(x, y);
        card.Size = new Vector2(CardW, CardH);
        parent.AddChild(card);

        Color tagColor = info.Accent;
        if (def.Ultimate)
        {
            tagColor = new Color(1.0f, 0.68f, 0.30f);
        }
        Label tag = UIKit.MakeLabel(def.Kind + (def.Ultimate ? " · 终极技" : ""), 12, "", tagColor, null, false);
        UIKit.Place(tag, 8f, 10f, CardW - 16f, 16f, HorizontalAlignment.Center);
        card.AddChild(tag);

        Label name = UIKit.MakeLabel(def.Name, 24, "TitleLabel", info.Title, null, true);
        UIKit.Place(name, 8f, 30f, CardW - 16f, 30f, HorizontalAlignment.Center);
        card.AddChild(name);

        // 说明按字换行：先入树再设 Size，否则离树时 Size 会被单行最小宽度夹住
        Label desc = UIKit.MakeLabel(def.Desc, 12, "", info.Text, null, false);
        UIKit.PlaceBlock(desc, 14f, 68f, CardW - 28f, 114f, HorizontalAlignment.Left, true);
        card.AddChild(desc);

        Label air = UIKit.MakeLabel(def.CanHitAir ? "对空：可打飞行怪" : "对空：不造成伤害", 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(air, 8f, 188f, CardW - 16f, 16f, HorizontalAlignment.Center);
        card.AddChild(air);

        Button pick = UIKit.MakeButton("学习", "");
        pick.Position = new Vector2(16f, 210f);
        pick.Size = new Vector2(CardW - 32f, 34f);
        SkillDef captured = def;
        pick.Pressed += delegate { OnPick(captured); };
        card.AddChild(pick);
        _pickButtons.Add(pick);
    }

    /// <summary>刷新按钮文案 / 可用性：未学「命运重骰」→ 置灰提示；次数用完 / 本英雄本级技能池不比现在多 → 置灰。</summary>
    private void RefreshRerollButton()
    {
        if (_rerollButton == null)
        {
            return;
        }
        if (_battle == null || !IsInstanceValid(_battle) || _battle.RerollTalentLevel <= 0)
        {
            _rerollButton.Text = "刷新（天赋解锁）";
            _rerollButton.Disabled = true;
            return;
        }
        int left = _battle.RerollsLeft;
        if (left <= 0)
        {
            _rerollButton.Text = "刷新（剩 0）";
            _rerollButton.Disabled = true;
            return;
        }
        if (!_battle.CanRerollSkill(_hero, _level, _offers.Count))
        {
            _rerollButton.Text = "无可换技能";
            _rerollButton.Disabled = true;
            return;
        }
        _rerollButton.Text = "刷新（剩 " + left + "）";
        _rerollButton.Disabled = false;
    }

    /// <summary>刷新候选技能：消耗 1 次本局刷新次数 → 重抽本英雄本级候选 → 重建卡片。</summary>
    private void OnRerollPressed()
    {
        if (_picked || _battle == null || !IsInstanceValid(_battle) || _hero == null || !IsInstanceValid(_hero))
        {
            return;
        }
        if (!_battle.ConsumeReroll())
        {
            AudioManager.PlayUISFX("ui_cancel");
            RefreshRerollButton();
            return;
        }
        List<SkillDef> next = _battle.RollSkillAgain(_hero, _level);
        if (next != null && next.Count > 0)
        {
            _offers.Clear();
            for (int i = 0; i < next.Count; i++)
            {
                _offers.Add(next[i]);
            }
            RebuildCards();
        }
        RefreshRerollButton();
        if (_rerollButton != null && !_rerollButton.Disabled)
        {
            _rerollButton.CallDeferred(Control.MethodName.GrabFocus);
        }
        else if (_pickButtons.Count > 0)
        {
            _pickButtons[0].CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void OnPick(SkillDef def)
    {
        if (_picked)
        {
            return;
        }
        _picked = true;
        AudioManager.PlayUISFX("ui_confirm");
        if (_battle != null && IsInstanceValid(_battle))
        {
            _battle.OnSkillPicked(_hero, def.Id);
        }
    }

    /// <summary>调试用（--autoplay / --auto-skill）：直接选第一个候选技能。</summary>
    public void DebugPickFirst()
    {
        if (_offers.Count > 0)
        {
            OnPick(_offers[0]);
        }
    }
}
