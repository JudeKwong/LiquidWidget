using System;
using System.Collections.Generic;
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

/// <summary>倒数日：最多 8 个重要日子，按最近到期排序，显示还有多少天 / 已过多少天。</summary>
public sealed class CountdownWidget : WidgetWindow
{
    private readonly StackPanel _list = new();
    private readonly DispatcherTimer _timer;

    public CountdownWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Countdown, settings, store, 340, 222)
    {
        Glass.IdleIntervalMs = 400;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("倒数日", 11, Palette.Tertiary));
        var hint = Ui.Label("右键设置里添加", 9.5, Palette.Tertiary);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        header.Children.Add(hint);

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _list,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(scroller, 1);
        root.Children.Add(header);
        root.Children.Add(scroller);

        SetContent(root);
        ApplyInk();
        Rebuild();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Rebuild();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Rebuild(); _timer.Start(); } else _timer.Stop(); };
    }

    private void ApplyInk() { }

    private static DateTime? ParseDate(string text) =>
        DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date.Date : null;

    private void Rebuild()
    {
        _list.Children.Clear();
        var today = DateTime.Today;

        var items = Settings.Countdowns
            .Select(item => (Item: item, Date: ParseDate(item.Date)))
            .Where(x => x.Date is not null)
            .OrderBy(x => Math.Abs(((x.Date!.Value - today).TotalDays)))
            .Take(4)
            .ToList();

        if (items.Count == 0)
        {
            var empty = Ui.Label("在卡片设置里添加一个日子，例如 生日 / 考试 / 假期。", 10.5, Palette.Tertiary);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(2, 8, 0, 0);
            _list.Children.Add(empty);
            return;
        }

        foreach (var (item, date) in items)
        {
            int days = (int)(date!.Value - today).TotalDays;
            var row = new Grid { Height = 40, Margin = new Thickness(0, 0, 0, 5) };
            row.Children.Add(new GlassSurface { CornerRadius = 14 });

            var name = Ui.Label(item.Name, 12, Palette.Primary, FontWeights.Medium);
            name.Margin = new Thickness(12, 0, 0, 0);
            name.VerticalAlignment = VerticalAlignment.Center;

            var dateText = Ui.Label(date.Value.ToString("M月d日", CultureInfo.InvariantCulture), 9.5, Palette.Tertiary);
            dateText.HorizontalAlignment = HorizontalAlignment.Right;
            dateText.VerticalAlignment = VerticalAlignment.Bottom;
            dateText.Margin = new Thickness(0, 0, 12, 7);

            string text = days == 0 ? "今天" : days > 0 ? $"还有 {days} 天" : $"已过 {-days} 天";
            var number = Ui.Numeric(text, 15, days > 0 ? Palette.Primary : Palette.Secondary, FontWeights.SemiBold);
            number.HorizontalAlignment = HorizontalAlignment.Right;
            number.VerticalAlignment = VerticalAlignment.Top;
            number.Margin = new Thickness(0, 5, 12, 0);

            row.Children.Add(name);
            row.Children.Add(number);
            row.Children.Add(dateText);
            _list.Children.Add(row);
        }
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("倒数日", "日期格式 yyyy-MM-dd，最多 8 个，卡片只显示最近的 4 个。"));
        foreach (var item in Settings.Countdowns.ToList())
        {
            var captured = item;
            var row = new Grid { Height = 32, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(new GlassSurface { CornerRadius = 12 });
            var label = Ui.Label($"{item.Name} · {item.Date}", 11, Palette.Primary);
            label.Margin = new Thickness(12, 0, 40, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            var delete = new GlassButton
            {
                Icon = IconKind.Close,
                Width = 22,
                Height = 22,
                Pad = 3,
                Variant = GlassButtonVariant.Ghost,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            };
            delete.Click += (_, _) =>
            {
                Settings.Countdowns.Remove(captured);
                Store.SaveSoon();
                Rebuild();
            };
            row.Children.Add(label);
            row.Children.Add(delete);
            page.Children.Add(row);
        }

        if (Settings.Countdowns.Count >= 8)
        {
            page.Children.Add(ui.Note("已满 8 个，先删除一个再添加。"));
            return;
        }

        var nameBox = new TextBox { Height = 32, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(10, 0, 6, 0), FontSize = 11.5, FontFamily = Ui.TextFont, Foreground = Palette.Primary, VerticalContentAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "倒数日名称");
        var dateBox = new TextBox { Height = 32, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(10, 0, 6, 0), FontSize = 11.5, FontFamily = Ui.TextFont, Foreground = Palette.Primary, VerticalContentAlignment = VerticalAlignment.Center, Text = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        System.Windows.Automation.AutomationProperties.SetName(dateBox, "倒数日日期");

        var nameRow = new Grid { Height = 32, Margin = new Thickness(0, 6, 0, 6) };
        nameRow.Children.Add(new GlassSurface { CornerRadius = 16 });
        nameRow.Children.Add(nameBox);
        var dateRow = new Grid { Height = 32, Margin = new Thickness(0, 0, 0, 6) };
        dateRow.Children.Add(new GlassSurface { CornerRadius = 16 });
        dateRow.Children.Add(dateBox);
        page.Children.Add(nameRow);
        page.Children.Add(dateRow);

        page.Children.Add(ui.Buttons(("添加倒数日", () =>
        {
            string name = nameBox.Text.Trim();
            if (name.Length == 0 || ParseDate(dateBox.Text.Trim()) is null) return;
            Settings.Countdowns.Add(new CountdownItem { Name = name, Date = ParseDate(dateBox.Text.Trim())!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
            Store.SaveSoon();
            Rebuild();
        })));
    }
}
