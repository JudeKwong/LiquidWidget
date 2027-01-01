using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 真液态玻璃右键菜单：不是系统 ContextMenu，而是一个圆角 + 抓屏折射的小窗口，
/// 因此菜单背后的壁纸和窗口会真的在边沿弯折，菜单本身随背后明暗自适应墨色。
/// 主菜单与子菜单各复用一个实例，避免频繁开关积累 GDI 缓冲。
/// </summary>
public sealed class GlassMenuWindow : Window
{
    private const double RowHeight = 34;
    private const double SeparatorHeight = 9;
    private const double EdgePadding = 8;
    private const double MenuWidth = 220;

    private static GlassMenuWindow? _main;

    /// <summary>由 App 启动时注入；没有设置时不弹菜单（例如自检早期）。</summary>
    public static AppSettings? Settings { get; set; }

    private readonly AppSettings _settings;
    private readonly GlassChrome _chrome;
    private readonly StackPanel _host = new();
    private readonly List<Row> _rows = new();
    private readonly DispatcherTimer _closeSubTimer;
    private GlassMenuWindow? _sub;
    private GlassMenuWindow? _parent;
    private int _selected = -1;
    private int _submenuIndex = -1;
    private bool _closing;
    private bool _noActivate;
    private long _revealGeneration;
    private readonly DispatcherTimer _outsideTimer;
    private bool _watchLeft, _watchRight, _watchMiddle;

    private sealed class Row
    {
        public GlassMenuItem Item = GlassMenuItem.Separator();
        public Border Border = new();
        public int Index;
        public bool Selectable;
    }

