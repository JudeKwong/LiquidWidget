using System;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

public enum IconKind
{
    Clock, Gauge, CloudSun, Note, Settings, Close, Sliders, Info,
    Sun, Moon, Cloud, Rain, Snow, Thunder, Fog, Drizzle, Check, Refresh,
    Folder, Power, ChevronDown, ChevronLeft, ChevronRight, Plus, Search, Drop, Logo,
    Calendar, Timer, Launch, Play, Pause, SkipBack, SkipForward, Music, Volume, VolumeMute, Circle, Clipboard,
    Globe, Battery, Feed, Coin, Wifi, Stopwatch, Chart,
    Hourglass, Repeat, Download, Camera, Users, Toggle, Bell,
    Dock, MenuBar,
}

/// <summary>
/// 24×24 网格上绘制的矢量图标。线条图标用圆头描边，天气图标用填充，
/// 颜色默认取自当前墨色，尺寸随控件缩放。
/// </summary>
public sealed class IconView : FrameworkElement
{
    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(IconKind), typeof(IconView),
        new FrameworkPropertyMetadata(IconKind.Clock, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(IconView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(IconView),
        new FrameworkPropertyMetadata(1.6, FrameworkPropertyMetadataOptions.AffectsRender));

    public IconKind Kind
    {
        get => (IconKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public IconView()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 20 : Math.Min(availableSize.Width, 24);
        double height = double.IsInfinity(availableSize.Height) ? 20 : Math.Min(availableSize.Height, 24);
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ink = Ink.PaletteOf(this);
        var brush = Stroke ?? ink.Secondary;
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 2) return;
        Draw(dc, Kind, (ActualWidth - size) / 2, (ActualHeight - size) / 2, size, brush, Thickness);
    }

    /// <summary>把图标画进任意 DrawingContext（按钮、自绘控件共用）。</summary>
    public static void Draw(DrawingContext dc, IconKind kind, double x, double y, double size, Brush brush, double thickness = 1.6)
    {
        if (size <= 1) return;
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new ScaleTransform(size / 24.0, size / 24.0));

        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round,
        };

