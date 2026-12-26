using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using LiquidWidget.Core;
using LiquidWidget.DockSystem.Services;

namespace LiquidWidget.DockSystem.UI;

/// <summary>
/// MyDockFinder 风格的启动台：覆盖主屏的应用网格，支持搜索、翻页、回车启动与 Esc 关闭。
/// 应用来源复用开始菜单枚举（DockInstalledApps），不读取或依赖 MyDockFinder 的私有资源。
/// </summary>
public sealed class LaunchpadWindow : Window
{
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpShowWindow = 0x0040;
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private const int Columns = 7;
    private const int Rows = 4;
    private const int PageSize = Columns * Rows;

    private readonly SettingsService _settings;
    private readonly Grid _root = new();
    private readonly UniformGrid _grid = new() { Columns = Columns };
    private readonly ScrollViewer _scroll = new();
    private readonly TextBox _search = new();
    private readonly Border _searchFrame = new();
    private readonly TextBlock _title = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _pageInfo = new();
    private readonly Button _prev;
    private readonly Button _next;
    private List<InstalledApp> _all = new();
    private List<InstalledApp> _filtered = new();
    private int _page;
    private bool _loading;

    private SolidColorBrush _bg = new(Color.FromArgb(0xE6, 0x18, 0x1A, 0x20));
    private SolidColorBrush _text = new(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private SolidColorBrush _muted = new(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF));
    private SolidColorBrush _field = new(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    private SolidColorBrush _hover = new(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));
    private SolidColorBrush _fieldBorder = new(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));

    public LaunchpadWindow(SettingsService settings, ThemeService theme)
    {
        _settings = settings;
        Title = "启动台 · LiquidWidget";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
        var screen = System.Windows.Forms.Screen.PrimaryScreen ?? System.Windows.Forms.Screen.AllScreens[0];
        var bounds = ScreenHelper.DpiBounds(screen);
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = Math.Max(420, bounds.Height - 8);

        _prev = PageButton("上一页", () => { if (_page > 0) { _page--; BuildTiles(); } });
        _next = PageButton("下一页", () => { if (_page + 1 < PageCount) { _page++; BuildTiles(); } });
        BuildLayout();
        ApplyTheme();

        _search.TextChanged += (_, _) => { _page = 0; ApplyFilter(); };
        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += async (_, _) =>
        {
            CoverScreen();
            FocusSearch();
            await LoadAppsAsync();
        };
        Closed += (_, _) => _settings.Changed -= OnSettingsChanged;
        _settings.Changed += OnSettingsChanged;
    }

    private int PageCount => Math.Max(1, (_filtered.Count + PageSize - 1) / PageSize);

    private void BuildLayout()
    {
        _root.Background = _bg;
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(104) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(56) });

        var top = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        _title.Text = "启动台";
        _title.FontSize = 24;
        _title.FontWeight = FontWeights.SemiBold;
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        top.Children.Add(_title);
        _searchFrame.Width = 480;
        _searchFrame.Height = 40;
        _searchFrame.CornerRadius = new CornerRadius(20);
        _searchFrame.BorderThickness = new Thickness(1);
        _searchFrame.Margin = new Thickness(0, 8, 0, 0);
        _search.BorderThickness = new Thickness(0);
        _search.Background = Brushes.Transparent;
        _search.FontSize = 15;
        _search.Padding = new Thickness(18, 0, 18, 0);
        _search.VerticalContentAlignment = VerticalAlignment.Center;
        _search.ToolTip = "搜索应用（回车启动第一个结果，Esc 关闭）";
        _searchFrame.Child = _search;
        top.Children.Add(_searchFrame);
        Grid.SetRow(top, 0);
        _root.Children.Add(top);

        _grid.Margin = new Thickness(12, 4, 12, 8);
        _scroll.Content = _grid;
        _scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _scroll.MaxWidth = 1160;
        _scroll.HorizontalAlignment = HorizontalAlignment.Center;
        _scroll.Focusable = false;
        Grid.SetRow(_scroll, 1);
        _root.Children.Add(_scroll);

        _status.FontSize = 15;
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.VerticalAlignment = VerticalAlignment.Center;
        _status.IsHitTestVisible = false;
        Grid.SetRow(_status, 1);
        _root.Children.Add(_status);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _prev.Margin = new Thickness(0, 0, 18, 0);
        _next.Margin = new Thickness(18, 0, 0, 0);
        _pageInfo.MinWidth = 76;
        _pageInfo.TextAlignment = TextAlignment.Center;
        _pageInfo.VerticalAlignment = VerticalAlignment.Center;
        _pageInfo.FontSize = 12.5;
        footer.Children.Add(_prev);
        footer.Children.Add(_pageInfo);
        footer.Children.Add(_next);
        Grid.SetRow(footer, 2);
        _root.Children.Add(footer);

        Content = _root;
    }

    /// <summary>启动台覆盖整块屏幕（含 AppBar 预留区），避免被 DWM/WPF 自动夹到
    /// 菜单栏和 Dock 的预留工作区里。</summary>
    private void CoverScreen()
    {
        try
        {
            var screen = System.Windows.Forms.Screen.PrimaryScreen ?? System.Windows.Forms.Screen.AllScreens[0];
            var b = screen.Bounds;
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, HwndTopmost, b.Left, b.Top, b.Width, b.Height, SwpShowWindow);
        }
        catch { /* 失败时保留 WPF 设置的屏幕内尺寸 */ }
    }

    private Button PageButton(string text, Action click)
    {
        var b = new Button
        {
            Content = text,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 7, 14, 7),
            Cursor = Cursors.Hand,
            Focusable = false,
            FontSize = 12.5,
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void OnSettingsChanged(object? sender, AppSettings settings) => ApplyTheme();

    private void ApplyTheme()
    {
        var light = _settings.Current.IsLightTheme;
        _bg.Color = light ? Color.FromArgb(0xE6, 0xF2, 0xF2, 0xF7) : Color.FromArgb(0xE6, 0x18, 0x1A, 0x20);
        _text.Color = light ? Color.FromRgb(0x1D, 0x1D, 0x1F) : Color.FromRgb(0xFF, 0xFF, 0xFF);
        _muted.Color = light ? Color.FromArgb(0x99, 0x1D, 0x1D, 0x1F) : Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF);
        _field.Color = light ? Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF);
        _fieldBorder.Color = light ? Color.FromArgb(0x38, 0x3C, 0x3C, 0x43) : Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF);
        _hover.Color = light ? Color.FromArgb(0x16, 0x00, 0x00, 0x00) : Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF);
        _title.Foreground = _text;
        _status.Foreground = _muted;
        _pageInfo.Foreground = _muted;
        _search.Foreground = _text;
        _search.CaretBrush = _text;
        _searchFrame.Background = _field;
        _searchFrame.BorderBrush = _fieldBorder;
        _prev.Foreground = _text;
        _next.Foreground = _text;
        _root.Background = _bg;
        if (!_loading) BuildTiles();
    }

    public void FocusSearch()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!IsVisible) return;
            _search.Focus();
            _search.SelectAll();
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    private async Task LoadAppsAsync()
    {
        if (_all.Count > 0) { ApplyFilter(); return; }
        _loading = true;
        _status.Text = "正在载入应用…";
        _status.Visibility = Visibility.Visible;
        _grid.Children.Clear();
        try
        {
            _all = await Task.Run(() => DockInstalledApps.Enumerate());
        }
        catch { _all = new List<InstalledApp>(); }
        _loading = false;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = (_search.Text ?? string.Empty).Trim();
        _filtered = query.Length == 0
            ? _all
            : _all.Where(a => a.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToList();
        _page = Math.Clamp(_page, 0, PageCount - 1);
        BuildTiles();
    }

    private void BuildTiles()
    {
        _grid.Children.Clear();
        if (_loading) return;
        if (_all.Count == 0)
        {
            _status.Text = "没有找到已安装的应用";
            _status.Visibility = Visibility.Visible;
            _pageInfo.Text = "0 / 0";
            _prev.IsEnabled = _next.IsEnabled = false;
            return;
        }
        if (_filtered.Count == 0)
        {
            _status.Text = "没有匹配的应用";
            _status.Visibility = Visibility.Visible;
            _pageInfo.Text = "0 / 0";
            _prev.IsEnabled = _next.IsEnabled = false;
            return;
        }

        _status.Visibility = Visibility.Collapsed;
        _pageInfo.Text = $"{_page + 1} / {PageCount}";
        _prev.IsEnabled = _page > 0;
        _next.IsEnabled = _page + 1 < PageCount;
        foreach (var app in _filtered.Skip(_page * PageSize).Take(PageSize))
            _grid.Children.Add(BuildTile(app));
    }

    private FrameworkElement BuildTile(InstalledApp app)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        var icon = DockAppInfo.GetIcon(app.PinPath) ?? DockAppInfo.GetIcon(app.LaunchPath);
        if (icon is ImageSource source)
        {
            stack.Children.Add(new Image { Source = source, Width = 58, Height = 58, Stretch = Stretch.Uniform, SnapsToDevicePixels = false });
        }
        else
        {
            var initial = string.IsNullOrWhiteSpace(app.Name) ? "?" : app.Name[..1].ToUpperInvariant();
            stack.Children.Add(new Border
            {
                Width = 58, Height = 58,
                CornerRadius = new CornerRadius(14),
                Background = _field,
                Child = new TextBlock
                {
                    Text = initial,
                    FontSize = 24,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _text,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
        var label = new TextBlock
        {
            Text = app.Name,
            FontSize = 12.5,
            Foreground = _text,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = 36,
            MaxWidth = 112,
            Margin = new Thickness(0, 8, 0, 0),
        };
        stack.Children.Add(label);

        var tile = new Border
        {
            Width = 118,
            Height = 116,
            CornerRadius = new CornerRadius(14),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Margin = new Thickness(6),
            Child = stack,
            ToolTip = app.PinPath,
            Tag = app,
        };
        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Launch(app);
        };
        tile.MouseEnter += (_, _) => tile.Background = _hover;
        tile.MouseLeave += (_, _) => tile.Background = Brushes.Transparent;
        return tile;
    }

    private void Launch(InstalledApp app)
    {
        DockAppLauncher.TryLaunch(app.LaunchPath);
        Close();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
        else if (e.Key == Key.Enter && _filtered.Count > 0)
        {
            e.Handled = true;
            Launch(_filtered[Math.Clamp(_page * PageSize, 0, _filtered.Count - 1)]);
        }
        else if (e.Key == Key.PageDown && _page + 1 < PageCount)
        {
            e.Handled = true;
            _page++;
            BuildTiles();
        }
        else if (e.Key == Key.PageUp && _page > 0)
        {
            e.Handled = true;
            _page--;
            BuildTiles();
        }
    }
}
