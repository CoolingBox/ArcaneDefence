// 文件：MonsterHpBar.cs
// 描述：怪物头顶血条的独立绘制层：作为 Monster 的最后一个子节点（在 AnimatedSprite2D 之后 AddChild），
//       保证血条与血量数字始终画在怪物贴图之上——若画在 Monster 自己的 _Draw 里，会被子节点贴图盖住
//       （典型问题：绿史莱姆的 jump 动画向上跳到峰值时越过固定血条高度，血条整段消失）。
//       具体绘制内容由 Monster 传入的 DrawHpBar 委托负责。

using System;
using Godot;

public partial class MonsterHpBar : Node2D
{
    /// <summary>绘制委托：由 Monster.DrawHpBar 赋值，入参是本节点（CanvasItem）。</summary>
    public Action<CanvasItem> DrawAction;

    public override void _Draw()
    {
        if (DrawAction != null)
        {
            DrawAction(this);
        }
    }
}
