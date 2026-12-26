using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LiquidWidget.Core;

/// <summary>
/// 一块窗口自己的墨色与玻璃薄膜配色。玻璃背后的明暗由材质层采样得到，
/// 这里负责白字/黑字两套墨色的平滑切换，保证复杂壁纸和纯白窗口上文字都读得清。
/// 所有文字与自绘控件共享同一批 Brush 实例，改色即全窗口同步。
/// </summary>
public sealed class InkPalette
{
    private static readonly Duration SwitchDuration = TimeSpan.FromMilliseconds(260);

    public SolidColorBrush Primary { get; } = New();
    public SolidColorBrush Secondary { get; } = New();
    public SolidColorBrush Tertiary { get; } = New();
    public SolidColorBrush Shadow { get; } = New();
    public SolidColorBrush Accent { get; } = New();
    public SolidColorBrush AccentSoft { get; } = New();
    public SolidColorBrush FilmTop { get; } = New();
    public SolidColorBrush FilmBottom { get; } = New();
    public SolidColorBrush Stroke { get; } = New();
    public SolidColorBrush Shade { get; } = New();
    public SolidColorBrush Track { get; } = New();
    public SolidColorBrush TrackFill { get; } = New();
    public SolidColorBrush Knob { get; } = New();
    public SolidColorBrush Danger { get; } = New();
    /// <summary>WinIsland 式表单控件的填充底色 / 边框 / 悬停 / 分组卡片底 / 强调色上的文字色。</summary>
    public SolidColorBrush Field { get; } = New();
    public SolidColorBrush FieldBorder { get; } = New();
    public SolidColorBrush Hover { get; } = New();
    public SolidColorBrush Card { get; } = New();
    public SolidColorBrush OnAccent { get; } = New();

    /// <summary>true = 浅色背景上用的深墨；false = 深色背景上的白墨。</summary>
    public bool DarkInk { get; private set; }

    private Color _baseAccent = Colors.White;
    private Color _baseAccentSoft = Colors.White;

    public event EventHandler? Changed;

    public InkPalette(bool darkInk = false)
    {
        DarkInk = darkInk;
        Apply(darkInk ? DarkColors : LightColors, animate: false);
    }

