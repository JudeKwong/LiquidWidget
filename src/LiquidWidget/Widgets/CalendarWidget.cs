using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>日历卡片：月历、今天高亮、农历，以及从本地 .ics 读到的下一条日程。</summary>
public sealed class CalendarWidget : WidgetWindow
{
    private readonly TextBlock _monthLabel = new();
    private readonly TextBlock _todayLine = new();
    private readonly TextBlock _eventLine = new();
    private readonly MonthView _monthView = new();
    private readonly DispatcherTimer _clock;
    private DateTime _month;
    private DateTime _knownToday;
    private List<IcsEvent> _events = new();
    private CancellationTokenSource? _cts;
    private string _lastReminded = "";

    public CalendarWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Calendar, settings, store, 340, 316)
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

        _monthView.Height = 212;
        _monthView.Margin = new Thickness(0, 4, 0, 0);
        _monthView.Month = _month;
        _monthView.Today = now;

        _todayLine.FontSize = 10;
        _todayLine.Margin = new Thickness(0, 4, 0, 0);
        _eventLine.FontSize = 9.5;
        _eventLine.Margin = new Thickness(0, 2, 0, 0);
        _eventLine.TextTrimming = TextTrimming.CharacterEllipsis;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(_monthView, 1);
        Grid.SetRow(_todayLine, 2);
        Grid.SetRow(_eventLine, 3);
        root.Children.Add(header);
        root.Children.Add(_monthView);
        root.Children.Add(_todayLine);
        root.Children.Add(_eventLine);

        SetContent(root);
        ApplyInk();
        UpdateLabels();
        LoadEvents();

        _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _clock.Tick += (_, _) => Tick();
        _clock.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Tick(); _clock.Start(); } else _clock.Stop(); };
    }

    private void ApplyInk()
    {
        _monthLabel.Foreground = Palette.Primary;
        _todayLine.Foreground = Palette.Tertiary;
        _eventLine.Foreground = Palette.Secondary;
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
            LoadEvents();
        }
        UpdateLabels();
        CheckReminder();
    }

    private void LoadEvents()
    {
        _ = LoadEventsAsync();
    }

    private async System.Threading.Tasks.Task LoadEventsAsync()
    {
        var sources = new List<string>();
        if (!string.IsNullOrWhiteSpace(Settings.CalendarIcsPath)) sources.Add(Settings.CalendarIcsPath);
        foreach (var source in Settings.CalendarSources ?? Array.Empty<string>())
            if (!string.IsNullOrWhiteSpace(source)) sources.Add(source);
        if (sources.Count == 0)
        {
            _events = new List<IcsEvent>();
            _monthView.EventDates = new HashSet<DateTime>();
            UpdateLabels();
            return;
        }

        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        var events = await IcsService.FetchAllAsync(sources, 8, _cts.Token);
        _events = events;
        _monthView.EventDates = new HashSet<DateTime>(events.Select(e => e.Start.Date));
        UpdateLabels();
        CheckReminder();
    }

    private void CheckReminder()
    {
        if (_events.Count == 0) return;
        var next = _events.FirstOrDefault(e => e.Start >= DateTime.Now);
        if (next is null) return;
        var delta = next.Start - DateTime.Now;
        string key = next.Start.Ticks + "|" + next.Title;
        if (delta.TotalMinutes > 15 || _lastReminded == key) return;
        _lastReminded = key;
        App.Notify("日程提醒", $"{next.When()} · {next.Title}");
    }

    private void UpdateLabels()
    {
        _monthLabel.Text = $"{_month.Year} 年 {_month.Month} 月";
        var today = DateTime.Today;
        string lunar = Settings.CalendarLunar ? " · 农历 " + LunarService.Describe(today) : "";
        _todayLine.Text = $"今天 {today.Month} 月 {today.Day} 日 · {Ui.Weekday(today)}{lunar}";

        if (_events.Count == 0)
        {
            _eventLine.Text = Settings.CalendarIcsPath.Length > 0 ? "日程里没有近期安排" : "";
            _eventLine.Visibility = Settings.CalendarIcsPath.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        var next = _events[0];
        _eventLine.Text = "接下来 " + next.When() + " · " + next.Title;
        _eventLine.Visibility = Visibility.Visible;
        _eventLine.ToolTip = string.Join("\n", _events.ConvertAll(e => e.When() + " " + e.Title));
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        LoadEvents();
        Tick();
    }

    protected override void OnShown() => LoadEvents();

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("显示", "农历用系统自带的 ChineseLunisolarCalendar，不联网。"));
        page.Children.Add(ui.Toggle("显示农历", "在日期行后面加「农历 八月廿三」。",
            Settings.CalendarLunar, value =>
            {
                Settings.CalendarLunar = value;
                UpdateLabels();
            }));

        page.Children.Add(ui.Section("日程（ICS）", "只读 VEVENT，不展开重复日程；支持本地 .ics 与 https 订阅链接（Outlook 发布日历）。"));
        page.Children.Add(ui.Text("文件路径", Settings.CalendarIcsPath, value =>
        {
            Settings.CalendarIcsPath = value;
            LoadEvents();
            UpdateLabels();
        }, @"C:\Users\你\Documents\calendar.ics"));
        page.Children.Add(ui.Buttons(
            ("选择 .ics 文件", () =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "选择日历文件",
                    Filter = "iCalendar|*.ics|所有文件|*.*",
                };
                if (dialog.ShowDialog(this) != true) return;
                Settings.CalendarIcsPath = dialog.FileName;
                Store.SaveSoon();
                LoadEvents();
                UpdateLabels();
            }),
            ("清除路径", () =>
            {
                Settings.CalendarIcsPath = "";
                Store.SaveSoon();
                LoadEvents();
                UpdateLabels();
            })));
        page.Children.Add(ui.Multiline("额外日历源（每行一个）",
            string.Join("\n", Settings.CalendarSources ?? Array.Empty<string>()),
            value =>
            {
                Settings.CalendarSources = value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                LoadEvents();
            }));
    }

    public override void Shutdown()
    {
        _clock.Stop();
        _cts?.Cancel();
        base.Shutdown();
    }
}
