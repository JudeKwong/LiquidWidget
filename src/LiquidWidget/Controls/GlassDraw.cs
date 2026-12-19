using System;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>
/// 内层玻璃的公共画法：薄膜 + 上亮下暗 + 1px 亮边 + 顶部镜面高光 + 底部内阴影。
/// 这里的玻璃是「玻璃上的玻璃膜」——真实的桌面折射由窗口最底层的 LiquidGlassLayer 负责，
/// 同一窗口里再叠抓屏层会把彼此折进去（Skill 第 9 条）。
/// </summary>
public static class GlassDraw
{
    public static void Plate(DrawingContext dc, Rect bounds, double radius, InkPalette ink, double lift = 0)
    {
        var rect = new Rect(bounds.X + 0.5, bounds.Y + 0.5, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));
        if (rect.Width < 1 || rect.Height < 1) return;

        double r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
        var geometry = new RectangleGeometry(rect, r, r);
        dc.DrawGeometry(ink.FilmBottom, null, geometry);

        dc.PushClip(geometry);

        // 上亮下暗的薄膜色差（固定白，不随墨色跳）
        var film = new LinearGradientBrush(
            Color.FromArgb((byte)Math.Clamp(0x1C + lift * 0x58, 0, 255), 255, 255, 255),
            Color.FromArgb(0x03, 255, 255, 255), 90);
        dc.DrawRectangle(film, null, rect);

        // 左上柔光斑，让薄膜有「厚度」
        var gloss = new LinearGradientBrush(
            Color.FromArgb((byte)Math.Clamp(0x24 + lift * 0x50, 0, 255), 255, 255, 255),
            Color.FromArgb(0, 255, 255, 255), 48);
        dc.DrawRectangle(gloss, null, new Rect(rect.X, rect.Y, rect.Width, rect.Height * 0.62));

        dc.Pop();

        // 亮边
        dc.DrawRoundedRectangle(null, new Pen(ink.Stroke, 1), rect, r, r);

        // 顶部镜面高光线（中间亮、两头收）
        if (rect.Width > 48)
        {
            double inset = Math.Min(rect.Width * 0.18, 52);
            var line = new Rect(rect.X + inset, rect.Y + 0.5, Math.Max(1, rect.Width - inset * 2), 1);
            var brush = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 0),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0),
                    new GradientStop(Color.FromArgb(0x70, 255, 255, 255), 0.5),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 1),
                },
            };
            dc.DrawRectangle(brush, null, line);
        }

        // 底部内阴影，收住下沿
        if (rect.Height > 12)
        {
            double inset = Math.Min(rect.Width * 0.22, 60);
            var shade = new Rect(rect.X + inset, rect.Bottom - 1.5, Math.Max(1, rect.Width - inset * 2), 1);
            dc.DrawRectangle(ink.Shade, null, shade);
        }
    }

    /// <summary>选中态：在玻璃上盖一层柔和的强调色，不改变边框。</summary>
    public static void AccentWash(DrawingContext dc, Rect bounds, double radius, InkPalette ink, double strength = 0.22)
    {
        var rect = new Rect(bounds.X + 1, bounds.Y + 1, Math.Max(0, bounds.Width - 2), Math.Max(0, bounds.Height - 2));
        if (rect.Width < 1 || rect.Height < 1) return;
        double r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
        var color = ink.Accent.Color;
        color.A = (byte)Math.Clamp(strength * 255, 0, 255);
        dc.DrawRoundedRectangle(new SolidColorBrush(color), null, rect, r, r);
    }

    public static void FocusRing(DrawingContext dc, Rect bounds, double radius, InkPalette ink)
    {
        var rect = new Rect(2.5, 2.5, Math.Max(0, bounds.Width - 5), Math.Max(0, bounds.Height - 5));
        if (rect.Width < 4 || rect.Height < 4) return;
        double r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2);
        var pen = new Pen(ink.Accent, 1.6) { DashStyle = new DashStyle(new double[] { 2.2, 2.2 }, 0) };
        dc.DrawRoundedRectangle(null, pen, rect, r, r);
    }

    public static void KnobShadow(DrawingContext dc, Point center, double radius)
    {
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), null,
            new Point(center.X, center.Y + 1.2), radius, radius);
    }

    public static FormattedText Format(string text, double size, FontWeight weight, Brush brush, Visual visual, bool display = false)
    {
        var family = display ? Ui.DisplayFont : Ui.TextFont;
        var typeface = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
        return new FormattedText(
            text,
            System.Globalization.CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            size,
            brush,
            Ui.PixelsPerDip(visual));
    }
}

/// <summary>一块内层玻璃膜，放在内容下面当底。</summary>
public sealed class GlassSurface : FrameworkElement
{
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(GlassSurface),
        new FrameworkPropertyMetadata(18.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LiftProperty = DependencyProperty.Register(
        nameof(Lift), typeof(double), typeof(GlassSurface),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public double Lift
    {
        get => (double)GetValue(LiftProperty);
        set => SetValue(LiftProperty, value);
    }

    public GlassSurface()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        GlassDraw.Plate(dc, new Rect(0, 0, ActualWidth, ActualHeight), CornerRadius, Ink.PaletteOf(this), Lift);
    }
}