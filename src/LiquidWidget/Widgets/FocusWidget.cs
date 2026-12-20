using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>专注统计：今天/本周的专注分钟数与最近七天的柱状图，数据由番茄钟写入。</summary>
public sealed class FocusWidget : WidgetWindow
{
    private readonly ShadowText _today = new() { TextSize = 38, Weight = FontWeights.Light };
    private readonly TextBlock _unit = new();
    private readonly TextBlock _sessionText = new();
    private readonly TextBlock _week = new();
    private readonly Grid _bars = new();
    private readonly DispatcherTimer _timer;

    public FocusWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Focus, settings, store, 340, 226)
    {
        _unit.Text = "分钟";
        _unit.FontSize = 12;
        _unit.VerticalAlignment = VerticalAlignment.Bottom;
        _unit.Margin = new Thickness(6, 0, 0, 8);

        _sessionText.FontSize = 10;
        _sessionText.HorizontalAlignment = HorizontalAlignment.Right;
        _sessionText.VerticalAlignment = VerticalAlignment.Bottom;
        _sessionText.Margin = new Thickness(0, 0, 0, 8);

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("专注统计", 11, Palette.Tertiary));
        _week.FontSize = 10;
        _week.HorizontalAlignment = HorizontalAlignment.Right;
        _week.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(_week);

        var top = new Grid { Height = 52, Margin = new Thickness(0, 2, 0, 0) };
        _today.VerticalAlignment = VerticalAlignment.Bottom;
        _today.HorizontalAlignment = HorizontalAlignment.Left;
        top.Children.Add(_today);
        top.Children.Add(_unit);
        top.Children.Add(_sessionText);
        _unit.HorizontalAlignment = HorizontalAlignment.Left;
        _unit.Margin = new Thickness(92, 0, 0, 8);
        _sessionText.Margin = new Thickness(0, 0, 0, 10);

        _bars.Height = 88;
        _bars.Margin = new Thickness(0, 8, 0, 0);
        for (int i = 0; i < 7; i++)
            _bars.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(top, 1);
        Grid.SetRow(_bars, 2);
        root.Children.Add(header);
        root.Children.Add(top);
        root.Children.Add(_bars);

        SetContent(root);
        ApplyInk();
        Render();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _timer.Tick += (_, _) => Render();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Render(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk()
    {
        _today.Foreground = Palette.Primary;
        _today.Shadow = Palette.Shadow;
        _unit.Foreground = Palette.Secondary;
        _sessionText.Foreground = Palette.Tertiary;
        _week.Foreground = Palette.Tertiary;
    }

    private void Render()
    {
        var days = Enumerable.Range(0, 7)
            .Select(offset => DateTime.Today.AddDays(offset - 6))
            .Select(date => (Date: date, Data: Settings.FocusDays.FirstOrDefault(d => d.Day == date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))))
            .ToList();

        var today = days[^1].Data;
        int todayMinutes = today?.Minutes ?? 0;
        int sessions = today?.Sessions ?? 0;
        _today.Text = todayMinutes.ToString(CultureInfo.InvariantCulture);
        _sessionText.Text = sessions == 0 ? "" : $"{sessions} 个番茄";
        _week.Text = "本周 " + days.Skip(1).Sum(d => d.Data?.Minutes ?? 0) + " 分钟";

        _bars.Children.Clear();
        int max = Math.Max(30, days.Max(d => d.Data?.Minutes ?? 0));
        for (int i = 0; i < days.Count; i++)
        {
            var (date, data) = days[i];
            int minutes = data?.Minutes ?? 0;

            var cell = new Grid();
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            cell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });

            double fraction = Math.Clamp(minutes / (double)max, 0, 1);
            var bar = new Border
            {
                Width = 18,
                Height = Math.Max(2, 60 * fraction),
                CornerRadius = new CornerRadius(6),
                Background = date == DateTime.Today ? Palette.Accent : Palette.AccentSoft,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 3),
                ToolTip = $"{date:M月d日} · {minutes} 分钟",
            };
            Grid.SetRow(bar, 0);
            cell.Children.Add(bar);

            var label = new TextBlock
            {
                Text = date.ToString("ddd", CultureInfo.GetCultureInfo("zh-CN")).Replace("周", ""),
                FontSize = 9,
                FontFamily = Ui.TextFont,
                Foreground = date == DateTime.Today ? Palette.Secondary : Palette.Tertiary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            Grid.SetRow(label, 1);
            cell.Children.Add(label);

            Grid.SetColumn(cell, i);
            _bars.Children.Add(cell);
        }
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("数据", "番茄钟每完成一个专注段就会记一笔，这里只做汇总。"));
        page.Children.Add(ui.Buttons(
            ("清空统计数据", () =>
            {
                Settings.FocusDays.Clear();
                Store.SaveSoon();
                Render();
            })));
        page.Children.Add(ui.Note("统计按本地日期归档，保留最近 90 天。"));
    }
}
