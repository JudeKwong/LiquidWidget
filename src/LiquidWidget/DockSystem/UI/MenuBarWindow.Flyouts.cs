using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.DockSystem.Services;

namespace LiquidWidget.DockSystem.UI;

/// <summary>
/// 菜单栏右侧状态项的可点击面板：后台应用（后台窗口列表）、电池、网络、搜索、控制中心、日历。
/// 每个面板都是圆角 + 液态玻璃的 ContextMenu（复用 <see cref="GlassMenuStyler"/>），
/// 点击菜单栏右侧对应的按钮 / 日期 / 时钟时打开。
/// </summary>
public partial class MenuBarWindow
{
    private ContextMenu? _calendarMenu, _batteryMenu, _networkMenu, _controlCenterMenu, _backgroundAppsMenu;
    private ContextMenu? _monitorMenu, _weatherMenu, _volumeMenu, _bluetoothMenu;
    private MenuItem? _calendarHost, _batteryHost, _networkHost, _controlCenterHost, _backgroundAppsHost;
    private MenuItem? _monitorHost, _weatherHost, _volumeHost, _bluetoothHost;
    private readonly Dictionary<ContextMenu, DateTime> _flyoutWarmAt = new();
    private DockAppsWindow? _searchWindow;

    private bool IsZh => (Localization.CurrentLanguage ?? "zh-CN").StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    private TextBlock FlyLabel(string text, double size = 12.5, bool bold = false, double opacity = 1.0) => new()
    {
        Text = text,
        Foreground = _textBrush,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Opacity = opacity,
    };

