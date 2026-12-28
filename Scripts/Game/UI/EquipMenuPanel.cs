// 文件：EquipMenuPanel.cs
// 描述：主菜单「装备」入口的 BasePanel 包装：只负责挂一个全屏 EquipmentView（仓库 + 每位已解锁英雄三槽），
//       关闭时关掉本面板并把焦点还给主菜单「装备」按钮。界面本体与局内浮层共用 EquipmentView（见 EquipmentView.cs）。

using Godot;
using TinyFramework;

public class EquipMenuPanel : BasePanel
{
    private const float W = 960f;
    private const float H = 540f;

    private Control _root;
    private EquipmentView _view;

    public override void OnBind(Control control)
    {
        base.OnBind(control);
        _root = control;
        _root.Position = Vector2.Zero;
        _root.Size = new Vector2(W, H);

        _view = new EquipmentView();
        _root.AddChild(_view);
        _view.Setup(SaveManager.Load<ProgressData>(), false, "", OnViewClosed);
    }

    private void OnViewClosed()
    {
        ClosePanel<EquipMenuPanel>();
        if (MainMenuPanel.Instance != null)
        {
            MainMenuPanel.Instance.FocusEquip();
        }
    }
}
