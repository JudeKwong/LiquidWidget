using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows;
using LiquidWidget.Core;
using Forms = System.Windows.Forms;

namespace LiquidWidget.Shell;

/// <summary>
/// 托盘入口。右键菜单不再用系统原生 ContextMenuStrip，而是弹自己的圆角玻璃菜单——
/// NotifyIcon 只负责图标与双击，菜单是应用内的窗口，因此能真折射、能圆角。
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _notify;
    private readonly WidgetManager _manager;

    public static TrayIcon? Current { get; private set; }

    public TrayIcon(WidgetManager manager)
    {
        Current = this;
        _manager = manager;
        _notify = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Liquid Widget · 桌面小组件",
            Visible = true,
        };
        _notify.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Right) ShowMenu(manager);
        };
        _notify.DoubleClick += (_, _) => manager.ShowControlCenter();
    }

    /// <summary>自检用：直接弹出托盘菜单，验证菜单项与玻璃外观。</summary>
    internal void OpenMenuForTest() => ShowMenu(_manager);

    private static void ShowMenu(WidgetManager manager)
    {
        var items = new List<GlassMenuItem>
        {
            GlassMenuItem.Item("打开控制中心", manager.ShowControlCenter),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("显示全部小组件", manager.ShowAll),
            GlassMenuItem.Item("隐藏全部小组件", manager.HideAll),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("退出 Liquid Widget", App.RequestExit),
        };
        GlassMenuWindow.Show(items, Native.CursorPosition());
    }

    /// <summary>托盘气泡提示（番茄钟结束、快捷启动失败等场景）。</summary>
    public void Notify(string title, string text)
    {
        try
        {
            _notify.BalloonTipTitle = title;
            _notify.BalloonTipText = text;
            _notify.BalloonTipIcon = Forms.ToolTipIcon.Info;
            _notify.ShowBalloonTip(4000);
        }
        catch
        {
            // 系统通知被关闭时静默失败。
        }
    }

    private static Icon LoadIcon()
    {
        try
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (resource?.Stream is not null)
                return new Icon(resource.Stream, Forms.SystemInformation.SmallIconSize);
        }
        catch
        {
            // 资源缺失时退回系统图标，托盘仍然可用。
        }
        return SystemIcons.Application;
    }

    public void Dispose()
    {
        Current = null;
        _notify.Visible = false;
        _notify.Dispose();
    }
}
