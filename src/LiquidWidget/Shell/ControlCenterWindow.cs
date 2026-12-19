using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Widgets;

namespace LiquidWidget.Shell;

/// <summary>
/// 控制中心：一整块液态玻璃窗口，三页分别是小组件、外观、通用。
/// 页内控件都是同一套玻璃膜材质（抓屏层只做窗口这一层）。
/// </summary>
public sealed class ControlCenterWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly WidgetManager _manager;
    private readonly GlassChrome _chrome;
    private readonly GlassSegmented _tabs;
    private readonly Grid _pageHost = new();
    private readonly ScrollViewer[] _pages = new ScrollViewer[3];
    private readonly TextBlock _status = new();
    private readonly List<(WidgetId Id, GlassToggle Toggle)> _widgetToggles = new();
    private readonly List<GlassCardButton> _presetCards = new();
    private readonly Dictionary<string, GlassSlider> _sliders = new();
    private readonly Dictionary<string, TextBlock> _sliderValues = new();
    private readonly List<(string Tint, GlassButton Button)> _tintButtons = new();
    private readonly UpdateService _updateService = new();
    private GlassButton? _updateButton;
    private TextBlock? _updateStatus;
    private string? _latestUrl;
    private string? _latestTag;
    private bool _syncing;

    public ControlCenterWindow(AppSettings settings, SettingsStore store, WidgetManager manager)
    {
        _settings = settings;
        _store = store;
        _manager = manager;

        Width = 520;
        Height = 612;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 控制中心";

        _chrome = new GlassChrome(this, settings, 30, new Thickness(26, 22, 26, 18));
        _chrome.Glass.IdleIntervalMs = 800;
        Content = _chrome.Root;

        _tabs = new GlassSegmented
        {
            Items = new[] { "小组件", "外观", "通用" },
            SelectedIndex = 0,
            Height = 42,
            Margin = new Thickness(0, 16, 0, 14),
        };
        System.Windows.Automation.AutomationProperties.SetName(_tabs, "页面切换");
        _tabs.SelectionChanged += (_, _) => ShowPage(_tabs.SelectedIndex);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = BuildHeader();
        var footer = BuildFooter();
        Grid.SetRow(header, 0);
        Grid.SetRow(_tabs, 1);
        Grid.SetRow(_pageHost, 2);
        Grid.SetRow(footer, 3);
        root.Children.Add(header);
        root.Children.Add(_tabs);
        root.Children.Add(_pageHost);
        root.Children.Add(footer);

        _chrome.Content.Children.Add(root);

        BuildPages();
        ShowPage(0);
        UpdateStatus();
        _manager.Changed += (_, _) => SyncWidgetToggles();

        Loaded += (_, _) =>
        {
            _chrome.Activate(_settings);
            UpdateStatus();
        };
        Closing += (_, e) =>
        {
            if (App.Exiting) return;
            e.Cancel = true;
            Hide();
        };
    }

    private UIElement BuildHeader()
    {
        var header = new Grid { Height = 42, Background = Brushes.Transparent };
        header.MouseLeftButtonDown += (_, e) =>
        {
            try { DragMove(); } catch { }
            e.Handled = true;
        };

        var logo = new IconView
        {
            Kind = IconKind.Logo,
            Width = 30,
            Height = 30,
            Stroke = Palette.Primary,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = Ui.Label("Liquid Widget", 16.5, Palette.Primary, FontWeights.SemiBold);
        var subtitle = Ui.Label("桌面小组件 · 液态玻璃", 10.5, Palette.Tertiary);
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
        Grid.SetColumn(logo, 0);
        Grid.SetColumn(titleStack, 1);
        Grid.SetColumn(close, 2);
        header.Children.Add(logo);
        header.Children.Add(titleStack);
        header.Children.Add(close);
        return header;
    }

    private UIElement BuildFooter()
    {
        var footer = new Grid { Height = 34, Margin = new Thickness(0, 8, 0, 0) };
        var line = Ui.Line(Palette.Stroke);
        line.VerticalAlignment = VerticalAlignment.Top;
        _status.FontSize = 10.5;
        _status.VerticalAlignment = VerticalAlignment.Bottom;
        var version = Ui.Label("v" + Program.VersionText, 10, Palette.Tertiary);
        version.HorizontalAlignment = HorizontalAlignment.Right;
        version.VerticalAlignment = VerticalAlignment.Bottom;
        footer.Children.Add(line);
        footer.Children.Add(_status);
        footer.Children.Add(version);
        return footer;
    }

    private InkPalette Palette => _chrome.Ink;

    private void BuildPages()
    {
        _widgetToggles.Clear();
        _presetCards.Clear();
        _sliders.Clear();
        _sliderValues.Clear();
        _tintButtons.Clear();
        _pageHost.Children.Clear();

        var widgets = BuildWidgetsPage();
        var look = BuildLookPage();
        var general = BuildGeneralPage();

        for (int i = 0; i < 3; i++)
        {
            var scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Focusable = false,
                Content = i switch { 0 => widgets, 1 => look, _ => general },
            };
            _pages[i] = scroller;
            _pageHost.Children.Add(scroller);
        }
    }

    private void ShowPage(int index)
    {
        for (int i = 0; i < _pages.Length; i++)
        {
            if (_pages[i] is null) continue;
            _pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_tabs.SelectedIndex != index) _tabs.SelectedIndex = index;
    }

    /// <summary>供自检/自动化切换页签。</summary>
    public void SelectTab(int index) => ShowPage(Math.Clamp(index, 0, 2));

    private StackPanel NewPage(string heading, string hint)
    {
        var page = new StackPanel { Margin = new Thickness(0, 0, 2, 6) };
        page.Children.Add(Ui.Label(heading, 15.5, Palette.Primary, FontWeights.SemiBold));
        var hintBlock = Ui.Label(hint, 10.5, Palette.Tertiary);
        hintBlock.TextWrapping = TextWrapping.Wrap;
        hintBlock.Margin = new Thickness(0, 4, 0, 14);
        page.Children.Add(hintBlock);
        return page;
    }

    private StackPanel BuildWidgetsPage()
    {
        var page = NewPage("小组件", "选择要显示在桌面上的卡片。拖动卡片空白处移动，右键卡片回到这里。");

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

    private StackPanel BuildLookPage()
    {
        var page = NewPage("视觉搭配", "三套搭配的手感完全一致，只差反光强度与显现时机；换一套不会改动你调过的滑杆。");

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
        page.Children.Add(BuildSlider("blur", "模糊", 0, 1, material.Blur, v => v.ToString("0.00")));
        page.Children.Add(BuildSlider("refraction", "折射", 0, 60, material.Refraction, v => v.ToString("0")));
        page.Children.Add(BuildSlider("edge", "边沿", 4, 40, material.Edge, v => v.ToString("0")));
        page.Children.Add(BuildSlider("highlight", "高光", 0, 1.2, material.Highlight, v => v.ToString("0.00")));
        page.Children.Add(BuildSlider("dispersion", "色散", 0, 0.6, material.Dispersion, v => v.ToString("0.00")));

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

        page.Children.Add(BuildToggleRow("夜间收敛高光", "19:00–07:00 自动把反光收 0.12，白天恢复；不重置其他参数。", _settings.ThemeFollow, value =>
        {
            _settings.ThemeFollow = value;
            _store.SaveSoon();
            _manager.ApplyAppearance();
            UpdateStatus();
        }));

        var note = Ui.Label("色散只在模糊低于 0.25 时可见；模糊越高，边沿的彩色错位越少。", 10, Palette.Tertiary);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 14, 0, 0);
        page.Children.Add(note);
        return page;
    }

    private Grid BuildSlider(string key, string label, double min, double max, double value, Func<double, string> format)
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });

        var name = Ui.Label(label, 11, Palette.Secondary);
        var valueText = Ui.Label(format(value), 11, Palette.Primary, FontWeights.Medium);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;

        var top = new Grid();
        top.Children.Add(name);
        top.Children.Add(valueText);

        var slider = new GlassSlider
        {
            Minimum = min,
            Maximum = max,
            Value = Math.Clamp(value, min, max),
            SmallChange = (max - min) / 100,
            LargeChange = (max - min) / 10,
            Height = 28,
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        slider.ValueChanged += (_, e) =>
        {
            valueText.Text = format(e.NewValue);
            if (_syncing) return;
            _settings.Custom = true;
            ApplyCustomValue(key, e.NewValue);
            _store.SaveSoon();
            _manager.ApplyAppearance();
            UpdateLookUi();
        };

        Grid.SetRow(top, 0);
        Grid.SetRow(slider, 1);
        panel.Children.Add(top);
        panel.Children.Add(slider);
        _sliders[key] = slider;
        _sliderValues[key] = valueText;
        return panel;
    }

    private void ApplyCustomValue(string key, double value)
    {
        switch (key)
        {
            case "blur": _settings.Blur = value; break;
            case "refraction": _settings.Refraction = value; break;
            case "edge": _settings.Edge = value; break;
            case "highlight": _settings.Highlight = value; break;
            case "dispersion": _settings.Dispersion = value; break;
        }
    }

    private void ChooseStyle(int style)
    {
        _settings.Style = style;
        _settings.Custom = false;
        _store.SaveSoon();
        _manager.ApplyAppearance();
        SyncSliders();
        UpdateLookUi();
        UpdateStatus();
    }

    private void ChooseTint(string tint)
    {
        _settings.Tint = tint;
        _store.SaveSoon();
        _manager.ApplyAppearance();
        UpdateLookUi();
    }

    private void SyncSliders()
    {
        var material = GlassLook.Preset(_settings.Style);
        material.Tint = GlassLook.TintValue(_settings.Tint);
        _syncing = true;
        SetSlider("blur", material.Blur);
        SetSlider("refraction", material.Refraction);
        SetSlider("edge", material.Edge);
        SetSlider("highlight", material.Highlight);
        SetSlider("dispersion", material.Dispersion);
        _syncing = false;
    }

    private void SetSlider(string key, double value)
    {
        if (!_sliders.TryGetValue(key, out var slider)) return;
        slider.Value = Math.Clamp(value, slider.Minimum, slider.Maximum);
        if (_sliderValues.TryGetValue(key, out var text))
            text.Text = key switch
            {
                "blur" => value.ToString("0.00"),
                "highlight" => value.ToString("0.00"),
                "dispersion" => value.ToString("0.00"),
                _ => value.ToString("0"),
            };
    }

    private void UpdateLookUi()
    {
        for (int i = 0; i < _presetCards.Count; i++)
            _presetCards[i].Selected = !_settings.Custom && _settings.Style == i + 1;

        foreach (var (tint, button) in _tintButtons)
            button.Variant = _settings.Tint == tint ? GlassButtonVariant.Primary : GlassButtonVariant.Default;
        UpdateStatus();
    }

    private StackPanel BuildGeneralPage()
    {
        var page = NewPage("通用", "这里放行为类开关。所有改动即时生效并写入本地配置。");

        page.Children.Add(BuildToggleRow("始终置顶", "让卡片浮在所有窗口上方，方便随时看时间与占用。", _settings.Topmost, value =>
        {
            _settings.Topmost = value;
            _store.SaveSoon();
            _manager.ApplyAll();
        }));

        page.Children.Add(BuildToggleRow("开机自启", "登录 Windows 后自动启动 Liquid Widget（写入当前用户启动项）。", _settings.RunAtStartup, value =>
        {
            bool ok = Native.SetAutoStart(value);
            _settings.RunAtStartup = value && ok;
            _store.SaveSoon();
            if (!ok) UpdateStatus("无法写入启动项，请检查权限。");
        }));

        page.Children.Add(BuildToggleRow("全局快捷键", $"{App.HotKeyText} 快速显示/隐藏全部卡片，不改变各组件的启用状态。", _settings.HotkeyEnabled, value =>
        {
            _settings.HotkeyEnabled = value;
            _store.SaveSoon();
            App.SetHotKeyEnabled(value);
            UpdateStatus(value ? $"快捷键已启用：{App.HotKeyText}" : "快捷键已关闭");
        }));

        page.Children.Add(BuildToggleRow("排除出屏幕捕获", "真实折射的前提：窗口从截图/录屏里挖掉。关闭后卡片改用不透明外观，截图可见。", _settings.ExcludeFromCapture, value =>
        {
            _settings.ExcludeFromCapture = value;
            _store.SaveSoon();
            _manager.ApplyAll();
            UpdateStatus();
        }));

        page.Children.Add(BuildToggleRow("全屏自动隐藏", "前台是全屏视频/游戏时自动收起卡片，退出全屏后恢复。", _settings.AutoHideFullscreen, value =>
        {
            _settings.AutoHideFullscreen = value;
            _store.SaveSoon();
            UpdateStatus(value ? "全屏时将自动收起卡片" : "已关闭全屏自动隐藏");
        }));

        var cityTitle = Ui.Label("天气城市", 13, Palette.Primary, FontWeights.SemiBold);
        cityTitle.Margin = new Thickness(0, 18, 0, 2);
        page.Children.Add(cityTitle);
        var cityHint = Ui.Label("输入城市名后按回车或点保存，用 Open-Meteo 免密钥接口取数。", 10, Palette.Tertiary);
        cityHint.TextWrapping = TextWrapping.Wrap;
        cityHint.Margin = new Thickness(0, 0, 0, 8);
        page.Children.Add(cityHint);
        page.Children.Add(BuildCityRow());
        page.Children.Add(BuildPomodoroSection());

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 18, 0, 0) };
        var reset = new GlassButton { Text = "复位卡片位置", Height = 34 };
        reset.Click += (_, _) =>
        {
            _manager.ResetWidgetPositions();
            UpdateStatus("卡片已回到默认位置。");
        };
        var folder = new GlassButton
        {
            Text = "打开配置目录",
            Icon = IconKind.Folder,
            Height = 34,
            Margin = new Thickness(10, 0, 0, 0),
            Variant = GlassButtonVariant.Ghost,
        };
        folder.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", SettingsStore.FolderPath) { UseShellExecute = true }); }
            catch { }
        };
        actions.Children.Add(reset);
        actions.Children.Add(folder);
        page.Children.Add(actions);

        var updateRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        _updateButton = new GlassButton { Text = "检查更新", Height = 34 };
        _updateButton.Click += async (_, _) => await HandleUpdateClickAsync();
        var exportButton = new GlassButton
        {
            Text = "导出配置",
            Height = 34,
            Margin = new Thickness(10, 0, 0, 0),
            Variant = GlassButtonVariant.Ghost,
        };
        exportButton.Click += (_, _) => ExportSettings();
        var importButton = new GlassButton
        {
            Text = "导入配置",
            Height = 34,
            Margin = new Thickness(10, 0, 0, 0),
            Variant = GlassButtonVariant.Ghost,
        };
        importButton.Click += (_, _) => ImportSettings();
        updateRow.Children.Add(_updateButton);
        updateRow.Children.Add(exportButton);
        updateRow.Children.Add(importButton);
        page.Children.Add(updateRow);

        _updateStatus = Ui.Label("从 GitHub 检查正式版更新", 10, Palette.Tertiary);
        _updateStatus.TextWrapping = TextWrapping.Wrap;
        _updateStatus.Margin = new Thickness(0, 6, 0, 0);
        page.Children.Add(_updateStatus);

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

    private Grid BuildToggleRow(string title, string description, bool value, Action<bool> setter)
    {
        var row = new Grid { Height = 62, Margin = new Thickness(0, 0, 0, 10) };
        row.Children.Add(new GlassSurface { CornerRadius = 18 });

        var inner = new Grid { Margin = new Thickness(16, 10, 14, 10) };
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Ui.Label(title, 12.5, Palette.Primary, FontWeights.Medium));
        var desc = Ui.Label(description, 10, Palette.Tertiary);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.Margin = new Thickness(0, 2, 10, 0);
        text.Children.Add(desc);

        var toggle = new GlassToggle { IsChecked = value, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(toggle, title);
        toggle.Checked += (_, _) => { if (!_syncing) setter(true); };
        toggle.Unchecked += (_, _) => { if (!_syncing) setter(false); };

        Grid.SetColumn(text, 0);
        Grid.SetColumn(toggle, 1);
        inner.Children.Add(text);
        inner.Children.Add(toggle);
        row.Children.Add(inner);
        return row;
    }

    private Grid BuildCityRow()
    {
        var row = new Grid { Height = 38 };
        row.Children.Add(new GlassSurface { CornerRadius = 19 });

        var box = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(_settings.City) ? "北京" : _settings.City,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 0, 8, 0),
            FontSize = 12.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            CaretBrush = Palette.Accent,
            SelectionBrush = Palette.Accent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 84, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(box, "天气城市");

        var save = new GlassButton
        {
            Text = "保存",
            Height = 30,
            Pad = 12,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        save.Click += (_, _) =>
        {
            _manager.SetCity(box.Text);
            UpdateStatus("天气城市已更新。");
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            _manager.SetCity(box.Text);
            UpdateStatus("天气城市已更新。");
            e.Handled = true;
        };

        row.Children.Add(box);
        row.Children.Add(save);
        return row;
    }

    public void RefreshFromSettings()
    {
        BuildPages();
        ShowPage(_tabs.SelectedIndex);
        UpdateLookUi();
        UpdateStatus();
        if (IsLoaded) _chrome.Activate(_settings);
    }

    public void ApplyAppearance()
    {
        _chrome.Glass.Material = GlassLook.Create(_settings);
        UpdateStatus();
    }

    private StackPanel BuildPomodoroSection()
    {
        var panel = new StackPanel();
        var title = Ui.Label("番茄钟时长", 13, Palette.Primary, FontWeights.SemiBold);
        title.Margin = new Thickness(0, 18, 0, 2);
        var hint = Ui.Label("专注与休息的分钟数，改动会通知已打开的番茄钟卡片。", 10, Palette.Tertiary);
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(0, 0, 0, 8);
        panel.Children.Add(title);
        panel.Children.Add(hint);

        panel.Children.Add(BuildNumberSlider("专注", 5, 90, _settings.PomodoroFocus, value =>
        {
            _settings.PomodoroFocus = value;
            _store.SaveSoon();
            _manager.ApplyPomodoroSettings();
        }));
        panel.Children.Add(BuildNumberSlider("休息", 1, 30, _settings.PomodoroBreak, value =>
        {
            _settings.PomodoroBreak = value;
            _store.SaveSoon();
            _manager.ApplyPomodoroSettings();
        }));

        panel.Children.Add(BuildToggleRow("自动开始下一轮", "专注结束自动进入休息，休息结束自动开始专注。", _settings.PomodoroAutoStart, value =>
        {
            _settings.PomodoroAutoStart = value;
            _store.SaveSoon();
            _manager.ApplyPomodoroSettings();
        }));
        return panel;
    }

    private Grid BuildNumberSlider(string label, int min, int max, int value, Action<int> setter)
    {
        var panel = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });

        var name = Ui.Label(label, 11, Palette.Secondary);
        var valueText = Ui.Label($"{value} 分钟", 11, Palette.Primary, FontWeights.Medium);
        valueText.HorizontalAlignment = HorizontalAlignment.Right;

        var top = new Grid();
        top.Children.Add(name);
        top.Children.Add(valueText);

        var slider = new GlassSlider
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            SmallChange = 1,
            LargeChange = 5,
            Height = 28,
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, label + "时长");
        slider.ValueChanged += (_, e) =>
        {
            int minutes = (int)Math.Round(e.NewValue);
            valueText.Text = $"{minutes} 分钟";
            if (_syncing) return;
            setter(minutes);
        };

        Grid.SetRow(top, 0);
        Grid.SetRow(slider, 1);
        panel.Children.Add(top);
        panel.Children.Add(slider);
        return panel;
    }

    private async Task HandleUpdateClickAsync()
    {
        if (_latestUrl is not null)
        {
            OpenUrl(_latestUrl);
            return;
        }

        if (_updateButton is null || _updateStatus is null) return;
        _updateButton.IsEnabled = false;
        _updateStatus.Text = "正在检查更新…";

        var latest = await _updateService.GetLatestAsync();
        _updateButton.IsEnabled = true;
        if (latest is null)
        {
            _updateStatus.Text = "检查失败（网络或 GitHub 不可用），稍后再试。";
            return;
        }

        var (tag, url) = latest.Value;
        if (UpdateService.IsNewer(Program.VersionText, tag))
        {
            _latestTag = tag;
            _latestUrl = url;
            _updateStatus.Text = $"发现 {tag}（当前 {Program.VersionText}），点击「下载更新」打开 Release。";
            _updateButton.Text = "下载更新";
        }
        else
        {
            _updateStatus.Text = $"已是最新版本（{Program.VersionText}）。";
        }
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
        _chrome.Glass.IdleIntervalMs = 800;
        _chrome.Glass.RequestRedraw();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        _chrome.Glass.IdleIntervalMs = 4000;
    }
}
