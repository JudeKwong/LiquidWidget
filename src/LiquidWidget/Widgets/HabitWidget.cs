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

/// <summary>习惯打卡：每个习惯一行，显示连续天数、最近 7 天圆点和今日打卡按钮。</summary>
public sealed class HabitWidget : WidgetWindow
{
    private readonly StackPanel _list = new();
    private readonly TextBlock _summary = new();
    private readonly DispatcherTimer _timer;

    public HabitWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Habit, settings, store, 340, 238)
    {
        Glass.IdleIntervalMs = 400;

        _summary.FontSize = 10;
        _summary.HorizontalAlignment = HorizontalAlignment.Right;
        _summary.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("习惯打卡", 11, Palette.Tertiary));
        header.Children.Add(_summary);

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
        Rebuild();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Rebuild();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Rebuild(); _timer.Start(); } else _timer.Stop(); };
    }

    private static string Day(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static int Streak(HabitItem habit)
    {
        var days = new System.Collections.Generic.HashSet<string>(habit.Days);
        var cursor = DateTime.Today;
        if (!days.Contains(Day(cursor))) cursor = cursor.AddDays(-1);
        int streak = 0;
        while (days.Contains(Day(cursor))) { streak++; cursor = cursor.AddDays(-1); }
        return streak;
    }

    private void Rebuild()
    {
        _list.Children.Clear();
        var today = DateTime.Today;
        string todayKey = Day(today);
        int doneToday = 0;

        if (Settings.Habits.Count == 0)
        {
            var empty = Ui.Label("在卡片设置里添加一个习惯，比如喝水 / 阅读 / 运动。", 10.5, Palette.Tertiary);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(2, 8, 0, 0);
            _list.Children.Add(empty);
            _summary.Text = "";
            return;
        }

        foreach (var habit in Settings.Habits)
        {
            bool done = habit.Days.Contains(todayKey);
            if (done) doneToday++;
            _list.Children.Add(BuildRow(habit, done, today));
        }

        _summary.Text = $"今日 {doneToday}/{Settings.Habits.Count}";
        _summary.Foreground = Palette.Tertiary;
    }

    private FrameworkElement BuildRow(HabitItem habit, bool done, DateTime today)
    {
        var row = new Grid { Height = 42, Margin = new Thickness(0, 0, 0, 5) };
        row.Children.Add(new GlassSurface { CornerRadius = 14 });

        var name = Ui.Label(habit.Name, 12, Palette.Primary, FontWeights.Medium);
        name.Margin = new Thickness(12, 0, 0, 0);
        name.VerticalAlignment = VerticalAlignment.Top;
        name.Margin = new Thickness(12, 6, 0, 0);

        int streak = Streak(habit);
        var meta = Ui.Label(streak > 0 ? $"连续 {streak} 天" : "今天开始", 9.5, Palette.Tertiary);
        meta.Margin = new Thickness(12, 0, 0, 6);
        meta.VerticalAlignment = VerticalAlignment.Bottom;

        var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 42, 0) };
        for (int i = 6; i >= 0; i--)
        {
            var date = today.AddDays(-i);
            bool hit = habit.Days.Contains(Day(date));
            dots.Children.Add(new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(1.5, 0, 1.5, 0),
                Background = hit ? Palette.Accent : Palette.Track,
                Opacity = hit ? 1 : 0.7,
                ToolTip = date.ToString("M/d", CultureInfo.InvariantCulture),
            });
        }

        var toggle = new GlassButton
        {
            Icon = done ? IconKind.Check : IconKind.Circle,
            Width = 26,
            Height = 26,
            Pad = 5,
            Variant = done ? GlassButtonVariant.Primary : GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, habit.Name + " 今日打卡");
        toggle.Click += (_, _) =>
        {
            string key = Day(DateTime.Today);
            if (habit.Days.Contains(key)) habit.Days.RemoveAll(d => d == key);
            else habit.Days.Add(key);
            if (habit.Days.Count > 400) habit.Days.RemoveRange(0, habit.Days.Count - 400);
            Store.SaveSoon();
            Rebuild();
        };

        row.Children.Add(name);
        row.Children.Add(meta);
        row.Children.Add(dots);
        row.Children.Add(toggle);
        return row;
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("习惯", "最多 6 个，保留最近 400 天记录。"));
        foreach (var habit in Settings.Habits.ToList())
        {
            var captured = habit;
            var row = new Grid { Height = 32, Margin = new Thickness(0, 0, 0, 6) };
            row.Children.Add(new GlassSurface { CornerRadius = 12 });
            var label = Ui.Label(habit.Name, 11, Palette.Primary);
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
                Settings.Habits.Remove(captured);
                Store.SaveSoon();
                Rebuild();
            };
            row.Children.Add(label);
            row.Children.Add(delete);
            page.Children.Add(row);
        }

        if (Settings.Habits.Count >= 6)
        {
            page.Children.Add(ui.Note("已满 6 个，先删除一个再添加。"));
            return;
        }

        var nameBox = new TextBox
        {
            Height = 32,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 0, 6, 0),
            FontSize = 11.5,
            FontFamily = Ui.TextFont,
            Foreground = Palette.Primary,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "新习惯名称");
        var boxRow = new Grid { Height = 32, Margin = new Thickness(0, 6, 0, 6) };
        boxRow.Children.Add(new GlassSurface { CornerRadius = 16 });
        boxRow.Children.Add(nameBox);
        page.Children.Add(boxRow);

        page.Children.Add(ui.Buttons(("添加习惯", () =>
        {
            string name = nameBox.Text.Trim();
            if (name.Length == 0) return;
            Settings.Habits.Add(new HabitItem { Name = name.Length > 12 ? name[..12] : name });
            Store.SaveSoon();
            Rebuild();
        })));
    }
}