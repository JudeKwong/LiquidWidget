using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

public enum GlassButtonVariant
{
    Default,
    Primary,
    Danger,
    Ghost,
}

/// <summary>
/// 玻璃按钮：按下是欠阻尼弹簧（ω28/ζ.78），松手先舒展再回落（20/.59），
/// 形变用控件尺寸的比例，不用像素。内容用 FormattedText 自绘，避免模板开销。
/// </summary>
public class GlassButton : Button, IFrameTicker
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(GlassButton),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(IconKind?), typeof(GlassButton),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VariantProperty = DependencyProperty.Register(
        nameof(Variant), typeof(GlassButtonVariant), typeof(GlassButton),
        new FrameworkPropertyMetadata(GlassButtonVariant.Default, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextSizeProperty = DependencyProperty.Register(
        nameof(TextSize), typeof(double), typeof(GlassButton),
        new FrameworkPropertyMetadata(12.5, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PadProperty = DependencyProperty.Register(
        nameof(Pad), typeof(double), typeof(GlassButton),
        new FrameworkPropertyMetadata(16.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private readonly Spring _press = Spring.ForPress();
    private readonly Spring _pulse = Spring.ForPulse();
    private readonly ScaleTransform _scale = new(1, 1, 0.5, 0.5);
    private bool _hover;

    public GlassButton()
    {
        // 默认按钮模板会画一层系统灰底，这里清空模板，全部由 OnRender 自绘。
        Template = new ControlTemplate(typeof(GlassButton));
        Focusable = true;
        IsTabStop = true;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        RenderTransform = _scale;
        RenderTransformOrigin = new Point(0.5, 0.5);
        UseLayoutRounding = true;
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public IconKind? Icon
    {
        get => (IconKind?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public GlassButtonVariant Variant
    {
        get => (GlassButtonVariant)GetValue(VariantProperty);
        set => SetValue(VariantProperty, value);
    }

    public double TextSize
    {
        get => (double)GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    public double Pad
    {
        get => (double)GetValue(PadProperty);
        set => SetValue(PadProperty, value);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == TextProperty && !string.IsNullOrEmpty(Text))
            System.Windows.Automation.AutomationProperties.SetName(this, Text);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double height = double.IsNaN(Height) ? 34 : Height;
        double width = Pad * 2;
        var ink = Ink.PaletteOf(this);
        if (!string.IsNullOrEmpty(Text))
        {
            var format = GlassDraw.Format(Text, TextSize, FontWeights.Medium, ink.Primary, this);
            width += format.WidthIncludingTrailingWhitespace;
        }
        if (Icon is not null) width += 20 + (string.IsNullOrEmpty(Text) ? 0 : 7);
        width = Math.Max(width, height);
        if (!double.IsInfinity(availableSize.Width)) width = Math.Min(width, availableSize.Width);
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        double radius = Math.Min(ActualWidth, ActualHeight) / 2;
        double lift = (IsPressed ? 0.55 : 0) + (_hover ? 0.12 : 0);

        if (Variant == GlassButtonVariant.Ghost)
        {
            if (_hover || IsPressed)
                dc.DrawRoundedRectangle(new SolidColorBrush(WithAlpha(ink.Primary.Color, 0x14)), null,
                    Inset(bounds, 0.5), radius, radius);
        }
        else
        {
            GlassDraw.Plate(dc, bounds, radius, ink, lift);
        }

        if (Variant is GlassButtonVariant.Primary or GlassButtonVariant.Danger)
        {
            var color = Variant == GlassButtonVariant.Primary ? ink.Accent.Color : ink.Danger.Color;
            color.A = 0xA8;
            dc.DrawRoundedRectangle(new SolidColorBrush(color), null, Inset(bounds, 1.5), Math.Max(0, radius - 1), Math.Max(0, radius - 1));
        }

        var brush = Variant is GlassButtonVariant.Primary or GlassButtonVariant.Danger ? ink.Knob : ink.Primary;
        double contentWidth = 0;
        FormattedText? text = null;
        if (!string.IsNullOrEmpty(Text))
        {
            text = GlassDraw.Format(Text, TextSize, FontWeights.Medium, brush, this);
            contentWidth = text.WidthIncludingTrailingWhitespace;
        }
        if (Icon is not null) contentWidth += 20 + (text is null ? 0 : 7);

        double x = (ActualWidth - contentWidth) / 2;
        if (Icon is not null)
        {
            IconView.Draw(dc, Icon.Value, x, (ActualHeight - 18) / 2, 18, brush, 1.5);
            x += 20 + (text is null ? 0 : 7);
        }
        if (text is not null)
        {
            dc.DrawText(text, new Point(x, (ActualHeight - text.Height) / 2));
        }

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, bounds, radius, ink);
    }

    private static Rect Inset(Rect rect, double amount) =>
        new(rect.X + amount, rect.Y + amount, Math.Max(0, rect.Width - amount * 2), Math.Max(0, rect.Height - amount * 2));

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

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

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _press.Target = 1;
        _pulse.Value = 0;
        _pulse.Target = 0;
        _pulse.Kick(46);
        StartAnimation();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        ReleasePress();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        ReleasePress();
    }

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        if (!IsPressed) ReleasePress();
        StartAnimation();
    }

    private void ReleasePress()
    {
        if (_press.Target == 0 && Math.Abs(_press.Value) < 0.001) return;
        _press.Target = 0;
        if (IsMouseOver && _press.Value > 0.71)
        {
            _press.Omega = 20;
            _press.Zeta = 0.59;
            _press.Kick(-19);
        }
        StartAnimation();
    }

    private void StartAnimation()
    {
        if (FrameClock.ReduceMotion)
        {
            _press.Snap();
            _pulse.Snap();
            ApplyTransform();
            return;
        }
        FrameClock.Add(this);
    }

    public bool Tick(double dt)
    {
        bool moving = _press.Step(dt);
        moving |= _pulse.Step(dt);
        ApplyTransform();
        return moving;
    }

    private void ApplyTransform()
    {
        double press = _press.Value;
        double pulse = Math.Clamp(_pulse.Value, -0.95, 0.99);
        double scale = 1 + 0.028 * press - 0.010 * pulse;
        _scale.ScaleX = _scale.ScaleY = Math.Max(0.9, scale);
        InvalidateVisual();
    }
}
