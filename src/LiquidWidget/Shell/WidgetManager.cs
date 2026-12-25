using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Widgets;
using Microsoft.Win32;

namespace LiquidWidget.Shell;

/// <summary>
/// 管理所有小组件窗口、控制中心、通知与布局方案。窗口只创建一次，隐藏而不销毁——
/// LiquidGlassLayer 持有的 GDI 缓冲没有释放接口，反复 new 会积累句柄。
/// </summary>
public sealed class WidgetManager
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Dictionary<WidgetId, WidgetWindow> _windows = new();
    private readonly Dictionary<WidgetId, HotKey> _cardHotKeys = new();
    private readonly DispatcherTimer _autoHideTimer;
    private readonly List<WidgetWindow> _autoHidden = new();
    private bool _fullscreenHidden;
    private bool _suspended;
    private string _ruleAppliedLayout = "";
    private string _layoutBeforeRule = "";
    private ControlCenterWindow? _center;
    private ToastWindow? _toast;

    public WidgetManager(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;
        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _autoHideTimer.Tick += (_, _) =>
        {
            CheckFullscreen();
            CheckLayoutRules();
            CheckReminders();
        };
        _autoHideTimer.Start();

        try { SystemEvents.DisplaySettingsChanged += OnDisplayChanged; } catch { }
        ApplyCardHotKeys();
        WidgetWindow.GroupActiveChanged += (_, _) => ApplyGroups();
    }

    public AppSettings Settings => _settings;

    public SettingsStore Store => _store;

    public IReadOnlyDictionary<WidgetId, WidgetWindow> Windows => _windows;

    public IReadOnlyList<LayoutProfile> Layouts => _settings.Layouts;

    /// <summary>组件显示状态变化（托盘或控制中心触发），控制中心用它同步开关。</summary>
    public event EventHandler? Changed;

    public void RestoreVisible()
    {
        foreach (var id in WidgetInfo.Order)
            if (_settings.State(id).Enabled)
                EnsureWindow(id).Show();
        ApplyGroups();
    }

    public bool IsEnabled(WidgetId id) => _settings.State(id).Enabled;

    public WidgetWindow EnsureWindow(WidgetId id)
    {
        if (_windows.TryGetValue(id, out var existing)) return existing;

        WidgetWindow window = id switch
        {
            WidgetId.Clock => new ClockWidget(_settings, _store),
            WidgetId.System => new SystemWidget(_settings, _store),
            WidgetId.Weather => new WeatherWidget(_settings, _store),
            WidgetId.Notes => new NotesWidget(_settings, _store),
            WidgetId.Calendar => new CalendarWidget(_settings, _store),
            WidgetId.Pomodoro => new PomodoroWidget(_settings, _store),
            WidgetId.Launcher => new LauncherWidget(_settings, _store),
            WidgetId.Media => new MediaWidget(_settings, _store),
            WidgetId.Volume => new VolumeWidget(_settings, _store),
            WidgetId.Todo => new TodoWidget(_settings, _store),
            WidgetId.Clipboard => new ClipboardWidget(_settings, _store),
            WidgetId.WorldClock => new WorldClockWidget(_settings, _store),
            WidgetId.Battery => new BatteryWidget(_settings, _store),
            WidgetId.Feed => new FeedWidget(_settings, _store),
            WidgetId.Finance => new FinanceWidget(_settings, _store),
            WidgetId.Network => new NetworkWidget(_settings, _store),
            WidgetId.Timers => new TimersWidget(_settings, _store),
            WidgetId.Focus => new FocusWidget(_settings, _store),
            WidgetId.Countdown => new CountdownWidget(_settings, _store),
            WidgetId.Habit => new HabitWidget(_settings, _store),
            WidgetId.Downloads => new DownloadsWidget(_settings, _store),
            WidgetId.Screenshot => new ScreenshotWidget(_settings, _store),
            WidgetId.Meeting => new MeetingWidget(_settings, _store),
            WidgetId.QuickToggles => new QuickTogglesWidget(_settings, _store),
            _ => new NotificationsWidget(_settings, _store),
        };
        window.DefaultPosition = DefaultPosition(id);
        window.SettingsRequested += (_, _) => ShowControlCenter();
        window.HideRequested += (_, _) =>
        {
            _settings.State(id).Enabled = false;
            _store.SaveSoon();
            Changed?.Invoke(this, EventArgs.Empty);
        };
        _windows[id] = window;
        if (!_suspended) window.ApplyClickThrough();
        return window;
    }

    public void SetEnabled(WidgetId id, bool enabled)
    {
        _settings.State(id).Enabled = enabled;
        if (enabled)
        {
            var window = EnsureWindow(id);
            window.ApplySettings();
            if (AllowedOnMonitor(id, window)) window.Show();
            window.Refresh();
        }
        else if (_windows.TryGetValue(id, out var window))
        {
            window.Hide();
        }
        _store.SaveSoon();
        Changed?.Invoke(this, EventArgs.Empty);
        ApplyGroups();
    }

    public void ShowAll()
    {
        foreach (var id in WidgetInfo.Order) SetEnabled(id, true);
    }

    public void HideAll()
    {
        foreach (var id in WidgetInfo.Order) SetEnabled(id, false);
    }

    /// <summary>拖滑杆、换染色时只刷新材质，不动数据源。</summary>
    public void ApplyAppearance()
    {
        foreach (var window in _windows.Values) window.ApplyAppearance();
        _center?.ApplyAppearance();
    }

    /// <summary>行为类设置（置顶、抓屏排除、尺寸、点穿）变化时全量刷新。</summary>
    public void ApplyAll()
    {
        foreach (var window in _windows.Values)
        {
            window.ApplySettings();
            if (_settings.State(window.Id).Enabled && !AllowedOnMonitor(window.Id, window)) window.Hide();
        }
        _center?.ApplyAppearance();
        ApplyCardHotKeys();
        ApplyGroups();
    }

    /// <summary>卡片分组：同一组的成员只显示 GroupActive 指向的那一张。</summary>
    public void ApplyGroups()
    {
        var groups = new Dictionary<string, List<WidgetId>>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in WidgetInfo.Order)
        {
            string group = (_settings.State(id).Group ?? "").Trim();
            if (group.Length == 0) continue;
            if (!groups.TryGetValue(group, out var list)) groups[group] = list = new List<WidgetId>();
            list.Add(id);
        }

        foreach (var pair in groups)
        {
            if (pair.Value.Count <= 1) continue;
            string group = pair.Key;
            if (!_settings.GroupActive.TryGetValue(group, out var active) || string.IsNullOrEmpty(active))
                active = AppSettings.Key(pair.Value[0]);

            var activeId = IdOf(active);
            if (activeId is null || !pair.Value.Contains(activeId.Value)) activeId = pair.Value[0];
            if (!_settings.State(activeId.Value).Enabled)
            {
                var enabled = pair.Value.Where(id => _settings.State(id).Enabled).ToList();
                if (enabled.Count > 0) activeId = enabled[0];
            }
            _settings.GroupActive[group] = AppSettings.Key(activeId.Value);

            foreach (var id in pair.Value)
            {
                bool shouldShow = id == activeId.Value && _settings.State(id).Enabled;
                if (shouldShow)
                {
                    var window = EnsureWindow(id);
                    if (!AllowedOnMonitor(id, window)) { window.Hide(); continue; }
                    if (!window.IsVisible) window.Show();
                }
                else if (_windows.TryGetValue(id, out var hidden) && hidden.IsVisible)
                {
                    hidden.Hide();
                }
            }
        }
    }

    public void SetCity(string city)
    {
        city = city.Trim();
        if (city.Length == 0) return;
        _settings.City = city;
        var cities = new List<string>(_settings.Cities);
        if (!cities.Exists(c => string.Equals(c, city, StringComparison.OrdinalIgnoreCase)))
        {
            cities.Add(city);
            if (cities.Count > 8) cities.RemoveAt(0);
            _settings.Cities = cities.ToArray();
        }
        _settings.Latitude = null;
        _settings.Longitude = null;
        _settings.Weather = null;
        _store.SaveSoon();
        if (_windows.TryGetValue(WidgetId.Weather, out var window) && window is WeatherWidget weather)
            weather.RefreshWeather();
    }

    public void ApplyPomodoroSettings()
    {
        if (_windows.TryGetValue(WidgetId.Pomodoro, out var window) && window is PomodoroWidget pomodoro)
            pomodoro.ApplySettingsValues();
    }

    public void ResetWidgetPositions()
    {
        foreach (var id in WidgetInfo.Order)
        {
            var point = DefaultPosition(id);
            if (_windows.TryGetValue(id, out var window)) window.ResetPlacement(point);
            else _settings.State(id).X = _settings.State(id).Y = null;
        }
        _store.SaveSoon();
    }

    /// <summary>右侧竖排，放不下就换到左边一列。按每张卡片的实际尺寸计算。</summary>
    public Point DefaultPosition(WidgetId target)
    {
        var area = Native.PrimaryMonitor().Work;
        double columnWidth = 340;
        double x = area.Right - columnWidth - 26;
        double y = area.Top + 36;

        foreach (var id in WidgetInfo.Order)
        {
            var state = _settings.State(id);
            double scale = WidgetInfo.ScaleOf(state.Size);
            var size = WidgetInfo.SizeOf(id);
            double height = size.Height * scale;
            if (y + height > area.Bottom - 24)
            {
                x -= columnWidth + 14;
                y = area.Top + 36;
            }
            if (id == target) return new Point(x, y);
            y += height + 12;
        }
        return new Point(x, y);
    }

    public void ShowControlCenter()
    {
        if (_center is null)
        {
            _center = new ControlCenterWindow(_settings, _store, this);
            _center.Closed += (_, _) => _center = null;
        }
        if (!_center.IsVisible)
        {
            _center.RefreshFromSettings();
            _center.Show();
        }
        _center.Activate();
    }

    public void SelectControlCenterTab(int index) => _center?.SelectTab(index);

    public void ShowWidgetSettings(WidgetId id)
    {
        var window = EnsureWindow(id);
        if (!_settings.State(id).Enabled)
        {
            SetEnabled(id, true);
        }
        window.Show();
        window.OpenSettings();
    }

    public void Notify(string title, string text)
    {
        _toast ??= new ToastWindow(_settings);
        _toast.Enqueue(title, text);
    }

    public void SaveLayout(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;

        var profile = new LayoutProfile { Name = name };
        foreach (var id in WidgetInfo.Order)
        {
            var state = _settings.State(id);
            profile.Widgets.Add(new LayoutEntry
            {
                Key = AppSettings.Key(id),
                Enabled = state.Enabled,
                X = state.X,
                Y = state.Y,
                Size = state.Size,
            });
        }

        _settings.Layouts.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        _settings.Layouts.Insert(0, profile);
        if (_settings.Layouts.Count > 12) _settings.Layouts.RemoveRange(12, _settings.Layouts.Count - 12);
        _settings.ActiveLayout = name;
        _store.SaveSoon();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool ApplyLayout(string name)
    {
        var profile = _settings.Layouts.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (profile is null) return false;

        _settings.ActiveLayout = profile.Name;
        foreach (var entry in profile.Widgets)
        {
            var id = IdOf(entry.Key);
            if (id is null) continue;
            var state = _settings.State(id.Value);
            state.Enabled = entry.Enabled;
            state.X = entry.X;
            state.Y = entry.Y;
            state.Size = entry.Size;

            if (entry.Enabled)
            {
                var window = EnsureWindow(id.Value);
                window.ApplySettings();
                window.Show();
                if (entry.X is double x && entry.Y is double y)
                {
                    window.Left = x;
                    window.Top = y;
                }
                window.Refresh();
            }
            else if (_windows.TryGetValue(id.Value, out var existing))
            {
                existing.Hide();
            }
        }

        _store.SaveSoon();
        Changed?.Invoke(this, EventArgs.Empty);
        _center?.RefreshFromSettings();
        return true;
    }

    public void DeleteLayout(string name)
    {
        _settings.Layouts.RemoveAll(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (string.Equals(_settings.ActiveLayout, name, StringComparison.OrdinalIgnoreCase)) _settings.ActiveLayout = "";
        _store.SaveSoon();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public static WidgetId? IdOf(string key)
    {
        foreach (var id in WidgetInfo.Order)
            if (string.Equals(AppSettings.Key(id), key, StringComparison.OrdinalIgnoreCase)) return id;
        return null;
    }

    public static string CardHotKeyText(WidgetId id)
    {
        int index = Array.IndexOf(WidgetInfo.Order, id);
        if (index < 0 || index > 9) return "";
        return "Ctrl+Alt+" + ((index + 1) % 10);
    }

    private void ApplyCardHotKeys()
    {
        foreach (var hotkey in _cardHotKeys.Values) hotkey.Dispose();
        _cardHotKeys.Clear();
        if (!_settings.PerCardHotkeys) return;

        for (int i = 0; i < WidgetInfo.Order.Length && i < 10; i++)
        {
            var id = WidgetInfo.Order[i];
            int key = (i + 1) % 10; // 1..9, 0
            uint vk = (uint)('0' + key);
            var hotkey = new HotKey(0x4C60 + i, 0x0002 | 0x0001, vk, "Ctrl+Alt+" + key);
            var captured = id;
            hotkey.Pressed += (_, _) => Dispatcher.CurrentDispatcher.BeginInvoke(() => ToggleCard(captured));
            if (hotkey.Register()) _cardHotKeys[id] = hotkey;
            else hotkey.Dispose();
        }
    }

    public void ToggleCard(WidgetId id)
    {
        var window = EnsureWindow(id);
        if (window.IsVisible)
        {
            window.Hide();
            return;
        }
        window.ApplySettings();
        window.Show();
        window.Refresh();
    }

    /// <summary>锁屏/休眠时暂停抓屏，回来后恢复。</summary>
    public void SuspendCapture()
    {
        if (_suspended) return;
        _suspended = true;
        foreach (var window in _windows.Values) window.PauseCapture();
        _center?.PauseCapture();
    }

    public void ResumeCapture()
    {
        if (!_suspended) return;
        _suspended = false;
        foreach (var window in _windows.Values) window.ResumeCapture();
        _center?.ResumeCapture();
    }

    public void Shutdown()
    {
        _autoHideTimer.Stop();
        try { SystemEvents.DisplaySettingsChanged -= OnDisplayChanged; } catch { }
        foreach (var hotkey in _cardHotKeys.Values) hotkey.Dispose();
        _cardHotKeys.Clear();
        foreach (var window in _windows.Values)
        {
            window.Shutdown();
            window.Close();
        }
        _windows.Clear();
        _toast?.Close();
        _toast = null;
        _center?.Close();
        _center = null;
    }

    private void OnDisplayChanged(object? sender, EventArgs e)
    {
        foreach (var window in _windows.Values)
        {
            try { window.ClampToVisible(); } catch { }
        }
        ApplyMonitorFilter();
    }

    /// <summary>「只在这一块屏幕显示」：卡片中心所在显示器不是它记住的那块就藏起来。</summary>
    private bool AllowedOnMonitor(WidgetId id, WidgetWindow window)
    {
        var state = _settings.State(id);
        if (!state.MonitorOnly || string.IsNullOrEmpty(state.Monitor)) return true;
        try
        {
            var monitor = Native.MonitorOf(new Point(window.Left + window.Width / 2, window.Top + window.Height / 2));
            return string.Equals(monitor.Device, state.Monitor, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    private void ApplyMonitorFilter()
    {
        foreach (var pair in _windows)
        {
            var state = _settings.State(pair.Key);
            if (!state.MonitorOnly) continue;
            if (AllowedOnMonitor(pair.Key, pair.Value))
            {
                if (state.Enabled && !pair.Value.IsVisible) pair.Value.Show();
            }
            else if (pair.Value.IsVisible)
            {
                pair.Value.Hide();
            }
        }
    }

    /// <summary>按规则自动切换布局：第一条命中的规则生效，都不命中就回到进入规则前的布局。</summary>
    private void CheckLayoutRules()
    {
        if (_settings.LayoutRules.Count == 0)
        {
            if (_ruleAppliedLayout.Length > 0)
            {
                string restore = _layoutBeforeRule;
                _ruleAppliedLayout = "";
                _layoutBeforeRule = "";
                if (restore.Length > 0 && _settings.Layouts.Any(p => string.Equals(p.Name, restore, StringComparison.OrdinalIgnoreCase)))
                    ApplyLayout(restore);
            }
            return;
        }

        string match = "";
        foreach (var rule in _settings.LayoutRules)
        {
            if (!rule.Enabled || string.IsNullOrWhiteSpace(rule.Layout)) continue;
            if (!_settings.Layouts.Any(p => string.Equals(p.Name, rule.Layout, StringComparison.OrdinalIgnoreCase))) continue;
            if (Matches(rule)) { match = rule.Layout; break; }
        }

        if (match.Length > 0)
        {
            if (string.Equals(match, _ruleAppliedLayout, StringComparison.OrdinalIgnoreCase)) return;
            if (_ruleAppliedLayout.Length == 0) _layoutBeforeRule = _settings.ActiveLayout;
            _ruleAppliedLayout = match;
            ApplyLayout(match);
        }
        else if (_ruleAppliedLayout.Length > 0)
        {
            string restore = _layoutBeforeRule;
            _ruleAppliedLayout = "";
            _layoutBeforeRule = "";
            if (restore.Length > 0 && _settings.Layouts.Any(p => string.Equals(p.Name, restore, StringComparison.OrdinalIgnoreCase)))
                ApplyLayout(restore);
        }
    }

    private static bool Matches(AutoLayoutRule rule)
    {
        string value = (rule.Value ?? "").Trim();
        switch (rule.Trigger)
        {
            case "Time":
            {
                var parts = value.Split('-', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 ||
                    !TimeSpan.TryParse(parts[0], out var start) || !TimeSpan.TryParse(parts[1], out var end)) return false;
                var now = DateTime.Now.TimeOfDay;
                if (start <= end) return now >= start && now < end;
                return now >= start || now < end;
            }
            case "Power":
            {
                var battery = BatteryService.Read();
                if (value.Equals("battery", StringComparison.OrdinalIgnoreCase)) return battery.HasBattery && !battery.AcOnline;
                if (value.Equals("ac", StringComparison.OrdinalIgnoreCase)) return battery.AcOnline;
                return false;
            }
            default:
            {
                string foreground = Native.ForegroundProcessName();
                if (foreground.Length == 0 || foreground.Equals("LiquidWidget", StringComparison.OrdinalIgnoreCase)) return false;
                string wanted = value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;
                return foreground.Equals(wanted, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private void CheckReminders()
    {
        bool changed = false;
        foreach (var item in _settings.Todos)
        {
            if (item.Reminded || string.IsNullOrWhiteSpace(item.RemindAt) || item.Done) continue;
            if (!DateTime.TryParse(item.RemindAt, out var at) || at > DateTime.Now) continue;
            item.Reminded = true;
            changed = true;
            Notify("待办提醒", item.Text);
        }
        if (changed) _store.SaveSoon();
    }

    /// <summary>前台是全屏应用/游戏时把卡片临时收起，退出全屏后恢复。</summary>
    private void CheckFullscreen()
    {
        if (!_settings.AutoHideFullscreen)
        {
            RestoreAutoHidden();
            return;
        }

        bool fullscreen = Native.IsFullscreenForeground(Environment.ProcessId);
        if (fullscreen && !_fullscreenHidden)
        {
            _autoHidden.Clear();
            foreach (var window in _windows.Values)
            {
                if (!window.IsVisible) continue;
                _autoHidden.Add(window);
                window.Hide();
            }
            _fullscreenHidden = _autoHidden.Count > 0;
            return;
        }

        if (!fullscreen && _fullscreenHidden) RestoreAutoHidden();
    }

    private void RestoreAutoHidden()
    {
        if (!_fullscreenHidden) return;
        foreach (var window in _autoHidden)
        {
            if (_settings.State(window.Id).Enabled) window.Show();
        }
        _autoHidden.Clear();
        _fullscreenHidden = false;
    }

    /// <summary>全局快捷键：临时收起/恢复卡片，不改动各自的启用状态。</summary>
    public void ToggleVisibility()
    {
        bool anyVisible = false;
        foreach (var window in _windows.Values)
            if (window.IsVisible) { anyVisible = true; break; }

        if (anyVisible)
        {
            foreach (var window in _windows.Values) window.Hide();
            return;
        }

        foreach (var id in WidgetInfo.Order)
        {
            if (!_settings.State(id).Enabled) continue;
            var window = EnsureWindow(id);
            window.Show();
            window.Refresh();
        }
    }
}
