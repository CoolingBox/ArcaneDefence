// 文件：BattleShop.cs
// 描述：局内商店浮层（每 3 波清场后弹出一次）：暂停波次推进，玩家用本局打怪攒的「余烬」买补给。
//       四张卡固定覆盖四类：① 局内遗物（整局唯一，买后从池里移除，跨商店不再出现；含「诅咒遗物」类：血契秘石，
//       每局限 1 件——上阵上限 +1 并立刻三选一招募，诅咒：全体英雄最大生命 -25%、伤害 -10%（价 12））；货品效果统一走 Hooks 触发器（BattleScene.OnShopItemBought → HookCatalog.ForShopItem）
//       ② 增强英雄（伤害 / 攻速 / 生命 / 重生减免，可重复购买叠加）③ 加强基地（加固上限 / 修补耐久）
//       ④ 回复（治疗药水；满血或阵亡时改为复苏之泉「重生时间 -5 秒」）。
//       操作：鼠标点「购买」；每张卡右上角「锁定」= 刷新时保留该卡（原位不重抽、已购状态保留，四张全锁时刷新按钮置灰）；
//       「刷新货单」花 ShopRefreshCost 余烬重抽未锁定的卡（已买遗物仍不会再出）；「装备」开装备浮层（可出售装备换余烬）；
//       ← → / Tab 在可用按钮间移动；Esc 或「继续战斗」离开并恢复波次。
//       样式走当前主题（UIThemeManager），字号只用 12 的倍数。

using System;
using System.Collections.Generic;
using Godot;
using TinyFramework;

/// <summary>商店货品定义（名称 / 分类 / 说明 / 价格）。</summary>
public sealed class ShopItemDef
{
    public string Id;
    public string Name;
    public string Category;
    public string Desc;
    public int Price;
}

/// <summary>本次商店里的一张卡（货品 + 是否已买 + 绑定按钮）。</summary>
public sealed class ShopOffer
{
    public ShopItemDef Def;
    public bool Purchased;
    public bool Locked;          // 锁定：本次商店内「刷新货单」时保留这张卡（不重抽、不丢已购状态）
    public Button BuyButton;
    public Button LockButton;
    public Color TagColor;
}

public partial class BattleShop : Control
{
    private const float W = BattleTuning.Width;
    private const float H = BattleTuning.Height;
    private const float CardW = 176f;
    private const float CardH = 220f;
    private const float CardGap = 12f;
    private const float CardX0 = 40f;
    private const float CardY = 84f;

    // 货品表：价格 rationale 见 BattleTuning 商店注释 / 设计文档
    private static readonly ShopItemDef[] DefaultDefs = new ShopItemDef[]
    {
        new ShopItemDef { Id = "relic_prism", Name = "余烬棱镜", Category = "遗物", Price = 6, Desc = "英雄造成的伤害 +20%" },
        new ShopItemDef { Id = "relic_hourglass", Name = "疾风沙漏", Category = "遗物", Price = 6, Desc = "英雄的攻击速度 +15%" },
        new ShopItemDef { Id = "relic_thorn", Name = "荆棘徽记", Category = "遗物", Price = 6, Desc = "英雄受到的伤害 -15%" },
        new ShopItemDef { Id = "relic_crystal", Name = "丰饶水晶", Category = "遗物", Price = 5, Desc = "之后每次击杀额外 +1 余烬" },

        // 诅咒遗物（2026-12-25 午后：-25% 生命 + 伤害 -10% / 价 12）：每局限拿 1 件；+1 上阵上限并立刻三选一招募
        new ShopItemDef { Id = "curse_bloodpact", Name = "血契秘石", Category = "诅咒遗物", Price = 12, Desc = "上阵上限 +1，立刻三选一招募；诅咒：全体英雄最大生命 -25%、伤害 -10%" },

        new ShopItemDef { Id = "potion_strength", Name = "力量药剂", Category = "增强英雄", Price = 4, Desc = "英雄造成的伤害 +15%" },
        new ShopItemDef { Id = "potion_life", Name = "生命药剂", Category = "增强英雄", Price = 4, Desc = "英雄最大生命 +15，并回复 15 点" },
        new ShopItemDef { Id = "scroll_swift", Name = "迅捷卷轴", Category = "增强英雄", Price = 4, Desc = "英雄的攻击速度 +10%" },
        new ShopItemDef { Id = "spring_rebirth", Name = "复苏之泉", Category = "增强英雄", Price = 5, Desc = "英雄阵亡后的重生时间 -5 秒" },

        new ShopItemDef { Id = "core_fortify", Name = "核心加固", Category = "加强基地", Price = 6, Desc = "核心耐久上限 +2，并回复 2 点" },
        new ShopItemDef { Id = "core_repair", Name = "核心修补", Category = "加强基地", Price = 4, Desc = "核心回复 3 点耐久" },

        new ShopItemDef { Id = "heal_potion", Name = "治疗药水", Category = "回复", Price = 3, Desc = "立即回复英雄 40 点生命" },
        new ShopItemDef { Id = "heal_bandage", Name = "急救绷带", Category = "回复", Price = 2, Desc = "立即回复英雄 15 点生命" },
    };

