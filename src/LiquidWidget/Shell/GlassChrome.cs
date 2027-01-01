using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    private static readonly List<GlassChrome> Lives = new();
    private static Dictionary<IntPtr, int> _zOrder = new();
    private static DateTime _zOrderAt = DateTime.MinValue;

    private readonly Window _window;
    private readonly AppSettings _settings;
    private readonly Border _fallback;
    private readonly bool _settingsSurface;
    private bool _themeDark;
    private readonly Border? _settingsEdge;
    private readonly SolidColorBrush _themeSolidBrush;
    private readonly SolidColorBrush _themeVeilBrush;
    private readonly DispatcherTimer _health;
    private readonly DispatcherTimer _autoTimer;
    private readonly double _radius;
    private bool _fallbackVisible;
    private double _lastAutoLuma;
    private int _dynamicScore;
    private int _idleBase;
    private bool _dynamic;
    private uint _appliedTint;
    private bool _patching;
    private byte[]? _snapshot;
    private int _snapshotWidth;
    private int _snapshotHeight;
    private DateTime _snapshotAt = DateTime.MinValue;
    private readonly Border _fxGradient = new() { IsHitTestVisible = false };
    private readonly System.Windows.Shapes.Rectangle _fxNoise = new() { IsHitTestVisible = false };
    private readonly Border _fxVignette = new() { IsHitTestVisible = false };
    private static ImageSource? _noiseTile;
    private DateTime _retryAt = DateTime.MinValue;
    private int _retryDelaySeconds = 2;
    private Color? _appliedAccent;

    public GlassChrome(Window window, AppSettings settings, double radius = 28, Thickness? contentMargin = null,
        bool settingsSurface = false)
    {
        _window = window;
        _settings = settings;
        _radius = radius;
        _settingsSurface = settingsSurface;
        _themeDark = !settings.IsLightTheme;
        _themeSolidBrush = new SolidColorBrush(_themeDark
            ? Color.FromRgb(0x1C, 0x1C, 0x1E)
            : Color.FromRgb(0xF2, 0xF2, 0xF7));
        var theme = _themeSolidBrush.Color;
        _themeVeilBrush = new SolidColorBrush(Color.FromArgb(settingsSurface ? (byte)0x40 : (byte)0x66,
            theme.R, theme.G, theme.B));
        // 应用有明确的深/浅主题：墨色与色罩不再跟随壁纸亮度来回切换，保证整个界面一致。
        Ink = new InkPalette(settings.IsLightTheme);
        Glass = new LiquidGlassLayer { CornerRadius = radius, Material = MaterialFor(settings) };
        if (settingsSurface) Glass.RedrawBurstMs = 0;
        Glass.BackdropPatcher = PatchBackdrop;

        _fallback = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = _themeSolidBrush,
            BorderBrush = ThemeEdgeBrush(_themeDark, 0x30),
            BorderThickness = new Thickness(1),
            Visibility = Visibility.Collapsed,
        };

        Veil = new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = _themeVeilBrush,
        };

        Content = new Grid { Margin = contentMargin ?? new Thickness(22, 20, 22, 20), Background = Brushes.Transparent };

        Root = new Grid();
        Root.Children.Add(_fallback);
        Root.Children.Add(Glass);
        Root.Children.Add(Veil);
        _fxGradient.CornerRadius = new CornerRadius(radius);
        _fxVignette.CornerRadius = new CornerRadius(radius);
        _fxNoise.RadiusX = radius;
        _fxNoise.RadiusY = radius;
        Root.Children.Add(_fxGradient);
        Root.Children.Add(_fxNoise);
        Root.Children.Add(_fxVignette);
        if (settingsSurface)
        {
            _settingsEdge = new Border
            {
                CornerRadius = new CornerRadius(radius),
                BorderBrush = ThemeEdgeBrush(_themeDark, 0x1A),
                BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
            };
            Root.Children.Add(_settingsEdge);
        }
        Root.Children.Add(Content);
        Core.Ink.SetPalette(Root, Ink);
        ApplyEffects();

        _health = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _health.Tick += (_, _) => SyncFailureState();
        _health.Start();

        // 壁纸取色与动态画面自适应都放在 2.5s 这一档，避免逐帧改材质。
        _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
        _autoTimer.Tick += (_, _) => AutoTick();
        _autoTimer.Start();
    }

    public InkPalette Ink { get; }

    /// <summary>自检用：有多少次把下层玻璃窗口补回背景。</summary>
    public static long PatchCount { get; private set; }

    public LiquidGlassLayer Glass { get; }

    public Grid Root { get; }

    public Border Veil { get; }

    public Grid Content { get; }

    /// <summary>窗口句柄就绪后调用：尝试排除抓屏并开启玻璃，失败则用不透明底。</summary>
    public void Activate(AppSettings settings)
    {
        ApplyTheme(settings);
        // 隐藏的卡片/设置窗口不抓屏、不跑背景定时器；重新显示时再恢复。
        if (!_window.IsVisible)
        {
            Glass.IsActive = false;
            return;
        }
        if (!_health.IsEnabled) _health.Start();
        if (!_autoTimer.IsEnabled) _autoTimer.Start();
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle == IntPtr.Zero) return;

        if (!Lives.Contains(this)) Lives.Add(this);

        bool want = settings.ExcludeFromCapture;
        bool excluded = DesktopBackdropCapture.ExcludeFromCapture(handle, want);
        // 唯一的「硬件加速」开关也决定是否启用需要逐帧抓屏的玻璃表面；关闭后全部走轻量不透明回退。
        Glass.IsActive = GpuInfo.Requested && want && excluded;
        SetFallback(!Glass.IsActive || Glass.HasFailed);
        if (Glass.IsActive) Glass.RequestRedraw();
    }

    public void Apply(AppSettings settings)
    {
        ApplyTheme(settings);
        _appliedTint = 0;
        Glass.Material = MaterialFor(settings);
        ApplyEffects();
        Activate(settings);
    }

    private GlassMaterial MaterialFor(AppSettings settings) =>
        _settingsSurface ? GlassLook.SettingsWindow() : GlassLook.Create(settings);

    /// <summary>应用级深/浅主题：更新回退底板、色罩、窗沿与墨色，供已打开窗口即时刷新。</summary>
    public void ApplyTheme(AppSettings settings)
    {
        _themeDark = !settings.IsLightTheme;
        var theme = _themeDark
            ? Color.FromRgb(0x1C, 0x1C, 0x1E)
            : Color.FromRgb(0xF2, 0xF2, 0xF7);
        _themeSolidBrush.Color = theme;
        _themeVeilBrush.Color = Color.FromArgb(_settingsSurface ? (byte)0x40 : (byte)0x66,
            theme.R, theme.G, theme.B);
        _fallback.BorderBrush = ThemeEdgeBrush(_themeDark, 0x30);
        if (_settingsEdge is not null) _settingsEdge.BorderBrush = ThemeEdgeBrush(_themeDark, 0x1A);
        Ink.SetDarkInk(settings.IsLightTheme, animate: false);
        UpdateVeil();
    }

    /// <summary>磨砂噪点 / 暗角 / 顶部渐变：都画在玻璃与内容之间，不进入合成器与金色哈希。</summary>
    public void ApplyEffects()
    {
        if (_settingsSurface)
        {
            // 设置窗口的材质外观独立于「外观」页：不叠加用户设置的噪点、暗角与顶部渐变。
            _fxGradient.Visibility = Visibility.Collapsed;
            _fxNoise.Visibility = Visibility.Collapsed;
            _fxVignette.Visibility = Visibility.Collapsed;
            return;
        }
        double gradient = Math.Clamp(_settings.GlassGradient, 0, 1);
        _fxGradient.Visibility = gradient > 0.01 ? Visibility.Visible : Visibility.Collapsed;
        if (gradient > 0.01)
        {
            byte alpha = (byte)Math.Clamp(gradient * 90, 0, 255);
            _fxGradient.Background = new LinearGradientBrush(
                Color.FromArgb(alpha, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
        }

        double noise = Math.Clamp(_settings.GlassNoise, 0, 1);
        _fxNoise.Visibility = noise > 0.01 ? Visibility.Visible : Visibility.Collapsed;
        if (noise > 0.01)
        {
            _fxNoise.Fill = new ImageBrush(NoiseTile())
            {
                TileMode = TileMode.Tile,
                Viewbox = new Rect(0, 0, 64, 64),
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewport = new Rect(0, 0, 64, 64),
                ViewportUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.None,
            };
            _fxNoise.Opacity = noise * 0.35;
        }

        double vignette = Math.Clamp(_settings.GlassVignette, 0, 1);
        _fxVignette.Visibility = vignette > 0.01 ? Visibility.Visible : Visibility.Collapsed;
        if (vignette > 0.01)
        {
            var brush = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
                RadiusX = 0.75,
                RadiusY = 0.75,
            };
            brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.5));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 1.0));
            _fxVignette.Background = brush;
            _fxVignette.Opacity = vignette * 0.55;
        }
    }

    private static ImageSource NoiseTile()
    {
        if (_noiseTile is not null) return _noiseTile;
        const int size = 64;
        var random = new Random(7);
        var pixels = new byte[size * size * 4];
        for (int i = 0; i < size * size; i++)
        {
            byte value = (byte)random.Next(0, 256);
            pixels[i * 4] = value;
            pixels[i * 4 + 1] = value;
            pixels[i * 4 + 2] = value;
            pixels[i * 4 + 3] = 255;
        }
        var bitmap = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, size, size), pixels, size * 4, 0);
        bitmap.Freeze();
        _noiseTile = bitmap;
        return bitmap;
    }

    /// <summary>抓屏连续失败时切回不透明底（粘性失败，需要重新激活才恢复）。</summary>
    public void SyncFailureState()
    {
        if (!Glass.IsActive) return;
        if (Glass.HasFailed)
        {
            SetFallback(true);

            if (_settings.AutoRetryCapture)
            {
                if (_retryAt == DateTime.MinValue) _retryAt = DateTime.UtcNow.AddSeconds(2);
                if (DateTime.UtcNow >= _retryAt)
                {
                    Glass.ResetFailure();
                    Activate(_settings);
                    if (Glass.HasFailed)
                    {
                        _retryAt = DateTime.UtcNow.AddSeconds(_retryDelaySeconds);
                        _retryDelaySeconds = Math.Min(60, _retryDelaySeconds * 2);
                    }
                    else
                    {
                        _retryAt = DateTime.MinValue;
                        _retryDelaySeconds = 2;
                    }
                }
            }
        }
        else
        {
            SetFallback(false);
            _retryAt = DateTime.MinValue;
            _retryDelaySeconds = 2;
        }
    }

    public void SetCornerRadius(double radius)
    {
        if (_settingsSurface) return;
        Glass.CornerRadius = radius;
        _fallback.CornerRadius = new CornerRadius(radius);
        Veil.CornerRadius = new CornerRadius(radius);
        if (_settingsEdge is not null) _settingsEdge.CornerRadius = new CornerRadius(radius);
    }

    private void SetFallback(bool visible)
    {
        if (_fallbackVisible == visible) return;
        _fallbackVisible = visible;
        _fallback.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        // 玻璃可用时在底层玻璃上盖主题色罩；玻璃关闭或失败时移除色罩，只露出不透明主题底板。
        UpdateVeil();
        Ink.SetDarkInk(!_themeDark, animate: false);
    }

    private void UpdateVeil() =>
        Veil.Background = _fallbackVisible ? Brushes.Transparent : _themeVeilBrush;

    private static SolidColorBrush ThemeEdgeBrush(bool dark, byte alpha) =>
        new(dark
            ? Color.FromArgb(alpha, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(alpha, 0x3C, 0x3C, 0x43));

    public void Deactivate()
    {
        Lives.Remove(this);
        _health.Stop();
        _autoTimer.Stop();
        Glass.IsActive = false;
        var handle = new WindowInteropHelper(_window).Handle;
        if (handle != IntPtr.Zero) DesktopBackdropCapture.ExcludeFromCapture(handle, false);
    }

    /// <summary>壁纸取色 + 动态画面降帧。</summary>
    private void AutoTick()
    {
        if (!Glass.IsActive) return;
        ApplyBackdropTint();
        ApplyAdaptive();
        ApplyAccent();
        Glass.IdleMultiplier = _settings.SmartFrameRate ? Services.PowerDirector.Factor : 1;
    }

    private void ApplyAccent()
    {
        if (_settingsSurface) return;
        if (!_settings.AccentFromWallpaper)
        {
            if (_appliedAccent is not null)
            {
                _appliedAccent = null;
                Ink.SetAccent(null);
            }
            return;
        }

        var color = Glass.BackdropColor;
        if (_appliedAccent is { } previous &&
            Math.Abs(previous.R - color.R) + Math.Abs(previous.G - color.G) + Math.Abs(previous.B - color.B) < 12)
            return;
        _appliedAccent = color;
        Ink.SetAccent(color);
    }

    private void ApplyBackdropTint()
    {
        if (_settingsSurface) return;
        var material = Glass.Material;
        if (material is null) return;

        if (!_settings.WallpaperTint)
        {
            uint baseTint = GlassLook.TintValue(_settings.Tint);
            if (material.Tint == baseTint) return;
            material.Tint = baseTint;
            Glass.RequestRedraw();
            return;
        }

        var backdrop = Glass.BackdropColor;
        // 只取一点环境色：85% 保持原来的冷暖，15% 吸背后的颜色。
        uint tint = BlendTint(GlassLook.TintValue(_settings.Tint), backdrop, 0.15);
        if (tint == _appliedTint) return;
        _appliedTint = tint;
        material.Tint = tint;
        Glass.RequestRedraw();
    }

    private static uint BlendTint(uint baseTint, System.Windows.Media.Color backdrop, double amount)
    {
        double r = ((baseTint >> 16) & 0xFF) * (1 - amount) + backdrop.R * amount;
        double g = ((baseTint >> 8) & 0xFF) * (1 - amount) + backdrop.G * amount;
        double b = (baseTint & 0xFF) * (1 - amount) + backdrop.B * amount;
        uint ri = (uint)Math.Clamp(r, 0, 255);
        uint gi = (uint)Math.Clamp(g, 0, 255);
        uint bi = (uint)Math.Clamp(b, 0, 255);
        return (ri << 16) | (gi << 8) | bi;
    }

    /// <summary>背后画面持续变化时把刷新降下来；静止后恢复卡片自己的节奏。</summary>
    private void ApplyAdaptive()
    {
        if (!_settings.AdaptiveGlass)
        {
            if (_dynamic)
            {
                Glass.IdleIntervalMs = _idleBase;
                _dynamic = false;
            }
            _dynamicScore = 0;
            return;
        }

        double luma = Glass.BackdropLuminance;
        bool changed = Math.Abs(luma - _lastAutoLuma) > 0.006;
        _lastAutoLuma = luma;
        _dynamicScore = changed ? Math.Min(6, _dynamicScore + 1) : Math.Max(0, _dynamicScore - 1);

        bool wantDynamic = _dynamicScore >= 2;
        if (wantDynamic && !_dynamic)
        {
            _idleBase = Glass.IdleIntervalMs;
            Glass.IdleIntervalMs = Math.Max(280, _idleBase);
            _dynamic = true;
        }
        else if (!wantDynamic && _dynamic)
        {
            Glass.IdleIntervalMs = _idleBase;
            _dynamic = false;
        }
    }

    /// <summary>
    /// 抓屏会把所有玻璃窗口都挖掉，于是"上层玻璃透过下层玻璃"的地方会露出桌面。
    /// 这里把位于本窗口下方的其它玻璃窗口重新渲染进来，补回真实的下层画面，
    /// 保证玻璃只透出它下面的内容。
    /// </summary>
    private void PatchBackdrop(byte[] pixels, int width, int height, int screenX, int screenY)
    {
        if (_patching || Lives.Count <= 1) return;
        _patching = true;
        try
        {
            var selfHandle = new WindowInteropHelper(_window).Handle;
            if (selfHandle == IntPtr.Zero) return;
            // 第一遍只做可见性与屏幕矩形重叠快检；没有任何下层玻璃窗口重叠时
            // 不取 Z 序、不渲染任何快照，静止时几乎零开销。
            var overlaps = new List<(GlassChrome Chrome, IntPtr Handle, int X, int Y, int W, int H, int Left, int Top, int Right, int Bottom)>();
            foreach (var chrome in Lives.ToArray())
            {
                if (ReferenceEquals(chrome, this) || chrome._patching) continue;

                var window = chrome._window;
                if (!window.IsVisible || window.WindowState == WindowState.Minimized || window.Opacity <= 0.01) continue;

                var handle = new WindowInteropHelper(window).Handle;
                if (handle == IntPtr.Zero) continue;

                int x, y, w, h;
                try
                {
                    var origin = window.PointToScreen(new Point(0, 0));
                    var dpi = VisualTreeHelper.GetDpi(window);
                    x = (int)Math.Round(origin.X);
                    y = (int)Math.Round(origin.Y);
                    w = (int)Math.Round(window.ActualWidth * dpi.DpiScaleX);
                    h = (int)Math.Round(window.ActualHeight * dpi.DpiScaleY);
                }
                catch
                {
                    continue;
                }

                if (w < 2 || h < 2) continue;
                int left = Math.Max(screenX, x);
                int top = Math.Max(screenY, y);
                int right = Math.Min(screenX + width, x + w);
                int bottom = Math.Min(screenY + height, y + h);
                if (right <= left || bottom <= top) continue;
                overlaps.Add((chrome, handle, x, y, w, h, left, top, right, bottom));
            }
            if (overlaps.Count == 0) return;

            var order = ZOrderTable();
            if (!order.TryGetValue(selfHandle, out int selfIndex)) return;
            foreach (var overlap in overlaps)
            {
                if (!order.TryGetValue(overlap.Handle, out int otherIndex)) continue;
                if (otherIndex < selfIndex) continue; // 在我的上面：它本来就会盖住我

                var chrome = overlap.Chrome;
                var (x, y, w, h) = (overlap.X, overlap.Y, overlap.W, overlap.H);
                var (left, top, right, bottom) = (overlap.Left, overlap.Top, overlap.Right, overlap.Bottom);

                var snapshot = chrome.RenderSnapshot(w, h);
                if (snapshot is null) continue;
                PatchCount++;

                for (int row = top; row < bottom; row++)
                {
                    int dst = ((row - screenY) * width + (left - screenX)) * 4;
                    int src = ((row - y) * w + (left - x)) * 4;
                    for (int col = left; col < right; col++, dst += 4, src += 4)
                    {
                        int alpha = snapshot[src + 3];
                        if (alpha == 0) continue;
                        if (alpha == 255)
                        {
                            pixels[dst] = snapshot[src];
                            pixels[dst + 1] = snapshot[src + 1];
                            pixels[dst + 2] = snapshot[src + 2];
                            pixels[dst + 3] = 255;
                            continue;
                        }

                        int inverse = 255 - alpha;
                        // 源是 Pbgra32（已预乘），目标是 BGRA（不透明），直接叠加即可。
                        pixels[dst] = (byte)Math.Min(255, snapshot[src] + pixels[dst] * inverse / 255);
                        pixels[dst + 1] = (byte)Math.Min(255, snapshot[src + 1] + pixels[dst + 1] * inverse / 255);
                        pixels[dst + 2] = (byte)Math.Min(255, snapshot[src + 2] + pixels[dst + 2] * inverse / 255);
                        pixels[dst + 3] = 255;
                    }
                }
            }
        }
        catch
        {
            // 补丁只是视觉修正，失败时保持原始抓屏。
        }
        finally
        {
            _patching = false;
        }
    }

    /// <summary>把本窗口当前画面渲染成一张 BGRA 位图，供上层窗口当作背景。缓存 120ms。</summary>
    private byte[]? RenderSnapshot(int width, int height)
    {
        if (_snapshot is not null && _snapshotWidth == width && _snapshotHeight == height &&
            (DateTime.UtcNow - _snapshotAt).TotalMilliseconds < 120)
            return _snapshot;

        try
        {
            var dpi = VisualTreeHelper.GetDpi(_window);
            var bitmap = new RenderTargetBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            bitmap.Render(_window);

            var bytes = new byte[width * height * 4];
            bitmap.CopyPixels(bytes, width * 4, 0);
            _snapshot = bytes;
            _snapshotWidth = width;
            _snapshotHeight = height;
            _snapshotAt = DateTime.UtcNow;
            return bytes;
        }
        catch
        {
            return null;
        }
    }

    private static Dictionary<IntPtr, int> ZOrderTable()
    {
        if (_zOrder.Count > 0 && (DateTime.UtcNow - _zOrderAt).TotalMilliseconds < 50) return _zOrder;
        _zOrder = Native.WindowZOrder();
        _zOrderAt = DateTime.UtcNow;
        return _zOrder;
    }
}
