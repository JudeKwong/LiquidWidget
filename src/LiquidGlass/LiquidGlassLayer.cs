using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace LiquidGlass;

/// <summary>
/// 灵动岛背后的液态玻璃图层。
///
/// 工作方式（对应 Atrium 的 GlassRenderer 一帧）：
///   1. 抓取本图层所在屏幕矩形（窗口已设置 WDA_EXCLUDEFROMCAPTURE，抓到的只是它背后的桌面）；
///   2. 建 mip 链，给模糊档位用；
///   3. 用 <see cref="GlassCompositor"/> 逐像素合成一张预乘 BGRA；
///   4. 写进 WriteableBitmap，按 1:1 像素铺满自己。
///
/// 性能取舍：只抓灵动岛那么大一块（约 400×72），静止时 20 fps、卡片尺寸变化后 700ms 内 30 fps，
/// 桌面完全没有变化时直接跳过重绘。CPU 占用是一个核的百分之几，不需要 D3D 交换链。
/// </summary>
public sealed class LiquidGlassLayer : FrameworkElement
{
    private readonly DesktopBackdropCapture _capture = new();
    private readonly GlassBackdrop _backdrop = new();
    private readonly DispatcherTimer _timer;

    private byte[] _pixels = Array.Empty<byte>();
    private WriteableBitmap? _bitmap;
    private int _pixelWidth;
    private int _pixelHeight;
    private GlassMaterial? _material;
    private double _cornerRadius = 28;
    private bool _active;
    private bool _failed;
    private long _fastUntilTicks;
    private long _lastBackdropHash;
    private long _lastLuminanceTicks;
    private int _lastRenderWidth;
    private int _lastRenderHeight;
    private double _lastDpi = 1;
    private double _backdropLuminance;
    private System.Windows.Media.Color _backdropColor = System.Windows.Media.Colors.White;
    private GlassSpec _lastSpec;
    private readonly System.Diagnostics.Stopwatch _frameWatch = new();
    private readonly System.Diagnostics.Stopwatch _stageWatch = new();