    private static ShopItemDef[] _defs;

    /// <summary>货品表：优先读 Resources/Config/ArcaneShopConfig.json；缺失/为空时退回 DefaultDefs。</summary>
    private static ShopItemDef[] Defs
    {
        get
        {
            if (_defs != null)
            {
                return _defs;
            }
            List<ShopItemDef> list = new List<ShopItemDef>();
            List<ArcaneShopConfig> loaded = ConfigManager.GetAll<ArcaneShopConfig>();
            if (loaded != null)
            {
                for (int i = 0; i < loaded.Count; i++)
                {
                    ArcaneShopConfig cfg = loaded[i];
                    if (cfg == null || cfg.Key == null || cfg.Key == "")
                    {
                        continue;
                    }
                    ShopItemDef def = new ShopItemDef();
                    def.Id = cfg.Key;
                    def.Name = cfg.Name;
                    def.Category = cfg.Category;
                    def.Desc = cfg.Desc;
                    def.Price = cfg.Price;
                    list.Add(def);
                }
            }
            if (list.Count == 0)
            {
                list.AddRange(DefaultDefs);
                TinyLog.Warn("Shop", "ArcaneShopConfig.json 不可用，货品表退回内置默认（" + list.Count + " 件）");
            }
            else
            {
                TinyLog.Info("Shop", "货品表已加载：" + list.Count + " 件（Resources/Config/ArcaneShopConfig.json）");
            }
            _defs = list.ToArray();
            return _defs;
        }
    }

    private BattleScene _battle;
    private readonly List<ShopOffer> _offers = new List<ShopOffer>();
    private Label _emberLabel;
    private Label _hintLabel;
    private Control _cardsRoot;
    private Button _refreshButton;
    private Button _equipButton;
    private Button _departButton;
    private bool _closed;