    public void SetDarkInk(bool darkInk, bool animate = true)
    {
        if (DarkInk == darkInk) return;
        DarkInk = darkInk;
        Apply(darkInk ? DarkColors : LightColors, animate && !FrameClock.ReduceMotion);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Apply(InkColors colors, bool animate)
    {
        _baseAccent = colors.Accent;
        _baseAccentSoft = colors.AccentSoft;
        Set(Primary, colors.Primary, animate);
        Set(Secondary, colors.Secondary, animate);
        Set(Tertiary, colors.Tertiary, animate);
        Set(Shadow, colors.Shadow, animate);
        Set(Accent, colors.Accent, animate);
        Set(AccentSoft, colors.AccentSoft, animate);
        Set(FilmTop, colors.FilmTop, animate);
        Set(FilmBottom, colors.FilmBottom, animate);
        Set(Stroke, colors.Stroke, animate);
        Set(Shade, colors.Shade, animate);
        Set(Track, colors.Track, animate);
        Set(TrackFill, colors.TrackFill, animate);
        Set(Knob, colors.Knob, animate);
        Set(Danger, colors.Danger, animate);
        Set(Field, colors.Field, animate);
        Set(FieldBorder, colors.FieldBorder, animate);
        Set(Hover, colors.Hover, animate);
        Set(Card, colors.Card, animate);
        Set(OnAccent, colors.OnAccent, animate);
    }

    /// <summary>用壁纸主色派生出强调色；传 null 恢复主题默认。</summary>
    public void SetAccent(Color? accent)
    {
        if (accent is null)
        {
            Set(Accent, _baseAccent, false);
            Set(AccentSoft, _baseAccentSoft, false);
            return;
        }

        var color = accent.Value;
        var bright = Color.FromArgb(0xFF, (byte)Math.Min(255, color.R + 40), (byte)Math.Min(255, color.G + 40), (byte)Math.Min(255, color.B + 40));
        var soft = Color.FromArgb(0x40, color.R, color.G, color.B);
        Set(Accent, bright, false);
        Set(AccentSoft, soft, false);
    }

    private static void Set(SolidColorBrush brush, Color to, bool animate)
    {
        var from = brush.Color;
        brush.Color = to;
        if (!animate || from == to) return;
        var animation = new ColorAnimation(from, to, SwitchDuration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop,
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
    }

    private static SolidColorBrush New() => new(Colors.White);

    private readonly record struct InkColors(
        Color Primary, Color Secondary, Color Tertiary, Color Shadow,
        Color Accent, Color AccentSoft, Color FilmTop, Color FilmBottom,
        Color Stroke, Color Shade, Color Track, Color TrackFill, Color Knob, Color Danger,
        Color Field, Color FieldBorder, Color Hover, Color Card, Color OnAccent);

    private static readonly InkColors LightColors = new(
        Primary: Rgb(0xF6, 0xFA, 0xFF, 0xFF),
        Secondary: Rgb(0xF6, 0xFA, 0xFF, 0xB8),
        Tertiary: Rgb(0xF6, 0xFA, 0xFF, 0x78),
        Shadow: Rgb(0x00, 0x00, 0x00, 0x5C),
        Accent: Rgb(0xAE, 0xD7, 0xFF, 0xFF),
        AccentSoft: Rgb(0xAE, 0xD7, 0xFF, 0x38),
        FilmTop: Rgb(0x0B, 0x0E, 0x14, 0x2E),
        FilmBottom: Rgb(0x0B, 0x0E, 0x14, 0x0A),
        Stroke: Rgb(0xFF, 0xFF, 0xFF, 0x38),
        Shade: Rgb(0x00, 0x00, 0x00, 0x33),
        Track: Rgb(0xFF, 0xFF, 0xFF, 0x2E),
        TrackFill: Rgb(0xF6, 0xFA, 0xFF, 0xE6),
        Knob: Rgb(0xFF, 0xFF, 0xFF, 0xFF),
        Danger: Rgb(0xFF, 0x9C, 0x9C, 0xFF),
        Field: Rgb(0x78, 0x78, 0x80, 0x3D),
        FieldBorder: Rgb(0x54, 0x54, 0x58, 0xA6),
        Hover: Rgb(0xFF, 0xFF, 0xFF, 0x14),
        Card: Rgb(0x2C, 0x2C, 0x2E, 0xCC),
        OnAccent: Rgb(0x0F, 0x13, 0x1A, 0xFF));

    private static readonly InkColors DarkColors = new(
        Primary: Rgb(0x0F, 0x13, 0x1A, 0xF5),
        Secondary: Rgb(0x0F, 0x13, 0x1A, 0xAD),
        Tertiary: Rgb(0x0F, 0x13, 0x1A, 0x70),
        Shadow: Rgb(0xFF, 0xFF, 0xFF, 0x6B),
        Accent: Rgb(0x1E, 0x63, 0x9E, 0xFF),
        AccentSoft: Rgb(0x1E, 0x63, 0x9E, 0x2E),
        FilmTop: Rgb(0xFF, 0xFF, 0xFF, 0x52),
        FilmBottom: Rgb(0xFF, 0xFF, 0xFF, 0x2A),
        Stroke: Rgb(0xFF, 0xFF, 0xFF, 0x80),
        Shade: Rgb(0x0B, 0x0E, 0x14, 0x1A),
        Track: Rgb(0x0B, 0x0E, 0x14, 0x26),
        TrackFill: Rgb(0x0B, 0x0E, 0x14, 0xE0),
        Knob: Rgb(0xFF, 0xFF, 0xFF, 0xFF),
        Danger: Rgb(0xB4, 0x2B, 0x2B, 0xFF),
        Field: Rgb(0x78, 0x78, 0x80, 0x1F),
        FieldBorder: Rgb(0x3C, 0x3C, 0x43, 0x2E),
        Hover: Rgb(0x00, 0x00, 0x00, 0x0D),
        Card: Rgb(0xFF, 0xFF, 0xFF, 0xDD),
        OnAccent: Rgb(0xFF, 0xFF, 0xFF, 0xFF));

    private static Color Rgb(byte r, byte g, byte b, byte a) => Color.FromArgb(a, r, g, b);
}

/// <summary>把当前墨色调色板沿着可视树传下去，控件用 Ink.GetPalette(this) 读取。</summary>
public static class Ink
{
    public static readonly InkPalette Default = new();

    public static readonly DependencyProperty PaletteProperty =
        DependencyProperty.RegisterAttached(
            "Palette", typeof(InkPalette), typeof(Ink),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    public static void SetPalette(DependencyObject element, InkPalette? value) => element.SetValue(PaletteProperty, value);

    public static InkPalette? GetPalette(DependencyObject? element) =>
        element is null ? null : (InkPalette?)element.GetValue(PaletteProperty);

    public static InkPalette PaletteOf(DependencyObject element) => GetPalette(element) ?? Default;
}
