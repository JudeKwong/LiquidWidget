using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LiquidWidget.Core;

/// <summary>字体、排版与常用小部件的工厂。</summary>
public static class Ui
{
    public static readonly FontFamily TextFont =
        new("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");

    public static readonly FontFamily DisplayFont =
        new("Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");

    public static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static TextBlock Label(string text, double size, Brush brush, FontWeight? weight = null, double opacity = 1)
    {
        return new TextBlock
        {
            Text = text,
            FontFamily = TextFont,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            Foreground = brush,
            Opacity = opacity,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    public static TextBlock Numeric(string text, double size, Brush brush, FontWeight? weight = null)
    {
        var block = Label(text, size, brush, weight ?? FontWeights.SemiBold);
        block.FontFamily = DisplayFont;
        return block;
    }

    public static Border Spacer(double height) => new()
    {
        Height = height,
        Background = Brushes.Transparent,
        IsHitTestVisible = false,
    };

    public static Border Line(Brush brush, double marginTop = 0, double marginBottom = 0) => new()
    {
        Height = 1,
        Background = brush,
        Opacity = 0.5,
        Margin = new Thickness(2, marginTop, 2, marginBottom),
        IsHitTestVisible = false,
    };

    public static string Temperature(double value) => value.ToString("0", CultureInfo.InvariantCulture) + "°";

    public static string Weekday(DateTime time) => time.DayOfWeek switch
    {
        DayOfWeek.Monday => "星期一",
        DayOfWeek.Tuesday => "星期二",
        DayOfWeek.Wednesday => "星期三",
        DayOfWeek.Thursday => "星期四",
        DayOfWeek.Friday => "星期五",
        DayOfWeek.Saturday => "星期六",
        _ => "星期日",
    };

    public static double PixelsPerDip(Visual visual) =>
        VisualTreeHelper.GetDpi(visual).PixelsPerDip;

    /// <summary>窗口背后亮度 → 用深墨还是白墨。带迟滞，避免在明暗交界处反复跳。</summary>
    public static bool ShouldUseDarkInk(double luminance, bool currentlyDark)
    {
        if (currentlyDark) return luminance > 0.42;
        return luminance > 0.62;
    }
}