using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>
/// 玻璃开关：轨道是玻璃槽，滑块是实心玻璃珠。
/// 松手用 27/release、ζ .82 吸附；拖动中被禁用、失焦直接回到真实状态。
/// </summary>
public class GlassToggle : ToggleButton, IFrameTicker
{
    private readonly Spring _position = new(27, 0.82);
    private bool _hover;

    public GlassToggle()
    {
        Template = new ControlTemplate(typeof(GlassToggle));
        Focusable = true;
        IsTabStop = true;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsNaN(Width) ? 46 : Width;
        double height = double.IsNaN(Height) ? 26 : Height;
        return new Size(Math.Min(width, availableSize.Width), Math.Min(height, availableSize.Height));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        double w = ActualWidth, h = ActualHeight;
        if (w < 8 || h < 8) return;

        var track = new Rect(0.5, 3.5, w - 1, h - 7);
        double trackRadius = track.Height / 2;

        var trackBrush = IsChecked == true ? ink.Accent : ink.Track;
        dc.DrawRoundedRectangle(trackBrush, null, track, trackRadius, trackRadius);
        if (IsChecked == true)
        {
            var glow = new LinearGradientBrush(Color.FromArgb(0x66, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
            dc.DrawRoundedRectangle(glow, null, track, trackRadius, trackRadius);
        }
        dc.DrawRoundedRectangle(null, new Pen(ink.Stroke, 1), track, trackRadius, trackRadius);

        double radius = track.Height / 2 - 2.5;
        double left = track.X + radius + 2.5;
        double right = track.Right - radius - 2.5;
        double x = left + (right - left) * _position.Value;
        var center = new Point(x, h / 2);

        GlassDraw.KnobShadow(dc, center, radius);
        var knob = new SolidColorBrush(ink.Knob.Color);
        dc.DrawEllipse(knob, null, center, radius, radius);

        if (_hover && !IsPressed)
        {
            var halo = new SolidColorBrush(Color.FromArgb(0x22, 255, 255, 255));
            dc.DrawEllipse(halo, null, center, radius + 3, radius + 3);
            dc.DrawEllipse(knob, null, center, radius, radius);
        }

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, new Rect(0, 0, w, h), h / 2, ink);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == IsCheckedProperty)
        {
            _position.Target = IsChecked == true ? 1 : 0;
            if (FrameClock.ReduceMotion) { _position.Snap(); InvalidateVisual(); }
            else FrameClock.Add(this);
        }
        else if (e.Property == IsEnabledProperty && !IsEnabled)
        {
            _position.Target = IsChecked == true ? 1 : 0;
            _position.Snap();
            InvalidateVisual();
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        InvalidateVisual();
    }

    public bool Tick(double dt)
    {
        bool moving = _position.Step(dt);
        InvalidateVisual();
        return moving;
    }
}
