using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>
/// 玻璃滑块：5px 玻璃槽 + 白色玻璃珠。拖动时珠子用 55/0.92 跟随，
/// 键盘方向键、PageUp/Down、Home/End 都可用，读屏拿到的仍是标准 RangeValue。
/// </summary>
public class GlassSlider : Slider, IFrameTicker
{
    private readonly Spring _thumb = new(55, 0.92);
    private bool _dragging;

    public GlassSlider()
    {
        Template = new ControlTemplate(typeof(GlassSlider));
        Focusable = true;
        IsTabStop = true;
        Height = 30;
        MinWidth = 120;
        IsMoveToPointEnabled = true;
        SnapsToDevicePixels = true;
        SmallChange = 0.01;
        LargeChange = 0.1;
        Cursor = Cursors.Hand;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsNaN(Width) ? Math.Max(120, Math.Min(availableSize.Width, 260)) : Width;
        double height = double.IsNaN(Height) ? 30 : Height;
        return new Size(Math.Min(width, availableSize.Width), height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || h < 8) return;

        double range = Maximum - Minimum;
        double normalized = range <= 0 ? 0 : (Value - Minimum) / range;

        var track = new Rect(4, h / 2 - 2.5, Math.Max(1, w - 8), 5);
        double trackRadius = track.Height / 2;
        dc.DrawRoundedRectangle(ink.Track, null, track, trackRadius, trackRadius);

        double progressWidth = track.Width * Math.Clamp(normalized, 0, 1);
        if (progressWidth > 0.5)
        {
            var fill = new RectangleGeometry(new Rect(track.X, track.Y, progressWidth, track.Height), trackRadius, trackRadius);
            dc.DrawGeometry(ink.Accent, null, fill);
            var gloss = new LinearGradientBrush(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawGeometry(gloss, null, fill);
        }

        double radius = 8.5;
        double cx = track.X + Math.Clamp(_thumb.Value, 0, 1) * track.Width;
        cx = Math.Clamp(cx, track.X + radius, track.Right - radius);
        var center = new Point(cx, h / 2);

        GlassDraw.KnobShadow(dc, center, radius);
        dc.DrawEllipse(ink.Knob, new Pen(new SolidColorBrush(Color.FromArgb(0x33, 0, 0, 0)), 1), center, radius, radius);
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x88, 255, 255, 255)), null, new Point(cx - 2, h / 2 - 2.4), 2.4, 2.4);

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, new Rect(0, 0, w, h), h / 2, ink);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ValueProperty)
        {
            double range = Maximum - Minimum;
            _thumb.Target = range <= 0 ? 0 : (Value - Minimum) / range;
            if (_dragging) _thumb.Omega = 55;
            if (FrameClock.ReduceMotion) { _thumb.Snap(); InvalidateVisual(); }
            else FrameClock.Add(this);
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        _dragging = true;
        CaptureMouse();
        SetFromPoint(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) SetFromPoint(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _dragging = false;
        ReleaseMouseCapture();
        _thumb.Omega = 55;
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _dragging = false;
    }

    private void SetFromPoint(Point point)
    {
        double w = ActualWidth;
        if (w <= 8) return;
        double normalized = Math.Clamp((point.X - 4) / Math.Max(1, w - 8), 0, 1);
        Value = Minimum + normalized * (Maximum - Minimum);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        double step = SmallChange;
        bool handled = true;
        switch (e.Key)
        {
            case Key.Left:
            case Key.Down:
                Value = Math.Max(Minimum, Value - step);
                break;
            case Key.Right:
            case Key.Up:
                Value = Math.Min(Maximum, Value + step);
                break;
            case Key.PageDown:
                Value = Math.Max(Minimum, Value - LargeChange);
                break;
            case Key.PageUp:
                Value = Math.Min(Maximum, Value + LargeChange);
                break;
            case Key.Home:
                Value = Minimum;
                break;
            case Key.End:
                Value = Maximum;
                break;
            default:
                handled = false;
                break;
        }

        if (handled) e.Handled = true;
        else base.OnKeyDown(e);
    }

    public bool Tick(double dt)
    {
        bool moving = _thumb.Step(dt);
        InvalidateVisual();
        return moving;
    }
}
