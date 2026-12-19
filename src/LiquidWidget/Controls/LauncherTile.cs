using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>快捷启动格子：玻璃底 + 程序图标 + 名称；空位显示加号。可键盘操作与读屏。</summary>
public sealed class LauncherTile : Button
{
    public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(
        nameof(IconSource), typeof(ImageSource), typeof(LauncherTile),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(
        nameof(Caption), typeof(string), typeof(LauncherTile),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsEmptyProperty = DependencyProperty.Register(
        nameof(IsEmpty), typeof(bool), typeof(LauncherTile),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public LauncherTile()
    {
        Template = new ControlTemplate(typeof(LauncherTile));
        Focusable = true;
        IsTabStop = true;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
    }

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    public string Caption
    {
        get => (string)GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    public bool IsEmpty
    {
        get => (bool)GetValue(IsEmptyProperty);
        set => SetValue(IsEmptyProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 91 : availableSize.Width;
        double height = double.IsInfinity(availableSize.Height) ? 81 : availableSize.Height;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        var bounds = new Rect(0, 0, ActualWidth, ActualHeight);
        double radius = 16;
        GlassDraw.Plate(dc, bounds, radius, ink, IsMouseOver ? 0.14 : 0);

        double centerY = ActualHeight / 2 - 9;

        if (IsEmpty)
        {
            IconView.Draw(dc, IconKind.Plus, ActualWidth / 2 - 10, centerY - 10, 20, ink.Secondary, 1.6);
            var add = GlassDraw.Format(Caption, 10, FontWeights.Normal, ink.Tertiary, this);
            dc.DrawText(add, new Point((ActualWidth - add.WidthIncludingTrailingWhitespace) / 2, centerY + 14));
        }
        else
        {
            if (IconSource is not null)
                dc.DrawImage(IconSource, new Rect(ActualWidth / 2 - 14, centerY - 14, 28, 28));

            var name = GlassDraw.Format(Caption, 10, FontWeights.Normal, ink.Primary, this);
            name.MaxTextWidth = Math.Max(20, ActualWidth - 12);
            name.Trimming = TextTrimming.CharacterEllipsis;
            dc.DrawText(name, new Point((ActualWidth - Math.Min(name.WidthIncludingTrailingWhitespace, name.MaxTextWidth)) / 2, centerY + 17));
        }

        if (IsKeyboardFocused) GlassDraw.FocusRing(dc, bounds, radius, ink);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        InvalidateVisual();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ButtonAutomationPeer(this);
}