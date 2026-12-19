using System;
using System.Collections.Generic;
using System.Windows;
using LiquidWidget.Core;
using LiquidWidget.Widgets;

namespace LiquidWidget.Shell;

/// <summary>
/// 管理所有小组件窗口与控制中心。窗口只创建一次，隐藏而不销毁——
/// LiquidGlassLayer 持有的 GDI 缓冲没有释放接口，反复 new 会积累句柄。
/// </summary>
public sealed class WidgetManager
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly Dictionary<WidgetId, WidgetWindow> _windows = new();
    private ControlCenterWindow? _center;

    public WidgetManager(AppSettings settings, SettingsStore store)
    {
        _settings = settings;
        _store = store;
    }

    public AppSettings Settings => _settings;

    public SettingsStore Store => _store;

    public IReadOnlyDictionary<WidgetId, WidgetWindow> Windows => _windows;

    /// <summary>组件显示状态变化（托盘或控制中心触发），控制中心用它同步开关。</summary>
    public event EventHandler? Changed;

    public void RestoreVisible()
    {
        foreach (var id in WidgetInfo.Order)
            if (_settings.State(id).Enabled)
                EnsureWindow(id).Show();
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
            _ => new LauncherWidget(_settings, _store),
        };
        window.DefaultPosition = DefaultPosition(id);
        window.SettingsRequested += (_, _) => ShowControlCenter();
        _windows[id] = window;
        return window;
    }

    public void SetEnabled(WidgetId id, bool enabled)
    {
        _settings.State(id).Enabled = enabled;
        if (enabled)
        {
            var window = EnsureWindow(id);
            window.ApplySettings();
            window.Show();
            window.Refresh();
        }
        else if (_windows.TryGetValue(id, out var window))
        {
            window.Hide();
        }
        _store.SaveSoon();
        Changed?.Invoke(this, EventArgs.Empty);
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

    /// <summary>行为类设置（置顶、抓屏排除）变化时全量刷新。</summary>
    public void ApplyAll()
    {
        foreach (var window in _windows.Values) window.ApplySettings();
        _center?.ApplyAppearance();
    }

    public void SetCity(string city)
    {
        _settings.City = city.Trim();
        _settings.Latitude = null;
        _settings.Longitude = null;
        _settings.Weather = null;
        _store.SaveSoon();
        if (_windows.TryGetValue(WidgetId.Weather, out var window) && window is WeatherWidget weather)
            weather.RefreshWeather();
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

    /// <summary>右侧竖排，放不下就换到左边一列。</summary>
    public Point DefaultPosition(WidgetId target)
    {
        var area = SystemParameters.WorkArea;
        double width = WidgetInfo.SizeOf(WidgetId.Clock).Width;
        double x = area.Right - width - 26;
        double y = area.Top + 36;

        foreach (var id in WidgetInfo.Order)
        {
            var size = WidgetInfo.SizeOf(id);
            if (y + size.Height > area.Bottom - 24)
            {
                x -= width + 14;
                y = area.Top + 36;
            }
            if (id == target) return new Point(x, y);
            y += size.Height + 12;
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

    public void Shutdown()
    {
        foreach (var window in _windows.Values)
        {
            window.Shutdown();
            window.Close();
        }
        _windows.Clear();
        _center?.Close();
        _center = null;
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