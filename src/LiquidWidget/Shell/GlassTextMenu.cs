using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 文本框的右键菜单也走玻璃菜单：撤销/重做/剪切/复制/粘贴/删除/全选。
/// 用类事件处理器一次接管全应用的 TextBox，避免每个输入框各写一遍。
/// </summary>
public static class GlassTextMenu
{
    private static bool _installed;

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        EventManager.RegisterClassHandler(
            typeof(TextBox),
            FrameworkElement.ContextMenuOpeningEvent,
            new ContextMenuEventHandler(OnOpening),
            handledEventsToo: true);
    }

    private static void OnOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not TextBox box) return;
        e.Handled = true;

        var items = new List<GlassMenuItem>
        {
            GlassMenuItem.Item("撤销", () => box.Undo(), box.CanUndo),
            GlassMenuItem.Item("重做", () => box.Redo(), box.CanRedo),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("剪切", box.Cut, box.SelectionLength > 0),
            GlassMenuItem.Item("复制", box.Copy, box.SelectionLength > 0),
            GlassMenuItem.Item("粘贴", box.Paste, CanPaste()),
            GlassMenuItem.Item("删除", () => box.SelectedText = "", box.SelectionLength > 0),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("全选", box.SelectAll, box.Text.Length > 0),
        };

        GlassMenuWindow.Show(items, Native.CursorPosition());
    }

    private static bool CanPaste()
    {
        try
        {
            return Clipboard.ContainsText() || Clipboard.ContainsImage() || Clipboard.ContainsFileDropList();
        }
        catch
        {
            return false;
        }
    }
}