    private GlassMenuWindow(AppSettings settings)
    {
        _settings = settings;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Title = "Liquid Widget 菜单";
        ShowActivated = false;

        _chrome = new GlassChrome(this, settings, 14, new Thickness(EdgePadding, EdgePadding - 1, EdgePadding, EdgePadding - 1));
        _chrome.Glass.IdleIntervalMs = 600;
        _chrome.Glass.RedrawBurstMs = 0;
        Content = _chrome.Root;
        _chrome.Content.Children.Add(_host);

        _closeSubTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        _closeSubTimer.Tick += (_, _) =>
        {
            _closeSubTimer.Stop();
            if (_parent is not null)
            {
                if (!IsMouseOver && !_parent.IsMouseOver) HideMenu();
                return;
            }
            if (_sub is { IsVisible: true } && (_sub.IsMouseOver || IsMouseOver)) return;
            HideSubmenu();
        };

        _outsideTimer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) };
        _outsideTimer.Tick += (_, _) => CheckOutsideClick();

        SourceInitialized += (_, _) =>
        {
            Native.MakeToolWindow(this);
            if (_noActivate) Native.MakeNoActivate(this);
        };
        Deactivated += (_, _) => HideMenu();
        MouseLeave += (_, _) =>
        {
            _closeSubTimer.Stop();
            _closeSubTimer.Start();
        };
        MouseEnter += (_, _) => _closeSubTimer.Stop();
        PreviewKeyDown += OnKeyDown;
    }

    /// <summary>在鼠标位置弹出菜单（device 像素）。</summary>
    public static void Show(IReadOnlyList<GlassMenuItem> items, Point devicePoint)
    {
        if (Settings is null || items.Count == 0) return;
        _main ??= new GlassMenuWindow(Settings);
        _main.Open(items, devicePoint, activate: true, placeLeft: false);
    }

    public static void HideAll()
    {
        _main?.HideMenu();
    }

    /// <summary>自检用：弹出菜单并展开指定索引的子菜单。</summary>
    public static void ShowWithSubmenu(IReadOnlyList<GlassMenuItem> items, Point devicePoint, int index)
    {
        Show(items, devicePoint);
        _main?.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => _main?.OpenSubmenuByIndex(index)));
    }

    private void OpenSubmenuByIndex(int index)
    {
        foreach (var row in _rows)
            if (row.Index == index && row.Item.HasChildren) OpenSubmenu(row);
    }

    /// <summary>App 退出时释放两个菜单窗口。</summary>
    public static void Shutdown()
    {
        try { _main?.CloseAll(); } catch { }
        try { _main?.Close(); } catch { }
        _main = null;
        Settings = null;
    }

    private void Open(IReadOnlyList<GlassMenuItem> items, Point devicePoint, bool activate, bool placeLeft)
    {
        _closing = false;
        _selected = -1;
        _submenuIndex = -1;
        _noActivate = !activate;
        ShowActivated = activate;
        Build(items);

        double total = EdgePadding * 2;
        foreach (var row in _rows) total += row.Item.IsSeparator ? SeparatorHeight : RowHeight;
        Width = MenuWidth;
        Height = total;

        double scale = Native.DpiScaleAt(devicePoint);
        var monitor = Native.MonitorOf(devicePoint);
        double workLeft = monitor.Work.Left / scale;
        double workTop = monitor.Work.Top / scale;
        double workRight = monitor.Work.Right / scale;
        double workBottom = monitor.Work.Bottom / scale;

        double x = devicePoint.X / scale;
        double y = devicePoint.Y / scale;
        double left = placeLeft ? x - Width : x;
        double top = y;

        if (left + Width > workRight - 4) left = Math.Max(workLeft + 4, x - Width);
        if (left < workLeft + 4) left = workLeft + 4;
        if (top + Height > workBottom - 4) top = Math.Max(workTop + 4, y - Height);
        if (top < workTop + 4) top = workTop + 4;

        Left = left;
        Top = top;

        // 先以 0 透明度上屏：等第一帧真实折射合成好再显示，
        // 否则用户会先看到一块完全透明的菜单，再"长"出玻璃。
        Opacity = 0;
        Show();
        if (activate)
        {
            Activate();
            Keyboard.Focus(this);
        }
        _chrome.Glass.IdleIntervalMs = 16;
        _chrome.Activate(_settings);
        RevealWhenComposited();
        if (_parent is null) StartOutsideWatch();
    }

    private void RevealWhenComposited()
    {
        long generation = ++_revealGeneration;
        var framesBefore = _chrome.Glass.FrameCount;
        var watch = Stopwatch.StartNew();

        void Reveal()
        {
            if (_closing || generation != _revealGeneration) return;
            bool composited = _chrome.Glass.FrameCount > framesBefore;
            if (!composited && _chrome.Glass.IsActive && watch.ElapsedMilliseconds < 220)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(Reveal));
                return;
            }

            _chrome.Glass.IdleIntervalMs = 600;
            Opacity = 1;
            _chrome.Glass.RequestRedraw();
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(Reveal));
    }

    private void CloseAll()
    {
        try { _sub?.Close(); } catch { }
        _sub = null;
    }

    private void Build(IReadOnlyList<GlassMenuItem> items)
    {
        _chrome.ApplyTheme(_settings);
        _host.Children.Clear();
        _rows.Clear();

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.IsSeparator)
            {
                var line = Ui.Line(_chrome.Ink.Stroke);
                line.Margin = new Thickness(10, 0, 10, 0);
                _host.Children.Add(new Border
                {
                    Height = SeparatorHeight,
                    Child = line,
                    IsHitTestVisible = false,
                });
                _rows.Add(new Row { Item = item, Index = i, Selectable = false });
                continue;
            }

            var row = BuildRow(item, i);
            _host.Children.Add(row.Border);
            _rows.Add(row);
        }
    }

    private Row BuildRow(GlassMenuItem item, int index)
    {
        var border = new Border
        {
            Height = RowHeight,
            CornerRadius = new CornerRadius(9),
            Background = Brushes.Transparent,
            Padding = new Thickness(12, 0, 10, 0),
            Cursor = item.IsEnabled ? Cursors.Hand : Cursors.Arrow,
            SnapsToDevicePixels = true,
        };

        var grid = new Grid();
        var text = Ui.Label(item.Text, 12.5, item.IsEnabled ? _chrome.Ink.Primary : _chrome.Ink.Tertiary);
        text.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(text);

        if (item.HasChildren)
        {
            var chevron = Ui.Label("›", 15, _chrome.Ink.Secondary);
            chevron.HorizontalAlignment = HorizontalAlignment.Right;
            chevron.VerticalAlignment = VerticalAlignment.Center;
            chevron.Margin = new Thickness(0, 0, 1, 1);
            grid.Children.Add(chevron);
        }
        else if (item.IsChecked)
        {
            var check = Ui.Label("✓", 12, _chrome.Ink.Accent);
            check.HorizontalAlignment = HorizontalAlignment.Right;
            check.VerticalAlignment = VerticalAlignment.Center;
            check.Margin = new Thickness(0, 0, 2, 0);
            grid.Children.Add(check);
        }

        border.Child = grid;
        System.Windows.Automation.AutomationProperties.SetName(border, item.Text);

        var row = new Row
        {
            Item = item,
            Border = border,
            Index = index,
            Selectable = item.IsEnabled,
        };

        border.MouseEnter += (_, _) =>
        {
            if (!item.IsEnabled) return;
            Select(row);
            if (item.HasChildren) OpenSubmenu(row);
            else HideSubmenu();
        };
        border.MouseLeftButtonUp += (_, e) =>
        {
            Activate(row);
            e.Handled = true;
        };

        return row;
    }

    private void Select(Row row)
    {
        _selected = row.Index;
        foreach (var other in _rows)
            other.Border.Background = other == row ? _chrome.Ink.AccentSoft : Brushes.Transparent;
    }

    private void ActivateSelected()
    {
        foreach (var row in _rows)
        {
            if (!row.Selectable) continue;
            if (row.Index == _selected) { Activate(row); return; }
        }
    }

    private void Activate(Row row)
    {
        if (!row.Item.IsEnabled) return;
        if (row.Item.HasChildren)
        {
            OpenSubmenu(row);
            return;
        }

        var action = row.Item.Invoke;
        HideAll();
        try { action?.Invoke(); } catch { }
    }

    private void OpenSubmenu(Row row)
    {
        if (!row.Item.HasChildren || row.Border.ActualHeight <= 0) return;
        if (_submenuIndex == row.Index && _sub is { IsVisible: true }) return;

        var anchor = row.Border.TranslatePoint(new Point(0, 0), this);
        var screen = PointToScreen(new Point(Width - 6, anchor.Y - 4));

        _sub ??= new GlassMenuWindow(_settings);
        _sub._parent = this;
        _sub.Open(row.Item.Children, screen, activate: false, placeLeft: false);
        _submenuIndex = row.Index;
        _closeSubTimer.Stop();
    }

    private void HideSubmenu()
    {
        _submenuIndex = -1;
        _sub?.HideMenu();
    }

    private void HideMenu()
    {
        if (_closing) return;
        _closing = true;
        _outsideTimer.Stop();
        _closeSubTimer.Stop();
        _revealGeneration++;
        if (_sub is { IsVisible: true }) _sub.HideMenu();
        Hide();
        _chrome.Deactivate();
        _host.Children.Clear();
        _rows.Clear();
        _selected = -1;
    }

    private void StartOutsideWatch()
    {
        _watchLeft = IsKeyDown(0x01);
        _watchRight = IsKeyDown(0x02);
        _watchMiddle = IsKeyDown(0x04);
        _outsideTimer.Start();
    }

    private void CheckOutsideClick()
    {
        if (!IsVisible || _closing) return;
        var left = IsKeyDown(0x01);
        var right = IsKeyDown(0x02);
        var middle = IsKeyDown(0x04);
        var pressed = (left && !_watchLeft) || (right && !_watchRight) || (middle && !_watchMiddle);
        _watchLeft = left;
        _watchRight = right;
        _watchMiddle = middle;
        if (!pressed || !GetCursorPos(out var point)) return;

        var root = GetAncestor(WindowFromPoint(point), 2);
        var own = new WindowInteropHelper(this).Handle;
        if (root == own) return;
        if (_sub is { IsVisible: true } && root == new WindowInteropHelper(_sub).Handle) return;
        HideMenu();
    }

    private static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(POINT point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                if (_sub is { IsVisible: true }) HideSubmenu();
                else HideMenu();
                e.Handled = true;
                break;
            case Key.Down:
            case Key.Up:
                MoveSelection(e.Key == Key.Down ? 1 : -1);
                e.Handled = true;
                break;
            case Key.Right:
                foreach (var row in _rows)
                    if (row.Index == _selected && row.Item.HasChildren) OpenSubmenu(row);
                e.Handled = true;
                break;
            case Key.Left:
                HideSubmenu();
                e.Handled = true;
                break;
            case Key.Enter:
            case Key.Space:
                ActivateSelected();
                e.Handled = true;
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        var selectable = _rows.FindAll(r => r.Selectable);
        if (selectable.Count == 0) return;

        int current = selectable.FindIndex(r => r.Index == _selected);
        int next = current < 0 ? (delta > 0 ? 0 : selectable.Count - 1)
                               : (current + delta + selectable.Count) % selectable.Count;
        Select(selectable[next]);
        if (selectable[next].Item.HasChildren) OpenSubmenu(selectable[next]);
        else HideSubmenu();
    }
}
