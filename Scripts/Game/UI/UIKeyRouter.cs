// 文件：UIKeyRouter.cs
// 描述：最小的键盘路由节点：挂在全屏面板根 Control 下面，把未处理的按键转给回调。
//       BasePanel 不是 Node，没法直接重写 _UnhandledInput，所以借这个子节点接键；
//       鼠标交互仍由各控件自己的 GuiInput / Pressed 处理。

using System;
using Godot;

public partial class UIKeyRouter : Node
{
    public Action<Key> KeyPressed;

    public override void _UnhandledInput(InputEvent @event)
    {
        InputEventKey key = @event as InputEventKey;
        if (key == null)
        {
            return;
        }
        if (!key.Pressed || key.Echo)
        {
            return;
        }
        if (KeyPressed != null)
        {
            KeyPressed(key.Keycode);
        }
        GetViewport().SetInputAsHandled();
    }
}
