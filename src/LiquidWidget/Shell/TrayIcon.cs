using System;
using System.Drawing;
using System.Windows;
using Forms = System.Windows.Forms;

namespace LiquidWidget.Shell;

/// <summary>托盘入口。菜单用系统原生样式（系统托盘菜单不属于应用界面元素，无法玻璃化）。</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _notify;

    public static TrayIcon? Current { get; private set; }

    public TrayIcon(WidgetManager manager)
    {
        Current = this;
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