    /// <summary>由 BattleScene 在 AddChild 之后调用：搭界面 + 生成本次货单 + 聚焦第一个可买按钮。</summary>
    public void Open(BattleScene battle)
    {
        _battle = battle;
        Position = Vector2.Zero;
        Size = new Vector2(W, H);
        MouseFilter = MouseFilterEnum.Stop;

        Theme theme = UIThemeManager.LoadTheme(UIThemeManager.Current.Id);
        if (theme != null)
        {
            Theme = theme;
        }

        BuildOffers(false);
        BuildUi();
        UpdateUi();
        AudioManager.PlayUISFX("ui_open");

        Button first = FindFirstEnabledBuy();
        if (first != null)
        {
            GrabFocusSafe(first);
        }
        else if (_departButton != null)
        {
            _departButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private void BuildUi()
    {
        UIThemeInfo info = UIThemeManager.Current;

        ColorRect dim = new ColorRect();
        dim.Color = new Color(0.02f, 0.03f, 0.06f, 0.74f);
        dim.Position = Vector2.Zero;
        dim.Size = new Vector2(W, H);
        dim.MouseFilter = MouseFilterEnum.Stop;
        AddChild(dim);

        Panel panel = new Panel();
        panel.Position = new Vector2(70f, 56f);
        panel.Size = new Vector2(820f, 428f);
        AddChild(panel);

        Label title = UIKit.MakeLabel("奥术商店", 36, "TitleLabel", info.Title, null, true);
        UIKit.Place(title, 40f, 12f, 300f, 40f, HorizontalAlignment.Left);
        panel.AddChild(title);

        Label sub = UIKit.MakeLabel("每 3 波清场后开放 · 补给完再出发", 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(sub, 40f, 52f, 480f, 16f, HorizontalAlignment.Left);
        panel.AddChild(sub);

        _emberLabel = UIKit.MakeLabel("余烬：" + _battle.Embers, 24, "TitleLabel", info.Accent, null, true);
        UIKit.Place(_emberLabel, 520f, 18f, 260f, 28f, HorizontalAlignment.Right);
        panel.AddChild(_emberLabel);

        // 卡片容器：刷新货单时整批移除重建，按钮/文字/标题区不动
        _cardsRoot = new Control();
        _cardsRoot.Position = Vector2.Zero;
        _cardsRoot.Size = new Vector2(820f, 304f);
        _cardsRoot.MouseFilter = Control.MouseFilterEnum.Ignore;
        panel.AddChild(_cardsRoot);
        RenderOfferCards();

        _departButton = UIKit.MakeButton("继续战斗", "PrimaryButton");
        _departButton.Position = new Vector2(130f, 322f);
        _departButton.Size = new Vector2(170f, 44f);
        _departButton.Pressed += OnDepartPressed;
        panel.AddChild(_departButton);

        _refreshButton = UIKit.MakeButton("刷新货单 " + _battle.RefreshCost, "");
        _refreshButton.Position = new Vector2(320f, 322f);
        _refreshButton.Size = new Vector2(180f, 44f);
        _refreshButton.Pressed += OnRefreshPressed;
        panel.AddChild(_refreshButton);

        _equipButton = UIKit.MakeButton("装备", "");
        _equipButton.Position = new Vector2(520f, 322f);
        _equipButton.Size = new Vector2(170f, 44f);
        _equipButton.Pressed += OnEquipPressed;
        panel.AddChild(_equipButton);

        _hintLabel = UIKit.MakeLabel("点击购买 · 「锁定」保留该卡 · 刷新换未锁定的卡 · 装备可换装/出售 · Esc 离开商店", 12, "MutedLabel", info.Sub, null, false);
        UIKit.Place(_hintLabel, 40f, 386f, 740f, 16f, HorizontalAlignment.Center);
        panel.AddChild(_hintLabel);
    }

    /// <summary>按当前 _offers 重建四张货卡（首次搭建与刷新货单共用）。</summary>
    private void RenderOfferCards()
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
        UIThemeInfo info = UIThemeManager.Current;
        for (int i = 0; i < _offers.Count; i++)
        {
            ShopOffer offer = _offers[i];
            Panel card = new Panel();
            card.ThemeTypeVariation = "CardPanel";
            card.Position = new Vector2(CardX0 + i * (CardW + CardGap), CardY);
            card.Size = new Vector2(CardW, CardH);
            _cardsRoot.AddChild(card);

            Label tag = UIKit.MakeLabel(offer.Def.Category, 12, "", offer.TagColor, null, false);
            UIKit.Place(tag, 12f, 12f, CardW - 80f, 16f, HorizontalAlignment.Left);
            card.AddChild(tag);

            Label name = UIKit.MakeLabel(offer.Def.Name, 24, "TitleLabel", info.Title, null, true);
            UIKit.Place(name, 6f, 30f, CardW - 12f, 30f, HorizontalAlignment.Center);
            card.AddChild(name);

            // 说明按字换行：控件先入树再设 Size，否则离树时 Size 会被单行最小宽度夹住，中文不会折行
            Label desc = UIKit.MakeLabel(offer.Def.Desc, 12, "", info.Sub, null, false);
            UIKit.PlaceBlock(desc, 14f, 68f, CardW - 28f, 82f, HorizontalAlignment.Left, true);
            card.AddChild(desc);

            Button buy = UIKit.MakeButton("购买 " + offer.Def.Price, "");
            buy.Position = new Vector2(16f, 160f);
            buy.Size = new Vector2(CardW - 32f, 44f);
            ShopOffer captured = offer;
            buy.Pressed += delegate { OnBuy(captured); };
            card.AddChild(buy);
            offer.BuyButton = buy;

            // 锁定按钮（卡片右上角）：锁定的卡在「刷新货单」时保留原货品与已购状态
            Button lockBtn = UIKit.MakeButton("锁定", "", 12);
            lockBtn.Position = new Vector2(CardW - 66f, 8f);
            lockBtn.Size = new Vector2(54f, 26f);
            lockBtn.Pressed += delegate { OnLockPressed(captured); };
            card.AddChild(lockBtn);
            offer.LockButton = lockBtn;
            UpdateLockVisual(offer);
        }
    }

    /// <summary>锁定按钮文案与颜色：锁定态「已锁」用强调色，未锁「锁定」用次要色。</summary>
    private static void UpdateLockVisual(ShopOffer offer)
    {
        if (offer == null || offer.LockButton == null)
        {
            return;
        }
        UIThemeInfo info = UIThemeManager.Current;
        offer.LockButton.Text = offer.Locked ? "已锁" : "锁定";
        offer.LockButton.AddThemeColorOverride("font_color", offer.Locked ? info.Accent : info.Sub);
    }

    /// <summary>点锁定/解锁：只改本次商店的锁定标记（下次进商店重新随机货单，锁不跨店）。</summary>
    private void OnLockPressed(ShopOffer offer)
    {
        if (_closed || offer == null)
        {
            return;
        }
        offer.Locked = !offer.Locked;
        AudioManager.PlayUISFX("ui_click");
        TinyLog.Info("Shop", (offer.Locked ? "锁定货品：" : "解锁货品：") + offer.Def.Name + "（" + offer.Def.Id + "）");
        UpdateLockVisual(offer);
        UpdateUi();
    }

    // ============================ 货单生成 ============================

    /// <summary>
    /// 生成一批货单：四张卡固定覆盖四类（① 遗物/增强英雄 ② 增强英雄 ③ 加强基地 ④ 回复）。
    /// keepLocked = true（刷新货单）时：已锁定的卡原位保留（不重抽、不丢已购状态），其余位置重抽，
    /// 且新抽的卡不会与被保留的卡重复；reserved = 被保留卡的 id 集合。
    /// </summary>
    private void BuildOffers(bool keepLocked)
    {
        List<ShopOffer> old = new List<ShopOffer>(_offers);
        HashSet<string> reserved = new HashSet<string>();
        if (keepLocked)
        {
            for (int i = 0; i < old.Count; i++)
            {
                if (old[i] != null && old[i].Locked)
                {
                    reserved.Add(old[i].Def.Id);
                }
            }
        }
        List<ShopOffer> fresh = BuildFreshOffers(reserved);

        _offers.Clear();
        if (keepLocked && old.Count == 4)
        {
            int fi = 0;
            for (int i = 0; i < 4; i++)
            {
                if (old[i].Locked)
                {
                    _offers.Add(old[i]);
                }
                else if (fi < fresh.Count)
                {
                    _offers.Add(fresh[fi]);
                    fi++;
                }
            }
            while (_offers.Count < 4 && fi < fresh.Count)
            {
                _offers.Add(fresh[fi]);
                fi++;
            }
        }
        else
        {
            for (int i = 0; i < fresh.Count; i++)
            {
                _offers.Add(fresh[i]);
            }
        }
    }

    /// <summary>按四类规则抽 4 张新卡（reserved 里的 id 不重复出现；为 null 视为空集）。</summary>
    private List<ShopOffer> BuildFreshOffers(HashSet<string> reserved)
    {
        List<ShopOffer> list = new List<ShopOffer>();
        UIThemeInfo info = UIThemeManager.Current;
        if (reserved == null)
        {
            reserved = new HashSet<string>();
        }

        // ① 遗物位池：普通遗物 + 诅咒遗物（诅咒遗物每局限 1 件；没拿过且还有可招募英雄时才进池）
        List<string> relicPool = new List<string>();
        for (int i = 0; i < Defs.Length; i++)
        {
            bool relic = Defs[i].Category == "遗物";
            bool curse = Defs[i].Category == "诅咒遗物";
            if (!relic && !curse)
            {
                continue;
            }
            if (_battle.OwnedRelics.Contains(Defs[i].Id) || reserved.Contains(Defs[i].Id))
            {
                continue;
            }
            if (curse && !_battle.CanOfferCurseRelic())
            {
                continue;
            }
            relicPool.Add(Defs[i].Id);
        }

        List<string> heroPool = new List<string>();
        heroPool.Add("potion_strength");
        heroPool.Add("potion_life");
        heroPool.Add("scroll_swift");
        heroPool.Add("spring_rebirth");
        for (int i = heroPool.Count - 1; i >= 0; i--)
        {
            if (reserved.Contains(heroPool[i]))
            {
                heroPool.RemoveAt(i);
            }
        }

        // ① 遗物位：还有没买过的遗物就出一件（随机），全部买完后改出增强英雄
        string firstId;
        if (relicPool.Count > 0)
        {
            firstId = PickRandom(relicPool);
            AddFresh(list, firstId, info.Accent);
        }
        else if (heroPool.Count > 0)
        {
            firstId = PickRandom(heroPool);
            heroPool.Remove(firstId);
            AddFresh(list, firstId, info.Accent);
        }
        else
        {
            // 兜底：四张全被锁定占满 id 时不再抽第一张
            firstId = "";
        }

        // ② 增强英雄：随机一件（与①不重复、不被锁定卡占用）
        if (heroPool.Count > 0)
        {
            string heroId = PickRandom(heroPool);
            AddFresh(list, heroId, info.Title);
        }

        // ③ 加强基地：核心有损时一半概率出修补，否则出加固；被锁定卡占用时换另一张
        string coreId = "core_fortify";
        if (_battle.Core != null && _battle.Core.Hp < _battle.Core.MaxHp && (GD.Randi() % 2) == 0)
        {
            coreId = "core_repair";
        }
        if (reserved.Contains(coreId))
        {
            coreId = coreId == "core_repair" ? "core_fortify" : "core_repair";
        }
        if (!reserved.Contains(coreId))
        {
            AddFresh(list, coreId, info.Text);
        }

        // ④ 回复：有在场英雄掉血 → 治疗药水；全员满血或阵亡 → 复苏之泉（已出过则退回治疗药水）
        List<HeroUnit> heroes = _battle.Heroes;
        bool anyHurt = false;
        for (int i = 0; i < heroes.Count; i++)
        {
            HeroUnit h = heroes[i];
            if (h != null && h.IsAlive && h.Hp < h.MaxHp)
            {
                anyHurt = true;
            }
        }
        string healId;
        if (anyHurt)
        {
            healId = "heal_potion";
        }
        else if (!ContainsId(list, "spring_rebirth"))
        {
            healId = "spring_rebirth";
        }
        else
        {
            healId = "heal_potion";
        }
        if (reserved.Contains(healId))
        {
            healId = healId == "heal_potion" ? "heal_bandage" : "heal_potion";
        }
        if (!reserved.Contains(healId))
        {
            AddFresh(list, healId, new Color(0.55f, 0.92f, 0.62f));
        }
        return list;
    }

    private void AddFresh(List<ShopOffer> list, string id, Color tagColor)
    {
        ShopItemDef def = FindDef(id);
        if (def == null)
        {
            TinyLog.Error("Shop", "未知货品 id: " + id);
            return;
        }
        ShopOffer offer = new ShopOffer();
        offer.Def = def;
        offer.Purchased = false;
        offer.Locked = false;
        offer.TagColor = tagColor;
        list.Add(offer);
    }

    private static bool ContainsId(List<ShopOffer> list, string id)
    {
        if (list == null)
        {
            return false;
        }
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && list[i].Def.Id == id)
            {
                return true;
            }
        }
        return false;
    }

