// 文件：BattleRecruit.cs
// 描述：局内招募三选一浮层（第 4 / 8 波清场后弹出，最多 MaxHeroes 名英雄上阵；诅咒遗物「血契秘石」另触发一次「额外招募」）：
//       候选来自 HeroCatalog.RollRecruitCandidates（只从「已解锁」且「未上阵」的英雄里抽，至多 3 位）；
//       每张卡：待机动画立绘（按 hero_visual.json 统一身高与偏移）+ 名字 + 定位 + 一句话说明 + 「招募」按钮；
//       点「招募」或 Enter 后回调 BattleScene.OnRecruitPicked(info)：新英雄上阵（自动选空站位槽）、关店、休整进下一波。
//       「刷新（剩 N）」按钮（2026-12-25，三选一刷新）：消耗 1 次本局刷新次数（局外全局天赋「命运重骰」每级 +1 次/局），
//       立刻重抽候选并重建卡片；未学天赋 / 次数用完 / 候选池不比现在多（换了也一样）时按钮置灰。
//       没有候选时不会打开本浮层（BattleScene 直接跳过并打日志）。样式走当前主题（UIThemeManager），字号只用 12 的倍数。

using System.Collections.Generic;
using Godot;
using TinyFramework;

public partial class BattleRecruit : Control
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;

    private const float PanelX = 60f;
    private const float PanelY = 54f;
    private const float PanelW = 840f;
    private const float PanelH = 432f;

    private const float CardW = 248f;
    private const float CardH = 324f;
    private const float CardGap = 18f;
    private const float CardY = 70f;
    private const float SpriteGroundY = 118f;
    private const float BodyScale = 2.2f;   // 卡片内立绘：28 × 2.2 ≈ 62 逻辑像素高

    private const float RerollW = 156f;     // 右下「刷新」按钮
    private const float RerollH = 30f;

    private BattleScene _battle;
    private Panel _panel;
    private Control _cardsRoot;
    private Button _rerollButton;
    private readonly List<HeroInfo> _candidates = new List<HeroInfo>();
    private readonly List<Button> _pickButtons = new List<Button>();
    private int _currentCount;
    private int _waveNumber;
    private int _maxHeroes = BattleTuning.MaxHeroes;
    private bool _curseRecruit;   // 血契秘石触发的额外招募（副标题换说法）
    private bool _picked;

    /// <summary>由 BattleScene 在 AddChild 之后调用：搭卡面、刷新按钮并聚焦第一张卡的「招募」按钮。</summary>
    public void Open(BattleScene battle, List<HeroInfo> candidates, int currentCount, int waveNumber, int maxHeroes, bool curseRecruit)
    {
        _battle = battle;
        _picked = false;
        _candidates.Clear();
        _pickButtons.Clear();
        _currentCount = currentCount;
        _waveNumber = waveNumber;
        _maxHeroes = maxHeroes > 0 ? maxHeroes : BattleTuning.MaxHeroes;
        _curseRecruit = curseRecruit;
        for (int i = 0; i < candidates.Count; i++)
        {
            _candidates.Add(candidates[i]);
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

        _panel = new Panel();
        _panel.Position = new Vector2(PanelX, PanelY);
        _panel.Size = new Vector2(PanelW, PanelH);
        AddChild(_panel);

        Label title = UIKit.MakeLabel("招募英雄", 36, "TitleLabel", info.Title, null, true);
        UIKit.Place(title, 20f, 8f, PanelW - 40f, 40f, HorizontalAlignment.Center);
        _panel.AddChild(title);

        string subText = _curseRecruit
            ? "血契秘石 · 额外招募三选一（当前英雄 " + _currentCount + " / " + _maxHeroes + "，上阵上限已 +1）"
            : "第 " + _waveNumber + " 波清场 · 三选一（当前英雄 " + _currentCount + " / " + _maxHeroes + "，招募后自动站上空闲站位）";
        Label sub = UIKit.MakeLabel(subText, 12, "MutedLabel", info.Sub, null, true);
        UIKit.Place(sub, 20f, 48f, PanelW - 40f, 18f, HorizontalAlignment.Center);
        _panel.AddChild(sub);

        // 候选卡容器：刷新时整块清空重建（标题 / 副标题 / 底部按钮不动）
        _cardsRoot = new Control();
        _cardsRoot.Position = Vector2.Zero;
        _cardsRoot.Size = new Vector2(PanelW, PanelH);
        _cardsRoot.MouseFilter = MouseFilterEnum.Ignore;
        _panel.AddChild(_cardsRoot);
        RebuildCards();

        Label hint = UIKit.MakeLabel("点击「招募」或 ← → 选择 · Enter 确认", 12, "MutedLabel", info.Sub, null, true);
        UIKit.Place(hint, 20f, 404f, PanelW - 40f, 18f, HorizontalAlignment.Center);
        _panel.AddChild(hint);

        _rerollButton = UIKit.MakeButton("刷新", "");
        _rerollButton.AddThemeFontSizeOverride("font_size", 12);
        _rerollButton.Position = new Vector2(PanelW - 176f, 396f);
        _rerollButton.Size = new Vector2(RerollW, RerollH);
        _rerollButton.Pressed += OnRerollPressed;
        _panel.AddChild(_rerollButton);
        RefreshRerollButton();

        if (_pickButtons.Count > 0)
        {
            _pickButtons[0].CallDeferred(Control.MethodName.GrabFocus);
        }
        AudioManager.PlayUISFX("ui_open");
    }

    /// <summary>按当前 _candidates 重建候选卡（首次打开与刷新重抽共用）；不重算面板外框。</summary>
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
        int count = _candidates.Count;
        float totalW = count * CardW + (count - 1) * CardGap;
        float x0 = (PanelW - totalW) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            BuildCard(_cardsRoot, _candidates[i], x0 + i * (CardW + CardGap), CardY, info);
        }
    }

    private void BuildCard(Control parent, HeroInfo hero, float x, float y, UIThemeInfo info)
    {
        Panel card = new Panel();
        card.ThemeTypeVariation = "CardPanel";
        card.Position = new Vector2(x, y);
        card.Size = new Vector2(CardW, CardH);
        parent.AddChild(card);

        string framesPath = "res://Resources/Art/Characters/hero/" + hero.Id + "/" + hero.Id + "_frames.tres";
        SpriteFrames frames = ResourceLoader.Load<SpriteFrames>(framesPath);
        if (frames != null)
        {
            HeroVisual visual = HeroCatalog.Visual(hero.Id);
            AnimatedSprite2D sprite = new AnimatedSprite2D();
            sprite.SpriteFrames = frames;
            sprite.Centered = true;
            sprite.FlipH = true;
            sprite.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            sprite.Scale = new Vector2(visual.DisplayScale * BodyScale, visual.DisplayScale * BodyScale);
            // FlipH 朝右后 center_offset_x 符号跟着反：节点x = 卡中心 + 偏移
            sprite.Position = new Vector2(CardW * 0.5f + visual.CenterOffsetX * BodyScale, SpriteGroundY - visual.FootOffsetY * BodyScale);
            if (frames.HasAnimation(visual.IdleTag))
            {
                sprite.Play(visual.IdleTag);
            }
            card.AddChild(sprite);
        }
        else
        {
            TinyLog.Warn("Recruit", "英雄动画资源缺失: " + framesPath);
        }

        Label name = UIKit.MakeLabel(hero.Name, 24, "TitleLabel", info.Title, null, true);
        UIKit.Place(name, 8f, 136f, CardW - 16f, 30f, HorizontalAlignment.Center);
        card.AddChild(name);

        Label role = UIKit.MakeLabel(hero.Role, 12, "", info.Accent, null, false);
        UIKit.Place(role, 8f, 168f, CardW - 16f, 16f, HorizontalAlignment.Center);
        card.AddChild(role);

        Label blurb = UIKit.MakeLabel(hero.Blurb, 12, "", info.Sub, null, false);
        UIKit.PlaceBlock(blurb, 16f, 188f, CardW - 32f, 68f, HorizontalAlignment.Center, true);
        card.AddChild(blurb);

        Button pick = UIKit.MakeButton("招募", "");
        pick.Position = new Vector2(20f, 268f);
        pick.Size = new Vector2(CardW - 40f, 42f);
        HeroInfo captured = hero;
        pick.Pressed += delegate { OnPick(captured); };
        card.AddChild(pick);
        _pickButtons.Add(pick);
    }

    /// <summary>刷新按钮文案 / 可用性：未学天赋「命运重骰」→ 置灰提示；次数用完 / 候选池没有更多可换 → 置灰。</summary>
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
        if (!_battle.CanRerollRecruit(_candidates.Count))
        {
            _rerollButton.Text = "无可换候选";
            _rerollButton.Disabled = true;
            return;
        }
        _rerollButton.Text = "刷新（剩 " + left + "）";
        _rerollButton.Disabled = false;
    }

    /// <summary>刷新候选：消耗 1 次本局刷新次数 → 重抽三选一 → 重建卡片（不关浮层、不改已选状态）。</summary>
    private void OnRerollPressed()
    {
        if (_picked || _battle == null || !IsInstanceValid(_battle))
        {
            return;
        }
        if (!_battle.ConsumeReroll())
        {
            AudioManager.PlayUISFX("ui_cancel");
            RefreshRerollButton();
            return;
        }
        List<HeroInfo> next = _battle.RollRecruitAgain();
        if (next != null && next.Count > 0)
        {
            _candidates.Clear();
            for (int i = 0; i < next.Count; i++)
            {
                _candidates.Add(next[i]);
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

    private void OnPick(HeroInfo hero)
    {
        if (_picked)
        {
            return;
        }
        _picked = true;
        AudioManager.PlayUISFX("ui_confirm");
        if (_battle != null && IsInstanceValid(_battle))
        {
            _battle.OnRecruitPicked(hero);
        }
    }

    /// <summary>调试用（--autoplay）：直接选第一位候选。</summary>
    public void DebugPickFirst()
    {
        if (_candidates.Count > 0)
        {
            OnPick(_candidates[0]);
        }
    }
}