        switch (kind)
        {
            case IconKind.Clock:
                DrawStroke(dc, pen, "M12,4 A8,8 0 1 1 11.99,4 Z", "M12,7.4 V12.3 L15.4,14.3");
                break;
            case IconKind.Gauge:
                DrawStroke(dc, pen, "M4.4,17.2 A8.2,8.2 0 0 1 19.6,17.2", "M12,16.6 L16.4,10.4");
                dc.DrawEllipse(brush, null, new Point(12, 17.2), 1.2, 1.2);
                break;
            case IconKind.CloudSun:
                dc.DrawEllipse(brush, null, new Point(16.6, 6.6), 2.9, 2.9);
                DrawStroke(dc, new Pen(brush, 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M22,6.6 L23.2,6.6", "M16.6,1.4 L16.6,0.2", "M20.4,3.4 L21.3,2.5");
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.6,20 A3.6,3.6 0 0 1 6.6,12.8 A5,5 0 0 1 16.2,11.9 A3.5,3.5 0 0 1 16.6,20 Z"));
                break;
            case IconKind.Note:
                DrawStroke(dc, pen, "M5,6 A2.4,2.4 0 0 1 7.4,3.6 H16.6 A2.4,2.4 0 0 1 19,6 V18 A2.4,2.4 0 0 1 16.6,20.4 H7.4 A2.4,2.4 0 0 1 5,18 Z",
                    "M8.4,9 H15.6", "M8.4,13 H15.6", "M8.4,17 H12.6");
                break;
            case IconKind.Settings:
                DrawStroke(dc, pen, "M12,3.4 V5.3", "M12,18.7 V20.6", "M3.4,12 H5.3", "M18.7,12 H20.6",
                    "M6.1,6.1 L7.5,7.5", "M16.5,16.5 L17.9,17.9", "M17.9,6.1 L16.5,7.5", "M7.5,16.5 L6.1,17.9");
                dc.DrawEllipse(null, pen, new Point(12, 12), 4.1, 4.1);
                break;
            case IconKind.Close:
                DrawStroke(dc, pen, "M7.4,7.4 L16.6,16.6", "M16.6,7.4 L7.4,16.6");
                break;
            case IconKind.Sliders:
                DrawStroke(dc, pen, "M4,7.4 H20", "M4,12 H20", "M4,16.6 H20");
                dc.DrawEllipse(brush, null, new Point(9, 7.4), 2.1, 2.1);
                dc.DrawEllipse(brush, null, new Point(15, 12), 2.1, 2.1);
                dc.DrawEllipse(brush, null, new Point(8, 16.6), 2.1, 2.1);
                break;
            case IconKind.Info:
                DrawStroke(dc, pen, "M12,3.4 A8.6,8.6 0 1 1 11.99,3.4 Z", "M12,10.6 V16.4");
                dc.DrawEllipse(brush, null, new Point(12, 7.6), 0.9, 0.9);
                break;
            case IconKind.Sun:
                dc.DrawEllipse(brush, null, new Point(12, 12), 4.1, 4.1);
                DrawStroke(dc, pen, "M12,2.6 V4.4", "M12,19.6 V21.4", "M2.6,12 H4.4", "M19.6,12 H21.4",
                    "M5.4,5.4 L6.7,6.7", "M17.3,17.3 L18.6,18.6", "M18.6,5.4 L17.3,6.7", "M6.7,17.3 L5.4,18.6");
                break;
            case IconKind.Moon:
                dc.DrawGeometry(brush, null, Geometry.Parse("M14.8,3.4 A8.4,8.4 0 1 0 20.6,14.6 A6.6,6.6 0 0 1 14.8,3.4 Z"));
                break;
            case IconKind.Cloud:
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.6,19.4 A3.8,3.8 0 0 1 6.6,11.8 A5.3,5.3 0 0 1 16.4,10.8 A3.7,3.7 0 0 1 16.8,19.4 Z"));
                break;
            case IconKind.Rain:
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.4,16.2 A3.7,3.7 0 0 1 6.4,8.8 A5.2,5.2 0 0 1 15.8,7.9 A3.6,3.6 0 0 1 16.2,16.2 Z"));
                DrawStroke(dc, new Pen(brush, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M8.4,18.2 L7.4,21", "M12.4,18.2 L11.4,21", "M16.4,18.2 L15.4,21");
                break;
            case IconKind.Drizzle:
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.4,16.2 A3.7,3.7 0 0 1 6.4,8.8 A5.2,5.2 0 0 1 15.8,7.9 A3.6,3.6 0 0 1 16.2,16.2 Z"));
                DrawStroke(dc, new Pen(brush, 1.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M9.4,18.4 L8.8,20.4", "M14.4,18.4 L13.8,20.4");
                break;
            case IconKind.Snow:
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.4,15.4 A3.7,3.7 0 0 1 6.4,8 A5.2,5.2 0 0 1 15.8,7.1 A3.6,3.6 0 0 1 16.2,15.4 Z"));
                DrawStroke(dc, new Pen(brush, 1.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M8,18.6 V21.4", "M6.8,20 L9.2,20", "M15.8,18.6 V21.4", "M14.6,20 L17,20");
                break;
            case IconKind.Thunder:
                dc.DrawGeometry(brush, null, Geometry.Parse("M6.4,14.6 A3.7,3.7 0 0 1 6.4,7.2 A5.2,5.2 0 0 1 15.8,6.3 A3.6,3.6 0 0 1 16.2,14.6 Z"));
                dc.DrawGeometry(brush, null, Geometry.Parse("M12.8,14.8 L9.6,19.2 H12.2 L11,22 L15.4,16.6 H12.6 L13.8,14.8 Z"));
                break;
            case IconKind.Fog:
                DrawStroke(dc, pen, "M4,8.4 H20", "M6.4,12 H17.6", "M4,15.6 H20", "M7.6,19 H16.4");
                break;
            case IconKind.Check:
                DrawStroke(dc, pen, "M5.6,12.4 L10,16.8 L18.4,7.6");
                break;
            case IconKind.Refresh:
                DrawStroke(dc, pen, "M19.4,12 A7.4,7.4 0 1 1 16.4,5.8", "M17.2,3.2 L16.9,8.6 L11.6,8.2");
                break;
            case IconKind.Folder:
                DrawStroke(dc, pen, "M4,7.4 A2,2 0 0 1 6,5.4 H9.6 L11.4,7.6 H18 A2,2 0 0 1 20,9.6 V16.6 A2,2 0 0 1 18,18.6 H6 A2,2 0 0 1 4,16.6 Z");
                break;
            case IconKind.Power:
                DrawStroke(dc, pen, "M12,3.6 V11.4", "M7.4,6.4 A7.6,7.6 0 1 0 16.6,6.4");
                break;
            case IconKind.ChevronDown:
                DrawStroke(dc, pen, "M7,9.6 L12,14.6 L17,9.6");
                break;
            case IconKind.Plus:
                DrawStroke(dc, pen, "M12,5.6 V18.4", "M5.6,12 H18.4");
                break;
            case IconKind.Search:
                DrawStroke(dc, pen, "M10.6,4.4 A6.2,6.2 0 1 1 10.59,4.4 Z", "M15.2,15.2 L19.6,19.6");
                break;
            case IconKind.Drop:
                dc.DrawGeometry(brush, null, Geometry.Parse("M12,3.2 C12,3.2 5.6,10.4 5.6,14.4 A6.4,6.4 0 0 0 18.4,14.4 C18.4,10.4 12,3.2 12,3.2 Z"));
                break;
            case IconKind.Circle:
                dc.DrawEllipse(null, new Pen(brush, 1.8), new Point(12, 12), 6.4, 6.4);
                break;
            case IconKind.Clipboard:
                DrawStroke(dc, pen, "M7,5.4 H9.2 A2.8,2.8 0 0 1 11.99,4.4 A2.8,2.8 0 0 1 14.8,5.4 H17 A2,2 0 0 1 19,7.4 V18.6 A2,2 0 0 1 17,20.6 H7 A2,2 0 0 1 5,18.6 V7.4 A2,2 0 0 1 7,5.4 Z",
                    "M8.4,10 H15.6", "M8.4,13.4 H15.6", "M8.4,16.8 H13.2");
                break;
            case IconKind.Volume:
                dc.DrawGeometry(brush, null, Geometry.Parse("M4,9.4 H7.8 L12.4,5.6 V18.4 L7.8,14.6 H4 Z"));
                DrawStroke(dc, new Pen(brush, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M15.4,9.4 A4,4 0 0 1 15.4,14.6", "M17.8,7.2 A7,7 0 0 1 17.8,16.8");
                break;
            case IconKind.VolumeMute:
                dc.DrawGeometry(brush, null, Geometry.Parse("M4,9.4 H7.8 L12.4,5.6 V18.4 L7.8,14.6 H4 Z"));
                DrawStroke(dc, new Pen(brush, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    "M15.6,9.6 L20.4,14.4", "M20.4,9.6 L15.6,14.4");
                break;
            case IconKind.SkipBack:
                dc.DrawGeometry(brush, null, Geometry.Parse("M7,5.6 L7,18.4"));
                dc.DrawGeometry(brush, null, Geometry.Parse("M18,5.8 L8.8,12 L18,18.2 Z"));
                break;
            case IconKind.SkipForward:
                dc.DrawGeometry(brush, null, Geometry.Parse("M17,5.6 L17,18.4"));
                dc.DrawGeometry(brush, null, Geometry.Parse("M6,5.8 L15.2,12 L6,18.2 Z"));
                break;
            case IconKind.Music:
                DrawStroke(dc, pen, "M9,17.4 V6.2 L18.4,4.4 V15.6");
                dc.DrawEllipse(brush, null, new Point(7.2, 17.6), 2.2, 2.0);
                dc.DrawEllipse(brush, null, new Point(16.6, 15.8), 2.2, 2.0);
                break;
            case IconKind.Globe:
                DrawStroke(dc, pen, "M12,3.6 A8.4,8.4 0 1 1 11.99,3.6 Z", "M3.8,12 H20.2");
                dc.DrawGeometry(null, pen, Geometry.Parse("M12,3.6 C8.4,6.2 8.4,17.8 12,20.4 C15.6,17.8 15.6,6.2 12,3.6 Z"));
                break;
            case IconKind.Battery:
                DrawStroke(dc, pen, "M3.6,8.4 A2,2 0 0 1 5.6,6.4 H15.6 A2,2 0 0 1 17.6,8.4 V15.6 A2,2 0 0 1 15.6,17.6 H5.6 A2,2 0 0 1 3.6,15.6 Z",
                    "M19.2,10.4 H20.4 A1,1 0 0 1 21.4,11.4 V12.6 A1,1 0 0 1 20.4,13.6 H19.2");
                dc.DrawRectangle(brush, null, new Rect(5.6, 8.6, 8.2, 6.8));
                break;
            case IconKind.Feed:
                DrawStroke(dc, pen, "M5,5.6 H19", "M5,12 H15.4", "M5,18.4 H11.6");
                dc.DrawEllipse(brush, null, new Point(18.2, 18.2), 1.5, 1.5);
                break;
            case IconKind.Coin:
                DrawStroke(dc, pen, "M12,3.8 A8.2,8.2 0 1 1 11.99,3.8 Z");
                dc.DrawGeometry(null, pen, Geometry.Parse("M12,7.2 V16.8"));
                DrawStroke(dc, pen, "M14.6,9.4 C14.6,8.2 13.4,7.6 12,7.6 C10.4,7.6 9.4,8.4 9.4,9.6 C9.4,11 10.6,11.5 12,11.9 C13.6,12.4 14.7,13 14.7,14.4 C14.7,15.6 13.5,16.4 12,16.4 C10.5,16.4 9.3,15.7 9.3,14.4");
                break;
            case IconKind.Wifi:
                dc.DrawGeometry(null, pen, Geometry.Parse("M3.4,9.4 A13,13 0 0 1 20.6,9.4"));
                dc.DrawGeometry(null, pen, Geometry.Parse("M6.6,13 A8.4,8.4 0 0 1 17.4,13"));
                dc.DrawGeometry(null, pen, Geometry.Parse("M9.6,16.4 A4.2,4.2 0 0 1 14.4,16.4"));
                dc.DrawEllipse(brush, null, new Point(12, 19.6), 1.25, 1.25);
                break;
            case IconKind.Stopwatch:
                DrawStroke(dc, pen, "M12,5.8 A7,7 0 1 1 11.99,5.8 Z", "M12,9.4 V13 L14.6,14.6", "M9.6,3.2 H14.4", "M12,3.2 V5.8");
                break;
            case IconKind.Chart:
                DrawStroke(dc, pen, "M4.4,19.2 H19.6", "M6.6,19.2 V13.4", "M10.6,19.2 V9.2", "M14.6,19.2 V11.6", "M18.2,19.2 V6.4");
                break;
            case IconKind.Hourglass:
                DrawStroke(dc, pen, "M6.4,4.2 H17.6", "M6.4,19.8 H17.6",
                    "M7.6,4.2 C7.6,9 10.2,10.6 12,12 C13.8,10.6 16.4,9 16.4,4.2",
                    "M7.6,19.8 C7.6,15 10.2,13.4 12,12 C13.8,13.4 16.4,15 16.4,19.8");
                break;
            case IconKind.Repeat:
                DrawStroke(dc, pen, "M17.4,3.8 L20.4,6.8 L17.4,9.8", "M20.4,6.8 H8.4 A4.8,4.8 0 0 0 3.6,11.6",
                    "M6.6,20.2 L3.6,17.2 L6.6,14.2", "M3.6,17.2 H15.6 A4.8,4.8 0 0 0 20.4,12.4");
                break;
            case IconKind.Download:
                DrawStroke(dc, pen, "M12,3.6 V15.2", "M7.4,10.8 L12,15.4 L16.6,10.8", "M4.4,19.6 H19.6");
                break;
            case IconKind.Camera:
                DrawStroke(dc, pen, "M4,8 A1.8,1.8 0 0 1 5.8,6.2 H8 L9.6,4 H14.4 L16,6.2 H18.2 A1.8,1.8 0 0 1 20,8 V17 A1.8,1.8 0 0 1 18.2,18.8 H5.8 A1.8,1.8 0 0 1 4,17 Z");
                dc.DrawEllipse(null, pen, new Point(12, 12.2), 3.4, 3.4);
                break;
            case IconKind.Users:
                DrawStroke(dc, pen, "M9,10.4 A3,3 0 1 1 9.01,10.4 Z", "M3.6,19.2 C3.6,15.8 6,14.2 9,14.2 C12,14.2 14.4,15.8 14.4,19.2",
                    "M15.4,4.4 A2.8,2.8 0 0 1 15.4,9.8", "M17,14.4 C19.2,14.7 20.6,16.2 20.6,19.2");
                break;
            case IconKind.Toggle:
                DrawStroke(dc, pen, "M7,7.4 H17 A4.6,4.6 0 0 1 17,16.6 H7 A4.6,4.6 0 0 1 7,7.4 Z");
                dc.DrawEllipse(brush, null, new Point(16.4, 12), 2.6, 2.6);
                break;
            case IconKind.Bell:
                DrawStroke(dc, pen, "M6.4,16.6 V10.8 A5.6,5.6 0 0 1 17.6,10.8 V16.6 L19.4,18.6 H4.6 Z", "M10.2,20.6 A2.2,2.2 0 0 0 13.8,20.6");
                break;
            case IconKind.Dock:
                DrawStroke(dc, pen, "M3.4,14.6 A2.6,2.6 0 0 1 6,12 H18 A2.6,2.6 0 0 1 20.6,14.6 V18 A2,2 0 0 1 18.6,20 H5.4 A2,2 0 0 1 3.4,18 Z");
                dc.DrawEllipse(brush, null, new Point(7.2, 16.4), 1.1, 1.1);
                dc.DrawEllipse(brush, null, new Point(10.4, 16.4), 1.1, 1.1);
                dc.DrawEllipse(brush, null, new Point(13.6, 16.4), 1.1, 1.1);
                dc.DrawEllipse(brush, null, new Point(16.8, 16.4), 1.1, 1.1);
                break;
            case IconKind.MenuBar:
                DrawStroke(dc, pen, "M3.8,4.6 H20.2 V9.4 H3.8 Z");
                dc.DrawEllipse(brush, null, new Point(6.8, 7), 0.9, 0.9);
                dc.DrawEllipse(brush, null, new Point(9.8, 7), 0.9, 0.9);
                dc.DrawEllipse(brush, null, new Point(12.8, 7), 0.9, 0.9);
                DrawStroke(dc, pen, "M4.4,13.6 H19.6", "M4.4,17.2 H15.4");
                break;
            case IconKind.Calendar:
                DrawStroke(dc, pen, "M5,6 A2,2 0 0 1 7,4 H17 A2,2 0 0 1 19,6 V18 A2,2 0 0 1 17,20 H7 A2,2 0 0 1 5,18 Z", "M5,9 H19", "M8,2.6 V5.4", "M16,2.6 V5.4");
                foreach (var dot in new[] { new Point(9, 12.6), new Point(12, 12.6), new Point(15, 12.6), new Point(9, 16.2), new Point(12, 16.2) })
                    dc.DrawEllipse(brush, null, dot, 1.05, 1.05);
                break;
            case IconKind.Timer:
                DrawStroke(dc, pen, "M12,6 A7,7 0 1 1 11.99,6 Z", "M12,13 V9.6", "M10,3.2 H14", "M12,3.2 V6");
                dc.DrawEllipse(brush, null, new Point(12, 13), 1.1, 1.1);
                break;
            case IconKind.Launch:
                DrawStroke(dc, pen, "M5.6,4.6 H10.4 A1,1 0 0 1 11.4,5.6 V10.4 A1,1 0 0 1 10.4,11.4 H5.6 A1,1 0 0 1 4.6,10.4 V5.6 A1,1 0 0 1 5.6,4.6 Z",
                    "M13.6,4.6 H18.4 A1,1 0 0 1 19.4,5.6 V10.4 A1,1 0 0 1 18.4,11.4 H13.6 A1,1 0 0 1 12.6,10.4 V5.6 A1,1 0 0 1 13.6,4.6 Z",
                    "M5.6,12.6 H10.4 A1,1 0 0 1 11.4,13.6 V18.4 A1,1 0 0 1 10.4,19.4 H5.6 A1,1 0 0 1 4.6,18.4 V13.6 A1,1 0 0 1 5.6,12.6 Z",
                    "M13.6,12.6 H18.4 A1,1 0 0 1 19.4,13.6 V18.4 A1,1 0 0 1 18.4,19.4 H13.6 A1,1 0 0 1 12.6,18.4 V13.6 A1,1 0 0 1 13.6,12.6 Z");
                break;
            case IconKind.ChevronLeft:
                DrawStroke(dc, pen, "M14.2,6 L8.6,12 L14.2,18");
                break;
            case IconKind.ChevronRight:
                DrawStroke(dc, pen, "M9.8,6 L15.4,12 L9.8,18");
                break;
            case IconKind.Play:
                dc.DrawGeometry(brush, null, Geometry.Parse("M8.4,5.4 L18.6,12 L8.4,18.6 Z"));
                break;
            case IconKind.Pause:
                DrawStroke(dc, new Pen(brush, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, "M9,6 V18", "M15,6 V18");
                break;
            case IconKind.Logo:
                DrawLogo(dc, brush);
                break;
        }

        dc.Pop();
        dc.Pop();
    }

    private static void DrawStroke(DrawingContext dc, Pen pen, params string[] paths)
    {
        foreach (var data in paths)
            dc.DrawGeometry(null, pen, Geometry.Parse(data));
    }

    /// <summary>应用标记：两片重叠的玻璃镜片，留出高光点。</summary>
    private static void DrawLogo(DrawingContext dc, Brush brush)
    {
        var outer = new Pen(brush, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawEllipse(null, outer, new Point(9.8, 12), 6.4, 6.4);
        var accent = brush.Clone();
        accent.Opacity = 0.55;
        dc.DrawEllipse(null, new Pen(accent, 1.8), new Point(14.4, 12), 6.4, 6.4);
        dc.DrawEllipse(brush, null, new Point(8.2, 8.4), 1.35, 1.35);
    }
}
