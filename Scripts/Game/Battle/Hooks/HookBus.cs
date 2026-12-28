// 文件：Hooks/HookBus.cs
// 描述：Hooks 触发器总线（每局一个，归 BattleScene）：注册 / 注销触发器、按事件派发、冷却时间轴、命中判定。
//       派发规则（Emit）：
//         1. 快照遍历：动作执行中可能注册 / 注销触发器（如血契买下就挂上「后招英雄吃诅咒」），快照保证不边遍历边改集合；
//         2. 英雄绑定：BoundHero 非空时要求该英雄存活；且 ctx.Hero 非空时必须是同一位（击杀者 / 命中者 / 出手者）；
//            ctx.Hero 为空的事件（如 MonsterReachedCore）则全体存活英雄各自名下的触发器都会生效（= 旧 ward 的全体遍历）；
//         3. 冷却：Cooldown > 0 时先判 Now < ReadyAt，通过后先写 ReadyAt 再执行（动作可覆盖 ReadyAt，如陨星按天赋/装备改冷却）；
//         4. 概率：Chance < 1 时掷 GD.Randf()，未中跳过；
//         5. 深度保护：嵌套派发（命中 → 击杀 → 嗜血）超过 MaxDepth 直接丢弃，防止触发器互相触发成环；
//         6. OneShot：执行完立即注销。

using System.Collections.Generic;
using Godot;

/// <summary>Hooks 触发器总线。</summary>
public sealed class HookBus
{
    /// <summary>嵌套派发深度上限（防触发器成环）。</summary>
    public const int MaxDepth = 3;

    private readonly BattleScene _battle;
    private readonly List<HookTrigger> _triggers = new List<HookTrigger>();
    private readonly List<HookTrigger> _snapshot = new List<HookTrigger>();
    private double _now;
    private int _depth;

    public HookBus(BattleScene battle)
    {
        _battle = battle;
    }

    /// <summary>本局战斗时间轴（秒）；由 BattleScene._Process 在非暂停时推进。</summary>
    public double Now
    {
        get { return _now; }
    }

    /// <summary>当前已注册触发器数量（调试 / 日志用）。</summary>
    public int Count
    {
        get { return _triggers.Count; }
    }

    /// <summary>推进时间轴（冷却计时用；暂停时不调用 → 冷却冻结）。</summary>
    public void Tick(float dt)
    {
        _now += dt;
    }

    /// <summary>清空全部触发器（重开一局时用）。</summary>
    public void Clear()
    {
        _triggers.Clear();
        _now = 0.0;
        _depth = 0;
    }

    public void Register(HookTrigger trigger)
    {
        if (trigger == null)
        {
            return;
        }
        _triggers.Add(trigger);
    }

    public void RegisterAll(List<HookTrigger> triggers)
    {
        if (triggers == null)
        {
            return;
        }
        for (int i = 0; i < triggers.Count; i++)
        {
            Register(triggers[i]);
        }
    }

    /// <summary>注销一条触发器。</summary>
    public void Unregister(HookTrigger trigger)
    {
        if (trigger == null)
        {
            return;
        }
        trigger.Removed = true;
        _triggers.Remove(trigger);
    }

    /// <summary>清掉某英雄名下某一类触发器（装备刷新时重挂传说特效：idPrefix = "legend:"）。</summary>
    public void UnregisterHeroSource(HeroUnit hero, string idPrefix)
    {
        if (hero == null)
        {
            return;
        }
        for (int i = _triggers.Count - 1; i >= 0; i--)
        {
            HookTrigger t = _triggers[i];
            if (t.BoundHero == hero && t.Id.StartsWith(idPrefix))
            {
                t.Removed = true;
                _triggers.RemoveAt(i);
            }
        }
    }

    /// <summary>某事件对某英雄是否有「已就绪」的触发器（不掷概率、不执行；陨星就绪判断用）。</summary>
    public bool HasReady(HookEvent evt, HeroUnit hero)
    {
        for (int i = 0; i < _triggers.Count; i++)
        {
            HookTrigger t = _triggers[i];
            if (t.Removed || t.Event != evt)
            {
                continue;
            }
            if (t.BoundHero != null && t.BoundHero != hero)
            {
                continue;
            }
            if (t.Chance <= 0f)
            {
                continue;
            }
            if (t.Cooldown > 0f && _now < t.ReadyAt)
            {
                continue;
            }
            return true;
        }
        return false;
    }

    /// <summary>派发「可被接管」的事件（BeforeHeroAttack）：返回是否被触发器接管（ctx.Handled）。</summary>
    public bool EmitOverride(HookEvent evt, HeroUnit hero, Monster target)
    {
        HookContext ctx = new HookContext();
        ctx.Hero = hero;
        ctx.Target = target;
        Emit(evt, ctx);
        return ctx.Handled;
    }

    /// <summary>派发事件：快照遍历全部触发器，逐个做匹配 / 冷却 / 概率判定并执行动作。</summary>
    public void Emit(HookEvent evt, HookContext ctx)
    {
        if (ctx == null || _depth > MaxDepth)
        {
            return;
        }
        ctx.Event = evt;
        _snapshot.Clear();
        for (int i = 0; i < _triggers.Count; i++)
        {
            _snapshot.Add(_triggers[i]);
        }
        for (int i = 0; i < _snapshot.Count; i++)
        {
            HookTrigger t = _snapshot[i];
            if (t.Removed || t.Event != evt)
            {
                continue;
            }
            if (!Matches(t, ctx))
            {
                continue;
            }
            if (t.Cooldown > 0f && _now < t.ReadyAt)
            {
                continue;
            }
            if (t.Chance < 1f && GD.Randf() >= t.Chance)
            {
                continue;
            }
            if (t.Cooldown > 0f)
            {
                t.ReadyAt = _now + t.Cooldown;
            }
            _depth++;
            _battle.ExecuteHookAction(t, ctx);
            _depth--;
            if (t.OneShot)
            {
                t.Removed = true;
                _triggers.Remove(t);
            }
        }
    }

    /// <summary>英雄绑定匹配：绑定英雄须存活；ctx.Hero 非空时必须是同一位。</summary>
    private static bool Matches(HookTrigger t, HookContext ctx)
    {
        if (t.BoundHero == null)
        {
            return true;
        }
        if (!GodotObject.IsInstanceValid(t.BoundHero) || !t.BoundHero.IsAlive)
        {
            return false;
        }
        if (ctx.Hero != null && ctx.Hero != t.BoundHero)
        {
            return false;
        }
        return true;
    }
}
