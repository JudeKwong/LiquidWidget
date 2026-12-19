using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidGlass;
using LiquidWidget.Core;

namespace LiquidWidget.Shell;

/// <summary>
/// 一个玻璃窗口的公共外壳：真实抓屏层 + 不透明回退底 + 自适应对比薄膜 + 内容层。
/// 换成不透明外观时只显示回退底，绝不留下半透明残影。
/// </summary>
public sealed class GlassChrome
{
    private readonly Window _window;
    private readonly Border _fallback;
    private readonly DispatcherTimer _health;
    private readonly DispatcherTimer _inkTimer;
    private readonly double _radius;
    private bool _fallbackVisible;
    private bool _lumaInitialized;
    private double _lumaEma;
    private DateTime _lastInkSwitch = DateTime.MinValue;

    public GlassChrome(Window window, AppSettings settings, double radius = 28, Thickness? contentMargin = null)
    {
        _window = window;
        _radius = radius;
        Ink = new InkPalette();
        Glass = new LiquidGlassLayer { CornerRadius = radius, Material = GlassLook.Create(settings) };

        _fallback = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x12, 0x15, 0x1C)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Visibility = Visibility.Collapsed,
        };

        Veil = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = Ink.FilmTop,
        };

        Content = new Grid { Margin = contentMargin ?? new Thickness(22, 20, 22, 20), Background = Brushes.Transparent };

        Root = new Grid();
        Root.Children.Add(_fallback);
        Root.Children.Add(Glass);
        Root.Children.Add(Veil);
        Root.Children.Add(Content);
        Core.Ink.SetPalette(Root, Ink);

        _health = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _health.Tick += (_, _) => SyncFailureState();
        _health.Start();

        // 每 500ms 读一次背景亮度；带迟滞与冷却，避免动态壁纸下反复切墨色把界面重新渲染到 60fps。
        _inkTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _inkTimer.Tick += (_, _) => PollInk();
        _inkTimer.Start();
    }

    public InkPalette Ink { get; }

    public LiquidGlassLayer Glass { get; }

    public Grid Root { get; }

    public Border Veil { get; }

    public Grid Content { get; }

    /// <summary>窗口句柄就绪后调用：尝试排除抓屏并开启玻璃，失败则用不透明底。</summary>
    public void Activate(AppSettings settings)
    {
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero) return;

        bool want = settings.ExcludeFromCapture;
        bool excluded = DesktopBackdropCapture.ExcludeFromCapture(handle, want);
        Glass.IsActive = want && excluded;
        SetFallback(!Glass.IsActive || Glass.HasFailed);
        if (Glass.IsActive) Glass.RequestRedraw();
    }

    public void Apply(AppSettings settings)
    {
        Glass.Material = GlassLook.Create(settings);
        Activate(settings);
    }

    /// <summary>抓屏连续失败时切回不透明底（粘性失败，需要重新激活才恢复）。</summary>
    public void SyncFailureState()
    {
        if (!Glass.IsActive) return;
        if (Glass.HasFailed)
        {
            SetFallback(true);
            Ink.SetDarkInk(false);
        }
        else
        {
            SetFallback(false);
        }
    }

    public void SetCornerRadius(double radius)
    {
        Glass.CornerRadius = radius;
        _fallback.CornerRadius = new CornerRadius(radius);
        Veil.CornerRadius = new CornerRadius(radius);
    }

    private void SetFallback(bool visible)
    {
        if (_fallbackVisible == visible) return;
        _fallbackVisible = visible;
        _fallback.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible) Ink.SetDarkInk(false);
    }

    private void PollInk()
    {
        if (!Glass.IsActive) return;

        double luma = Glass.BackdropLuminance;
        if (double.IsNaN(luma)) return;

        if (!_lumaInitialized)
        {
            _lumaInitialized = true;
            _lumaEma = luma;
            if (luma > 0.55) Ink.SetDarkInk(true, animate: false);
            return;
        }

        // EMA 抹掉滚动内容/视频造成的抖动。
        _lumaEma = _lumaEma * 0.75 + luma * 0.25;

        if ((DateTime.UtcNow - _lastInkSwitch).TotalSeconds < 4) return;

        // 迟滞区间 0.40–0.66：落在里面的画面不切换，避免明暗交界处闪烁。
        bool wantDark = Ink.DarkInk ? _lumaEma > 0.40 : _lumaEma > 0.66;
        if (wantDark == Ink.DarkInk) return;

        _lastInkSwitch = DateTime.UtcNow;
        Ink.SetDarkInk(wantDark);
    }

    public void Deactivate()
    {
        _health.Stop();
        _inkTimer.Stop();
        Glass.IsActive = false;
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle != IntPtr.Zero) DesktopBackdropCapture.ExcludeFromCapture(handle, false);
    }
}
