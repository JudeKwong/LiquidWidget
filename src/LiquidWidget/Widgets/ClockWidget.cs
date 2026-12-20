using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>时钟卡片：大号时间 + 日期星期 + 今日进度。整点会轻推一次窗口重绘。</summary>
public sealed class ClockWidget : WidgetWindow
{
    private readonly ShadowText _time = new() { TextSize = 50, Weight = FontWeights.Light };
    private readonly TextBlock _date = new();
    private readonly TextBlock _progressText = new();
    private readonly GlassProgress _progress = new();
    private readonly DispatcherTimer _timer;
    private string _lastTime = "";

    public ClockWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Clock, settings, store, 340, 152)
    {
        _time.VerticalAlignment = VerticalAlignment.Bottom;

        var timeRow = new Grid { Height = 62 };
        timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var timeStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom };
        timeStack.Children.Add(_time);
        Grid.SetColumn(timeStack, 0);
        timeRow.Children.Add(timeStack);

        _date.FontSize = 12.5;
        _date.Margin = new Thickness(1, 0, 0, 0);

        _progressText.FontSize = 10.5;

        var bottom = new Grid { Height = 16, VerticalAlignment = VerticalAlignment.Bottom };
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _progressText.VerticalAlignment = VerticalAlignment.Center;
        _progress.HorizontalAlignment = HorizontalAlignment.Stretch;
        _progress.Margin = new Thickness(12, 0, 0, 0);
        _progress.Height = 4;
        Grid.SetColumn(_progressText, 0);
        Grid.SetColumn(_progress, 1);
        bottom.Children.Add(_progressText);
        bottom.Children.Add(_progress);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
        Grid.SetRow(timeRow, 0);
        Grid.SetRow(_date, 1);
        _date.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(bottom, 2);
        root.Children.Add(timeRow);
        root.Children.Add(_date);
        root.Children.Add(bottom);
        SetContent(root);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        _timer.Tick += (_, _) => UpdateClock();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { UpdateClock(); _timer.Start(); } else _timer.Stop(); };

        ApplyInk();
        UpdateClock();
    }

    protected override void OnSettingsApplied()
    {
        _progress.Visibility = Settings.ClockProgress ? Visibility.Visible : Visibility.Collapsed;
        _progressText.Visibility = Settings.ClockProgress ? Visibility.Visible : Visibility.Collapsed;
        UpdateClock();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("时间显示", "改动立即生效。"));
        page.Children.Add(ui.Toggle("显示秒", "秒数会让时间字号自动变小，避免撑破卡片。",
            Settings.ShowSeconds, value => Settings.ShowSeconds = value));
        page.Children.Add(ui.Toggle("显示今日进度", "底部显示今天已过去的百分比与进度条。",
            Settings.ClockProgress, value =>
            {
                Settings.ClockProgress = value;
                _progress.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
                _progressText.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }));
    }

    private void ApplyInk()
    {
        _date.Foreground = Palette.Secondary;
        _progressText.Foreground = Palette.Tertiary;
        _progress.Fill = Palette.Accent;
        _time.Foreground = Palette.Primary;
        _time.Shadow = Palette.Shadow;
    }

    private void UpdateClock()
    {
        var now = DateTime.Now;
        bool withSeconds = Settings.ShowSeconds;
        string time = withSeconds ? now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : now.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (time != _lastTime)
        {
            _lastTime = time;
            _time.Text = time;
            _time.TextSize = withSeconds ? 44 : 50;
        }

        _date.Text = $"{Ui.Weekday(now)} · {now.Month}月{now.Day}日";

        double dayProgress = (now.Hour * 3600 + now.Minute * 60 + now.Second) / 86400.0;
        _progress.Value = dayProgress;
        _progressText.Text = $"今日已过 {dayProgress * 100:0}%";
    }
}
