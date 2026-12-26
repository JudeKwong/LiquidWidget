using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 首次启动引导：分别询问是否开启 Dock、顶部菜单栏与桌面小组件。
/// 只有点击「开始使用」才会按勾选应用；直接关闭或按 Esc 则不启用任何功能。
/// </summary>
public sealed class OnboardingWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Action _completed;
    private readonly GlassChrome _chrome;
    private bool _dock = true;
    private bool _menuBar = true;
    private bool _widgets = true;
    private bool _applied;

    public OnboardingWindow(AppSettings settings, SettingsStore store, Action completed)
    {
        _settings = settings;
        _store = store;
        _completed = completed;

        Title = "欢迎使用 Liquid Widget";
        Width = Math.Clamp(SystemParameters.WorkArea.Width - 48, 660, 720);
        Height = Math.Clamp(SystemParameters.WorkArea.Height - 48, 580, 620);
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = true;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;

        _chrome = new GlassChrome(this, settings, 24, new Thickness(28, 22, 28, 24), settingsSurface: true);
        Content = _chrome.Root;
        WinUi.Install(this, Palette);
        _chrome.Content.Children.Add(BuildRoot());

        Loaded += (_, _) => _chrome.Activate(settings);
        Closed += (_, _) => _chrome.Deactivate();
    }

    private InkPalette Palette => _chrome.Ink;

    private UIElement BuildRoot()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titles = new StackPanel();
        titles.Children.Add(Ui.Label("欢迎使用 Liquid Widget", 25, Palette.Primary, FontWeights.SemiBold));
        var subtitle = Ui.Label("选择要开启的功能，之后可以在「设置」里随时修改。", 12.5, Palette.Secondary);
        subtitle.TextWrapping = TextWrapping.Wrap;
        subtitle.Margin = new Thickness(0, 6, 0, 0);
        titles.Children.Add(subtitle);
        Grid.SetColumn(titles, 0);
        header.Children.Add(titles);

        var close = WinUi.Button("✕", Close, Palette);
        close.Padding = new Thickness(10, 5, 10, 5);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Top;
        close.IsCancel = true;
        close.ToolTip = "暂不启用任何功能（之后可在设置里开启）";
        AutomationProperties.SetName(close, "稍后设置");
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        Grid.SetRow(header, 0);
        root.Children.Add(header);

        var options = new StackPanel { Margin = new Thickness(0, 18, 0, 12) };
        options.Children.Add(BuildOption("底部程序坞", "固定应用、启动台、运行中程序与窗口预览。",
            IconKind.Dock, value => _dock = value));
        options.Children.Add(BuildOption("顶部菜单栏", "应用菜单、CPU / 内存、天气、音量、输入法与状态面板。",
            IconKind.MenuBar, value => _menuBar = value));
        options.Children.Add(BuildOption("桌面小组件", "默认开启时钟、系统监控、天气、便签、日历；其余可在设置中启用。",
            IconKind.Gauge, value => _widgets = value));
        Grid.SetRow(options, 1);
        root.Children.Add(options);

        var footer = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var hint = WinUi.Hint("这些功能之后都可在「设置」中单独开关。", Palette);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(0, 0, 16, 0);
        Grid.SetColumn(hint, 0);
        footer.Children.Add(hint);
        var confirm = WinUi.Button("开始使用", ConfirmAndClose, Palette, primary: true);
        confirm.Padding = new Thickness(22, 9, 22, 9);
        confirm.IsDefault = true;
        confirm.HorizontalAlignment = HorizontalAlignment.Right;
        AutomationProperties.SetName(confirm, "开始使用");
        Grid.SetColumn(confirm, 1);
        footer.Children.Add(confirm);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        return root;
    }

    private Border BuildOption(string title, string description, IconKind iconKind, Action<bool> changed)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconHost = new Border
        {
            Width = 38,
            Height = 38,
            CornerRadius = new CornerRadius(11),
            Background = Palette.AccentSoft,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new IconView
            {
                Kind = iconKind,
                Width = 21,
                Height = 21,
                Stroke = Palette.Accent,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(iconHost, 0);
        grid.Children.Add(iconHost);

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 10, 0) };
        texts.Children.Add(Ui.Label(title, 15, Palette.Primary, FontWeights.SemiBold));
        var desc = Ui.Label(description, 11.5, Palette.Secondary);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.Margin = new Thickness(0, 3, 0, 0);
        texts.Children.Add(desc);
        Grid.SetColumn(texts, 1);
        grid.Children.Add(texts);

        var check = WinUi.Check(string.Empty, true, changed, Palette);
        check.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(check, title + "开关");
        Grid.SetColumn(check, 2);
        grid.Children.Add(check);

        return new Border
        {
            Background = Palette.Card,
            BorderBrush = Palette.FieldBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 10),
            Child = grid,
        };
    }

    private void ConfirmAndClose()
    {
        Apply(skip: false);
        Close();
    }

    internal void ConfirmForTest() => ConfirmAndClose();

    /// <summary>关闭窗口（含 Alt+F4 / Esc）时没有点「开始使用」，按不启用任何功能处理。</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_applied) Apply(skip: true);
        base.OnClosing(e);
    }

    private void Apply(bool skip)
    {
        if (_applied) return;
        _applied = true;
        var dock = !skip && _dock;
        var menuBar = !skip && _menuBar;
        var widgets = !skip && _widgets;
        _settings.FirstRun = false;
        _settings.DockEnabled = dock;
        _settings.MenuBarEnabled = menuBar;
        foreach (var id in WidgetInfo.Order)
            _settings.State(id).Enabled = widgets && Array.IndexOf(AppSettings.DefaultEnabled, id) >= 0;
        _store.SaveNow();
        _completed();
    }
}
