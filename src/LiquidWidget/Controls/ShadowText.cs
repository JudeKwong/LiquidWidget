using System;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>带投影的大号数字/标题：先画一层暗影再压主色，保证在复杂壁纸上也清楚。</summary>
public sealed class ShadowText : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(ShadowText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextSizeProperty = DependencyProperty.Register(
        nameof(TextSize), typeof(double), typeof(ShadowText),
        new FrameworkPropertyMetadata(44.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty WeightProperty = DependencyProperty.Register(
        nameof(Weight), typeof(FontWeight), typeof(ShadowText),
        new FrameworkPropertyMetadata(FontWeights.SemiBold, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(ShadowText),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShadowProperty = DependencyProperty.Register(
        nameof(Shadow), typeof(Brush), typeof(ShadowText),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public double TextSize
    {
        get => (double)GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    public FontWeight Weight
    {
        get => (FontWeight)GetValue(WeightProperty);
        set => SetValue(WeightProperty, value);
    }

    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public Brush? Shadow
    {
        get => (Brush?)GetValue(ShadowProperty);
        set => SetValue(ShadowProperty, value);
    }

    public ShadowText()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    private FormattedText Format(InkPalette ink)
    {
        var brush = Foreground ?? ink.Primary;
        var typeface = new Typeface(Ui.DisplayFont, FontStyles.Normal, Weight, FontStretches.Normal);
        return new FormattedText(Text ?? "", System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, typeface, TextSize, brush, Ui.PixelsPerDip(this))
        {
            Trimming = TextTrimming.None,
            TextAlignment = TextAlignment.Left,
        };
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var ink = Ink.GetPalette(this) ?? Ink.Default;
        var format = Format(ink);
        return new Size(format.WidthIncludingTrailingWhitespace + 1, format.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        if (string.IsNullOrEmpty(Text)) return;
        var format = Format(ink);
        var shadowBrush = Shadow ?? ink.Shadow;
        var shadowFormat = new FormattedText(Text, System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight, new Typeface(Ui.DisplayFont, FontStyles.Normal, Weight, FontStretches.Normal),
            TextSize, shadowBrush, Ui.PixelsPerDip(this));

        const double offset = 1.4;
        dc.DrawText(shadowFormat, new Point(0, offset));
        dc.DrawText(format, new Point(0, 0));
    }
}

/// <summary>网络速率的小折线，最近 60 个采样自动归一化。</summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(double[]), typeof(Sparkline),
        new FrameworkPropertyMetadata(Array.Empty<double>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double[] Values
    {
        get => (double[])GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public Sparkline()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        Height = 26;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var values = Values;
        double w = ActualWidth, h = ActualHeight;
        if (values is null || values.Length < 2 || w < 4 || h < 4) return;

        double max = 1;
        foreach (var value in values) if (value > max) max = value;

        var ink = Ink.PaletteOf(this);
        var brush = Stroke ?? ink.Accent;
        double step = w / (values.Length - 1);
        double baseline = h - 2;

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(0, baseline), false, false);
            for (int i = 0; i < values.Length; i++)
            {
                double y = baseline - Math.Clamp(values[i] / max, 0, 1) * (h - 4);
                ctx.LineTo(new Point(i * step, y), true, false);
            }
        }
        line.Freeze();

        var fill = line.Clone();
        using (var ctx = fill.Open())
        {
            ctx.BeginFigure(new Point(0, baseline), true, true);
            for (int i = 0; i < values.Length; i++)
            {
                double y = baseline - Math.Clamp(values[i] / max, 0, 1) * (h - 4);
                ctx.LineTo(new Point(i * step, y), true, false);
            }
            ctx.LineTo(new Point(w, baseline), true, false);
        }
        fill.Freeze();

        var fillBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(WithAlpha(brush, 0x55), 0),
                new GradientStop(WithAlpha(brush, 0x00), 1),
            },
        };
        dc.DrawGeometry(fillBrush, null, fill);
        dc.DrawGeometry(null, new Pen(brush, 1.4) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);
    }

    private static Color WithAlpha(Brush brush, byte alpha)
    {
        var color = brush is SolidColorBrush solid ? solid.Color : Colors.White;
        return Color.FromArgb(alpha, color.R, color.G, color.B);
    }
}