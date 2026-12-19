using System;
using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace LiquidWidget.Shell;

/// <summary>托盘入口。菜单用系统原生样式（系统托盘菜单不属于应用界面元素，无法玻璃化）。</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _notify;

    public TrayIcon(WidgetManager manager)
    {
        var menu = new Forms.ContextMenuStrip { ShowImageMargin = false };

        var open = new Forms.ToolStripMenuItem("打开控制中心");
        open.Font = new Font(open.Font, System.Drawing.FontStyle.Bold);
        open.Click += (_, _) => manager.ShowControlCenter();

        var showAll = new Forms.ToolStripMenuItem("显示全部小组件");
        showAll.Click += (_, _) => manager.ShowAll();

        var hideAll = new Forms.ToolStripMenuItem("隐藏全部小组件");
        hideAll.Click += (_, _) => manager.HideAll();

        var exit = new Forms.ToolStripMenuItem("退出 Liquid Widget");
        exit.Click += (_, _) => App.RequestExit();

        menu.Items.Add(open);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(showAll);
        menu.Items.Add(hideAll);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exit);

        _notify = new Forms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "Liquid Widget · 桌面小组件",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _notify.DoubleClick += (_, _) => manager.ShowControlCenter();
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
        _notify.Visible = false;
        _notify.Dispose();
    }
}
