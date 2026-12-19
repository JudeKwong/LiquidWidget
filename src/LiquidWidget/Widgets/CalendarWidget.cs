using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;

namespace LiquidWidget.Widgets;

/// <summary>日历卡片：月历网格、今天高亮、翻月，底部显示今天的日期与星期。</summary>
public sealed class CalendarWidget : WidgetWindow
{
    private readonly TextBlock _monthLabel = new();
    private readonly TextBlock _todayLine = new();
    private readonly MonthView _monthView = new();
    private readonly DispatcherTimer _clock;
    private DateTime _month;
    private DateTime _knownToday;

    public CalendarWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Calendar, settings, store, 340, 306)
    {
        var now = DateTime.Now;
        _month = new DateTime(now.Year, now.Month, 1);
        _knownToday = now.Date;

        _monthLabel.FontSize = 14;
        _monthLabel.FontWeight = FontWeights.SemiBold;
        _monthLabel.VerticalAlignment = VerticalAlignment.Center;

        var previous = new GlassButton
        {
            Icon = IconKind.ChevronLeft,
            Variant = GlassButtonVariant.Ghost,
            Width = 28,
            Height = 28,
            Pad = 4,
            ToolTip = "上一月",
        };
        System.Windows.Automation.AutomationProperties.SetName(previous, "上一月");
        previous.Click += (_, _) => ChangeMonth(-1);

        var next = new GlassButton
        {
            Icon = IconKind.ChevronRight,
            Variant = GlassButtonVariant.Ghost,
            Width = 28,
            Height = 28,
            Pad = 4,
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "下一月",
        };
        System.Windows.Automation.AutomationProperties.SetName(next, "下一月");
        next.Click += (_, _) => ChangeMonth(1);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(previous);
        buttons.Children.Add(next);

        var header = new Grid { Height = 30 };
        header.Children.Add(_monthLabel);
        header.Children.Add(buttons);

        _monthView.Height = 218;
        _monthView.Margin = new Thickness(0, 4, 0, 0);
        _monthView.Month = _month;
        _monthView.Today = now;

        _todayLine.FontSize = 10;
        _todayLine.Margin = new Thickness(0, 4, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(_monthView, 1);
        Grid.SetRow(_todayLine, 2);
        root.Children.Add(header);
        root.Children.Add(_monthView);
        root.Children.Add(_todayLine);

        SetContent(root);
        ApplyInk();
        UpdateLabels();

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _clock.Tick += (_, _) => Tick();
        _clock.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Tick(); _clock.Start(); } else _clock.Stop(); };
    }

    private void ApplyInk()
    {
        _monthLabel.Foreground = Palette.Primary;
        _todayLine.Foreground = Palette.Tertiary;
    }

    private void ChangeMonth(int delta)
    {
        _month = _month.AddMonths(delta);
        _monthView.Month = _month;
        UpdateLabels();
    }

    private void Tick()
    {
        var today = DateTime.Today;
        if (today != _knownToday)
        {
            _knownToday = today;
            _monthView.Today = today;
        }
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        _monthLabel.Text = $"{_month.Year} 年 {_month.Month} 月";
        var today = DateTime.Today;
        _todayLine.Text = $"今天 {today.Month} 月 {today.Day} 日 · {Ui.Weekday(today)}";
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        Tick();
    }

    public override void Shutdown()
    {
        _clock.Stop();
        base.Shutdown();
    }
}