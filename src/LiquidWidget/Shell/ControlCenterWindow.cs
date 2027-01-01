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
    private readonly List<(WidgetId Id, CheckBox Toggle)> _widgetToggles = new();
    private readonly List<(string Name, Button Apply)> _layoutButtons = new();
    private ComboBox? _styleCombo;
    private ComboBox? _tintCombo;
    private readonly List<(int Index, Border Pill, TextBlock Text, IconView Icon)> _navItems = new();
    private readonly TextBlock _pageTitle = new();
    private readonly TextBlock _pageSubtitle = new();
    private TextBox? _searchBox;
    private TextBlock? _searchHint;
    private Border? _searchPanel;
    private int _currentPage;
    private readonly UpdateService _updateService = new();
    private Button? _updateButton;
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

        // 设置窗口放大，同时保证小屏仍能完整显示；2560×1440 下为 960×840。
        Width = Math.Clamp(SystemParameters.WorkArea.Width - 40, 800, 960);
        Height = Math.Clamp(SystemParameters.WorkArea.Height - 40, 720, 840);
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

        // 与 WinIslands 设置窗口一致：24px 圆角、1px 窗沿、主题底色 25% 色罩叠在液态玻璃上；
        // 禁用排除抓屏 / 玻璃失败时退回 #1C1C1E（深色）或 #F2F2F7（浅色）不透明底板。
        _chrome = new GlassChrome(this, settings, 24, new Thickness(24, 14, 24, 14), settingsSurface: true);
        _chrome.Glass.IdleIntervalMs = 1400;
        Content = _chrome.Root;
        WinUi.Install(this, Palette);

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
            if (!GpuInfo.Active) _chrome.Glass.IdleIntervalMs = 2800;
            UpdateStatus();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsLoaded) return;
            if (IsVisible) _chrome.Activate(_settings);
            else _chrome.Deactivate();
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

        var close = WinUi.Button("✕", () => Hide(), Palette);
        close.Padding = new Thickness(11, 6, 11, 6);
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
        var export = WinUi.Button("导出配置", () => ExportSettings(), Palette);
        var import = WinUi.Button("导入配置", () => ImportSettings(), Palette);
        import.Margin = new Thickness(8, 0, 0, 0);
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
        _searchBox = WinUi.Box("", Palette);
        _searchBox.Width = 230;
        _searchBox.Height = 34;
        _searchBox.FontSize = 11.5;
        _searchBox.Padding = new Thickness(11, 0, 8, 0);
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
        ("主题模式（深色 / 浅色）", 2, "主题 深色 浅色 暗色 亮色 模式 theme"),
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
        ("Dock 图标大小与间距", 5, "Dock 图标 大小 间距 紧凑 缩小 放大倍率"),
        ("Dock 图标效果（放大 / 光照 / 选择）", 5, "Dock 图标 效果 放大 光照 选择 关闭"),
        ("菜单栏开关与外观", 6, "菜单栏 顶部 透明 高度 不透明度"),
        ("菜单栏蓝牙 / 系统监视 / 天气 / 音量", 6, "菜单栏 蓝牙 CPU 内存 监视 天气 温度 音量 音量条"),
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

        page.Children.Add(_ui.Section("图标大小与间距", "拖动立即生效；默认：图标 34 DIP、间距 6 DIP、放大 1.55×、范围 112 DIP。"));
        page.Children.Add(_ui.Slider("图标大小", 24, 96, _settings.DockIconSize, v => $"{v:0} DIP", v => _settings.DockIconSize = v));
        page.Children.Add(_ui.Slider("图标间距", 0, 24, _settings.DockIconSpacing, v => $"{v:0} DIP", v => _settings.DockIconSpacing = v));

        page.Children.Add(WinUi.Label("图标效果", Palette));
        var effectKeys = new[] { "Scale", "ScaleAndLight", "Light", "Select", "SelectAndLight", "None" };
        var effectNames = new[] { "放大（默认）", "放大 + 光照", "光照", "选择", "选择 + 光照", "无" };
        var currentEffect = LiquidWidget.DockSystem.Services.DockLayoutMath.NormalizeIconEffect(_settings.DockIconEffect);
        var effectIndex = Array.IndexOf(effectKeys, currentEffect);
        if (effectIndex < 0) effectIndex = 0;
        var effectCombo = WinUi.Combo(effectNames, effectIndex, index =>
        {
            if (_syncing) return;
            _settings.DockIconEffect = effectKeys[Math.Clamp(index, 0, effectKeys.Length - 1)];
            _store.SaveSoon();
        }, Palette, 220);
        System.Windows.Automation.AutomationProperties.SetName(effectCombo, "Dock 图标效果");
        page.Children.Add(effectCombo);
        page.Children.Add(WinUi.Hint("放大：悬停波峰；光照：柔和蓝色光晕；选择：悬停高亮。可叠加或选择「无」关闭效果。", Palette));
        page.Children.Add(_ui.Slider("放大倍率", 1.0, 3.2, _settings.DockMagnification, v => $"{v:0.00}×", v => _settings.DockMagnification = v));
        page.Children.Add(_ui.Slider("放大影响范围", 50, 320, _settings.DockMagnificationRange, v => $"{v:0} DIP", v => _settings.DockMagnificationRange = v));
        page.Children.Add(_ui.Slider("底边距（负值贴边下沉）", -12, 40, _settings.DockBottomMargin, v => $"{v:0} DIP", v => _settings.DockBottomMargin = v));

        var resetDock = WinUi.Button("恢复紧凑默认", () =>
        {
            _settings.DockIconEffect = "Scale";
            _settings.DockIconSize = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultIconSize;
            _settings.DockIconSpacing = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultSpacing;
            _settings.DockMagnification = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultMagnification;
            _settings.DockMagnificationRange = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultRange;
            _settings.DockBottomMargin = LiquidWidget.DockSystem.Services.DockLayoutMath.DefaultBottomMargin;
            _store.SaveNow();
            RefreshFromSettings();
            UpdateStatus("已恢复 Dock 紧凑默认外观");
        }, Palette);
        resetDock.HorizontalAlignment = HorizontalAlignment.Left;
        resetDock.Margin = new Thickness(0, 8, 0, 2);
        page.Children.Add(resetDock);

        page.Children.Add(_ui.Section("显示与行为"));
        page.Children.Add(_ui.Toggle("自动隐藏", "鼠标碰到底边时滑出，移开后收回。", _settings.DockAutoHide, v => _settings.DockAutoHide = v));
        page.Children.Add(_ui.Toggle("保证应用窗口不被 Dock 覆盖", "只为 Dock 胶囊实际占用的高度在底部预留工作区。", _settings.DockReserveSpace, v => _settings.DockReserveSpace = v));
        page.Children.Add(_ui.Toggle("显示运行中的程序", "把未固定的运行中应用也显示在 Dock。", _settings.DockShowRunningApps, v => _settings.DockShowRunningApps = v));
        page.Children.Add(_ui.Toggle("显示最近使用的应用", "最多 3 个未固定的最近应用。", _settings.DockShowRecents, v => _settings.DockShowRecents = v));
        page.Children.Add(_ui.Toggle("显示「启动台」入口", "在 Dock 上显示全屏应用网格入口（搜索、翻页、回车启动）。", _settings.DockShowAppsEntry, v => _settings.DockShowAppsEntry = v));
        page.Children.Add(_ui.Toggle("显示下载文件夹入口", "在 Dock 上显示下载文件夹。", _settings.DockShowDownloads, v => _settings.DockShowDownloads = v));
        page.Children.Add(_ui.Toggle("显示回收站入口", "在 Dock 上显示回收站，可右键清空。", _settings.DockShowTrash, v => _settings.DockShowTrash = v));
        page.Children.Add(_ui.Toggle("显示未读徽标", "从窗口标题 (N) 解析未读数并显示在图标上。", _settings.DockBadges, v => _settings.DockBadges = v));
        page.Children.Add(_ui.Toggle("隐藏 Windows 任务栏", "Dock 运行时隐藏任务栏；退出或关闭 Dock 时恢复。", _settings.DockHideTaskbar, v => _settings.DockHideTaskbar = v));

        page.Children.Add(_ui.Section("启动台与排序"));
        page.Children.Add(_ui.Buttons(
            ("打开启动台…", () =>
            {
                var w = new LiquidWidget.DockSystem.UI.LaunchpadWindow(
                    new LiquidWidget.DockSystem.Services.SettingsService(_store), new LiquidWidget.DockSystem.Services.ThemeService());
                w.Show();
                w.Activate();
                w.FocusSearch();
            }),
            ("同步 Windows 任务栏固定顺序", () =>
            {
                var pins = LiquidWidget.DockSystem.Services.WindowsTaskbarPins.ReadPinnedApps();
                if (pins.Count == 0) return;
                _settings.DockPinnedApps = LiquidWidget.DockSystem.Services.WindowsTaskbarPins.MergePinnedOrder(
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
        page.Children.Add(_ui.Toggle("显示蓝牙", "显示蓝牙开关与状态面板。", _settings.MenuBarShowBluetooth, v => _settings.MenuBarShowBluetooth = v));
        page.Children.Add(_ui.Toggle("显示 CPU / 内存监视", "显示实时 CPU 与内存占用，点击查看磁盘、网络速率与运行时间。", _settings.MenuBarShowMonitor, v => _settings.MenuBarShowMonitor = v));
        page.Children.Add(_ui.Toggle("显示天气", "显示缓存或自动刷新的城市温度，点击查看详情。", _settings.MenuBarShowWeather, v => _settings.MenuBarShowWeather = v));
        page.Children.Add(_ui.Toggle("显示音量", "显示系统音量图标，点击展开控制中心与音量滑块。", _settings.MenuBarShowVolume, v => _settings.MenuBarShowVolume = v));
        page.Children.Add(_ui.Section("外观"));
        page.Children.Add(_ui.Toggle("纯色背景", "关闭全透明后生效，不使用半透明。", _settings.MenuBarSolid, v => _settings.MenuBarSolid = v));
        page.Children.Add(_ui.Slider("菜单栏高度", 20, 40, _settings.MenuBarHeight, v => $"{v:0} DIP", v => _settings.MenuBarHeight = v));
        page.Children.Add(_ui.Slider("背景不透明度（关闭全透明后生效）", 0.2, 1.0, _settings.MenuBarOpacity, v => $"{v:0.00}", v => _settings.MenuBarOpacity = v));
        page.Children.Add(_ui.Note("菜单栏为灵动岛以外的新功能；右侧的后台应用 / 电池 / 网络 / 搜索 / 控制中心 / 日历都可以点击，菜单打开时悬停另一个菜单会切换过去。"));
        return page;
    }

    private StackPanel BuildWidgetsPage()
    {
        var page = NewPage("小组件", "只控制显示与否。单张卡片的专属选项请右键卡片 →「设置…」，在卡片自己的窗口里改。");

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        var showAll = WinUi.Button("全部显示", () => { _manager.ShowAll(); RefreshFromSettings(); UpdateStatus(); }, Palette);
        var hideAll = WinUi.Button("全部隐藏", () => { _manager.HideAll(); RefreshFromSettings(); UpdateStatus(); }, Palette);
        hideAll.Margin = new Thickness(8, 0, 0, 0);
        actions.Children.Add(showAll);
        actions.Children.Add(hideAll);
        page.Children.Add(actions);

        foreach (var id in WidgetInfo.Order)
            page.Children.Add(BuildWidgetRow(id));

        page.Children.Add(WinUi.Hint("提示：卡片默认待在桌面层，不会盖住正在用的窗口；需要常驻最前可在「通用」里打开置顶。", Palette));
        return page;
    }

    private FrameworkElement BuildWidgetRow(WidgetId id)
    {
        var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var icon = new IconView
        {
            Kind = WidgetInfo.Icon(id),
            Width = 18,
            Height = 18,
            Stroke = Palette.Secondary,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 10, 0, 0),
        };

        var toggle = WinUi.Check(WidgetInfo.Name(id), _manager.IsEnabled(id), enabled => SetWidgetEnabled(id, enabled), Palette);
        System.Windows.Automation.AutomationProperties.SetName(toggle, WidgetInfo.Name(id));
        var text = new StackPanel();
        text.Children.Add(toggle);
        var desc = new TextBlock
        {
            Text = WidgetInfo.Description(id),
            FontFamily = Ui.TextFont,
            FontSize = 11,
            Foreground = Palette.Tertiary,
            Margin = new Thickness(27, 2, 0, 6),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        text.Children.Add(desc);

        Grid.SetColumn(icon, 0);
        Grid.SetColumn(text, 1);
        row.Children.Add(icon);
        row.Children.Add(text);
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
        page.Children.Add(WinUi.Label("布局方案", Palette));

        var nameRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var nameBox = WinUi.Box("我的布局", Palette);
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "布局名称");
        var save = WinUi.Button("保存当前布局", () =>
        {
            _manager.SaveLayout(nameBox.Text);
            UpdateStatus("布局已保存：" + nameBox.Text.Trim());
            RefreshFromSettings();
        }, Palette);
        save.Margin = new Thickness(8, 0, 0, 0);
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(save);
        page.Children.Add(nameRow);

        if (_settings.Layouts.Count == 0)
            page.Children.Add(WinUi.Hint("还没有保存过布局。摆好卡片后起个名字保存即可。", Palette));

        foreach (var profile in _settings.Layouts)
        {
            var row = new Grid { Height = 42, Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new TextBlock
            {
                Text = profile.Name,
                FontFamily = Ui.TextFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = Palette.Primary,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            label.VerticalAlignment = VerticalAlignment.Center;

            var active = string.Equals(_settings.ActiveLayout, profile.Name, StringComparison.OrdinalIgnoreCase);
            var apply = WinUi.Button("应用", () =>
            {
                _manager.ApplyLayout(profile.Name);
                UpdateStatus("已应用布局：" + profile.Name);
                RefreshFromSettings();
            }, Palette, primary: active);
            apply.Margin = new Thickness(0, 0, 6, 0);
            apply.VerticalAlignment = VerticalAlignment.Center;

            var delete = WinUi.Button("删除", () =>
            {
                _manager.DeleteLayout(profile.Name);
                UpdateStatus("已删除布局：" + profile.Name);
                RefreshFromSettings();
            }, Palette);
            System.Windows.Automation.AutomationProperties.SetName(delete, "删除布局 " + profile.Name);
            delete.VerticalAlignment = VerticalAlignment.Center;

            Grid.SetColumn(label, 0);
            Grid.SetColumn(apply, 1);
            Grid.SetColumn(delete, 2);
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

        var note = WinUi.Hint("跨屏拖动会记住坐标和所在显示器；显示器拔插后卡片会自动拉回可视区域。", Palette);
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
            var row = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            string trigger = rule.Trigger switch { "Time" => "时间段", "Power" => "电源", _ => "前台" };
            var label = new TextBlock
            {
                Text = $"{trigger} {rule.Value} → {rule.Layout}",
                FontFamily = Ui.TextFont,
                FontSize = 12,
                Foreground = Palette.Primary,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            label.VerticalAlignment = VerticalAlignment.Center;
            var captured = rule;
            var delete = WinUi.Button("删除", () =>
            {
                _settings.LayoutRules.Remove(captured);
                _store.SaveSoon();
                RefreshFromSettings();
            }, Palette);
            System.Windows.Automation.AutomationProperties.SetName(delete, "删除规则 " + rule.Value);
            delete.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(label, 0);
            Grid.SetColumn(delete, 1);
            row.Children.Add(label);
            row.Children.Add(delete);
            page.Children.Add(row);
        }

        if (_settings.Layouts.Count == 0)
        {
            page.Children.Add(WinUi.Hint("先在上面保存一套布局，再添加规则。", Palette));
            return;
        }

        int triggerIndex = 0;
        var layoutNames = new List<string>();
        foreach (var profile in _settings.Layouts) layoutNames.Add(profile.Name);

        var form = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
        form.Children.Add(WinUi.Label("布局", Palette));
        var layoutCombo = WinUi.Combo(layoutNames, 0, _ => { }, Palette, 200);
        System.Windows.Automation.AutomationProperties.SetName(layoutCombo, "规则布局");
        form.Children.Add(layoutCombo);
        form.Children.Add(WinUi.Label("触发条件", Palette));
        var triggerCombo = WinUi.Combo(new[] { "前台程序", "时间段", "电源" }, 0, i => triggerIndex = i, Palette, 200);
        form.Children.Add(triggerCombo);
        form.Children.Add(WinUi.Label("匹配值", Palette));

        var valueRow = new Grid();
        valueRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        valueRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var valueBox = WinUi.Box("", Palette);
        System.Windows.Automation.AutomationProperties.SetName(valueBox, "规则匹配值");
        var add = WinUi.Button("添加规则", () =>
        {
            string value = valueBox.Text.Trim();
            if (value.Length == 0) return;
            string trigger = triggerIndex switch { 1 => "Time", 2 => "Power", _ => "Foreground" };
            if (trigger == "Time" && !value.Contains('-')) return;
            int layoutIndex = layoutCombo.SelectedIndex >= 0 && layoutCombo.SelectedIndex < _settings.Layouts.Count
                ? layoutCombo.SelectedIndex
                : 0;
            _settings.LayoutRules.Add(new AutoLayoutRule
            {
                Layout = _settings.Layouts[layoutIndex].Name,
                Trigger = trigger,
                Value = value,
            });
            _store.SaveSoon();
            RefreshFromSettings();
        }, Palette);
        add.Margin = new Thickness(8, 0, 0, 0);
        valueRow.Children.Add(valueBox);
        valueRow.Children.Add(add);
        form.Children.Add(valueRow);
        form.Children.Add(WinUi.Hint("前台：程序名（如 chrome.exe）；时间段：09:00-18:00；电源：battery 或 ac。", Palette));
        page.Children.Add(form);
    }

    private StackPanel BuildLookPage()
    {
        var page = NewPage("视觉搭配", "三套搭配的手感完全一致，只差反光强度与显现时机；换一套不会改动你另存的预设。");

        page.Children.Add(WinUi.Label("主题模式", Palette));
        var themeCombo = WinUi.Combo(
            new[] { "深色（默认）", "浅色" },
            _settings.IsLightTheme ? 1 : 0,
            index => { if (!_syncing) ChooseTheme(index); },
            Palette, 220);
        System.Windows.Automation.AutomationProperties.SetName(themeCombo, "主题模式");
        page.Children.Add(themeCombo);
        page.Children.Add(WinUi.Hint("深色模式默认启用；切换后卡片、设置窗口、Dock、顶部菜单栏与弹出菜单立即跟随，不依赖 Windows 系统主题。", Palette));
        page.Children.Add(WinUi.Hint("设置窗口使用独立的轻量玻璃材质，不受下方搭配、滑杆、染色与噪点 / 暗角 / 渐变影响。", Palette));

        page.Children.Add(WinUi.Label("视觉搭配", Palette));
        int styleIndex = !_settings.Custom && _settings.Style >= 1 && _settings.Style <= 3 ? _settings.Style - 1 : 0;
        _styleCombo = WinUi.Combo(
            new[] { GlassLook.StyleName(1), GlassLook.StyleName(2), GlassLook.StyleName(3) },
            styleIndex,
            index => { if (!_syncing) ChooseStyle(index + 1); },
            Palette, 220);
        System.Windows.Automation.AutomationProperties.SetName(_styleCombo, "视觉搭配");
        page.Children.Add(_styleCombo);
        page.Children.Add(WinUi.Hint("三套搭配的手感完全一致，只差反光强度与显现时机；换一套不会改动你另存的预设。", Palette));

        page.Children.Add(_ui!.Section("细节", "拖动任一滑杆即进入自定义，参数直接作用在真实折射材质上。"));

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

        page.Children.Add(_ui.Section("染色", ""));
        var tintKeys = new[] { "Neutral", "Cool", "Warm" };
        int tintIndex = Array.IndexOf(tintKeys, _settings.Tint);
        _tintCombo = WinUi.Combo(new[] { "中性", "冷调", "暖调" }, tintIndex < 0 ? 0 : tintIndex,
            index => { if (!_syncing) ChooseTint(tintKeys[index]); }, Palette, 160);
        System.Windows.Automation.AutomationProperties.SetName(_tintCombo, "染色");
        page.Children.Add(_tintCombo);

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

        var note = WinUi.Hint("色散只在模糊低于 0.25 时可见；模糊越高，边沿的彩色错位越少。", Palette);
        note.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(note);
        return page;
    }

    /// <summary>切换应用级深/浅主题；立即保存触发 Dock/菜单栏刷新，并同步所有已打开卡片。</summary>
    private void ChooseTheme(int index)
    {
        var theme = index == 1 ? "Light" : "Dark";
        if (string.Equals(_settings.Theme, theme, StringComparison.OrdinalIgnoreCase)) return;
        _settings.Theme = theme;
        _store.SaveNow();
        _manager.ApplyAppearance();
        UpdateStatus(theme == "Light" ? "已切换为浅色模式" : "已切换为深色模式");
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
        if (_styleCombo is null) return;
        _syncing = true;
        _styleCombo.SelectedIndex = !_settings.Custom && _settings.Style >= 1 && _settings.Style <= 3 ? _settings.Style - 1 : -1;
        _syncing = false;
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
        if (_tintCombo is not null)
        {
            _syncing = true;
            _tintCombo.SelectedIndex = Array.IndexOf(new[] { "Neutral", "Cool", "Warm" }, tint);
            _syncing = false;
        }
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
        page.Children.Add(_ui!.Section("官方预设", "几个调好的配方，点一下套用并加入「我的材质预设」。"));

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
            var button = WinUi.Button(item.Name, () =>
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
            }, Palette, primary: _settings.ActivePreset == preset.Name);
            button.Margin = new Thickness(0, 0, 8, 8);
            wrap.Children.Add(button);
        }
        page.Children.Add(wrap);
    }

    private void BuildPresetSection(StackPanel page)
    {
        page.Children.Add(_ui!.Section("我的材质预设", "把当前滑杆存成命名预设，或导出成一段文本发给别人导入。"));
        var nameRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        nameRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var nameBox = WinUi.Box("我的预设", Palette);
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "预设名称");
        var add = WinUi.Button("保存", () =>
        {
            SavePreset(nameBox.Text);
            RefreshFromSettings();
        }, Palette);
        add.Margin = new Thickness(8, 0, 0, 0);
        nameRow.Children.Add(nameBox);
        nameRow.Children.Add(add);
        page.Children.Add(nameRow);

        foreach (var preset in _settings.Presets)
        {
            var row = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var label = new TextBlock
            {
                Text = preset.Name,
                FontFamily = Ui.TextFont,
                FontSize = 12,
                Foreground = Palette.Primary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var apply = WinUi.Button("应用", () =>
            {
                ApplyPreset(preset);
                RefreshFromSettings();
            }, Palette);
            apply.Margin = new Thickness(0, 0, 6, 0);
            var remove = WinUi.Button("删除", () =>
            {
                _settings.Presets.Remove(preset);
                _store.SaveSoon();
                RefreshFromSettings();
            }, Palette);
            Grid.SetColumn(label, 0);
            Grid.SetColumn(apply, 1);
            Grid.SetColumn(remove, 2);
            row.Children.Add(label);
            row.Children.Add(apply);
            row.Children.Add(remove);
            page.Children.Add(row);
        }

        var share = WinUi.Box("在这里粘贴一段预设文本，然后点「导入」。", Palette);
        share.Height = 62;
        share.Margin = new Thickness(0, 6, 0, 6);
        share.Padding = new Thickness(10, 6, 10, 6);
        share.TextWrapping = TextWrapping.Wrap;
        share.AcceptsReturn = true;
        share.FontSize = 10.5;
        share.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        share.VerticalContentAlignment = VerticalAlignment.Top;
        page.Children.Add(share);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 0) };
        var export = WinUi.Button("导出当前", () =>
        {
            share.Text = PresetCodec.Export(_settings);
            try { Clipboard.SetText(share.Text); } catch { }
            UpdateStatus("预设文本已复制到剪贴板。");
        }, Palette);
        var import = WinUi.Button("导入文本", () =>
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
        }, Palette);
        import.Margin = new Thickness(8, 0, 0, 0);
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

        page.Children.Add(_ui!.Toggle("硬件加速", "默认开启。唯一开关：同时控制液态玻璃、顶部菜单栏、Dock 与所有右键菜单的 WPF 硬件合成；关闭后这些界面统一回退到轻量不透明外观与软件渲染，适合远程桌面、虚拟机或显卡驱动异常的机器。改动需重启生效。",
            _settings.HardwareAcceleration, value =>
            {
                _settings.HardwareAcceleration = value;
                GpuInfo.SetEnabled(value, applyToProcess: false);
                UpdateStatus(value
                    ? "硬件加速已开启，重启后应用。"
                    : "硬件加速已关闭，重启后改用软件渲染。");
            }));

        page.Children.Add(_ui.Buttons(("立即重启应用", () => App.Restart())));
        page.Children.Add(_ui.Note("说明：玻璃的逐像素折射公式由 CPU 合成（金色哈希锁定的就是这条路径），硬件加速负责 WPF 的画面合成、模糊与上屏，菜单栏和右键菜单也共用这一条管线。关闭后一切玻璃表面改用不透明回退，并减少重绘，避免占满一个核。"));

        page.Children.Add(_ui.Toggle("启动时检查更新", "打开控制中心时静默向 GitHub 查询一次正式版更新。", _settings.AutoCheckUpdate, value =>
        {
            _settings.AutoCheckUpdate = value;
        }));

        var updateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        _updateButton = WinUi.Button("检查更新", () => { }, Palette, primary: true);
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

        var folder = WinUi.Button("打开配置目录", () =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", SettingsStore.FolderPath) { UseShellExecute = true }); }
            catch { }
        }, Palette);
        folder.Margin = new Thickness(0, 12, 0, 0);
        folder.HorizontalAlignment = HorizontalAlignment.Left;
        page.Children.Add(folder);

        var exit = WinUi.Button("退出 Liquid Widget", () => App.RequestExit(), Palette);
        exit.Foreground = Palette.Danger;
        exit.Margin = new Thickness(0, 14, 0, 0);
        exit.HorizontalAlignment = HorizontalAlignment.Left;
        page.Children.Add(exit);

        var about = WinUi.Hint("材质 LiquidGlass（MIT）· 天气数据 Open-Meteo · 配置存于 %AppData%\\Liquid Widget", Palette);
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
            _updateButton.Content = "下载并安装";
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
            _updateButton.Content = "检查更新";
            return;
        }

        _updateStatus.Text = $"发现 {latest.Tag}（当前 {Program.VersionText}）。";
            _updateButton.Content = "下载并安装";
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
        _chrome.ApplyTheme(_settings);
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
        // 960×840 的大图层不再进入 16ms 快循环：激活时约 0.7fps，失焦后约 0.17fps，把 UI 线程让给前台程序。
        _chrome.Glass.IdleIntervalMs = GpuInfo.Active ? 1400 : 2800;
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        _chrome.Glass.IdleIntervalMs = GpuInfo.Active ? 6000 : 10000;
    }
}
