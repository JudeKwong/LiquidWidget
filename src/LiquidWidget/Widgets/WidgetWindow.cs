using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidGlass;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 所有桌面小组件的共同外壳：真实液态玻璃抓屏层在最底层，上面是一层随壁纸明暗切换的
/// 对比薄膜，再上面才是内容。拖动空白处移动窗口；右键打开控制中心；位置写回设置。
/// </summary>
public abstract class WidgetWindow : Window
{
    private readonly GlassChrome _chrome;
    private bool _positionReady;

    protected WidgetWindow(WidgetId id, AppSettings settings, SettingsStore store, double width, double height)
    {
        Id = id;
        Settings = settings;
        Store = store;

        _chrome = new GlassChrome(this, settings, 28, new Thickness(22, 20, 22, 20));
        _chrome.Glass.IdleIntervalMs = 100;
        _chrome.Veil.Cursor = Cursors.SizeAll;
        _chrome.Veil.MouseLeftButtonDown += OnVeilMouseDown;
        MouseRightButtonUp += OnWindowRightClick;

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
        Closed += (_, _) => _chrome.Deactivate();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) _chrome.Activate(Settings);
        };
    }

    public WidgetId Id { get; }

    protected AppSettings Settings { get; }

    protected SettingsStore Store { get; }

    protected InkPalette Palette => _chrome.Ink;

    protected LiquidGlassLayer Glass => _chrome.Glass;

    /// <summary>首次没有保存位置时的落点，由管理器给出。</summary>
    public Point DefaultPosition { get; set; } = new(80, 80);

    public event EventHandler? SettingsRequested;

    /// <summary>派生类构造完内容后调用。</summary>
    protected void SetContent(UIElement content) => _chrome.Content.Children.Add(content);

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyPlacement();
        _chrome.Activate(Settings);
        OnShown();
    }

    private void OnVeilMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 1) return;
        try { DragMove(); } catch { }
        e.Handled = true;
    }

    /// <summary>右键卡片任意空白处回到控制中心；便签输入框保留自己的右键菜单。</summary>
    private void OnWindowRightClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindTextBox(source) is not null) return;
        SettingsRequested?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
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

    private void ApplyPlacement()
    {
        var state = Settings.State(Id);
        double x = state.X ?? DefaultPosition.X;
        double y = state.Y ?? DefaultPosition.Y;

        // 显示器拔掉/分辨率变化后，把窗口拉回可视区域。
        var area = SystemParameters.WorkArea;
        double maxX = area.Right - 80;
        double minX = area.Left - Width + 80;
        double maxY = area.Bottom - 40;
        double minY = area.Top;
        Left = Math.Clamp(x, minX, maxX);
        Top = Math.Clamp(y, minY, maxY);
        _positionReady = true;
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        if (!_positionReady || !IsLoaded) return;
        var state = Settings.State(Id);
        state.X = Left;
        state.Y = Top;
        Store.SaveSoon();
        // 拖动时进快速模式（16ms），停手 700ms 后回到 10fps。
        Glass.RequestRedraw();
    }

    /// <summary>按当前设置刷新材质、置顶与抓屏排除，并通知内容层。</summary>
    public void ApplySettings()
    {
        Topmost = Settings.Topmost;
        _chrome.Apply(Settings);
        OnSettingsApplied();
    }

    /// <summary>只刷新材质与置顶（拖滑杆时用，不触发数据源重载）。</summary>
    public void ApplyAppearance()
    {
        Topmost = Settings.Topmost;
        Glass.Material = GlassLook.Create(Settings);
        if (!Settings.ExcludeFromCapture) _chrome.Activate(Settings);
    }

    /// <summary>回到默认落点。</summary>
    public void ResetPlacement(Point point)
    {
        var state = Settings.State(Id);
        state.X = null;
        state.Y = null;
        DefaultPosition = point;
        ApplyPlacement();
        Store.SaveSoon();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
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
        }
        base.OnKeyDown(e);
    }

    /// <summary>控制中心里切换了与这个组件有关的设置。</summary>
    protected virtual void OnSettingsApplied() { }

    protected virtual void OnShown() { }

    public virtual void Refresh() { }

    public virtual void Shutdown() => _chrome.Deactivate();
}