    private Button FlyButton(string text, Action click)
    {
        var b = new Button
        {
            Content = text,
            Style = (Style)FindResource("MenuBarButton"),
            Foreground = _textBrush,
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 2),
            Cursor = Cursors.Hand,
            Focusable = false,
        };
        b.Click += (_, _) => click();
        return b;
    }

    private ContextMenu EnsureFlyout(ref ContextMenu? menu, ref MenuItem? host, Button anchor)
    {
        if (menu is null)
        {
            menu = GlassMenuStyler.CreateMenu(_settings, IsDarkTheme(), out var glass);
            _menus.Add(menu);
            _menuGlasses.Add(glass);
            host = new MenuItem { StaysOpenOnClick = true, Focusable = false };
            menu.Items.Add(host);
            anchor.ContextMenu = menu;
        }
        return menu;
    }

    private void ShowFlyout(ref ContextMenu? menu, ref MenuItem? host, Button anchor, Func<FrameworkElement> build)
    {
        EnsureFlyout(ref menu, ref host, anchor);
        FrameworkElement content;
        var maxAge = ReferenceEquals(menu, _networkMenu) || ReferenceEquals(menu, _backgroundAppsMenu)
            ? TimeSpan.FromSeconds(20)
            : TimeSpan.FromSeconds(5);
        if (host!.Header is FrameworkElement warmed
            && _flyoutWarmAt.TryGetValue(menu!, out var warmedAt)
            && DateTime.UtcNow - warmedAt <= maxAge)
        {
            content = warmed;
            _flyoutWarmAt.Remove(menu!);
        }
        else
        {
            content = build();
            host.Header = content;
        }
        menu!.PlacementTarget = anchor;
        menu.Placement = PlacementMode.Bottom;
        var width = double.IsFinite(content.Width) && content.Width > 0 ? content.Width : 260;
        // 这些按钮都在右侧：让面板右缘与按钮右缘对齐（WPF 会自动把面板推回屏幕内）。
        menu.HorizontalOffset = -Math.Max(0, width + 30 - anchor.ActualWidth);
        menu.VerticalOffset = 3;
        _activeMenu = menu;
        _activeMenuAnchor = anchor;
        _menuMouseWasDown = IsAnyMouseButtonDown();
        menu.IsOpen = true;
    }

    private void PutWarmContent(ContextMenu menu, MenuItem host, FrameworkElement content)
    {
        host.Header = content;
        _flyoutWarmAt[menu] = DateTime.UtcNow;
    }

    /// <summary>鼠标悬停到菜单栏按钮上时预先构建该按钮的详情面板，点击时直接显示。</summary>
    private void WarmFlyoutForButton(Button anchor)
    {
        if (!IsLoaded) return;
        try
        {
            if (ReferenceEquals(anchor, BtnDate) || ReferenceEquals(anchor, BtnClock))
            {
                EnsureFlyout(ref _calendarMenu, ref _calendarHost, BtnDate);
                PutWarmContent(_calendarMenu!, _calendarHost!, BuildCalendarContent());
            }
            else if (ReferenceEquals(anchor, BtnBattery))
            {
                EnsureFlyout(ref _batteryMenu, ref _batteryHost, BtnBattery);
                PutWarmContent(_batteryMenu!, _batteryHost!, BuildBatteryContent());
            }
            else if (ReferenceEquals(anchor, BtnNetwork))
            {
                EnsureFlyout(ref _networkMenu, ref _networkHost, BtnNetwork);
                PutWarmContent(_networkMenu!, _networkHost!, BuildNetworkContent());
            }
            else if (ReferenceEquals(anchor, BtnControlCenter))
            {
                EnsureFlyout(ref _controlCenterMenu, ref _controlCenterHost, BtnControlCenter);
                PutWarmContent(_controlCenterMenu!, _controlCenterHost!, BuildControlCenterContent());
            }
            else if (ReferenceEquals(anchor, BtnVolume))
            {
                EnsureFlyout(ref _volumeMenu, ref _volumeHost, BtnVolume);
                PutWarmContent(_volumeMenu!, _volumeHost!, BuildVolumeContent());
            }
            else if (ReferenceEquals(anchor, BtnBluetooth))
            {
                EnsureFlyout(ref _bluetoothMenu, ref _bluetoothHost, BtnBluetooth);
                PutWarmContent(_bluetoothMenu!, _bluetoothHost!, BuildBluetoothContent());
            }
            else if (ReferenceEquals(anchor, BtnMonitor))
            {
                EnsureFlyout(ref _monitorMenu, ref _monitorHost, BtnMonitor);
                PutWarmContent(_monitorMenu!, _monitorHost!, BuildMonitorContent());
            }
            else if (ReferenceEquals(anchor, BtnWeather))
            {
                EnsureFlyout(ref _weatherMenu, ref _weatherHost, BtnWeather);
                PutWarmContent(_weatherMenu!, _weatherHost!, BuildWeatherContent());
            }
            else if (ReferenceEquals(anchor, BtnBackgroundApps))
            {
                EnsureFlyout(ref _backgroundAppsMenu, ref _backgroundAppsHost, BtnBackgroundApps);
                PutWarmContent(_backgroundAppsMenu!, _backgroundAppsHost!, BuildBackgroundAppsContent());
            }
        }
        catch { /* 预加载失败时点击仍会按需构建 */ }
    }

    /// <summary>菜单栏显示后空闲时一次性创建所有弹出菜单并预热模板；Wi‑Fi 列表也会提前扫描。</summary>
    private void PreloadFlyouts()
    {
        if (!IsLoaded) return;
        EnsureFlyout(ref _calendarMenu, ref _calendarHost, BtnDate);
        EnsureFlyout(ref _batteryMenu, ref _batteryHost, BtnBattery);
        EnsureFlyout(ref _networkMenu, ref _networkHost, BtnNetwork);
        EnsureFlyout(ref _controlCenterMenu, ref _controlCenterHost, BtnControlCenter);
        EnsureFlyout(ref _volumeMenu, ref _volumeHost, BtnVolume);
        EnsureFlyout(ref _bluetoothMenu, ref _bluetoothHost, BtnBluetooth);
        EnsureFlyout(ref _monitorMenu, ref _monitorHost, BtnMonitor);
        EnsureFlyout(ref _weatherMenu, ref _weatherHost, BtnWeather);
        EnsureFlyout(ref _backgroundAppsMenu, ref _backgroundAppsHost, BtnBackgroundApps);

        foreach (var menu in _menus) menu.ApplyTemplate();

        // 悬停 / 点击时都有内容可显示；Wi‑Fi 扫描现在就开始，结果直接写进已经预热的面板。
        PutWarmContent(_networkMenu!, _networkHost!, BuildNetworkContent());
    }

    /// <summary>诊断：返回已创建 / 已预热 / 已绑定模板的详情面板数量。</summary>
    internal string ProbeFlyouts()
    {
        var attached = 0;
        foreach (var menu in _menus)
            if (menu.Template is not null) attached++;
        return $"menus={_menus.Count} templated={attached} warm={_flyoutWarmAt.Count} "
            + $"networkWarm={_networkHost?.Header is FrameworkElement}";
    }

    internal bool ProbeOpenNetworkFlyout()
    {
        BtnNetwork.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        return _activeMenu?.IsOpen == true;
    }

    internal bool ProbeActiveMenuOpen => _activeMenu?.IsOpen == true;

    // ── 日历（日期 / 时钟） ─────────────────────────────────────

    private void CalendarButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _calendarMenu, ref _calendarHost, b, BuildCalendarContent);
    }

    private FrameworkElement BuildCalendarContent()
    {
        var now = DateTime.Now;
        var root = new StackPanel { Width = 262 };
        root.Children.Add(FlyLabel(IsZh ? now.ToString("yyyy年M月") : now.ToString("MMMM yyyy"), 14, true));
        root.Children.Add(FlyLabel(IsZh ? now.ToString("M月d日 dddd") : now.ToString("dddd, MMM d"), 11.5, false, 0.65));

        var grid = new UniformGrid { Columns = 7, Rows = 6, Margin = new Thickness(0, 8, 0, 0) };
        var names = IsZh ? new[] { "一", "二", "三", "四", "五", "六", "日" } : new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };
        foreach (var n in names)
        {
            grid.Children.Add(new TextBlock
            {
                Text = n,
                Foreground = _textBrush,
                Opacity = 0.55,
                FontSize = 10.5,
                TextAlignment = TextAlignment.Center,
                Padding = new Thickness(0, 2, 0, 4),
            });
        }

        var today = DateTime.Today;
        var first = new DateTime(today.Year, today.Month, 1);
        var offset = ((int)first.DayOfWeek + 6) % 7; // 周一为一周的开始
        var days = DateTime.DaysInMonth(today.Year, today.Month);
        for (var i = 0; i < 42; i++)
        {
            var day = i - offset + 1;
            if (day < 1 || day > days) { grid.Children.Add(new Border()); continue; }
            var isToday = day == today.Day;
            grid.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = isToday ? _theme.AccentBrush : new SolidColorBrush(Colors.Transparent),
                Height = 28,
                Child = new TextBlock
                {
                    Text = day.ToString(),
                    Foreground = isToday ? Brushes.White : _textBrush,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
        root.Children.Add(grid);
        return root;
    }

    // ── 电池 ───────────────────────────────────────────────────

    private void BatteryButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _batteryMenu, ref _batteryHost, b, BuildBatteryContent);
    }

    private FrameworkElement BuildBatteryContent()
    {
        var root = new StackPanel { Width = 250 };
        root.Children.Add(FlyLabel(IsZh ? "电池" : "Battery", 13.5, true));
        root.Children.Add(FlyLabel(_hasBattery && _batteryPercent >= 0 ? $"{_batteryPercent}%" : "—", 26, true));
        string status;
        if (!_hasBattery) status = IsZh ? "未检测到电池（可能是台式机）" : "No battery detected";
        else if (_batteryCharging) status = IsZh ? "已接通电源 · 正在充电" : "Plugged in · Charging";
        else status = IsZh ? "使用电池" : "On battery";
        root.Children.Add(FlyLabel(status, 12, false, 0.75));
        root.Children.Add(FlyButton(IsZh ? "电源和电池设置…" : "Power & battery settings…", () => OpenUrl("ms-settings:batterysaver")));
        return root;
    }

    // ── 网络 ───────────────────────────────────────────────────

    private void NetworkButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _networkMenu, ref _networkHost, b, BuildNetworkContent);
    }

    private FrameworkElement BuildNetworkContent()
    {
        var root = new StackPanel { Width = 280 };
        root.Children.Add(FlyLabel(IsZh ? "网络" : "Network", 13.5, true));
        Button? wifiToggle = null;
        string WifiLabel() => $"Wi‑Fi：{(QuickSwitchService.IsWifiOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}";
        wifiToggle = FlyButton(WifiLabel(), async () =>
        {
            wifiToggle!.IsEnabled = false;
            await QuickSwitchService.SetRadioAsync(false, !QuickSwitchService.IsWifiOn);
            wifiToggle.Content = FlyLabel(WifiLabel(), 12);
            wifiToggle.IsEnabled = true;
        });
        root.Children.Add(wifiToggle);
        _ = QuickSwitchService.RefreshRadiosAsync().ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() =>
        {
            try { wifiToggle.Content = FlyLabel(WifiLabel(), 12); } catch { }
        })), TaskScheduler.Default);
        var online = false;
        try { online = NetworkInterface.GetIsNetworkAvailable(); } catch { }
        root.Children.Add(FlyLabel(online ? (IsZh ? "已连接" : "Connected") : (IsZh ? "未连接" : "Not connected"), 12, false, 0.85));

        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces()
                         .Where(n => n.OperationalStatus == OperationalStatus.Up
                                     && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                                     && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                         .Take(3))
            {
                var type = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211
                    ? "Wi‑Fi"
                    : ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                        ? (IsZh ? "以太网" : "Ethernet")
                        : ni.NetworkInterfaceType.ToString();
                root.Children.Add(FlyLabel($"{type} · {ni.Name}", 11.5, false, 0.7));
            }
        }
        catch { /* 忽略 */ }

        var wifiInfo = FlyLabel(IsZh ? "正在读取 Wi‑Fi 信息…" : "Reading Wi‑Fi info…", 11, false, 0.6);
        root.Children.Add(wifiInfo);
        var wifiList = new StackPanel();
        root.Children.Add(wifiList);

        // netsh 查询可能要几百毫秒到几秒（Wi‑Fi 服务未运行 / 正在扫描）：放到后台线程，不阻塞面板弹出与悬停切换。
        _ = Task.Run(() => (TryGetCurrentWifiSsid(), TryGetWifiNetworks())).ContinueWith(task =>
        {
            if (!task.IsCompletedSuccessfully) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    wifiInfo.Visibility = Visibility.Collapsed;
                    var (ssid, networks) = task.Result;
                    if (!string.IsNullOrWhiteSpace(ssid))
                        wifiList.Children.Add(FlyLabel(IsZh ? $"当前 Wi‑Fi：{ssid}" : $"Wi‑Fi: {ssid}", 12, false, 0.9));
                    if (networks.Count > 0)
                    {
                        wifiList.Children.Add(FlyLabel(IsZh ? "可用网络（点击连接）" : "Available networks (click to join)", 11.5, true, 0.75));
                        foreach (var ssidName in networks.Take(8))
                        {
                            var target = ssidName;
                            wifiList.Children.Add(FlyButton(target, () => ConnectWifi(target)));
                        }
                    }
                    else
                    {
                        wifiList.Children.Add(FlyLabel(IsZh ? "没有可用的 Wi‑Fi 网络列表（无线服务未运行或没有无线网卡）。" : "No Wi‑Fi network list available.", 11, false, 0.6));
                    }
                }
                catch { /* 面板可能已关闭 */ }
            }));
        }, TaskScheduler.Default);

        root.Children.Add(FlyButton(IsZh ? "网络和 Internet 设置…" : "Network & Internet settings…", () => OpenUrl("ms-settings:network-wifi")));
        return root;
    }

    private static string RunNetsh(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c chcp 65001>nul & netsh {args}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p is null) return string.Empty;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(3000);
            return output;
        }
        catch { return string.Empty; }
    }

    private static string TryGetCurrentWifiSsid()
    {
        try
        {
            foreach (var line in RunNetsh("wlan show interfaces").Split('\n'))
            {
                var t = line.Trim();
                if (!t.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) || t.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase)) continue;
                var idx = t.IndexOf(':');
                if (idx < 0) continue;
                var value = t[(idx + 1)..].Trim();
                if (value.Length > 0) return value;
            }
        }
        catch { /* 忽略 */ }
        return string.Empty;
    }

    private static List<string> TryGetWifiNetworks()
    {
        var names = new List<string>();
        try
        {
            foreach (var line in RunNetsh("wlan show networks mode=bssid").Split('\n'))
            {
                var t = line.Trim();
                if (!t.StartsWith("SSID ", StringComparison.OrdinalIgnoreCase)) continue;
                var idx = t.IndexOf(':');
                if (idx < 0) continue;
                var value = t[(idx + 1)..].Trim();
                if (value.Length > 0 && !names.Contains(value)) names.Add(value);
            }
        }
        catch { /* 忽略 */ }
        return names;
    }

    private void ConnectWifi(string ssid)
    {
        try
        {
            Process.Start(new ProcessStartInfo("netsh", $"wlan connect name=\"{ssid.Replace("\"", string.Empty)}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }
        catch { /* 忽略 */ }
        _networkMenu!.IsOpen = false;
    }

    // ── 控制中心 ───────────────────────────────────────────────

    private void ControlCenterButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _controlCenterMenu, ref _controlCenterHost, b, BuildControlCenterContent);
    }

    private FrameworkElement BuildControlCenterContent()
    {
        var root = new StackPanel { Width = 292 };
        root.Children.Add(FlyLabel(IsZh ? "控制中心" : "Control Center", 13.5, true));
        _ = QuickSwitchService.RefreshRadiosAsync();

        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 8, 0, 4) };

        Button? wifi = null;
        wifi = FlyButton(string.Empty, async () =>
        {
            var target = !QuickSwitchService.IsWifiOn;
            wifi!.IsEnabled = false;
            await QuickSwitchService.SetRadioAsync(false, target);
            wifi.Content = FlyLabel($"Wi‑Fi：{(QuickSwitchService.IsWifiOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
            wifi.IsEnabled = true;
        });
        wifi.Content = FlyLabel($"Wi‑Fi：{(QuickSwitchService.IsWifiOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        grid.Children.Add(wifi);

        Button? bt = null;
        bt = FlyButton(string.Empty, async () =>
        {
            var target = !QuickSwitchService.IsBluetoothOn;
            bt!.IsEnabled = false;
            await QuickSwitchService.SetRadioAsync(true, target);
            bt.Content = FlyLabel($"蓝牙：{(QuickSwitchService.IsBluetoothOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
            bt.IsEnabled = true;
        });
        bt.Content = FlyLabel($"蓝牙：{(QuickSwitchService.IsBluetoothOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        grid.Children.Add(bt);

        Button? night = null;
        night = FlyButton(string.Empty, () =>
        {
            QuickSwitchService.ToggleNightMode();
            night!.Content = FlyLabel($"夜间模式：{(QuickSwitchService.IsNightMode ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        });
        night.Content = FlyLabel($"夜间模式：{(QuickSwitchService.IsNightMode ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        grid.Children.Add(night);

        Button? mute = null;
        mute = FlyButton(string.Empty, () =>
        {
            QuickSwitchService.ToggleMute();
            mute!.Content = FlyLabel($"静音：{(QuickSwitchService.IsMuted ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        });
        mute.Content = FlyLabel($"静音：{(QuickSwitchService.IsMuted ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        grid.Children.Add(mute);
        root.Children.Add(grid);

        root.Children.Add(FlyLabel(IsZh ? "音量" : "Volume", 11.5, true, 0.75));
        try
        {
            var slider = new Slider
            {
                Minimum = 0,
                Maximum = 100,
                Width = 262,
                Margin = new Thickness(0, 2, 0, 6),
                IsMoveToPointEnabled = true,
                Value = Math.Clamp((SystemVolume.GetVolume() ?? 0.5) * 100.0, 0, 100),
            };
            slider.ValueChanged += (_, args) =>
            {
                try { SystemVolume.SetVolume(Math.Clamp(args.NewValue / 100.0, 0, 1)); } catch { /* 忽略 */ }
            };
            root.Children.Add(slider);
        }
        catch { /* 忽略音量读取失败 */ }

        root.Children.Add(FlyButton(IsZh ? "Windows 设置…" : "Windows settings…", () => OpenUrl("ms-settings:")));
        root.Children.Add(FlyButton(IsZh ? "任务管理器" : "Task Manager", () => LaunchTool("taskmgr.exe")));
        return root;
    }

    // ── CPU / 内存监视（MyDockFinder 状态项） ────────────────────

    private void MonitorButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _monitorMenu, ref _monitorHost, b, BuildMonitorContent);
    }

    private static string FormatRate(double bytesPerSecond) => bytesPerSecond >= 1048576
        ? $"{bytesPerSecond / 1048576:0.0} MB/s"
        : bytesPerSecond >= 1024 ? $"{bytesPerSecond / 1024:0} KB/s" : $"{bytesPerSecond:0} B/s";

    private FrameworkElement BuildMonitorContent()
    {
        var root = new StackPanel { Width = 278 };
        root.Children.Add(FlyLabel(IsZh ? "系统监视" : "System monitor", 13.5, true));
        var sample = _lastSample;
        root.Children.Add(FlyLabel($"CPU：{sample.Cpu * 100:0}%   ·   {(IsZh ? "内存" : "Memory")}：{sample.Memory * 100:0}%", 12.5));
        root.Children.Add(FlyLabel($"{(IsZh ? "系统盘" : "System disk")}：{sample.Disk * 100:0}%", 12));
        root.Children.Add(FlyLabel($"{(IsZh ? "网络" : "Network")}  ↓ {FormatRate(sample.NetDownBytesPerSecond)}  ↑ {FormatRate(sample.NetUpBytesPerSecond)}", 12, false, 0.82));
        root.Children.Add(FlyLabel($"{(IsZh ? "已运行" : "Uptime")} {TimeSpan.FromSeconds(sample.UptimeSeconds):d\\d\\ hh\\:mm}", 11.5, false, 0.65));
        root.Children.Add(FlyButton(IsZh ? "打开任务管理器" : "Task Manager", () => LaunchTool("taskmgr.exe")));
        root.Children.Add(FlyButton(IsZh ? "打开 Windows 任务管理器性能页" : "Open Windows performance", () => LaunchTool("taskmgr.exe /7")));
        return root;
    }

    // ── 天气状态项（复用 AppSettings.Weather 缓存，后台刷新） ──────

    private void WeatherButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _weatherMenu, ref _weatherHost, b, BuildWeatherContent);
    }

    private FrameworkElement BuildWeatherContent()
    {
        var root = new StackPanel { Width = 268 };
        root.Children.Add(FlyLabel(IsZh ? "天气" : "Weather", 13.5, true));
        var w = _settings.Current.Weather;
        if (w is null)
        {
            root.Children.Add(FlyLabel(IsZh ? "正在获取天气…" : "Fetching weather…", 12, false, 0.7));
            if (!_weatherLoading)
            {
                _weatherRefreshAt = DateTime.MinValue;
                _weatherLoading = true;
                _ = RefreshWeatherAsync();
            }
            return root;
        }
        root.Children.Add(FlyLabel(string.IsNullOrWhiteSpace(w.Label) ? _settings.Current.City : w.Label, 12, false, 0.75));
        root.Children.Add(FlyLabel($"{w.Temperature:0}°C  ·  {(IsZh ? "体感" : "Feels")} {w.Apparent:0}°C", 18, true));
        root.Children.Add(FlyLabel($"{(IsZh ? "高" : "H")} {w.High:0}°  {(IsZh ? "低" : "L")} {w.Low:0}°  ·  {(IsZh ? "湿度" : "Humidity")} {w.Humidity:0}%", 12));
        root.Children.Add(FlyLabel($"{(IsZh ? "风" : "Wind")} {w.Wind:0} km/h{(w.Aqi > 0 ? $"  ·  AQI {w.Aqi} {w.AqiLabel}" : "")}", 12, false, 0.82));
        root.Children.Add(FlyLabel($"{(IsZh ? "更新" : "Updated")} {w.UpdatedAt}", 11, false, 0.55));
        root.Children.Add(FlyButton(IsZh ? "立即刷新" : "Refresh", () =>
        {
            _weatherRefreshAt = DateTime.MinValue;
            if (!_weatherLoading) { _weatherLoading = true; _ = RefreshWeatherAsync(); }
        }));
        return root;
    }

    // ── 系统音量状态项 ──────────────────────────────────────────

    private void VolumeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _volumeMenu, ref _volumeHost, b, BuildVolumeContent);
    }

    private FrameworkElement BuildVolumeContent()
    {
        var root = new StackPanel { Width = 286 };
        root.Children.Add(FlyLabel(IsZh ? "声音" : "Sound", 13.5, true));
        var status = FlyLabel(string.Empty, 12, false, 0.82);
        root.Children.Add(status);

        Button? mute = null;
        void RefreshState()
        {
            var volume = SystemVolume.GetVolume();
            var muted = SystemVolume.IsMuted();
            status.Text = volume is null
                ? (IsZh ? "音频服务不可用" : "Audio service unavailable")
                : muted ? (IsZh ? "已静音" : "Muted")
                : $"{(IsZh ? "音量" : "Volume")} {Math.Round(volume.Value * 100):0}%";
            if (mute is not null)
                mute.Content = FlyLabel($"{(IsZh ? "静音" : "Mute")}：{(muted ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}", 12);
        }
        mute = FlyButton(string.Empty, () =>
        {
            QuickSwitchService.ToggleMute();
            RefreshState();
        });
        RefreshState();
        root.Children.Add(mute);

        root.Children.Add(FlyLabel(IsZh ? "音量" : "Volume", 11.5, true, 0.7));
        var value = Math.Clamp((SystemVolume.GetVolume() ?? 0.5) * 100.0, 0, 100);
        var percent = FlyLabel($"{value:0}%", 11, false, 0.65);
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Width = 256,
            Margin = new Thickness(0, 2, 0, 2),
            IsMoveToPointEnabled = true,
            Value = value,
        };
        slider.ValueChanged += (_, args) =>
        {
            percent.Text = $"{args.NewValue:0}%";
            try { SystemVolume.SetVolume(Math.Clamp(args.NewValue / 100.0, 0, 1)); } catch { /* 忽略 */ }
            RefreshState();
        };
        root.Children.Add(slider);
        root.Children.Add(percent);

        var outputLabel = FlyLabel(string.Empty, 11.5, false, 0.72);
        var outputText = IsZh ? "输出设备" : "Output";
        void RefreshOutput(string? justSwitched = null)
        {
            if (!string.IsNullOrWhiteSpace(justSwitched))
            {
                outputLabel.Text = $"{outputText}：{justSwitched}";
                return;
            }
            var defaultEnd = SystemVolume.Endpoints().FirstOrDefault(e => e.IsDefault);
            outputLabel.Text = defaultEnd is null
                ? $"{(IsZh ? "输出设备：未检测到" : "Output: not detected")}"
                : $"{outputText}：{defaultEnd.Name}";
        }
        RefreshOutput();
        root.Children.Add(outputLabel);
        root.Children.Add(FlyButton(IsZh ? "切换输出设备" : "Switch output device", () =>
        {
            var switched = SystemVolume.CycleDefaultOutput();
            if (switched is null) outputLabel.Text = IsZh ? "没有其他可切换的播放设备。" : "No other playback device.";
            else RefreshOutput(switched);
        }));
        root.Children.Add(FlyButton(IsZh ? "声音设置…" : "Sound settings…", () => OpenUrl("ms-settings:sound")));
        return root;
    }

    // ── 蓝牙状态项 ──────────────────────────────────────────────

    private void BluetoothButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _bluetoothMenu, ref _bluetoothHost, b, BuildBluetoothContent);
    }

    private FrameworkElement BuildBluetoothContent()
    {
        var root = new StackPanel { Width = 270 };
        root.Children.Add(FlyLabel(IsZh ? "蓝牙" : "Bluetooth", 13.5, true));
        string Label() => $"{(IsZh ? "蓝牙" : "Bluetooth")}：{(QuickSwitchService.IsBluetoothOn ? (IsZh ? "开" : "On") : (IsZh ? "关" : "Off"))}";
        Button? toggle = null;
        toggle = FlyButton(Label(), async () =>
        {
            toggle!.IsEnabled = false;
            await QuickSwitchService.SetRadioAsync(true, !QuickSwitchService.IsBluetoothOn);
            toggle.Content = FlyLabel(Label(), 12);
            toggle.IsEnabled = true;
        });
        root.Children.Add(toggle);
        _ = QuickSwitchService.RefreshRadiosAsync().ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() =>
        {
            try { toggle.Content = FlyLabel(Label(), 12); } catch { }
        })), TaskScheduler.Default);
        root.Children.Add(FlyLabel(IsZh ? "管理已配对设备，或从设备发送 / 接收文件。" : "Manage paired devices or send / receive files.", 11.5, false, 0.68));
        root.Children.Add(FlyButton(IsZh ? "蓝牙和设备设置…" : "Bluetooth & devices settings…", () => OpenUrl("ms-settings:bluetooth")));
        root.Children.Add(FlyButton(IsZh ? "发送或接收文件…" : "Send or receive files…", () => LaunchTool("fsquirt.exe")));
        return root;
    }

    // ── 后台应用（托盘位置） ─────────────────────────────────────

    private void BackgroundAppsButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b) ShowFlyout(ref _backgroundAppsMenu, ref _backgroundAppsHost, b, BuildBackgroundAppsContent);
    }

    private FrameworkElement BuildBackgroundAppsContent()
    {
        var root = new StackPanel { Width = 370 };
        root.Children.Add(FlyLabel(IsZh ? "后台应用" : "Background apps", 13.5, true));

        List<RunningAppInfo> running;
        try { running = DockRunningApps.Enumerate(); } catch { running = new List<RunningAppInfo>(); }

        var shown = 0;
        foreach (var app in running)
        {
            var icon = DockAppInfo.GetIcon(app.ExePath);
            foreach (var window in app.Windows)
            {
                if (shown >= 16) break;
                var title = string.IsNullOrWhiteSpace(window.Title) ? app.Name : window.Title;
                if (title.Length > 46) title = title[..45] + "…";
                var handle = window.Handle;
                root.Children.Add(FlyAppButton(app.Name, title, icon, () =>
                {
                    DockAppLauncher.ActivateWindow(handle);
                    if (_backgroundAppsMenu is { } menu) menu.IsOpen = false;
                }));
                shown++;
            }
            if (shown >= 16) break;
        }
        if (shown == 0)
            root.Children.Add(FlyLabel(IsZh ? "没有正在运行的应用窗口。" : "No app windows are running.", 12, false, 0.7));
        return root;
    }

    private Button FlyAppButton(string appName, string title, ImageSource? icon, Action click)
    {
        var panel = new Grid { Width = 320 };
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        FrameworkElement iconVisual;
        if (icon is not null)
        {
            iconVisual = DockIconAdapter.Create(icon, 24);
            iconVisual.VerticalAlignment = VerticalAlignment.Center;
        }
        else
        {
            var initial = string.IsNullOrWhiteSpace(appName) ? "?" : appName[..1].ToUpperInvariant();
            iconVisual = new Border
            {
                Width = 24, Height = 24,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(0x28, 0x80, 0x80, 0x80)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = initial,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _textBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }
        Grid.SetColumn(iconVisual, 0);
        panel.Children.Add(iconVisual);

        var textPanel = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        textPanel.Children.Add(new TextBlock
        {
            Text = appName,
            FontSize = 11,
            Foreground = _textBrush,
            Opacity = 0.68,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 278,
        });
        textPanel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            Foreground = _textBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 278,
        });
        Grid.SetColumn(textPanel, 1);
        panel.Children.Add(textPanel);

        var button = new Button
        {
            Content = panel,
            Style = (Style)FindResource("MenuBarButton"),
            Foreground = _textBrush,
            Padding = new Thickness(8, 6, 10, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 2),
            Cursor = Cursors.Hand,
            Focusable = false,
            ToolTip = appName,
        };
        button.Click += (_, _) => click();
        return button;
    }

    /// <summary>诊断用：构建后台应用列表并统计软件图标/条目数量（不依赖真实弹出菜单）。</summary>
    internal string ProbeBackgroundApps()
    {
        var content = BuildBackgroundAppsContent();
        int buttons = 0, images = 0;
        void Walk(DependencyObject d)
        {
            if (d is Button) buttons++;
            if (d is Image) images++;
            foreach (var child in LogicalTreeHelper.GetChildren(d))
                if (child is DependencyObject dd) Walk(dd);
        }
        Walk(content);
        return $"buttons={buttons} images={images}";
    }

    // ── 搜索（打开应用库窗口） ───────────────────────────────────

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_searchWindow is { IsLoaded: true })
            {
                _searchWindow.Activate();
                _searchWindow.FocusSearch();
                return;
            }
            var w = new DockAppsWindow(_settings, _theme);
            _searchWindow = w;
            w.Closed += (_, _) => { if (ReferenceEquals(_searchWindow, w)) _searchWindow = null; };
            w.Show();
            w.FocusSearch();
        }
        catch { /* 忽略 */ }
    }
}
