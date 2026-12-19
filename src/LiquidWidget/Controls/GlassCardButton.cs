using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>外观搭配用的玻璃选项卡：标题 + 两行说明，选中时加一层强调色与描边。</summary>
public sealed class GlassCardButton : Button
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(GlassCardButton),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(GlassCardButton),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(
        nameof(Selected), typeof(bool), typeof(GlassCardButton),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _hover;

    public GlassCardButton()
    {
        Template = new ControlTemplate(typeof(GlassCardButton));
        Focusable = true;
        IsTabStop = true;
        Cursor = Cursors.Hand;
        Height = 96;
        SnapsToDevicePixels = true;
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public bool Selected
    {
        get => (bool)GetValue(SelectedProperty);
        set => SetValue(SelectedProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 150 : availableSize.Width;
        return new Size(width, Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        double radius = 18;

        GlassDraw.Plate(dc, bounds, radius, ink, _hover ? 0.16 : 0);
        if (Selected)
        {
            GlassDraw.AccentWash(dc, bounds, radius, ink, 0.26);
            var accent = ink.Accent.Color;
            accent.A = 0xB0;
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(accent), 1.4),
                new Rect(1, 1, ActualWidth - 2, ActualHeight - 2), radius, radius);
        }

        var title = GlassDraw.Format(Title, 13, FontWeights.SemiBold, ink.Primary, this);
        dc.DrawText(title, new Point(16, 15));

        var caption = GlassDraw.Format(Caption, 10.5, FontWeights.Normal, ink.Secondary, this);
        caption.MaxTextWidth = Math.Max(40, ActualWidth - 32);
        caption.MaxTextHeight = 44;
        dc.DrawText(caption, new Point(16, 40));

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, bounds, radius, ink);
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

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        InvalidateVisual();
    }
}
