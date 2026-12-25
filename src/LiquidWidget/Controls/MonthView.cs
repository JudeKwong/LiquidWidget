using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using LiquidWidget.Core;

namespace LiquidWidget.Controls;

/// <summary>
/// 月历视图：周一开头、6 行日期格、今天用强调色圆点标出。
/// 自绘 42 个格子，避免 42 个 TextBlock 的布局开销。
/// </summary>
public sealed class MonthView : FrameworkElement
{
    public static readonly DependencyProperty MonthProperty = DependencyProperty.Register(
        nameof(Month), typeof(DateTime), typeof(MonthView),
        new FrameworkPropertyMetadata(DateTime.Today, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TodayProperty = DependencyProperty.Register(
        nameof(Today), typeof(DateTime), typeof(MonthView),
        new FrameworkPropertyMetadata(DateTime.Today, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EventDatesProperty = DependencyProperty.Register(
        nameof(EventDates), typeof(HashSet<DateTime>), typeof(MonthView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly string[] Weekdays = { "一", "二", "三", "四", "五", "六", "日" };

    public DateTime Month
    {
        get => (DateTime)GetValue(MonthProperty);
        set => SetValue(MonthProperty, value);
    }

    public DateTime Today
    {
        get => (DateTime)GetValue(TodayProperty);
        set => SetValue(TodayProperty, value);
    }

    /// <summary>有日程的日期：在日期格下方画一个强调色小点。</summary>
    public HashSet<DateTime>? EventDates
    {
        get => (HashSet<DateTime>?)GetValue(EventDatesProperty);
        set => SetValue(EventDatesProperty, value);
    }

    public MonthView()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 120 || h < 80) return;

        var ink = Ink.PaletteOf(this);
        double cellWidth = w / 7;
        const double headerHeight = 18;
        double cellHeight = (h - headerHeight) / 6;
        double ppd = Ui.PixelsPerDip(this);

        for (int i = 0; i < 7; i++)
        {
            var brush = i >= 5 ? ink.Tertiary : ink.Secondary;
            var text = Label(Weekdays[i], 10, brush, ppd, FontWeights.Normal);
            dc.DrawText(text, new Point(cellWidth * i + (cellWidth - text.WidthIncludingTrailingWhitespace) / 2, 2));
        }

        var first = new DateTime(Month.Year, Month.Month, 1);
        int offset = ((int)first.DayOfWeek + 6) % 7;
        int days = DateTime.DaysInMonth(Month.Year, Month.Month);
        var previous = first.AddDays(-1);
        var next = first.AddMonths(1);

        var today = Today.Date;
        for (int cell = 0; cell < 42; cell++)
        {
            int dayNumber = cell - offset + 1;
            int column = cell % 7;
            int row = cell / 7;
            double cx = cellWidth * column + cellWidth / 2;
            double cy = headerHeight + cellHeight * row + cellHeight / 2;

            bool inMonth = dayNumber >= 1 && dayNumber <= days;
            DateTime date;
            if (inMonth) date = new DateTime(Month.Year, Month.Month, dayNumber);
            else if (dayNumber < 1) date = previous.AddDays(dayNumber);
            else date = next.AddDays(dayNumber - days - 1);

            bool isToday = date.Date == today;
            bool isWeekend = column >= 5;
            var brush = inMonth ? (isWeekend ? ink.Secondary : ink.Primary) : ink.Tertiary;

            if (isToday)
            {
                double radius = Math.Min(cellWidth, cellHeight) * 0.36;
                dc.DrawEllipse(ink.Accent, null, new Point(cx, cy), radius, radius);
                var gloss = new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255));
                dc.DrawEllipse(gloss, null, new Point(cx, cy - radius * 0.25), radius * 0.72, radius * 0.46);
                brush = ink.Knob;
            }

            var text = Label(dayNumber.ToString(CultureInfo.InvariantCulture), 11.5, brush, ppd,
                isToday ? FontWeights.SemiBold : FontWeights.Normal);
            dc.DrawText(text, new Point(cx - text.WidthIncludingTrailingWhitespace / 2, cy - text.Height / 2));

            if (EventDates is { } events && events.Contains(date.Date))
            {
                dc.DrawEllipse(isToday ? ink.Knob : ink.Accent, null,
                    new Point(cx, cy + cellHeight * 0.30), 1.8, 1.8);
            }
        }
    }

    private static FormattedText Label(string text, double size, Brush brush, double ppd, FontWeight weight)
    {
        return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(Ui.DisplayFont, FontStyles.Normal, weight, FontStretches.Normal), size, brush, ppd);
    }
}