    public LiquidGlassLayer()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
        _timer.Tick += (_, _) => Tick();
        Loaded += (_, _) => RestartTimer();
        Unloaded += (_, _) => _timer.Stop();
        IsVisibleChanged += (_, _) => RestartTimer();
    }

    /// <summary>抓屏/合成连续失败后置位，宿主据此回退到原来的不透明外观。</summary>
    public bool HasFailed => _failed;

    /// <summary>
    /// 本地扩展：玻璃背后（不含本窗口）画面的平均亮度，0..1。
    /// 宿主用它决定压白字还是黑字，避免在亮壁纸上白字读不清。合成与哈希未改动。
    /// </summary>
    public double BackdropLuminance => _backdropLuminance;

    /// <summary>
    /// 本地扩展：中心区域的平均颜色，供宿主做壁纸取色。
    /// 与亮度同一轮采样，合成路径与金色哈希均未改动。
    /// </summary>
    public System.Windows.Media.Color BackdropColor => _backdropColor;

    /// <summary>亮度变化超过 0.02 时触发（最多约 2.5 次/秒）。</summary>
    public event EventHandler<double>? BackdropLuminanceChanged;

    /// <summary>本地扩展：实际合成过的帧数与累计耗时，便于宿主做性能自检。</summary>
    public long FrameCount { get; private set; }

    public double TotalFrameMilliseconds { get; private set; }

    public double LastFrameMilliseconds { get; private set; }

    public long CaptureCount { get; private set; }

    public double TotalCaptureMilliseconds { get; private set; }

    public double TotalMipMilliseconds { get; private set; }

    /// <summary>清掉失败标记，让图层有机会重试（切换显示器、主题或用户重新开启时）。</summary>
    public void ResetFailure() => _failed = false;

    public GlassMaterial? Material
    {
        get => _material;
        set { _material = value; RequestRedraw(); }
    }

    /// <summary>形状圆角（DIP），跟随灵动岛卡片的 CornerRadius。</summary>
    public double CornerRadius
    {
        get => _cornerRadius;
        set
        {
            if (Math.Abs(_cornerRadius - value) < 0.01) return;
            _cornerRadius = value;
            RequestRedraw();
        }
    }

    /// <summary>是否启用玻璃（关闭时停止抓屏，宿主恢复自己的底色）。</summary>
    public bool IsActive
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            _failed = false;
            if (!value) _timer.Stop();
            else RestartTimer();
            RequestRedraw();
        }
    }

    /// <summary>
    /// 本地扩展：静止时的刷新间隔（毫秒，默认 50 = 20fps）。
    /// 桌面小组件在壁纸动效/视频上会把 CPU 吃满，宿主可以降到 100ms（10fps）；
    /// 拖动时宿主调用 <see cref="RequestRedraw"/> 进入 16ms 快速模式，手感不受影响。
    /// </summary>
    public int IdleIntervalMs { get; set; } = 50;

    /// <summary>
    /// 本地扩展：材质 / 圆角 / 位置变化后进入 16ms 快速重绘的持续时间（毫秒，默认 700）。
    /// 大面积表面（如设置窗口）可设为 0，让下一次空闲刷新直接出新帧，避免整窗逐帧重绘。
    /// </summary>
    public int RedrawBurstMs { get; set; } = 700;

    /// <summary>省电倍数：远程桌面/电池/会议时宿主把它调大，抓屏频率等比下降。</summary>
    public double IdleMultiplier { get; set; } = 1;

    /// <summary>
    /// 本地扩展：抓屏完成、合成之前对背景像素做一次修正。
    /// 参数为 BGRA 缓冲、宽、高、屏幕物理坐标。宿主用它把下层玻璃窗口补回背景，
    /// 避免两块玻璃互相把对方挖成洞。默认 null，不影响金色哈希。
    /// </summary>
    public Action<byte[], int, int, int, int>? BackdropPatcher { get; set; }

    /// <summary>强制下一帧重绘（材质、圆角、位置变化时调用）。</summary>
    public void RequestRedraw()
    {
        _lastBackdropHash = 0;
        _fastUntilTicks = RedrawBurstMs > 0 ? Environment.TickCount64 + RedrawBurstMs : 0;
        if (_active) RestartTimer();
        else InvalidateVisual();
    }

    private void RestartTimer()
    {
        if (_active && IsVisible && IsLoaded && !_failed)
        {
            if (!_timer.IsEnabled) _timer.Start();
        }
        else if (_timer.IsEnabled)
        {
            _timer.Stop();
        }
    }

    private void Tick()
    {
        // 卡片尺寸变化后的 700ms 内用高帧率跟住动画，静止时退回 20fps 省电。
        var interval = Environment.TickCount64 < _fastUntilTicks
            ? 16
            : Math.Clamp(IdleIntervalMs * Math.Clamp(IdleMultiplier, 0.25, 8), 16, 10000);
        if (Math.Abs(_timer.Interval.TotalMilliseconds - interval) > 0.5)
            _timer.Interval = TimeSpan.FromMilliseconds(interval);
        if (_active) Update();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        _fastUntilTicks = RedrawBurstMs > 0 ? Environment.TickCount64 + RedrawBurstMs : 0;
    }

    private void Update()
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 2 || height < 2)
            return;

        var dpi = VisualTreeHelper.GetDpi(this);
        double scale = dpi.DpiScaleX;

        int pw = Math.Max(1, (int)Math.Round(width * scale));
        int ph = Math.Max(1, (int)Math.Round(height * scale));
        if (pw > 4096 || ph > 4096)
        {
            Fail("尺寸异常");
            return;
        }

        // 本图层左上角在屏幕上的物理位置。
        Point origin;
        try
        {
            origin = PointToScreen(new Point(0, 0));
        }
        catch
        {
            Fail("取屏幕坐标失败");
            return;
        }

        _stageWatch.Restart();
        bool captured = _capture.Capture((int)Math.Round(origin.X), (int)Math.Round(origin.Y), pw, ph, _backdrop);
        _stageWatch.Stop();
        TotalCaptureMilliseconds += _stageWatch.Elapsed.TotalMilliseconds;
        CaptureCount++;
        if (!captured)
        {
            Fail("抓屏失败");
            return;
        }

        try
        {
            BackdropPatcher?.Invoke(_backdrop.Base, pw, ph,
                (int)Math.Round(origin.X), (int)Math.Round(origin.Y));
        }
        catch
        {
            // 宿主补丁失败不影响本帧渲染。
        }

        UpdateLuminance(pw, ph);

        long hash = HashBackdrop(_backdrop.Base);
        var spec = GlassSpec.For(_material ?? GlassMaterial.Liquid(), scale, _cornerRadius, insetDip: 0);

        bool sameFrame = hash == _lastBackdropHash
                         && pw == _lastRenderWidth && ph == _lastRenderHeight
                         && _lastDpi == scale && spec == _lastSpec;
        if (sameFrame && _bitmap is not null)
            return;

        _lastBackdropHash = hash;
        _lastRenderWidth = pw;
        _lastRenderHeight = ph;
        _lastDpi = scale;
        _lastSpec = spec;

        _stageWatch.Restart();
        _backdrop.BuildMips();
        _stageWatch.Stop();
        TotalMipMilliseconds += _stageWatch.Elapsed.TotalMilliseconds;

        _frameWatch.Restart();

        int length = pw * ph * 4;
        if (_pixels.Length != length) _pixels = new byte[length];
        else Array.Clear(_pixels);

        GlassCompositor.DrawOverlay(_backdrop, _pixels, 0, 0, pw, ph, spec);

        if (_bitmap is null || _bitmap.PixelWidth != pw || _bitmap.PixelHeight != ph)
        {
            _bitmap = new WriteableBitmap(pw, ph, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null);
            _pixelWidth = pw;
            _pixelHeight = ph;
        }

        _bitmap.Lock();
        System.Runtime.InteropServices.Marshal.Copy(_pixels, 0, _bitmap.BackBuffer, length);
        _bitmap.AddDirtyRect(new Int32Rect(0, 0, pw, ph));
        _bitmap.Unlock();

        InvalidateVisual();
        _frameWatch.Stop();
        LastFrameMilliseconds = _frameWatch.Elapsed.TotalMilliseconds;
        TotalFrameMilliseconds += LastFrameMilliseconds;
        FrameCount++;
    }

    /// <summary>稀疏采样做一次哈希：桌面没动时省掉 mip 与逐像素合成。</summary>
    private static long HashBackdrop(byte[] pixels)
    {
        long hash = unchecked((long)1469598103934665603UL);
        int step = Math.Max(1, pixels.Length / 512);
        for (int i = 0; i < pixels.Length; i += step)
        {
            hash ^= pixels[i];
            hash *= 1099511628211L;
        }
        return hash;
    }

    /// <summary>中心区域稀疏采样求平均亮度（BGRA，luma 用 Rec.709 系数）。</summary>
    private void UpdateLuminance(int width, int height)
    {
        long now = Environment.TickCount64;
        if (now - _lastLuminanceTicks < 400) return;
        _lastLuminanceTicks = now;

        var pixels = _backdrop.Base;
        int x0 = width / 6, x1 = width - width / 6;
        int y0 = height / 6, y1 = height - height / 6;
        if (x1 <= x0 || y1 <= y0) return;

        int stepX = Math.Max(1, (x1 - x0) / 32);
        int stepY = Math.Max(1, (y1 - y0) / 24);
        double sum = 0;
        double red = 0, green = 0, blue = 0;
        int count = 0;
        for (int y = y0; y < y1; y += stepY)
        {
            int row = y * width;
            for (int x = x0; x < x1; x += stepX)
            {
                int i = (row + x) * 4;
                blue += pixels[i];
                green += pixels[i + 1];
                red += pixels[i + 2];
                sum += (0.0722 * pixels[i] + 0.7152 * pixels[i + 1] + 0.2126 * pixels[i + 2]) / 255.0;
                count++;
            }
        }
        if (count == 0) return;

        var color = System.Windows.Media.Color.FromRgb(
            (byte)Math.Clamp(red / count, 0, 255),
            (byte)Math.Clamp(green / count, 0, 255),
            (byte)Math.Clamp(blue / count, 0, 255));
        if (Math.Abs(color.R - _backdropColor.R) > 2 ||
            Math.Abs(color.G - _backdropColor.G) > 2 ||
            Math.Abs(color.B - _backdropColor.B) > 2)
        {
            _backdropColor = color;
        }

        double luma = sum / count;
        if (Math.Abs(luma - _backdropLuminance) < 0.02) return;
        _backdropLuminance = luma;
        try
        {
            BackdropLuminanceChanged?.Invoke(this, luma);
        }
        catch
        {
            // 宿主回调异常不影响渲染。
        }
    }

    private void Fail(string reason)
    {
        if (_failed) return;
        _failed = true;
        _timer.Stop();
        GlassDiagnostics.Warn($"LiquidGlass: {reason}，回退到不透明外观");
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (!_active || _failed || _bitmap is null || _pixelWidth == 0 || _pixelHeight == 0)
            return;
        dc.DrawImage(_bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
    }
}
