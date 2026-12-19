using System;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>圆环进度：玻璃槽 + 强调色圆弧，用于番茄钟倒计时。</summary>
public sealed class RingProgress : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(RingProgress),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(RingProgress),
        new FrameworkPropertyMetadata(7.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public RingProgress()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 20 || h < 20) return;

        var ink = Ink.PaletteOf(this);
        double thickness = Math.Min(Thickness, Math.Min(w, h) / 4);
        var center = new Point(w / 2, h / 2);
        double radius = (Math.Min(w, h) - thickness) / 2;

        var trackPen = new Pen(new SolidColorBrush(WithAlpha(ink.Track.Color, 0x50)), thickness);
        dc.DrawEllipse(null, trackPen, center, radius, radius);

        double value = Math.Clamp(Value, 0, 1);
        if (value <= 0.001) return;

        var fillPen = new Pen(ink.Accent, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };

        if (value >= 0.999)
        {
            dc.DrawEllipse(null, fillPen, center, radius, radius);
        }
        else
        {
            double sweep = 360 * value;
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(PointOnCircle(center, radius, -90), false, false);
                ctx.ArcTo(PointOnCircle(center, radius, -90 + sweep),
                    new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false);
            }
            geometry.Freeze();
            dc.DrawGeometry(null, fillPen, geometry);
        }

        // 顶部一段柔光，让圆环看起来是玻璃做的
        var glossPen = new Pen(new SolidColorBrush(Color.FromArgb(0x50, 255, 255, 255)), thickness * 0.34)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        var gloss = new StreamGeometry();
        using (var ctx = gloss.Open())
        {
            ctx.BeginFigure(PointOnCircle(center, radius - thickness * 0.22, -150), false, false);
            ctx.ArcTo(PointOnCircle(center, radius - thickness * 0.22, -60),
                new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
        }
        gloss.Freeze();
        dc.DrawGeometry(null, glossPen, gloss);
    }

    private static Point PointOnCircle(Point center, double radius, double degrees)
    {
        double radians = degrees * Math.PI / 180.0;
        return new Point(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
    }

    private static Color WithAlpha(Color color, byte alpha) => Color.FromArgb(alpha, color.R, color.G, color.B);
}