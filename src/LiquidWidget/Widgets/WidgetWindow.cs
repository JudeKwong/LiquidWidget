using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LiquidGlass;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 所有桌面小组件的共同外壳：真实液态玻璃抓屏层在最底层，上面是一层随壁纸明暗切换的
/// 对比薄膜，再上面才是内容。拖动空白处移动窗口（带屏幕边与其他卡片的吸附），
/// 双击折叠成一条窄条，右键打开菜单（设置 / 折叠 / 隐藏 / 复位）。
/// </summary>
public abstract class WidgetWindow : Window
{
    private const double PeekStrip = 16;
    private const double CollapsedHeight = 56;
    private const double SnapDistance = 10;

    private readonly GlassChrome _chrome;
    private readonly Grid _host = new();
    private readonly Grid _collapsedPanel = new();
    private readonly TextBlock _collapsedLabel = new();
    private readonly IconView _collapsedIcon = new();
    private readonly DispatcherTimer _peekTimer;
    private readonly DispatcherTimer _occlusionTimer;
    private readonly Border _grip = new();
    private readonly StackPanel _groupBar = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 4) };
    private bool _docked;
    private double _dockedRestoreHeight;
    public static event EventHandler? GroupActiveChanged;
    private readonly Size _baseSize;

    private UIElement? _contentRoot;
    private WidgetSettingsWindow? _settingsWindow;
    private bool _positionReady;
    private bool _dragging;
    private bool _moved;
    private bool _peeking;
    private bool _collapsed;
    private Point _pressCursor;
    private double _pressLeft;
    private double _pressTop;
    private double _dpiX = 1;
    private double _dpiY = 1;
    private double _restoreLeft;
    private double _restoreTop;
    private DateTime _lastInteraction = DateTime.UtcNow;
    private bool _occlusionPaused;
    private bool _resizing;
    private Point _resizeStartCursor;
    private double _resizeStartHeight;
    private double _resizeScale = 1;

    protected WidgetWindow(WidgetId id, AppSettings settings, SettingsStore store, double width, double height)
    {
        Id = id;
        Settings = settings;
        Store = store;
        _baseSize = new Size(width, height);

        _chrome = new GlassChrome(this, settings, settings.CornerRadius, new Thickness(22, 20, 22, 20));
        _chrome.Glass.IdleIntervalMs = 150;

        _peekTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _peekTimer.Tick += (_, _) => UpdatePeek();
        _peekTimer.Start();

        BuildCollapsedStrip();
        _host.Children.Add(_collapsedPanel);
        _chrome.Content.Children.Add(_host);
        BuildGrip();
        _chrome.Root.Children.Add(_grip);
        _host.Children.Insert(0, _groupBar);
        _chrome.Veil.Cursor = Cursors.SizeAll;

        _occlusionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _occlusionTimer.Tick += (_, _) => UpdateOcclusion();
        _occlusionTimer.Start();

        Title = "Liquid Widget";
        Width = width;
        Height = height;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Topmost = settings.Topmost;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = Ui.TextFont;
        Foreground = Palette.Primary;
        Content = _chrome.Root;

        Loaded += OnLoaded;
        SourceInitialized += (_, _) => Native.MakeToolWindow(this);
        Closed += (_, _) =>
        {
            _chrome.Deactivate();
            _peekTimer.Stop();
            try { _settingsWindow?.Close(); } catch { }
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) _chrome.Activate(Settings);
            else
            {
                _peekTimer.Stop();
                // 隐藏的卡片不应继续抓屏或跑自动刷新定时器，否则会持续占 CPU 并拖慢可见窗口。
                _chrome.Deactivate();
            }
        };

        MouseEnter += (_, _) =>
        {
            _lastInteraction = DateTime.UtcNow;
            RestorePeek();
            if (!_collapsed) _grip.Opacity = 0.85;
        };
        MouseLeave += (_, _) =>
        {
            _lastInteraction = DateTime.UtcNow;
            _grip.Opacity = 0.28;
        };

        Palette.Changed += (_, _) => ApplyInk();
        ApplyGeometry();
        _collapsed = Settings.State(Id).Collapsed;
        ApplyCollapsed();
    }

    public WidgetId Id { get; }

    protected AppSettings Settings { get; }

    protected SettingsStore Store { get; }

    protected InkPalette Palette => _chrome.Ink;

    protected LiquidGlassLayer Glass => _chrome.Glass;

    /// <summary>首次没有保存位置时的落点，由管理器给出。</summary>
    public Point DefaultPosition { get; set; } = new(80, 80);

    public bool IsCollapsed => _collapsed;

    public Rect WindowRect => new(Left, Top, Width, Height);

    public event EventHandler? SettingsRequested;

    public event EventHandler? HideRequested;

    /// <summary>派生类构造完内容后调用。</summary>
    protected void SetContent(UIElement content)
    {
        _contentRoot = content;
        _host.Children.Insert(0, content);
        ApplyCollapsed();
    }

    private InkPalette Ink => Palette;

    /// <summary>卡片专属设置页。派生类把自己的选项加进 page 即可，通用项由设置窗口补齐。</summary>
    internal virtual void BuildSettingsPage(StackPanel page, SettingsUi ui) { }

    /// <summary>设置窗口里改了值之后回调，默认全量刷新。</summary>
    internal virtual void OnCardSettingsChanged()
    {
        ApplySettings();
        Refresh();
    }

    public void ApplySettings()
    {
        Topmost = Settings.Topmost;
        _chrome.Apply(Settings);
        ApplyGeometry();
        _collapsed = Settings.State(Id).Collapsed;
        ApplyCollapsed();
        ApplyClickThrough();
        ApplyInk();
        UpdateGroupBar();
        OnSettingsApplied();
        try { _settingsWindow?.ApplyAppearance(); } catch { }
    }

    /// <summary>只刷新材质与置顶（拖滑杆时用，不触发数据源重载）。</summary>
    public void ApplyAppearance()
    {
        Topmost = Settings.Topmost;
        _chrome.ApplyTheme(Settings);
        Glass.Material = GlassLook.Create(Settings);
        _chrome.SetCornerRadius(EffectiveRadius);
        _chrome.ApplyEffects();
        if (!Settings.ExcludeFromCapture) _chrome.Activate(Settings);
        try { _settingsWindow?.ApplyAppearance(); } catch { }
    }

    public void ApplyClickThrough() => Native.SetClickThrough(this, Settings.ClickThrough);

    /// <summary>锁屏/休眠：停掉抓屏，避免对着黑屏做合成。</summary>
    public void PauseCapture() => Glass.IsActive = false;

    public void ResumeCapture()
    {
        if (!Settings.ExcludeFromCapture) return;
        _chrome.Activate(Settings);
    }

    /// <summary>回到默认落点。</summary>
    public void ResetPlacement(Point point)
    {
        var state = Settings.State(Id);
        state.X = null;
        state.Y = null;
        state.Monitor = "";
        DefaultPosition = point;
        RestorePeek();
        ApplyPlacement();
        Store.SaveSoon();
    }

    public void OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new WidgetSettingsWindow(this, Settings, Store);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>显示器拔插/分辨率变化后，把窗口拉回它所在屏幕的可视区域。</summary>
    public void ClampToVisible()
    {
        var monitor = MonitorForCurrentPosition();
        double left = Math.Clamp(Left, monitor.Work.Left - Width + 80, monitor.Work.Right - 80);
        double top = Math.Clamp(Top, monitor.Work.Top, monitor.Work.Bottom - 40);
        if (Math.Abs(left - Left) < 0.5 && Math.Abs(top - Top) < 0.5) return;
        Left = left;
        Top = top;
        SavePosition();
    }

    public void ToggleCollapse()
    {
        double from = Height;
        _collapsed = !_collapsed;
        Settings.State(Id).Collapsed = _collapsed;
        Store.SaveSoon();
        ApplyCollapsed();
        double to = Height;
        if (Settings.Animations && !FrameClock.ReduceMotion && Math.Abs(from - to) > 0.5 && to > 0)
        {
            var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop,
            };
            BeginAnimation(HeightProperty, animation);
        }
        _grip.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        Glass.RequestRedraw();
    }

    /// <summary>卡片自己要求隐藏（右键菜单或设置窗口），同时同步控制中心的开关。</summary>
    public void RequestHide()
    {
        Settings.State(Id).Enabled = false;
        Store.SaveSoon();
        HideRequested?.Invoke(this, EventArgs.Empty);
        Hide();
    }

    public void NotifyGroupsChanged() => GroupActiveChanged?.Invoke(this, EventArgs.Empty);

    private void BuildCollapsedStrip()
    {
        _collapsedPanel.VerticalAlignment = VerticalAlignment.Center;
        _collapsedPanel.Margin = new Thickness(4, 0, 4, 0);
        _collapsedPanel.Visibility = Visibility.Collapsed;
        _collapsedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _collapsedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _collapsedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _collapsedIcon.Kind = WidgetInfo.Icon(Id);
        _collapsedIcon.Width = 18;
        _collapsedIcon.Height = 18;
        _collapsedIcon.VerticalAlignment = VerticalAlignment.Center;
        _collapsedIcon.Stroke = Palette.Secondary;

        _collapsedLabel.Text = WidgetInfo.Name(Id);
        _collapsedLabel.FontSize = 12.5;
        _collapsedLabel.FontFamily = Ui.TextFont;
        _collapsedLabel.FontWeight = FontWeights.Medium;
        _collapsedLabel.Foreground = Palette.Primary;
        _collapsedLabel.VerticalAlignment = VerticalAlignment.Center;
        _collapsedLabel.Margin = new Thickness(8, 0, 0, 0);

        var hint = new TextBlock
        {
            Text = "双击展开",
            FontSize = 9.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Tertiary,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(10, 0, 2, 0),
        };

        Grid.SetColumn(_collapsedIcon, 0);
        Grid.SetColumn(_collapsedLabel, 1);
        Grid.SetColumn(hint, 2);
        _collapsedLabel.HorizontalAlignment = HorizontalAlignment.Left;
        _collapsedPanel.Children.Add(_collapsedIcon);
        _collapsedPanel.Children.Add(_collapsedLabel);
        _collapsedPanel.Children.Add(hint);
    }

    private void ApplyInk()
    {
        _collapsedLabel.Foreground = Palette.Primary;
        _collapsedIcon.Stroke = Palette.Secondary;
    }

    private double EffectiveRadius
    {
        get
        {
            double scale = WidgetInfo.ScaleOf(Settings.State(Id).Size);
            return Math.Clamp(Settings.CornerRadius * (0.82 + 0.18 * scale), 12, 44);
        }
    }

    private void ApplyGeometry()
    {
        double scale = WidgetInfo.ScaleOf(Settings.State(Id).Size);
        Width = Math.Round(_baseSize.Width * scale);
        double baseHeight = _collapsed
            ? CollapsedHeight
            : Math.Max(84, Settings.State(Id).CustomHeight ?? _baseSize.Height);
        Height = Math.Round(baseHeight * scale);

        if (_host.LayoutTransform is not ScaleTransform transform || Math.Abs(transform.ScaleX - scale) > 0.001)
            _host.LayoutTransform = new ScaleTransform(scale, scale);

        _chrome.SetCornerRadius(EffectiveRadius);
    }

    private void ApplyCollapsed()
    {
        if (_contentRoot is not null)
            _contentRoot.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        _collapsedPanel.Visibility = _collapsed ? Visibility.Visible : Visibility.Collapsed;
        double baseHeight = _collapsed
            ? CollapsedHeight
            : Math.Max(84, Settings.State(Id).CustomHeight ?? _baseSize.Height);
        Height = Math.Round(baseHeight * WidgetInfo.ScaleOf(Settings.State(Id).Size));
        _grip.Visibility = _collapsed ? Visibility.Collapsed : Visibility.Visible;
        if (_collapsed) RestorePeek();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPlacement();
        _chrome.Activate(Settings);
        ApplyClickThrough();
        ApplyRenderProfile();
        OnShown();
        PlayEntrance();
    }

    private bool _entrancePlayed;

    /// <summary>卡片第一次显示时轻微淡入 + 上移；关掉「动画」或系统减少动效时瞬显。</summary>
    private void PlayEntrance()
    {
        if (!Settings.Animations || FrameClock.ReduceMotion) { Opacity = 1; return; }
        if (_entrancePlayed) return;
        _entrancePlayed = true;
        var from = Top + 10;
        Opacity = 0;
        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        var slide = new DoubleAnimation(from, Top, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
        BeginAnimation(OpacityProperty, fade);
        BeginAnimation(TopProperty, slide);
    }

    /// <summary>软件渲染时把抓屏合成降一半频率，避免占满一个核。</summary>
    private void ApplyRenderProfile()
    {
        if (GpuInfo.Active) return;
        Glass.IdleIntervalMs = Math.Max(300, Glass.IdleIntervalMs * 2);
    }

    private void ApplyPlacement()
    {
        var state = Settings.State(Id);
        double x = state.X ?? DefaultPosition.X;
        double y = state.Y ?? DefaultPosition.Y;

        var monitor = ResolveMonitor(state.Monitor, new Point(x, y));
        double maxX = monitor.Work.Right - 80;
        double minX = monitor.Work.Left - Width + 80;
        double maxY = monitor.Work.Bottom - 40;
        double minY = monitor.Work.Top;

        Left = Math.Clamp(x, minX, maxX);
        Top = Math.Clamp(y, minY, maxY);
        _positionReady = true;
    }

    private MonitorArea ResolveMonitor(string device, Point fallback)
    {
        if (!string.IsNullOrEmpty(device))
        {
            foreach (var monitor in Native.Monitors())
                if (string.Equals(monitor.Device, device, StringComparison.OrdinalIgnoreCase)) return monitor;
        }
        return Native.MonitorOf(fallback);
    }

    private MonitorArea MonitorForCurrentPosition()
    {
        var state = Settings.State(Id);
        var center = new Point(Left + Width / 2, Top + Height / 2);
        return ResolveMonitor(state.Monitor, center);
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (!_positionReady || !IsLoaded || _peeking) return;
        SavePosition();
        // 拖动时进快速模式（16ms），停手 700ms 后回到 10fps。
        Glass.RequestRedraw();
    }

    private void SavePosition()
    {
        var state = Settings.State(Id);
        state.X = Left;
        state.Y = Top;
        var monitor = Native.MonitorOf(new Point(Left + Width / 2, Top + Height / 2));
        if (!string.IsNullOrEmpty(monitor.Device)) state.Monitor = monitor.Device;
        Store.SaveSoon();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.Handled) return;
        if (IsInteractive(e.OriginalSource as DependencyObject)) return;

        if (e.ClickCount == 2)
        {
            ToggleCollapse();
            e.Handled = true;
            return;
        }

        BeginDrag();
        e.Handled = true;
    }

    private void BeginDrag()
    {
        if (_docked)
        {
            _docked = false;
            if (_dockedRestoreHeight > 80) Height = _dockedRestoreHeight;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        _dpiX = dpi.DpiScaleX <= 0 ? 1 : dpi.DpiScaleX;
        _dpiY = dpi.DpiScaleY <= 0 ? 1 : dpi.DpiScaleY;
        _pressCursor = Native.CursorPosition();
        _pressLeft = Left;
        _pressTop = Top;
        _dragging = true;
        _moved = false;
        RestorePeek();
        _lastInteraction = DateTime.UtcNow;
        try { CaptureMouse(); } catch { }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_dragging) return;

        var cursor = Native.CursorPosition();
        double dx = (cursor.X - _pressCursor.X) / _dpiX;
        double dy = (cursor.Y - _pressCursor.Y) / _dpiY;
        if (!_moved && Math.Abs(dx) < 2 && Math.Abs(dy) < 2) return;
        _moved = true;

        double left = _pressLeft + dx;
        double top = _pressTop + dy;

        bool snap = Settings.SnapEnabled && (Keyboard.Modifiers & ModifierKeys.Alt) == 0;
        if (snap)
        {
            if (Settings.GridSnap > 0)
            {
                left = Math.Round(left / Settings.GridSnap) * Settings.GridSnap;
                top = Math.Round(top / Settings.GridSnap) * Settings.GridSnap;
            }
            var snapped = Snap(left, top);
            left = snapped.Left;
            top = snapped.Top;
            if (Settings.AlignmentGuides && (snapped.GuideX is not null || snapped.GuideY is not null))
                AlignmentGuides.Show(snapped.GuideX, snapped.GuideY);
            else
                AlignmentGuides.Hide();
        }
        else
        {
            AlignmentGuides.Hide();
        }

        var monitor = Native.MonitorOf(new Point(left + Width / 2, top + Height / 2));
        left = Math.Clamp(left, monitor.Work.Left - Width + 60, monitor.Work.Right - 60);
        top = Math.Clamp(top, monitor.Work.Top, monitor.Work.Bottom - 40);

        Left = left;
        Top = top;
        Glass.RequestRedraw();
    }

    /// <summary>屏幕边与其他卡片的边吸附，返回吸附后的左上角。</summary>
    private (double Left, double Top, double? GuideX, double? GuideY) Snap(double left, double top)
    {
        var xTargets = new List<double>();
        var yTargets = new List<double>();

        foreach (var monitor in Native.Monitors())
        {
            xTargets.Add(monitor.Work.Left);
            xTargets.Add(monitor.Work.Right);
            yTargets.Add(monitor.Work.Top);
            yTargets.Add(monitor.Work.Bottom);
        }

        foreach (Window window in Application.Current.Windows)
        {
            if (ReferenceEquals(window, this) || window is not WidgetWindow other || !other.IsVisible) continue;
            xTargets.Add(other.Left);
            xTargets.Add(other.Left + other.Width);
            yTargets.Add(other.Top);
            yTargets.Add(other.Top + other.Height);
        }

        double bestDx = 0;
        double bestXTarget = 0;
        double bestAdx = SnapDistance + 1;
        foreach (double target in xTargets)
        {
            double dLeft = target - left;
            if (Math.Abs(dLeft) < bestAdx) { bestAdx = Math.Abs(dLeft); bestDx = dLeft; bestXTarget = target; }
            double dRight = target - (left + Width);
            if (Math.Abs(dRight) < bestAdx) { bestAdx = Math.Abs(dRight); bestDx = dRight; bestXTarget = target; }
        }

        double bestDy = 0;
        double bestYTarget = 0;
        double bestAdy = SnapDistance + 1;
        foreach (double target in yTargets)
        {
            double dTop = target - top;
            if (Math.Abs(dTop) < bestAdy) { bestAdy = Math.Abs(dTop); bestDy = dTop; bestYTarget = target; }
            double dBottom = target - (top + Height);
            if (Math.Abs(dBottom) < bestAdy) { bestAdy = Math.Abs(dBottom); bestDy = dBottom; bestYTarget = target; }
        }

        if (bestAdx <= SnapDistance) left += bestDx;
        if (bestAdy <= SnapDistance) top += bestDy;
        return (left, top,
            bestAdx <= SnapDistance ? bestXTarget : null,
            bestAdy <= SnapDistance ? bestYTarget : null);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging) return;
        _dragging = false;
        try { ReleaseMouseCapture(); } catch { }
        AlignmentGuides.Hide();
        if (_moved) SavePosition();
        MaybeDock();
        _lastInteraction = DateTime.UtcNow;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (FindTextBox(e.OriginalSource as DependencyObject) is not null) return;
        ShowMenu();
        e.Handled = true;
    }

    private void ShowMenu()
    {
        var items = new List<GlassMenuItem>
        {
            GlassMenuItem.Item("设置…", OpenSettings),
            GlassMenuItem.Item(_collapsed ? "展开卡片" : "折叠卡片", ToggleCollapse),
            GlassMenuItem.Item("隐藏这张卡片", RequestHide),
            GlassMenuItem.Item("重置位置", () => ResetPlacement(DefaultPosition)),
            GlassMenuItem.Separator(),
            GlassMenuItem.Item("打开控制中心", () => SettingsRequested?.Invoke(this, EventArgs.Empty)),
        };
        GlassMenuWindow.Show(items, Native.CursorPosition());
    }

    private static TextBox? FindTextBox(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is TextBox box) return box;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    /// <summary>按钮、输入框、滑杆，以及自己挂了点击处理的行走自己的路，不触发拖窗。</summary>
    private static bool IsInteractive(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is System.Windows.Controls.Primitives.ButtonBase or TextBoxBase or Slider
                or System.Windows.Controls.Primitives.ScrollBar or System.Windows.Controls.Primitives.Thumb
                or System.Windows.Controls.Primitives.Selector) return true;
            if (node is FrameworkElement { Tag: "click" }) return true;
            node = VisualTreeHelper.GetParent(node);
        }
        return false;
    }

    private bool EdgePeekEnabled => Settings.State(Id).EdgePeek ?? Settings.EdgePeekEnabled;

    private void UpdatePeek()
    {
        if (!IsVisible || _dragging || _collapsed || _settingsWindow is { IsVisible: true }) { RestorePeek(); return; }
        if (!EdgePeekEnabled) { RestorePeek(); return; }
        if (IsMouseOver) { RestorePeek(); return; }
        if ((DateTime.UtcNow - _lastInteraction).TotalMilliseconds < 1500) return;

        var monitor = MonitorForCurrentPosition();
        var rect = WindowRect;
        string edge = monitor.NearestEdge(rect, 3);
        if (edge.Length == 0) { RestorePeek(); return; }

        _restoreLeft = Left;
        _restoreTop = Top;
        _peeking = true;
        switch (edge)
        {
            case "left": Left = monitor.Work.Left - Width + PeekStrip; break;
            case "right": Left = monitor.Work.Right - PeekStrip; break;
            case "top": Top = monitor.Work.Top - Height + PeekStrip; break;
            case "bottom": Top = monitor.Work.Bottom - PeekStrip; break;
        }
    }

    private void RestorePeek()
    {
        if (!_peeking) return;
        _peeking = false;
        Left = _restoreLeft;
        Top = _restoreTop;
        Glass.RequestRedraw();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _lastInteraction = DateTime.UtcNow;
        if (Glass.IsActive) Glass.RequestRedraw();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        Store.SaveSoon();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox)
        {
            Hide();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    /// <summary>控制中心里切换了与这个组件有关的设置。</summary>
    protected virtual void OnSettingsApplied() { }

    protected virtual void OnShown() { }

    public virtual void Refresh() { }

    public virtual void Shutdown() => _chrome.Deactivate();

    /// <summary>贴边侧栏：拖到左/右屏边松手后拉成全高，再拖起来恢复原高度。</summary>
    private void MaybeDock()
    {
        var state = Settings.State(Id);
        if (!state.EdgeDock || _moved == false) return;
        var monitor = MonitorForCurrentPosition();
        bool atLeft = Math.Abs(Left - monitor.Work.Left) <= 6;
        bool atRight = Math.Abs(Left + Width - monitor.Work.Right) <= 6;
        if (!atLeft && !atRight) return;
        _dockedRestoreHeight = Height;
        _docked = true;
        Left = atLeft ? monitor.Work.Left : monitor.Work.Right - Width;
        Top = monitor.Work.Top;
        Height = monitor.Work.Height;
        SavePosition();
        Glass.RequestRedraw();
    }

    /// <summary>同一分组的卡片在标题位置显示切换标签，只显示当前那一张。</summary>
    private void UpdateGroupBar()
    {
        _groupBar.Children.Clear();
        string group = (Settings.State(Id).Group ?? "").Trim();
        if (group.Length == 0)
        {
            _groupBar.Visibility = Visibility.Collapsed;
            if (_contentRoot is FrameworkElement root) root.Margin = new Thickness(0);
            return;
        }

        var members = new List<WidgetId>();
        foreach (var id in WidgetInfo.Order)
            if (string.Equals((Settings.State(id).Group ?? "").Trim(), group, StringComparison.OrdinalIgnoreCase))
                members.Add(id);

        if (members.Count <= 1)
        {
            _groupBar.Visibility = Visibility.Collapsed;
            if (_contentRoot is FrameworkElement onlyRoot) onlyRoot.Margin = new Thickness(0);
            return;
        }

        string active = Settings.GroupActive.TryGetValue(group, out var saved) ? saved : AppSettings.Key(members[0]);
        for (int i = 0; i < members.Count && i < 4; i++)
        {
            var captured = members[i];
            var button = new GlassButton
            {
                Text = WidgetInfo.Name(captured),
                Height = 20,
                Pad = 8,
                TextSize = 9.5,
                Margin = new Thickness(0, 0, 4, 0),
                Variant = string.Equals(active, AppSettings.Key(captured), StringComparison.OrdinalIgnoreCase)
                    ? GlassButtonVariant.Primary
                    : GlassButtonVariant.Ghost,
            };
            System.Windows.Automation.AutomationProperties.SetName(button, "分组切换到 " + WidgetInfo.Name(captured));
            button.Click += (_, _) =>
            {
                Settings.GroupActive[group] = AppSettings.Key(captured);
                Store.SaveSoon();
                GroupActiveChanged?.Invoke(this, EventArgs.Empty);
            };
            _groupBar.Children.Add(button);
        }
        _groupBar.Visibility = Visibility.Visible;
        if (_contentRoot is FrameworkElement groupedRoot) groupedRoot.Margin = new Thickness(0, 22, 0, 0);
    }

    private void BuildGrip()
    {
        _grip.Width = 16;
        _grip.Height = 16;
        _grip.HorizontalAlignment = HorizontalAlignment.Right;
        _grip.VerticalAlignment = VerticalAlignment.Bottom;
        _grip.Background = Brushes.Transparent;
        _grip.Cursor = Cursors.SizeNS;
        _grip.ToolTip = "拖动调整卡片高度";
        _grip.Opacity = 0.28;
        _grip.Margin = new Thickness(0, 0, 4, 2);
        _grip.Child = new TextBlock
        {
            Text = "◢",
            FontSize = 9,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Tertiary,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
            Margin = new Thickness(0, 0, 2, 0),
        };
        _grip.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount != 1 || _collapsed) return;
            _resizing = true;
            _resizeStartCursor = Native.CursorPosition();
            _resizeStartHeight = Height;
            _resizeScale = VisualTreeHelper.GetDpi(this).DpiScaleY;
            if (_resizeScale <= 0) _resizeScale = 1;
            _grip.CaptureMouse();
            e.Handled = true;
        };
        _grip.MouseMove += (_, e) =>
        {
            if (!_resizing) return;
            var cursor = Native.CursorPosition();
            double delta = (cursor.Y - _resizeStartCursor.Y) / _resizeScale;
            double scale = WidgetInfo.ScaleOf(Settings.State(Id).Size);
            double target = Math.Clamp((_resizeStartHeight + delta) / scale, 84, 900);
            Settings.State(Id).CustomHeight = Math.Round(target, 1);
            Height = Math.Round(target * scale);
            Glass.RequestRedraw();
            e.Handled = true;
        };
        _grip.MouseLeftButtonUp += (_, e) =>
        {
            if (!_resizing) return;
            _resizing = false;
            try { _grip.ReleaseMouseCapture(); } catch { }
            Store.SaveSoon();
            e.Handled = true;
        };
    }

    /// <summary>
    /// 遮挡/虚拟桌面守卫：卡片完全被别的窗口盖住、或不在当前虚拟桌面时停掉抓屏，
    /// 重新露出来再恢复。被点击穿透时 WindowFromPoint 看不到自己，所以那一种跳过检测。
    /// </summary>
    private void UpdateOcclusion()
    {
        if (!IsLoaded || !IsVisible) return;
        if (!Settings.OcclusionPause)
        {
            if (_occlusionPaused) { _occlusionPaused = false; ResumeCapture(); }
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;

        bool visible = Native.IsOnCurrentVirtualDesktop(handle);
        if (visible && !Settings.ClickThrough)
        {
            try
            {
                var origin = PointToScreen(new Point(0, 0));
                var dpi = VisualTreeHelper.GetDpi(this);
                double width = ActualWidth * dpi.DpiScaleX;
                double height = ActualHeight * dpi.DpiScaleY;
                int selfPoints = 0;
                foreach (double fx in new[] { 0.12, 0.5, 0.88 })
                {
                    foreach (double fy in new[] { 0.12, 0.5, 0.88 })
                    {
                        int x = (int)Math.Round(origin.X + width * fx);
                        int y = (int)Math.Round(origin.Y + height * fy);
                        if (Native.RootWindowAt(x, y) == handle) selfPoints++;
                    }
                }
                visible = selfPoints > 0;
            }
            catch
            {
                visible = true;
            }
        }

        if (!visible)
        {
            if (!_occlusionPaused)
            {
                _occlusionPaused = true;
                PauseCapture();
            }
        }
        else if (_occlusionPaused)
        {
            _occlusionPaused = false;
            ResumeCapture();
            if (Glass.IsActive) Glass.RequestRedraw();
        }
    }
}