    private static ShopItemDef FindDef(string id)
    {
        for (int i = 0; i < Defs.Length; i++)
        {
            if (Defs[i].Id == id)
            {
                return Defs[i];
            }
        }
        return null;
    }

    private static string PickRandom(List<string> pool)
    {
        if (pool == null || pool.Count == 0)
        {
            return "";
        }
        int index = (int)(GD.Randi() % (uint)pool.Count);
        return pool[index];
    }

    // ============================ 购买 / 刷新 ============================

    private void UpdateUi()
    {
        if (_emberLabel != null)
        {
            _emberLabel.Text = "余烬：" + _battle.Embers;
        }
        for (int i = 0; i < _offers.Count; i++)
        {
            ShopOffer offer = _offers[i];
            Button button = offer.BuyButton;
            if (button == null)
            {
                continue;
            }
            if (offer.Purchased)
            {
                button.Text = "已购入";
                button.Disabled = true;
            }
            else if (_battle.Embers < offer.Def.Price)
            {
                button.Text = "余烬不足";
                button.Disabled = true;
            }
            else
            {
                button.Text = "购买 " + offer.Def.Price;
                button.Disabled = false;
            }
        }
        if (_refreshButton != null)
        {
            bool allLocked = _offers.Count > 0;
            for (int i = 0; i < _offers.Count; i++)
            {
                if (!_offers[i].Locked)
                {
                    allLocked = false;
                    break;
                }
            }
            if (allLocked)
            {
                _refreshButton.Text = "全部已锁定";
                _refreshButton.Disabled = true;
            }
            else if (_battle.Embers < _battle.RefreshCost)
            {
                _refreshButton.Text = "余烬不足";
                _refreshButton.Disabled = true;
            }
            else
            {
                _refreshButton.Text = "刷新货单 " + _battle.RefreshCost;
                _refreshButton.Disabled = false;
            }
        }
    }

