using System;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>4px 玻璃进度条：槽是玻璃，填充带一点顶部高光。</summary>
public sealed class GlassProgress : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(GlassProgress),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(GlassProgress),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public GlassProgress()
    {
        IsHitTestVisible = false;
        Height = 5;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2) return;

        var ink = Ink.PaletteOf(this);
        double radius = h / 2;
        var track = new Rect(0, 0, w, h);
        dc.DrawRoundedRectangle(ink.Track, null, track, radius, radius);

        double fillWidth = Math.Clamp(Value, 0, 1) * w;
        if (fillWidth < 1) return;

        var fillRect = new Rect(0, 0, fillWidth, h);
        var geometry = new RectangleGeometry(fillRect, radius, radius);
        dc.DrawGeometry(Fill ?? ink.Accent, null, geometry);
        var gloss = new LinearGradientBrush(Color.FromArgb(0x70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
        dc.DrawGeometry(gloss, null, geometry);
    }
}