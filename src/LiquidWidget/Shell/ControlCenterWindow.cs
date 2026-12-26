using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;

namespace LiquidWidget.Shell;

/// <summary>
/// 控制中心：WinIsland 式设置窗口——左侧导航、右侧标题 + 搜索 + 设置页。
/// 这里只放全局设置——单张卡片的选项在卡片上右键「设置…」，用卡片自己的设置窗口。
/// </summary>
public sealed class ControlCenterWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly WidgetManager _manager;
    private readonly GlassChrome _chrome;
    private readonly Grid _pageHost = new();
    private readonly ScrollViewer?[] _pages = new ScrollViewer?[7];
    private readonly TextBlock _status = new();
    private readonly List<(WidgetId Id, GlassToggle Toggle)> _widgetToggles = new();
    private readonly List<GlassCardButton> _presetCards = new();
    private readonly List<(string Tint, GlassButton Button)> _tintButtons = new();
    private readonly List<(string Name, GlassButton Apply)> _layoutButtons = new();
    private readonly List<(int Index, Border Pill, TextBlock Text, IconView Icon)> _navItems = new();
    private readonly TextBlock _pageTitle = new();
    private readonly TextBlock _pageSubtitle = new();
    private TextBox? _searchBox;
    private TextBlock? _searchHint;
    private Border? _searchPanel;
    private int _currentPage;
    private readonly UpdateService _updateService = new();
    private GlassButton? _updateButton;
    private TextBlock? _updateStatus;
    private TextBox? _updateLog;
    private SettingsUi? _ui;
    private UpdateInfo? _latest;
    private bool _syncing;

    public ControlCenterWindow(AppSettings settings, SettingsStore store, WidgetManager manager)
    {
        _settings = settings;
        _store = store;
        _manager = manager;

        Width = 800;
        Height = 730;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 设置";

        _chrome = new GlassChrome(this, settings, 28, new Thickness(24, 14, 24, 14));
        _chrome.Glass.IdleIntervalMs = GpuInfo.Active ? 800 : 1600;
        Content = _chrome.Root;

        // WinIsland 式设置窗口：标题栏 / 左侧导航 + 右侧内容 / 页脚导出导入。
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = BuildHeader();
        var body = BuildBody();
        var footer = BuildFooter();
        Grid.SetRow(header, 0);
        Grid.SetRow(body, 1);
        Grid.SetRow(footer, 2);
        root.Children.Add(header);
        root.Children.Add(body);
        root.Children.Add(footer);

        _chrome.Content.Children.Add(root);

        BuildPages();
        ShowPage(0);
        UpdateStatus();
        _manager.Changed += (_, _) => SyncWidgetToggles();

        Loaded += (_, _) =>
        {
            _chrome.Activate(_settings);
            if (!GpuInfo.Active) _chrome.Glass.IdleIntervalMs = Math.Max(1600, _chrome.Glass.IdleIntervalMs * 2);
            UpdateStatus();
        };
        Closing += (_, e) =>
        {
            if (App.Exiting) return;
            e.Cancel = true;
            Hide();
        };

        if (settings.AutoCheckUpdate)
            Dispatcher.BeginInvoke(new Action(async () => await SilentUpdateCheckAsync()));
    }

    private InkPalette Palette => _chrome.Ink;

    private UIElement BuildHeader()
    {
        var header = new Grid { Height = 50, Background = Brushes.Transparent };
        header.MouseLeftButtonDown += (_, e) =>
        {
            try { DragMove(); } catch { }
            e.Handled = true;
        };

        var logo = new IconView
        {
            Kind = IconKind.Logo,
            Width = 19,
            Height = 19,
            Stroke = Palette.Primary,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var logoBox = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(9),
            Background = Palette.AccentSoft,
            VerticalAlignment = VerticalAlignment.Center,
            Child = logo,
        };

        var title = Ui.Label("Liquid Widget", 15.5, Palette.Primary, FontWeights.SemiBold);
        var subtitle = Ui.Label("设置", 11, Palette.Tertiary);
        subtitle.Margin = new Thickness(0, 1, 0, 0);
        var titleStack = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(title);
        titleStack.Children.Add(subtitle);

        var close = new GlassButton
        {
            Icon = IconKind.Close,
            Variant = GlassButtonVariant.Ghost,
            Width = 32,
            Height = 32,
            Pad = 6,
        };
        close.Click += (_, _) => Hide();
        System.Windows.Automation.AutomationProperties.SetName(close, "关闭");
        close.HorizontalAlignment = HorizontalAlignment.Right;
        close.VerticalAlignment = VerticalAlignment.Center;

        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(logoBox, 0);
        Grid.SetColumn(titleStack, 1);
        Grid.SetColumn(close, 2);
        header.Children.Add(logoBox);
        header.Children.Add(titleStack);
        header.Children.Add(close);
        return header;
    }

    private UIElement BuildFooter()
    {
        var footer = new Grid { Height = 36, Margin = new Thickness(0, 8, 0, 0) };
        var line = Ui.Line(Palette.Stroke);
        line.VerticalAlignment = VerticalAlignment.Top;
        _status.FontSize = 10.5;
        _status.VerticalAlignment = VerticalAlignment.Bottom;
        _status.Margin = new Thickness(0, 0, 0, 6);
        footer.Children.Add(line);
        footer.Children.Add(_status);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom };
        var export = new GlassButton { Text = "导出配置", Height = 30, Pad = 12, TextSize = 11, Variant = GlassButtonVariant.Ghost };
        export.Click += (_, _) => ExportSettings();
        var import = new GlassButton { Text = "导入配置", Height = 30, Pad = 12, TextSize = 11, Variant = GlassButtonVariant.Ghost, Margin = new Thickness(8, 0, 0, 0) };
        import.Click += (_, _) => ImportSettings();
        buttons.Children.Add(export);
        buttons.Children.Add(import);
        footer.Children.Add(buttons);
        return footer;
    }

    /// <summary>WinIsland 式主体：左侧导航 204px + 右侧标题 / 搜索 / 页面。</summary>
    private UIElement BuildBody()
    {
        var body = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(204) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var sidebar = BuildSidebar();
        Grid.SetColumn(sidebar, 0);
        body.Children.Add(sidebar);

        var content = new Grid { Margin = new Thickness(20, 2, 0, 0) };
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var pageHeader = BuildPageHeader();
        Grid.SetRow(pageHeader, 0);
        Grid.SetRow(_pageHost, 1);
        content.Children.Add(pageHeader);
        content.Children.Add(_pageHost);

        _searchPanel = new Border
        {
            Width = 300,
            MaxHeight = 330,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(6),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x16, 0x1B, 0x26)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 52, 0, 0),
            Visibility = Visibility.Collapsed,
            Child = new StackPanel(),
        };
        System.Windows.Controls.Panel.SetZIndex(_searchPanel, 20);
        Grid.SetRow(_searchPanel, 0);
        Grid.SetRowSpan(_searchPanel, 2);
        content.Children.Add(_searchPanel);

        Grid.SetColumn(content, 1);
        body.Children.Add(content);
        return body;
    }

    private UIElement BuildSidebar()
    {
        var host = new Grid();
        host.Children.Add(new GlassSurface { CornerRadius = 16 });

        var panel = new StackPanel { Margin = new Thickness(8, 10, 8, 10) };
        for (int i = 0; i < PageTitles.Length; i++)
            panel.Children.Add(BuildNavItem(i, PageTitles[i], NavIcon(i)));

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = panel,
            Margin = new Thickness(0, 0, 0, 24),
        };
        host.Children.Add(scroller);

        var version = Ui.Label("v" + Program.VersionText, 9.5, Palette.Tertiary);
        version.HorizontalAlignment = HorizontalAlignment.Center;
        version.VerticalAlignment = VerticalAlignment.Bottom;
        version.Margin = new Thickness(0, 0, 0, 8);
        host.Children.Add(version);
        return host;
    }

    private static IconKind NavIcon(int page) => page switch
    {
        0 => IconKind.Launch,
        1 => IconKind.Sliders,
        2 => IconKind.Sun,
        3 => IconKind.Settings,
        4 => IconKind.Gauge,
        5 => IconKind.Dock,
        _ => IconKind.MenuBar,
    };

    private FrameworkElement BuildNavItem(int index, string text, IconKind icon)
    {
        var inner = new Grid();
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconView = new IconView { Kind = icon, Width = 15, Height = 15, Stroke = Palette.Secondary, VerticalAlignment = VerticalAlignment.Center };
        var label = Ui.Label(text, 12.5, Palette.Secondary);
        label.Margin = new Thickness(6, 0, 0, 0);
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(iconView, 0);
        Grid.SetColumn(label, 1);
        inner.Children.Add(iconView);
        inner.Children.Add(label);

        var pill = new Border
        {
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(1),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = inner,
        };
        System.Windows.Automation.AutomationProperties.SetName(pill, "设置页 " + text);
        pill.MouseLeftButtonUp += (_, e) =>
        {
            ShowPage(index);
            e.Handled = true;
        };
        _navItems.Add((index, pill, label, iconView));
        return pill;
    }

    private UIElement BuildPageHeader()
    {
        var header = new Grid { Margin = new Thickness(0, 0, 0, 8), Background = Brushes.Transparent };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _pageTitle.FontSize = 20.5;
        _pageTitle.FontWeight = FontWeights.SemiBold;
        _pageTitle.Foreground = Palette.Primary;
        _pageTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        _pageSubtitle.FontSize = 11;
        _pageSubtitle.Foreground = Palette.Tertiary;
        _pageSubtitle.TextWrapping = TextWrapping.Wrap;
        _pageSubtitle.Margin = new Thickness(0, 3, 0, 0);
        _pageSubtitle.MaxWidth = 420;

        var stack = new StackPanel();
        stack.Children.Add(_pageTitle);
        stack.Children.Add(_pageSubtitle);
        Grid.SetColumn(stack, 0);
        header.Children.Add(stack);

        var searchHost = new Grid { Width = 230, Height = 34, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 2, 0, 0) };
        searchHost.Children.Add(new GlassSurface { CornerRadius = 10 });

        _searchBox = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(11, 0, 8, 0),
            FontSize = 11.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(_searchBox, "搜索设置");
        _searchBox.TextChanged += (_, _) => OnSearchChanged();
        _searchBox.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            _searchBox.Text = "";
            e.Handled = true;
        };
        searchHost.Children.Add(_searchBox);

        _searchHint = Ui.Label("搜索设置…", 11.5, Palette.Tertiary);
        _searchHint.Margin = new Thickness(12, 0, 0, 0);
        _searchHint.VerticalAlignment = VerticalAlignment.Center;
        _searchHint.IsHitTestVisible = false;
        searchHost.Children.Add(_searchHint);

        Grid.SetColumn(searchHost, 1);
        header.Children.Add(searchHost);
        return header;
    }

    private static readonly string[] PageTitles = { "小组件", "布局", "外观", "通用", "维护", "Dock", "菜单栏" };

    private static readonly string[] PageSubtitles =
    {
        "只控制显示与否；单张卡片的专属选项请右键卡片 →「设置…」",
        "布局方案、网格吸附与参考线、自动切换规则",
        "三套搭配、材质滑杆、预设与玻璃效果",
        "行为类开关，改动即时生效并写入本地配置",
        "渲染后端、运行状态、更新、诊断与配置",
        "底部程序坞，默认关闭；开启后在屏幕底部显示一条 Dock",
        "顶部菜单栏，默认关闭、全透明；开启后显示菜单与状态面板",
    };

    private static readonly (string Title, int Page, string Keys)[] SearchIndex =
    {
        ("显示 / 隐藏小组件", 0, "小组件 卡片 开关 全部显示 全部隐藏"),
        ("布局方案（保存 / 应用）", 1, "布局 方案 保存 应用"),
        ("自动切换规则", 1, "规则 前台程序 时间段 电源 自动切换"),
        ("网格吸附", 1, "网格 吸附 对齐"),
        ("对齐参考线", 1, "参考线 对齐 拖动"),
        ("拖动吸附", 1, "吸附 拖动"),
        ("贴边半隐", 1, "贴边 半隐 边缘"),
        ("重置卡片位置", 1, "重置 位置 卡片"),
        ("视觉搭配", 2, "外观 搭配 预设 自然融合 微光 通透"),
        ("模糊 / 折射 / 边沿", 2, "模糊 折射 边沿 滑杆"),
        ("高光 / 色散", 2, "高光 色散 滑杆"),
        ("圆角 / 内侧投影", 2, "圆角 投影 阴影"),
        ("磨砂噪点 / 边角暗角 / 顶部渐变", 2, "噪点 暗角 渐变 磨砂"),
        ("染色 / 壁纸取色 / 强调色", 2, "染色 壁纸 取色 强调色 主题色"),
        ("夜间收敛高光 / 界面动画", 2, "夜间 动画 动效"),
        ("动态壁纸自适应", 2, "动态壁纸 自适应 降帧"),
        ("官方预设 / 我的材质预设", 2, "预设 材质 导出 导入"),
        ("始终置顶", 3, "置顶 最前"),
        ("开机自启", 3, "开机 自启 启动"),
        ("全局快捷键", 3, "快捷键 显示 隐藏"),
        ("每张卡片独立快捷键", 3, "快捷键 卡片 独立"),
        ("排除出屏幕捕获", 3, "排除 捕获 截图 录屏"),
        ("全屏自动隐藏", 3, "全屏 隐藏 游戏"),
        ("点击穿透", 3, "穿透 鼠标 点击"),
        ("玻璃通知", 3, "通知 提示 玻璃"),
        ("硬件加速", 4, "硬件加速 GPU 渲染 软件渲染"),
        ("遮挡时暂停抓屏", 4, "遮挡 暂停 抓屏 性能"),
        ("智能帧率", 4, "智能 帧率 远程 电池 会议"),
        ("抓屏失败自动重试", 4, "重试 抓屏 失败"),
        ("运行状态 / 导出诊断包", 4, "运行状态 诊断包 日志 内存 性能"),
        ("检查更新", 4, "更新 版本 GitHub"),
        ("Dock 开关与外观", 5, "Dock 程序坞 自动隐藏 任务栏 图标"),
        ("菜单栏开关与外观", 6, "菜单栏 顶部 透明 高度 不透明度"),
    };

    /// <summary>设置搜索：匹配标题或关键字，列出前 8 条，点一条跳到对应页。</summary>
    private void OnSearchChanged()
    {
        if (_searchBox is null || _searchHint is null || _searchPanel is null) return;
        string query = _searchBox.Text?.Trim() ?? "";
        _searchHint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var host = _searchPanel.Child as StackPanel;
        if (host is null) return;
        host.Children.Clear();
        if (query.Length == 0)
        {
            _searchPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var matches = new List<(string Title, int Page, string Keys)>();
        foreach (var entry in SearchIndex)
        {
            if (entry.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                entry.Keys.Contains(query, StringComparison.OrdinalIgnoreCase))
                matches.Add(entry);
            if (matches.Count >= 8) break;
        }

        if (matches.Count == 0)
        {
            var none = Ui.Label("没有匹配的设置", 11, Palette.Tertiary);
            none.Margin = new Thickness(10, 8, 10, 8);
            host.Children.Add(none);
        }
        else
        {
            foreach (var match in matches)
            {
                var item = match;
                var row = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 7, 10, 7),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand,
                };
                var text = new StackPanel();
                text.Children.Add(Ui.Label(item.Title, 12, Palette.Primary));
                var sub = Ui.Label(PageTitles[item.Page], 9.5, Palette.Tertiary);
                sub.Margin = new Thickness(0, 1, 0, 0);
                text.Children.Add(sub);
                row.Child = text;
                row.MouseEnter += (_, _) => row.Background = Palette.AccentSoft;
                row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
                row.MouseLeftButtonUp += (_, e) =>
                {
                    _searchBox.Text = "";
                    _searchPanel.Visibility = Visibility.Collapsed;
                    ShowPage(item.Page);
                    e.Handled = true;
                };
                host.Children.Add(row);
            }
        }
        _searchPanel.Visibility = Visibility.Visible;
    }

    private void BuildPages()
    {
        _widgetToggles.Clear();
        _presetCards.Clear();
        _tintButtons.Clear();
        _layoutButtons.Clear();
        _pageHost.Children.Clear();
        _ui = new SettingsUi(Palette, Commit);

        var widgets = BuildWidgetsPage();
        var layout = BuildLayoutPage();
        var look = BuildLookPage();
        var general = BuildGeneralPage();
        var maintenance = BuildMaintenancePage();
        var dock = BuildDockPage();
        var menuBar = BuildMenuBarPage();

        for (int i = 0; i < 7; i++)
        {
            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = i switch { 0 => widgets, 1 => layout, 2 => look, 3 => general, 4 => maintenance, 5 => dock, _ => menuBar },
            };
            _pages[i] = scroller;
            _pageHost.Children.Add(scroller);
        }
    }

    private void ShowPage(int index)
    {
        index = Math.Clamp(index, 0, _pages.Length - 1);
        _currentPage = index;
        for (int i = 0; i < _pages.Length; i++)
        {
            if (_pages[i] is null) continue;
            _pages[i]!.Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }
        _pageTitle.Text = PageTitles[index];
        _pageSubtitle.Text = PageSubtitles[index];
        foreach (var (itemIndex, pill, text, icon) in _navItems)
        {
            bool selected = itemIndex == index;
            pill.Background = selected ? Palette.AccentSoft : Brushes.Transparent;
            text.Foreground = selected ? Palette.Primary : Palette.Secondary;
            text.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            icon.Stroke = selected ? Palette.Primary : Palette.Secondary;
        }
        if (_searchPanel is not null) _searchPanel.Visibility = Visibility.Collapsed;
        _pages[index]?.ScrollToTop();
    }

    /// <summary>供自检/自动化切换页签。</summary>
    public void SelectTab(int index) => ShowPage(Math.Clamp(index, 0, 6));

    private StackPanel NewPage(string heading, string hint)
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 2, 6) };
        return page;
    }

    private void Commit()
    {
        _store.SaveSoon();
        UpdateStatus();
    }

    private StackPanel BuildDockPage()
    {
        var page = NewPage("Dock", "底部程序坞，默认关闭。开启后会在屏幕底部显示一条 macOS 风格的 Dock。");
        page.Children.Add(_ui!.Toggle("启用 Dock", "默认关闭。打开后创建底部 Dock；关闭即移除。", _settings.DockEnabled, v => _settings.DockEnabled = v));
        page.Children.Add(_ui.Toggle("自动隐藏", "鼠标碰到底边时滑出，移开后收回。", _settings.DockAutoHide, v => _settings.DockAutoHide = v));
        page.Children.Add(_ui.Toggle("保证应用窗口不被 Dock 覆盖", "只为 Dock 胶囊实际占用的高度在底部预留工作区。", _settings.DockReserveSpace, v => _settings.DockReserveSpace = v));
        page.Children.Add(_ui.Toggle("显示运行中的程序", "把未固定的运行中应用也显示在 Dock。", _settings.DockShowRunningApps, v => _settings.DockShowRunningApps = v));
        page.Children.Add(_ui.Toggle("显示最近使用的应用", "最多 3 个未固定的最近应用。", _settings.DockShowRecents, v => _settings.DockShowRecents = v));
        page.Children.Add(_ui.Toggle("显示「应用」入口", "在 Dock 上显示应用库入口。", _settings.DockShowAppsEntry, v => _settings.DockShowAppsEntry = v));
        page.Children.Add(_ui.Toggle("显示下载文件夹入口", "在 Dock 上显示下载文件夹。", _settings.DockShowDownloads, v => _settings.DockShowDownloads = v));
        page.Children.Add(_ui.Toggle("显示回收站入口", "在 Dock 上显示回收站，可右键清空。", _settings.DockShowTrash, v => _settings.DockShowTrash = v));
        page.Children.Add(_ui.Toggle("显示未读徽标", "从窗口标题 (N) 解析未读数并显示在图标上。", _settings.DockBadges, v => _settings.DockBadges = v));
        page.Children.Add(_ui.Toggle("隐藏 Windows 任务栏", "Dock 运行时隐藏任务栏；退出或关闭 Dock 时恢复。", _settings.DockHideTaskbar, v => _settings.DockHideTaskbar = v));

        page.Children.Add(_ui.Section("尺寸与间距"));
        page.Children.Add(_ui.Slider("图标大小", 32, 80, _settings.DockIconSize, v => $"{v:0} DIP", v => _settings.DockIconSize = v));
        page.Children.Add(_ui.Slider("放大倍率", 1.0, 2.2, _settings.DockMagnification, v => $"{v:0.00}×", v => _settings.DockMagnification = v));
        page.Children.Add(_ui.Slider("放大影响范围", 50, 240, _settings.DockMagnificationRange, v => $"{v:0} DIP", v => _settings.DockMagnificationRange = v));
        page.Children.Add(_ui.Slider("图标间距", 0, 24, _settings.DockIconSpacing, v => $"{v:0} DIP", v => _settings.DockIconSpacing = v));
        page.Children.Add(_ui.Slider("底边距", 0, 40, _settings.DockBottomMargin, v => $"{v:0} DIP", v => _settings.DockBottomMargin = v));

        page.Children.Add(_ui.Section("应用库与排序"));
        page.Children.Add(_ui.Buttons(
            ("打开应用库…", () =>
            {
                var w = new WinIslands.UI.DockAppsWindow(
                    new WinIslands.Services.SettingsService(_store), new WinIslands.Services.ThemeService());
                w.Show();
            }),
            ("同步 Windows 任务栏固定顺序", () =>
            {
                var pins = WinIslands.Services.WindowsTaskbarPins.ReadPinnedApps();
                if (pins.Count == 0) return;
                _settings.DockPinnedApps = WinIslands.Services.WindowsTaskbarPins.MergePinnedOrder(
                    _settings.DockPinnedApps, pins, out _, out _);
                _store.SaveSoon();
            })));
        page.Children.Add(_ui.Note("只同步真正固定到 Windows 任务栏的应用（不含仅因正在运行而出现的按钮），无法解析为 exe 的商店应用会跳过。Dock 图标上悬停会显示应用名称气泡。"));
        return page;
    }

    private StackPanel BuildMenuBarPage()
    {
        var page = NewPage("菜单栏", "顶部菜单栏，默认关闭、全透明。开启后显示当前应用的菜单与右侧状态面板。");
        page.Children.Add(_ui!.Toggle("启用菜单栏", "默认关闭。打开后创建顶部 AppBar 菜单栏。", _settings.MenuBarEnabled, v => _settings.MenuBarEnabled = v));
        page.Children.Add(_ui.Toggle("全透明", "不画底板、描边和玻璃，只保留文字；空白处点击穿透。", _settings.MenuBarTransparent, v => _settings.MenuBarTransparent = v));
        page.Children.Add(_ui.Toggle("显示时间", "", _settings.MenuBarShowClock, v => _settings.MenuBarShowClock = v));
        page.Children.Add(_ui.Toggle("显示日期", "", _settings.MenuBarShowDate, v => _settings.MenuBarShowDate = v));
        page.Children.Add(_ui.Toggle("显示电量", "设备有电池时显示。", _settings.MenuBarShowBattery, v => _settings.MenuBarShowBattery = v));
        page.Children.Add(_ui.Toggle("显示网络状态", "", _settings.MenuBarShowNetwork, v => _settings.MenuBarShowNetwork = v));
        page.Children.Add(_ui.Section("外观"));
        page.Children.Add(_ui.Toggle("纯色背景", "关闭全透明后生效，不使用半透明。", _settings.MenuBarSolid, v => _settings.MenuBarSolid = v));
        page.Children.Add(_ui.Slider("菜单栏高度", 22, 40, _settings.MenuBarHeight, v => $"{v:0} DIP", v => _settings.MenuBarHeight = v));
        page.Children.Add(_ui.Slider("背景不透明度（关闭全透明后生效）", 0.2, 1.0, _settings.MenuBarOpacity, v => $"{v:0.00}", v => _settings.MenuBarOpacity = v));
        page.Children.Add(_ui.Note("菜单栏为灵动岛以外的新功能；右侧的后台应用 / 电池 / 网络 / 搜索 / 控制中心 / 日历都可以点击，菜单打开时悬停另一个菜单会切换过去。"));
        return page;
    }

    private StackPanel BuildWidgetsPage()
    {
        var page = NewPage("小组件", "只控制显示与否。单张卡片的专属选项请右键卡片 →「设置…」，在卡片自己的窗口里改。");

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var showAll = new GlassButton { Text = "全部显示", Variant = GlassButtonVariant.Default, Height = 34 };
        showAll.Click += (_, _) => { _manager.ShowAll(); RefreshFromSettings(); UpdateStatus(); };
        var hideAll = new GlassButton { Text = "全部隐藏", Variant = GlassButtonVariant.Ghost, Height = 34, Margin = new Thickness(10, 0, 0, 0) };
        hideAll.Click += (_, _) => { _manager.HideAll(); RefreshFromSettings(); UpdateStatus(); };
        actions.Children.Add(showAll);
        actions.Children.Add(hideAll);
        page.Children.Add(actions);

        foreach (var id in WidgetInfo.Order)
            page.Children.Add(BuildWidgetRow(id));

        var note = Ui.Label("提示：卡片默认待在桌面层，不会盖住正在用的窗口；需要常驻最前可在「通用」里打开置顶。", 10, Palette.Tertiary);
        note.TextWrapping = TextWrapping.Wrap;
        page.Children.Add(note);
        return page;
    }

    private Grid BuildWidgetRow(WidgetId id)
    {
        var row = new Grid { Height = 62, Margin = new Thickness(0, 0, 0, 10) };
        row.Children.Add(new GlassSurface { CornerRadius = 18 });

        var inner = new Grid { Margin = new Thickness(14, 10, 14, 10) };
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new IconView
        {
            Kind = WidgetInfo.Icon(id),
            Width = 20,
            Height = 20,
            Stroke = Palette.Secondary,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var text = new StackPanel { Margin = new Thickness(12, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Ui.Label(WidgetInfo.Name(id), 13, Palette.Primary, FontWeights.Medium));
        var desc = Ui.Label(WidgetInfo.Description(id), 10.5, Palette.Tertiary);
        desc.Margin = new Thickness(0, 2, 0, 0);
        text.Children.Add(desc);

        var toggle = new GlassToggle { IsChecked = _manager.IsEnabled(id), VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(toggle, WidgetInfo.Name(id));
        toggle.Checked += (_, _) => SetWidgetEnabled(id, true);
        toggle.Unchecked += (_, _) => SetWidgetEnabled(id, false);

        Grid.SetColumn(icon, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(toggle, 2);
        inner.Children.Add(icon);
        inner.Children.Add(text);
        inner.Children.Add(toggle);
        row.Children.Add(inner);
        _widgetToggles.Add((id, toggle));
        return row;
    }

    private void SetWidgetEnabled(WidgetId id, bool enabled)
    {
        if (_syncing) return;
        _manager.SetEnabled(id, enabled);
        UpdateStatus();
    }

    /// <summary>托盘里改了显示状态后，把页面上的开关对齐，不重建控件。</summary>
    private void SyncWidgetToggles()
    {
        _syncing = true;
        foreach (var (id, toggle) in _widgetToggles)
            toggle.IsChecked = _manager.IsEnabled(id);
        _syncing = false;
    }

    private StackPanel BuildLayoutPage()
    {
        var page = NewPage("布局", "把当前「显示哪些卡片 + 各自位置和尺寸」存成一套方案，切场景时一键换回。");

        var nameRow = new Grid { Height = 38, Margin = new Thickness(0, 0, 0, 10) };
        nameRow.Children.Add(new GlassSurface { CornerRadius = 19 });
        var nameBox = new TextBox
        {
            Text = "我的布局",
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 8, 0),
            FontSize = 12.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 104, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "布局名称");
        var save = new GlassButton
        {
            Text = "保存当前布局",
            Height = 30,
            Pad = 12,
            TextSize = 11,
            Variant = GlassButtonVariant.Default,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        save.Click += (_, _) =>
        {
            _manager.SaveLayout(nameBox.Text);
            UpdateStatus("布局已保存：" + nameBox.Text.Trim());
            RefreshFromSettings();
        };
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(save);
        page.Children.Add(nameRow);

        if (_settings.Layouts.Count == 0)
        {
            var empty = Ui.Label("还没有保存过布局。摆好卡片后起个名字保存即可。", 10.5, Palette.Tertiary);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(2, 2, 0, 10);
            page.Children.Add(empty);
        }

        foreach (var profile in _settings.Layouts)
        {
            var row = new Grid { Height = 50, Margin = new Thickness(0, 0, 0, 8) };
            row.Children.Add(new GlassSurface { CornerRadius = 16 });

            var label = Ui.Label(profile.Name, 12.5, Palette.Primary, FontWeights.Medium);
            label.Margin = new Thickness(14, 0, 0, 0);
            label.VerticalAlignment = VerticalAlignment.Center;

            var apply = new GlassButton
            {
                Text = "应用",
                Height = 28,
                Pad = 10,
                TextSize = 11,
                Variant = string.Equals(_settings.ActiveLayout, profile.Name, StringComparison.OrdinalIgnoreCase)
                    ? GlassButtonVariant.Primary
                    : GlassButtonVariant.Ghost,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 62, 0),
            };
            apply.Click += (_, _) =>
            {
                _manager.ApplyLayout(profile.Name);
                UpdateStatus("已应用布局：" + profile.Name);
                RefreshFromSettings();
            };

            var delete = new GlassButton
            {
                Icon = IconKind.Close,
                Width = 26,
                Height = 26,
                Pad = 4,
                Variant = GlassButtonVariant.Ghost,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, 10, 0),
                ToolTip = "删除布局",
            };
            System.Windows.Automation.AutomationProperties.SetName(delete, "删除布局 " + profile.Name);
            delete.Click += (_, _) =>
            {
                _manager.DeleteLayout(profile.Name);
                UpdateStatus("已删除布局：" + profile.Name);
                RefreshFromSettings();
            };

            row.Children.Add(label);
            row.Children.Add(apply);
            row.Children.Add(delete);
            page.Children.Add(row);
            _layoutButtons.Add((profile.Name, apply));
        }

        var behavior = _ui!.Section("拖动与贴边", "吸附只在离屏幕边或其他卡片 10px 以内时生效。");
        page.Children.Add(behavior);

        page.Children.Add(_ui.Toggle("拖动吸附", "靠近屏幕边或另一张卡片时自动对齐；拖动时按住 Alt 可临时关闭。",
            _settings.SnapEnabled, value =>
            {
                _settings.SnapEnabled = value;
            }));

        page.Children.Add(_ui.Toggle("新卡片默认贴边半隐", "贴住屏幕边缘后只露出 16px，鼠标靠近再滑出。单张卡片可在自己的设置里覆盖。",
            _settings.EdgePeekEnabled, value =>
            {
                _settings.EdgePeekEnabled = value;
                _manager.ApplyAll();
            }));

        page.Children.Add(_ui.Choice("网格吸附", new[]
        {
            ("0", "关闭"), ("8", "8 px"), ("16", "16 px"), ("24", "24 px"),
        }, _settings.GridSnap.ToString(), key =>
        {
            _settings.GridSnap = int.TryParse(key, out int value) ? value : 0;
        }));

        page.Children.Add(_ui.Toggle("对齐参考线", "吸附到屏幕边或其他卡片时，显示一条贯穿屏幕的细线。",
            _settings.AlignmentGuides, value => _settings.AlignmentGuides = value));

        page.Children.Add(_ui.Buttons(
            ("重置全部卡片位置", () =>
            {
                _manager.ResetWidgetPositions();
                UpdateStatus("卡片已回到默认位置。");
            }),
            ("排布已保存的布局", () =>
            {
                if (_settings.Layouts.Count == 0)
                {
                    UpdateStatus("还没有保存过布局。");
                    return;
                }
                _manager.ApplyLayout(_settings.Layouts[0].Name);
                RefreshFromSettings();
            })));

        BuildLayoutRules(page);

        var note = Ui.Label("跨屏拖动会记住坐标和所在显示器；显示器拔插后卡片会自动拉回可视区域。", 10, Palette.Tertiary);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 16, 0, 0);
        page.Children.Add(note);
        return page;
    }

    /// <summary>自动布局规则：列表 + 添加表单。</summary>
    private void BuildLayoutRules(StackPanel page)
    {
        var section = _ui!.Section("自动切换规则", "前台程序、时间段或电源状态命中时套用某个已保存的布局；都不命中时回到进入规则前的布局。");
        page.Children.Add(section);

        foreach (var rule in _settings.LayoutRules)
        {
            var row = new Grid { Height = 42, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(new GlassSurface { CornerRadius = 14 });
            string trigger = rule.Trigger switch { "Time" => "时间段", "Power" => "电源", _ => "前台" };
            var label = Ui.Label($"{trigger} {rule.Value} → {rule.Layout}", 11.5, Palette.Primary);
            label.Margin = new Thickness(12, 0, 40, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            var delete = new GlassButton
            {
                Icon = IconKind.Close,
                Width = 24,
                Height = 24,
                Pad = 4,
                Variant = GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            System.Windows.Automation.AutomationProperties.SetName(delete, "删除规则 " + rule.Value);
            var captured = rule;
            delete.Click += (_, _) =>
            {
                _settings.LayoutRules.Remove(captured);
                _store.SaveSoon();
                RefreshFromSettings();
            };
            row.Children.Add(label);
            row.Children.Add(delete);
            page.Children.Add(row);
        }

        if (_settings.Layouts.Count == 0)
        {
            var empty = Ui.Label("先在上面保存一套布局，再添加规则。", 10, Palette.Tertiary);
            empty.Margin = new Thickness(2, 0, 0, 6);
            page.Children.Add(empty);
            return;
        }

        string chosenLayout = _settings.Layouts[0].Name;
        int triggerIndex = 0;
        var valueBox = new TextBox
        {
            Height = 34,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(12, 0, 8, 0),
            FontSize = 11.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(valueBox, "规则匹配值");

        var form = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
        var layoutRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        var layoutButton = new GlassButton { Text = "布局：" + chosenLayout, Height = 30, Pad = 12, TextSize = 11 };
        layoutButton.Click += (_, _) =>
        {
            int index = _settings.Layouts.FindIndex(p => p.Name == chosenLayout);
            chosenLayout = _settings.Layouts[(index + 1) % _settings.Layouts.Count].Name;
            layoutButton.Text = "布局：" + chosenLayout;
        };
        layoutRow.Children.Add(layoutButton);

        var triggerSeg = new GlassSegmented
        {
            Items = new[] { "前台程序", "时间段", "电源" },
            SelectedIndex = 0,
            Height = 30,
            Width = 240,
            TextSize = 11,
            Margin = new Thickness(8, 0, 0, 0),
        };
        triggerSeg.SelectionChanged += (_, _) => triggerIndex = triggerSeg.SelectedIndex;
        layoutRow.Children.Add(triggerSeg);
        form.Children.Add(layoutRow);

        var valueRow = new Grid { Height = 34, Margin = new Thickness(0, 0, 0, 8) };
        valueRow.Children.Add(new GlassSurface { CornerRadius = 17 });
        valueRow.Children.Add(valueBox);
        var add = new GlassButton
        {
            Text = "添加规则",
            Height = 30,
            Pad = 12,
            TextSize = 11,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        add.Click += (_, _) =>
        {
            string value = valueBox.Text.Trim();
            if (value.Length == 0) return;
            string trigger = triggerIndex switch { 1 => "Time", 2 => "Power", _ => "Foreground" };
            if (trigger == "Time" && !value.Contains('-')) return;
            _settings.LayoutRules.Add(new AutoLayoutRule { Layout = chosenLayout, Trigger = trigger, Value = value });
            _store.SaveSoon();
            RefreshFromSettings();
        };
        valueRow.Children.Add(add);
        form.Children.Add(valueRow);
        var hint = Ui.Label("前台：程序名（如 chrome.exe）；时间段：09:00-18:00；电源：battery 或 ac。", 9.5, Palette.Tertiary);
        hint.TextWrapping = TextWrapping.Wrap;
        form.Children.Add(hint);
        page.Children.Add(form);
    }

    private StackPanel BuildLookPage()
    {
        var page = NewPage("视觉搭配", "三套搭配的手感完全一致，只差反光强度与显现时机；换一套不会改动你另存的预设。");

        var cards = new Grid();
        for (int i = 0; i < 3; i++)
            cards.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        for (int i = 0; i < 3; i++)
        {
            int style = i + 1;
            var card = new GlassCardButton
            {
                Title = GlassLook.StyleName(style),
                Caption = GlassLook.StyleCaption(style),
                Margin = new Thickness(i == 0 ? 0 : 5, 0, i == 2 ? 0 : 5, 0),
                Selected = !_settings.Custom && _settings.Style == style,
            };
            card.Click += (_, _) => ChooseStyle(style);
            _presetCards.Add(card);
            Grid.SetColumn(card, i);
            cards.Children.Add(card);
        }
        page.Children.Add(cards);

        var detail = Ui.Label("细节", 13, Palette.Primary, FontWeights.SemiBold);
        detail.Margin = new Thickness(0, 20, 0, 2);
        page.Children.Add(detail);
        var detailHint = Ui.Label("拖动任一滑杆即进入自定义，参数直接作用在真实折射材质上。", 10, Palette.Tertiary);
        detailHint.TextWrapping = TextWrapping.Wrap;
        detailHint.Margin = new Thickness(0, 0, 0, 10);
        page.Children.Add(detailHint);

        var material = GlassLook.Create(_settings);
        page.Children.Add(_ui!.Slider("blur", "模糊", 0, 1, material.Blur, v => v.ToString("0.00"), v => SetCustom("blur", v)));
        page.Children.Add(_ui.Slider("refraction", "折射", 0, 60, material.Refraction, v => v.ToString("0"), v => SetCustom("refraction", v)));
        page.Children.Add(_ui.Slider("edge", "边沿", 4, 40, material.Edge, v => v.ToString("0"), v => SetCustom("edge", v)));
        page.Children.Add(_ui.Slider("highlight", "高光", 0, 1.2, material.Highlight, v => v.ToString("0.00"), v => SetCustom("highlight", v)));
        page.Children.Add(_ui.Slider("dispersion", "色散", 0, 0.6, material.Dispersion, v => v.ToString("0.00"), v => SetCustom("dispersion", v)));
        page.Children.Add(_ui.Slider("corner", "圆角", 12, 40, _settings.CornerRadius, v => v.ToString("0"), v =>
        {
            _settings.CornerRadius = v;
            _manager.ApplyAll();
        }));
        page.Children.Add(_ui.Slider("shadow", "内侧投影", 0, 0.25, _settings.GlassShadow, v => v.ToString("0.00"), v =>
        {
            _settings.GlassShadow = v;
            _manager.ApplyAppearance();
        }));

        page.Children.Add(_ui.Slider("noise", "磨砂噪点", 0, 1, _settings.GlassNoise, v => v.ToString("0.00"), v =>
        {
            _settings.GlassNoise = v;
            _manager.ApplyAppearance();
        }));
        page.Children.Add(_ui.Slider("vignette", "边角暗角", 0, 1, _settings.GlassVignette, v => v.ToString("0.00"), v =>
        {
            _settings.GlassVignette = v;
            _manager.ApplyAppearance();
        }));
        page.Children.Add(_ui.Slider("gradient", "顶部渐变", 0, 1, _settings.GlassGradient, v => v.ToString("0.00"), v =>
        {
            _settings.GlassGradient = v;
            _manager.ApplyAppearance();
        }));

        var tintTitle = Ui.Label("染色", 13, Palette.Primary, FontWeights.SemiBold);
        tintTitle.Margin = new Thickness(0, 14, 0, 6);
        page.Children.Add(tintTitle);

        var tints = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (key, label) in new[] { ("Neutral", "中性"), ("Cool", "冷调"), ("Warm", "暖调") })
        {
            var button = new GlassButton
            {
                Text = label,
                Height = 32,
                Pad = 14,
                Margin = new Thickness(key == "Neutral" ? 0 : 8, 0, 0, 0),
                Variant = _settings.Tint == key ? GlassButtonVariant.Primary : GlassButtonVariant.Default,
            };
            button.Click += (_, _) => ChooseTint(key);
            _tintButtons.Add((key, button));
            tints.Children.Add(button);
        }
        page.Children.Add(tints);

        page.Children.Add(_ui.Toggle("壁纸取色", "按卡片背后的画面自动给玻璃染一点环境色，比固定冷暖调更贴壁纸。",
            _settings.WallpaperTint, value =>
            {
                _settings.WallpaperTint = value;
                _manager.ApplyAppearance();
            }));

        page.Children.Add(_ui.Toggle("夜间收敛高光", "19:00–07:00 自动把反光收 0.12，白天恢复；不重置其他参数。",
            _settings.ThemeFollow, value =>
            {
                _settings.ThemeFollow = value;
                _manager.ApplyAppearance();
            }));

        page.Children.Add(_ui.Toggle("主题取色生成强调色", "从卡片背后取主色，给进度条、选中态、滑块上色。",
            _settings.AccentFromWallpaper, value =>
            {
                _settings.AccentFromWallpaper = value;
                _manager.ApplyAppearance();
            }));

        page.Children.Add(_ui.Toggle("界面动画", "卡片入场淡入上移、折叠高度过渡；关闭后全部瞬切。",
            _settings.Animations, value => _settings.Animations = value));

        page.Children.Add(_ui.Toggle("动态壁纸自适应", "背后画面持续变化时自动降帧、去掉色散，静止后恢复，避免视频壁纸把 CPU 吃满。",
            _settings.AdaptiveGlass, value =>
            {
                _settings.AdaptiveGlass = value;
                _manager.ApplyAll();
            }));

        BuildOfficialPresets(page);
        BuildPresetSection(page);

        var note = Ui.Label("色散只在模糊低于 0.25 时可见；模糊越高，边沿的彩色错位越少。", 10, Palette.Tertiary);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(note);
        return page;
    }

    private void SetCustom(string key, double value)
    {
        _settings.Custom = true;
        switch (key)
        {
            case "blur": _settings.Blur = value; break;
            case "refraction": _settings.Refraction = value; break;
            case "edge": _settings.Edge = value; break;
            case "highlight": _settings.Highlight = value; break;
            case "dispersion": _settings.Dispersion = value; break;
        }
        _manager.ApplyAppearance();
        UpdateStyleSelection();
    }

    private void UpdateStyleSelection()
    {
        for (int i = 0; i < _presetCards.Count; i++)
            _presetCards[i].Selected = !_settings.Custom && _settings.Style == i + 1;
    }

    private void ChooseStyle(int style)
    {
        _settings.Style = style;
        _settings.Custom = false;
        _settings.ActivePreset = "";
        _store.SaveSoon();
        _manager.ApplyAppearance();
        SyncSliders();
        UpdateStyleSelection();
        UpdateStatus();
    }

    private void ChooseTint(string tint)
    {
        _settings.Tint = tint;
        _settings.WallpaperTint = false;
        _store.SaveSoon();
        _manager.ApplyAppearance();
        foreach (var (key, button) in _tintButtons)
            button.Variant = _settings.Tint == key ? GlassButtonVariant.Primary : GlassButtonVariant.Default;
        UpdateStatus();
    }

    private void SyncSliders()
    {
        if (_ui is null) return;
        var material = GlassLook.Preset(_settings.Style);
        _ui.SetSlider("blur", material.Blur);
        _ui.SetSlider("refraction", material.Refraction);
        _ui.SetSlider("edge", material.Edge);
        _ui.SetSlider("highlight", material.Highlight);
        _ui.SetSlider("dispersion", material.Dispersion);
    }

    /// <summary>官方材质配方：一点就套用，和用户自己存的预设一样进预设列表。</summary>
    private void BuildOfficialPresets(StackPanel page)
    {
        var title = Ui.Label("官方预设", 13, Palette.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 20, 0, 2);
        page.Children.Add(title);
        var hint = Ui.Label("几个调好的配方，点一下套用并加入「我的材质预设」。", 10, Palette.Tertiary);
        hint.Margin = new Thickness(0, 0, 0, 8);
        hint.TextWrapping = TextWrapping.Wrap;
        page.Children.Add(hint);

        var official = new (string Name, double Blur, double Refraction, double Edge, double Highlight, double Dispersion, string Tint)[]
        {
            ("极光", 0.35, 30, 24, 0.85, 0.25, "Cool"),
            ("雾面", 0.90, 18, 16, 0.35, 0.05, "Neutral"),
            ("冰蓝", 0.20, 34, 26, 0.90, 0.35, "Cool"),
            ("暖阳", 0.45, 24, 20, 0.70, 0.20, "Warm"),
            ("黑曜", 0.55, 16, 18, 0.35, 0.20, "Neutral"),
            ("厚玻璃", 0.15, 48, 34, 0.85, 0.40, "Neutral"),
        };

        var wrap = new WrapPanel();
        foreach (var item in official)
        {
            var preset = new MaterialPreset
            {
                Name = "官方 · " + item.Name,
                Blur = item.Blur,
                Refraction = item.Refraction,
                Edge = item.Edge,
                Highlight = item.Highlight,
                Dispersion = item.Dispersion,
                Transparency = 0.95,
                Tint = item.Tint,
            };
            var button = new GlassButton
            {
                Text = item.Name,
                Height = 30,
                Pad = 12,
                TextSize = 11,
                Margin = new Thickness(0, 0, 8, 8),
                Variant = _settings.ActivePreset == preset.Name ? GlassButtonVariant.Primary : GlassButtonVariant.Default,
            };
            button.Click += (_, _) =>
            {
                PresetCodec.Apply(preset, _settings);
                _settings.ActivePreset = preset.Name;
                _settings.Presets.RemoveAll(p => string.Equals(p.Name, preset.Name, StringComparison.OrdinalIgnoreCase));
                _settings.Presets.Insert(0, preset);
                if (_settings.Presets.Count > 24) _settings.Presets.RemoveRange(24, _settings.Presets.Count - 24);
                _store.SaveSoon();
                _manager.ApplyAppearance();
                SyncSliders();
                UpdateStyleSelection();
                RefreshFromSettings();
                UpdateStatus("已应用官方预设：" + item.Name);
            };
            wrap.Children.Add(button);
        }
        page.Children.Add(wrap);
    }

    private void BuildPresetSection(StackPanel page)
    {
        var title = Ui.Label("我的材质预设", 13, Palette.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 20, 0, 2);
        page.Children.Add(title);
        var hint = Ui.Label("把当前滑杆存成命名预设，或导出成一段文本发给别人导入。", 10, Palette.Tertiary);
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(0, 0, 0, 8);
        page.Children.Add(hint);

        var nameRow = new Grid { Height = 36, Margin = new Thickness(0, 0, 0, 8) };
        nameRow.Children.Add(new GlassSurface { CornerRadius = 18 });
        var nameBox = new TextBox
        {
            Text = "我的预设",
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 8, 0),
            FontSize = 12,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 76, 0),
        };
        var add = new GlassButton
        {
            Text = "保存",
            Height = 28,
            Pad = 10,
            TextSize = 11,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        add.Click += (_, _) =>
        {
            SavePreset(nameBox.Text);
            RefreshFromSettings();
        };
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(add);
        page.Children.Add(nameRow);

        foreach (var preset in _settings.Presets)
        {
            var row = new Grid { Height = 42, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(new GlassSurface { CornerRadius = 14 });
            var label = Ui.Label(preset.Name, 12, Palette.Primary);
            label.Margin = new Thickness(14, 0, 0, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            var apply = new GlassButton
            {
                Text = "应用",
                Height = 26,
                Pad = 10,
                TextSize = 10.5,
                Variant = GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 62, 0),
            };
            apply.Click += (_, _) =>
            {
                ApplyPreset(preset);
                RefreshFromSettings();
            };
            var remove = new GlassButton
            {
                Icon = IconKind.Close,
                Width = 24,
                Height = 24,
                Pad = 4,
                Variant = GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            remove.Click += (_, _) =>
            {
                _settings.Presets.Remove(preset);
                _store.SaveSoon();
                RefreshFromSettings();
            };
            row.Children.Add(label);
            row.Children.Add(apply);
            row.Children.Add(remove);
            page.Children.Add(row);
        }

        var share = new TextBox
        {
            Height = 62,
            Margin = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 6, 10, 6),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            FontSize = 10.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Secondary,
            CaretBrush = Palette.Accent,
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            Text = "在这里粘贴一段预设文本，然后点「导入」。",
        };
        var shareBox = new Grid { Height = 62, Margin = new Thickness(0, 6, 0, 6) };
        shareBox.Children.Add(new GlassSurface { CornerRadius = 14 });
        shareBox.Children.Add(share);
        page.Children.Add(shareBox);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 0) };
        var export = new GlassButton { Text = "导出当前", Height = 30, Pad = 12, TextSize = 11, Variant = GlassButtonVariant.Ghost };
        export.Click += (_, _) =>
        {
            share.Text = PresetCodec.Export(_settings);
            try { Clipboard.SetText(share.Text); } catch { }
            UpdateStatus("预设文本已复制到剪贴板。");
        };
        var import = new GlassButton
        {
            Text = "导入文本",
            Height = 30,
            Pad = 12,
            TextSize = 11,
            Variant = GlassButtonVariant.Ghost,
            Margin = new Thickness(8, 0, 0, 0),
        };
        import.Click += (_, _) =>
        {
            if (!PresetCodec.TryImport(share.Text, _settings, out string message))
            {
                UpdateStatus(message);
                return;
            }
            _store.SaveSoon();
            _manager.ApplyAppearance();
            RefreshFromSettings();
            UpdateStatus(message);
        };
        buttons.Children.Add(export);
        buttons.Children.Add(import);
        page.Children.Add(buttons);
    }

    private void SavePreset(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        var preset = PresetCodec.Capture(name, _settings);
        _settings.Presets.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        _settings.Presets.Insert(0, preset);
        if (_settings.Presets.Count > 24) _settings.Presets.RemoveRange(24, _settings.Presets.Count - 24);
        _settings.ActivePreset = name;
        _store.SaveSoon();
        UpdateStatus("预设已保存：" + name);
    }

    private void ApplyPreset(MaterialPreset preset)
    {
        PresetCodec.Apply(preset, _settings);
        _settings.ActivePreset = preset.Name;
        _store.SaveSoon();
        _manager.ApplyAppearance();
        UpdateStatus("已应用预设：" + preset.Name);
    }

    private StackPanel BuildGeneralPage()
    {
        var page = NewPage("通用", "行为类开关与维护操作，改动即时生效并写入本地配置。");

        page.Children.Add(_ui!.Toggle("始终置顶", "让卡片浮在所有窗口上方，方便随时看时间与占用。", _settings.Topmost, value =>
        {
            _settings.Topmost = value;
            _manager.ApplyAll();
        }));

        page.Children.Add(_ui.Toggle("开机自启", "登录 Windows 后自动启动 Liquid Widget（写入当前用户启动项）。", _settings.RunAtStartup, value =>
        {
            bool ok = Native.SetAutoStart(value);
            _settings.RunAtStartup = value && ok;
            if (!ok) UpdateStatus("无法写入启动项，请检查权限。");
        }));

        page.Children.Add(_ui.Toggle("全局快捷键", $"{App.HotKeyText} 快速显示/隐藏全部卡片，不改变各组件的启用状态。", _settings.HotkeyEnabled, value =>
        {
            _settings.HotkeyEnabled = value;
            App.SetHotKeyEnabled(value);
            UpdateStatus(value ? $"快捷键已启用：{App.HotKeyText}" : "快捷键已关闭");
        }));

        page.Children.Add(_ui.Toggle("每张卡片独立快捷键", "Ctrl+Alt+1…9、Ctrl+Alt+0 依次显示/隐藏对应卡片（按小组件页的顺序）。", _settings.PerCardHotkeys, value =>
        {
            _settings.PerCardHotkeys = value;
            _manager.ApplyAll();
        }));

        page.Children.Add(_ui.Toggle("排除出屏幕捕获", "真实折射的前提：窗口从截图/录屏里挖掉。关闭后卡片改用不透明外观，截图可见。", _settings.ExcludeFromCapture, value =>
        {
            _settings.ExcludeFromCapture = value;
            _manager.ApplyAll();
        }));

        page.Children.Add(_ui.Toggle("全屏自动隐藏", "前台是全屏视频/游戏时自动收起卡片，退出全屏后恢复。", _settings.AutoHideFullscreen, value =>
        {
            _settings.AutoHideFullscreen = value;
        }));

        page.Children.Add(_ui.Toggle("点击穿透", "卡片只做展示，鼠标点击直接落到下面的窗口。打开后右键菜单也会暂时失效。", _settings.ClickThrough, value =>
        {
            _settings.ClickThrough = value;
            _manager.ApplyAll();
        }));

        page.Children.Add(_ui.Toggle("玻璃通知", "番茄钟、计时器结束时在右下角弹一张玻璃提示。", _settings.NotifyEnabled, value =>
        {
            _settings.NotifyEnabled = value;
        }));

        return page;
    }

    /// <summary>维护页：渲染后端、更新、配置与退出。和「通用」分开，避免一页塞十几行要滚三屏。</summary>
    private StackPanel BuildMaintenancePage()
    {
        var page = NewPage("维护", "渲染后端、更新与配置都在这里。改动即时写入本地配置。");

        BuildPerformanceSection(page);

        var gpuTitle = Ui.Label("渲染后端", 13, Palette.Primary, FontWeights.SemiBold);
        gpuTitle.Margin = new Thickness(0, 0, 0, 2);
        page.Children.Add(gpuTitle);

        var gpuLine = Ui.Label(GpuInfo.Describe(), 10, Palette.Tertiary);
        gpuLine.TextWrapping = TextWrapping.Wrap;
        gpuLine.Margin = new Thickness(0, 0, 0, 8);
        page.Children.Add(gpuLine);

        page.Children.Add(_ui!.Toggle("硬件加速", "默认开启：界面合成、模糊与缩放交给 GPU（WPF D3D 管线）。关掉后强制软件渲染，适合远程桌面、虚拟机或显卡驱动异常的机器；改动需重启生效。",
            _settings.HardwareAcceleration, value =>
            {
                _settings.HardwareAcceleration = value;
                GpuInfo.SetEnabled(value, applyToProcess: false);
                UpdateStatus(value
                    ? "硬件加速已开启，重启后应用。"
                    : "硬件加速已关闭，重启后改用软件渲染。");
            }));

        page.Children.Add(_ui.Buttons(("立即重启应用", () => App.Restart())));
        page.Children.Add(_ui.Note("说明：玻璃的逐像素折射公式由 CPU 合成（金色哈希锁定的就是这条路径），硬件加速负责 WPF 的画面合成与上屏。软件渲染模式下卡片会自动降帧，避免占满一个核。"));

        page.Children.Add(_ui.Toggle("启动时检查更新", "打开控制中心时静默向 GitHub 查询一次正式版更新。", _settings.AutoCheckUpdate, value =>
        {
            _settings.AutoCheckUpdate = value;
        }));

        var updateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        _updateButton = new GlassButton { Text = "检查更新", Height = 34 };
        _updateButton.Click += async (_, _) => await HandleUpdateClickAsync();
        updateRow.Children.Add(_updateButton);
        page.Children.Add(updateRow);

        _updateStatus = Ui.Label("从 GitHub 检查正式版更新，可直接下载安装。", 10, Palette.Tertiary);
        _updateStatus.TextWrapping = TextWrapping.Wrap;
        _updateStatus.Margin = new Thickness(0, 6, 0, 0);
        page.Children.Add(_updateStatus);

        _updateLog = new TextBox
        {
            Height = 0,
            Visibility = Visibility.Collapsed,
            IsReadOnly = true,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = Palette.Tertiary,
            FontSize = 10,
            TextWrapping = TextWrapping.Wrap,
        };
        page.Children.Add(_updateLog);

        var folder = new GlassButton
        {
            Text = "打开配置目录",
            Icon = IconKind.Folder,
            Height = 34,
            Margin = new Thickness(0, 12, 0, 0),
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        folder.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", SettingsStore.FolderPath) { UseShellExecute = true }); }
            catch { }
        };
        page.Children.Add(folder);

        var exit = new GlassButton
        {
            Text = "退出 Liquid Widget",
            Variant = GlassButtonVariant.Danger,
            Height = 34,
            Margin = new Thickness(0, 14, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        exit.Click += (_, _) => App.RequestExit();
        page.Children.Add(exit);

        var about = Ui.Label("材质 LiquidGlass（MIT）· 天气数据 Open-Meteo · 配置存于 %AppData%\\Liquid Widget", 9.5, Palette.Tertiary);
        about.TextWrapping = TextWrapping.Wrap;
        about.Margin = new Thickness(0, 18, 0, 0);
        page.Children.Add(about);
        return page;
    }

    /// <summary>性能与稳定性：运行状态、省电策略、诊断包。</summary>
    private void BuildPerformanceSection(StackPanel page)
    {
        var title = Ui.Label("运行状态", 13, Palette.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 0, 0, 2);
        page.Children.Add(title);

        var process = Process.GetCurrentProcess();
        double memory = process.WorkingSet64 / 1024.0 / 1024.0;
        var uptime = DateTime.Now - process.StartTime;
        int visibleCards = 0;
        foreach (var window in _manager.Windows.Values)
            if (window.IsVisible) visibleCards++;

        var stats = Ui.Label(
            $"内存 {memory:0} MB · 句柄 {process.HandleCount} · 线程 {process.Threads.Count} · 已运行 {(int)uptime.TotalHours:00}:{uptime.Minutes:00} · 可见卡片 {visibleCards}",
            10, Palette.Tertiary);
        stats.TextWrapping = TextWrapping.Wrap;
        stats.Margin = new Thickness(0, 0, 0, 4);
        page.Children.Add(stats);

        Services.PowerDirector.Refresh(force: true);
        var power = Ui.Label($"智能帧率：{Services.PowerDirector.Reason}（×{Services.PowerDirector.Factor:0.0}）", 10, Palette.Tertiary);
        power.TextWrapping = TextWrapping.Wrap;
        power.Margin = new Thickness(0, 0, 0, 8);
        page.Children.Add(power);

        page.Children.Add(_ui!.Toggle("遮挡时暂停抓屏", "卡片完全被其他窗口盖住、或不在当前虚拟桌面时停掉抓屏，露出来再恢复。",
            _settings.OcclusionPause, value => _settings.OcclusionPause = value));
        page.Children.Add(_ui.Toggle("智能帧率", "远程桌面 / 电池供电 / 正在开视频会议时自动降低刷新，结束后恢复。",
            _settings.SmartFrameRate, value =>
            {
                _settings.SmartFrameRate = value;
                _manager.ApplyAll();
            }));
        page.Children.Add(_ui.Toggle("抓屏失败自动重试", "抓屏暂时失败（锁屏、切换显示器）时按 2→4→8…60 秒退避重试，成功后恢复玻璃。",
            _settings.AutoRetryCapture, value => _settings.AutoRetryCapture = value));

        page.Children.Add(_ui.Buttons(("刷新状态", () => RefreshFromSettings()),
            ("导出诊断包", () =>
            {
                try
                {
                    var path = Services.DiagnosticsPack.Create(Services.DiagnosticsPack.DefaultPath(), _settings);
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"") { UseShellExecute = true });
                    UpdateStatus("诊断包已生成：" + path);
                }
                catch (Exception ex)
                {
                    UpdateStatus("诊断包生成失败：" + ex.Message);
                }
            })));

        var diagnosticsNote = Ui.Label("诊断包含环境信息、脱敏后的设置与错误日志末尾，不含便签/待办/剪贴板正文。", 9.5, Palette.Tertiary);
        diagnosticsNote.TextWrapping = TextWrapping.Wrap;
        diagnosticsNote.Margin = new Thickness(0, 6, 0, 0);
        page.Children.Add(diagnosticsNote);
    }

    private async Task SilentUpdateCheckAsync()
    {
        var latest = await _updateService.GetLatestAsync();
        if (latest is null) return;
        _latest = latest;
        if (!UpdateService.IsNewer(Program.VersionText, latest.Tag)) return;
        if (string.Equals(_settings.SkippedVersion, latest.Tag, StringComparison.OrdinalIgnoreCase)) return;
        if (_updateButton is null || _updateStatus is null) return;
        _updateStatus.Text = $"发现新版本 {latest.Tag}（当前 {Program.VersionText}），点「下载并安装」升级。";
        _updateButton.Text = "下载并安装";
    }

    private async Task HandleUpdateClickAsync()
    {
        if (_updateButton is null || _updateStatus is null) return;

        if (_latest is { } ready && UpdateService.IsNewer(Program.VersionText, ready.Tag))
        {
            await DownloadAndInstallAsync(ready);
            return;
        }

        _updateButton.IsEnabled = false;
        _updateStatus.Text = "正在检查更新…";
        var latest = await _updateService.GetLatestAsync();
        _updateButton.IsEnabled = true;
        if (latest is null)
        {
            _updateStatus.Text = "检查失败（网络或 GitHub 不可用），稍后再试。";
            return;
        }

        _latest = latest;
        if (!UpdateService.IsNewer(Program.VersionText, latest.Tag))
        {
            _updateStatus.Text = $"已是最新版本（{Program.VersionText}）。";
            _updateButton.Text = "检查更新";
            return;
        }

        _updateStatus.Text = $"发现 {latest.Tag}（当前 {Program.VersionText}）。";
        _updateButton.Text = "下载并安装";
    }

    private async Task DownloadAndInstallAsync(UpdateInfo info)
    {
        if (_updateButton is null || _updateStatus is null) return;
        var asset = info.PickAsset(Environment.Is64BitOperatingSystem);
        if (asset is null)
        {
            _updateStatus.Text = "这个版本没有可直接安装的 Windows 资产，已打开 Release 页面。";
            OpenUrl(info.Url);
            return;
        }

        _updateButton.IsEnabled = false;
        var progress = new Progress<double>(value => _updateStatus!.Text = $"正在下载 {asset.Name}… {value * 100:0}%");
        string path;
        try
        {
            path = await _updateService.DownloadAsync(asset, progress);
        }
        catch
        {
            _updateButton.IsEnabled = true;
            _updateStatus.Text = "下载失败，请检查网络后重试。";
            return;
        }

        _updateStatus.Text = "下载完成，正在退出并安装…";
        try
        {
            UpdateService.LaunchInstaller(path);
            App.RequestExit();
        }
        catch (Exception ex)
        {
            _updateButton.IsEnabled = true;
            _updateStatus.Text = "启动安装失败：" + ex.Message;
        }
    }

    public void RefreshFromSettings()
    {
        BuildPages();
        ShowPage(_currentPage);
        UpdateStatus();
        if (IsLoaded) _chrome.Activate(_settings);
    }

    public void ApplyAppearance()
    {
        _chrome.Glass.Material = GlassLook.Create(_settings);
        _chrome.SetCornerRadius(_settings.CornerRadius);
        _chrome.ApplyEffects();
        UpdateStatus();
    }

    public void PauseCapture() => _chrome.Glass.IsActive = false;

    public void ResumeCapture()
    {
        if (!_settings.ExcludeFromCapture) return;
        _chrome.Activate(_settings);
    }

    private void ExportSettings()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出配置",
            FileName = "LiquidWidget-settings.json",
            Filter = "JSON|*.json",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            _store.Flush();
            System.IO.File.Copy(SettingsStore.FilePath, dialog.FileName, true);
            UpdateStatus("配置已导出。");
        }
        catch
        {
            UpdateStatus("导出失败（目标文件不可写）。");
        }
    }

    private void ImportSettings()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "导入配置",
            Filter = "JSON|*.json",
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            var json = System.IO.File.ReadAllText(dialog.FileName);
            var imported = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json);
            if (imported is null) throw new InvalidOperationException();

            _store.Flush();
            System.IO.File.Copy(SettingsStore.FilePath, SettingsStore.FilePath + ".bak", true);
            System.IO.File.Copy(dialog.FileName, SettingsStore.FilePath, true);

            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe)) Process.Start(exe);
            App.RequestExit();
        }
        catch
        {
            UpdateStatus("导入失败：文件不是有效配置。");
        }
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { }
    }

    private void UpdateStatus(string? message = null)
    {
        if (_status is null) return;
        string glass = _settings.ExcludeFromCapture
            ? $"液态玻璃 · {GlassLook.StyleName(_settings.Style)}{(_settings.Custom ? "（自定义）" : "")}"
            : "已关闭真实折射 · 使用不透明外观";
        _status.Text = message ?? glass;
        _status.Foreground = Palette.Tertiary;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
        {
            Hide();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        // 交互时 1.25fps 的玻璃刷新；失去焦点后降到 0.25fps，把 CPU 让给前台程序。
        _chrome.Glass.IdleIntervalMs = GpuInfo.Active ? 800 : 1600;
        _chrome.Glass.RequestRedraw();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        _chrome.Glass.IdleIntervalMs = GpuInfo.Active ? 4000 : 8000;
    }
}
