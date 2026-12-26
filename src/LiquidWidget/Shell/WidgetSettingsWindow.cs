using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Widgets;

namespace LiquidWidget.Shell;

/// <summary>
/// 单张卡片自己的设置窗口。卡片的专属项由卡片实现，通用项（尺寸、贴边、位置、快捷键说明）
/// 在这里统一补齐；控制中心不再放任何单卡设置。
/// </summary>
public sealed class WidgetSettingsWindow : Window
{
    private readonly WidgetWindow _owner;
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly GlassChrome _chrome;

    public WidgetSettingsWindow(WidgetWindow owner, AppSettings settings, SettingsStore store)
    {
        _owner = owner;
        _settings = settings;
        _store = store;

        Width = 442;
        Height = 560;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = WidgetInfo.Name(owner.Id) + " 设置";
        Topmost = settings.Topmost;

        _chrome = new GlassChrome(this, settings, 28, new Thickness(24, 18, 24, 18));
        _chrome.Glass.IdleIntervalMs = 800;
        Content = _chrome.Root;
        WinUi.Install(this, Palette);

        var ui = new SettingsUi(_chrome.Ink, Persist);
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = BuildHeader();
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Margin = new Thickness(0, 10, 0, 0),
            Content = BuildBody(ui),
        };
        var footer = BuildFooter();

        Grid.SetRow(header, 0);
        Grid.SetRow(scroller, 2);
        Grid.SetRow(footer, 3);
        root.Children.Add(header);
        root.Children.Add(scroller);
        root.Children.Add(footer);
        _chrome.Content.Children.Add(root);

        Loaded += (_, _) => _chrome.Activate(_settings);
        Closed += (_, _) => _chrome.Deactivate();
        if (settings.Topmost) Topmost = true;
    }

    private InkPalette Palette => _chrome.Ink;

    /// <summary>主窗口切换深浅主题时，同步刷新已经打开的单卡设置窗口。</summary>
    public void ApplyAppearance() => _chrome.Apply(_settings);

    private UIElement BuildHeader()
    {
        var grid = new Grid { Height = 38, Background = Brushes.Transparent };
        grid.MouseLeftButtonDown += (_, e) =>
        {
            try { DragMove(); } catch { }
            e.Handled = true;
        };

        var icon = new IconView
        {
            Kind = WidgetInfo.Icon(_owner.Id),
            Width = 20,
            Height = 20,
            Stroke = Palette.Secondary,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = Ui.Label(WidgetInfo.Name(_owner.Id) + " · 设置", 14, Palette.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(10, 0, 0, 0);
        title.VerticalAlignment = VerticalAlignment.Center;

        var close = WinUi.Button("✕", () => Close(), Palette);
        close.Padding = new Thickness(10, 5, 10, 5);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(close, "关闭设置");

        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(icon, 0);
        Grid.SetColumn(title, 1);
        Grid.SetColumn(close, 2);
        grid.Children.Add(icon);
        grid.Children.Add(title);
        grid.Children.Add(close);
        return grid;
    }

    private UIElement BuildBody(SettingsUi ui)
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 2, 4) };

        var sizeState = _settings.State(_owner.Id);
        var sizeIndex = (int)sizeState.Size;
        page.Children.Add(WinUi.Label("卡片尺寸", Palette));
        var sizeRow = WinUi.Combo(new[] { "小", "标准", "大" }, sizeIndex, index =>
        {
            sizeState.Size = (WidgetSize)Math.Clamp(index, 0, 2);
            Persist();
        }, Palette, 180);
        sizeRow.Margin = new Thickness(0, 0, 0, 12);
        System.Windows.Automation.AutomationProperties.SetName(sizeRow, "卡片尺寸");
        page.Children.Add(sizeRow);

        page.Children.Add(ui.Toggle("贴边半隐",
            "卡片贴住屏幕边缘后自动只露出 16px，鼠标移上去再滑出。",
            sizeState.EdgePeek ?? _settings.EdgePeekEnabled,
            value =>
            {
                sizeState.EdgePeek = value;
                _owner.ApplySettings();
            }));

        page.Children.Add(ui.Toggle("只在这一块屏幕显示",
            "勾选后只出现在卡片当前所在的显示器；换屏拖过去会自动记住新显示器。",
            sizeState.MonitorOnly,
            value =>
            {
                sizeState.MonitorOnly = value;
                if (value)
                {
                    var monitor = Core.Native.MonitorOf(new Point(_owner.Left + _owner.Width / 2, _owner.Top + _owner.Height / 2));
                    if (!string.IsNullOrEmpty(monitor.Device)) sizeState.Monitor = monitor.Device;
                }
                _owner.ApplySettings();
            }));

        page.Children.Add(ui.Toggle("贴边成侧栏",
            "拖到屏幕左/右边缘松手后拉成全高（工作区高度），重新拖起来恢复原高度。",
            sizeState.EdgeDock,
            value =>
            {
                sizeState.EdgeDock = value;
                _owner.ApplySettings();
            }));

        page.Children.Add(ui.Text("卡片分组",
            sizeState.Group,
            value =>
            {
                sizeState.Group = value.Trim();
                _owner.ApplySettings();
            },
            "同组卡片只显示一张，卡片顶部会出现切换标签"));

        var heightRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        var resetHeight = WinUi.Button("恢复默认高度", () =>
        {
            sizeState.CustomHeight = null;
            Persist();
        }, Palette);
        heightRow.Children.Add(resetHeight);
        if (sizeState.CustomHeight is { } height)
        {
            var current = WinUi.Hint($"当前 {height:0} dpi", Palette);
            current.VerticalAlignment = VerticalAlignment.Center;
            current.Margin = new Thickness(8, 0, 0, 0);
            heightRow.Children.Add(current);
        }
        page.Children.Add(heightRow);

        var custom = new StackPanel();
        page.Children.Add(custom);
        _owner.BuildSettingsPage(custom, ui);
        if (custom.Children.Count == 0)
        {
            page.Children.Add(WinUi.Hint("这张卡片没有专属选项，通用项在上方。", Palette));
        }

        var info = WinUi.Hint("拖动卡片空白处移动，按住 Alt 可临时关闭吸附；双击卡片折叠。", Palette);
        info.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(info);
        return page;
    }

    private UIElement BuildFooter()
    {
        var grid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        var reset = WinUi.Button("重置位置", () =>
        {
            _owner.ResetPlacement(_owner.DefaultPosition);
            Close();
        }, Palette);
        var hide = WinUi.Button("隐藏这张卡片", () =>
        {
            _owner.RequestHide();
            Close();
        }, Palette);
        hide.Margin = new Thickness(8, 0, 0, 0);

        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(reset);
        left.Children.Add(hide);
        grid.Children.Add(left);
        return grid;
    }

    private void Persist()
    {
        _store.SaveSoon();
        _owner.OnCardSettingsChanged();
        _owner.NotifyGroupsChanged();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
        {
            Close();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }
}