    /// <summary>刷新货单：花 RefreshCost（基础 ShopRefreshCost − 全局天赋「议价筹码」，最低 1）余烬，整批重抽（已买的唯一遗物不会回来）。</summary>
    private void OnRefreshPressed()
    {
        if (_closed)
        {
            return;
        }
        int cost = _battle.RefreshCost;
        if (!_battle.SpendEmbers(cost))
        {
            UpdateUi();
            return;
        }
        BuildOffers(true);
        RenderOfferCards();
        UpdateUi();
        AudioManager.PlayUISFX("ui_click");
        int kept = 0;
        for (int i = 0; i < _offers.Count; i++)
        {
            if (_offers[i].Locked)
            {
                kept++;
            }
        }
        TinyLog.Info("Shop", "刷新货单：花费 " + cost + " 余烬，剩余 " + _battle.Embers + (kept > 0 ? "（保留锁定 " + kept + " 张）" : "") + " → " + OfferSummary());

        Button first = FindFirstEnabledBuy();
        if (first != null)
        {
            GrabFocusSafe(first);
        }
        else if (_refreshButton != null && !_refreshButton.Disabled)
        {
            _refreshButton.CallDeferred(Control.MethodName.GrabFocus);
        }
        else if (_departButton != null)
        {
            _departButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>日志用：本次四张货的名字（价格）。</summary>
    private string OfferSummary()
    {
        string text = "";
        for (int i = 0; i < _offers.Count; i++)
        {
            if (i > 0)
            {
                text += " / ";
            }
            text += _offers[i].Def.Name + "(" + _offers[i].Def.Price + ")";
        }
        return text;
    }

    private Button FindFirstEnabledBuy()
    {
        for (int i = 0; i < _offers.Count; i++)
        {
            Button b = _offers[i].BuyButton;
            if (b != null && !b.Disabled)
            {
                return b;
            }
        }
        return null;
    }

    private void OnBuy(ShopOffer offer)
    {
        if (_closed || offer == null || offer.Purchased)
        {
            return;
        }
        int price = offer.Def.Price;
        if (!_battle.SpendEmbers(price))
        {
            UpdateUi();
            return;
        }
        offer.Purchased = true;
        if (offer.Def.Category == "遗物" || offer.Def.Category == "诅咒遗物")
        {
            _battle.OwnedRelics.Add(offer.Def.Id);
        }
        // 货品效果走 Hooks 触发器（HookCatalog.ForShopItem：购买当场生效的 ItemBought + 常驻监听）；数值口径与原 ApplyEffect 完全一致
        _battle.OnShopItemBought(offer.Def.Id);
        _battle.RefreshHud();
        AudioManager.PlayUISFX("ui_confirm");
        TinyLog.Info("Shop", "购买「" + offer.Def.Name + "」花费 " + price + " 余烬，剩余 " + _battle.Embers);

        UpdateUi();

        // 买完这张卡就禁用，把焦点挪到下一张还能买的卡；都买不起就落到「继续战斗」
        Button next = null;
        for (int offset = 1; offset <= _offers.Count; offset++)
        {
            Button b = _offers[(GetOfferIndex(offer) + offset) % _offers.Count].BuyButton;
            if (b != null && !b.Disabled)
            {
                next = b;
                break;
            }
        }
        if (next != null)
        {
            GrabFocusSafe(next);
        }
        else if (_departButton != null)
        {
            _departButton.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>延迟聚焦一张货卡按钮：卡在刷新时会被销毁重建，执行前再检查一次还在不在树上（否则 focus 报 not in tree）。</summary>
    private static void GrabFocusSafe(Button button)
    {
        if (button == null)
        {
            return;
        }
        Callable.From(delegate
        {
            if (IsInstanceValid(button) && button.IsInsideTree())
            {
                button.GrabFocus();
            }
        }).CallDeferred();
    }

    private int GetOfferIndex(ShopOffer offer)
    {
        for (int i = 0; i < _offers.Count; i++)
        {
            if (_offers[i] == offer)
            {
                return i;
            }
        }
        return 0;
    }

    // ============================ 离开 ============================

    private void OnDepartPressed()
    {
        TryClose();
    }

    /// <summary>装备：打开局内装备浮层（BattleScene 挂在最上层；商店保持打开、战斗暂停；关闭装备后 BattleScene 刷新英雄装备）。</summary>
    private void OnEquipPressed()
    {
        AudioManager.PlayUISFX("ui_open");
        TinyLog.Info("Shop", "打开局内装备浮层（关闭后刷新在场英雄装备）");
        _battle.OpenEquipmentOverlay();
    }

    /// <summary>局内出售装备等外部加余烬后，让商店界面的余烬数 / 按钮可买状态立刻刷新。</summary>
    public void OnEmbersChanged()
    {
        UpdateUi();
    }

    /// <summary>调试用（--autoplay 自动跑流程）：依次买下当前买得起的货品，不关店。</summary>
    public void DebugAutoBuy()
    {
        for (int i = 0; i < _offers.Count; i++)
        {
            ShopOffer offer = _offers[i];
            if (!offer.Purchased && _battle.Embers >= offer.Def.Price)
            {
                OnBuy(offer);
            }
        }
    }

    /// <summary>离开商店（按钮或 Esc 都走这里；只关一次）。</summary>
    public void TryClose()
    {
        if (_closed)
        {
            return;
        }
        _closed = true;
        AudioManager.PlayUISFX("ui_close");
        _battle.CloseShop();
    }
}
