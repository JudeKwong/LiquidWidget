using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>世界时钟：本地时间 + 最多四地对照，跨日期时标出 +1 / -1。</summary>
public sealed class WorldClockWidget : WidgetWindow
{
    private static readonly (string Id, string Name)[] Zones =
    {
        ("China Standard Time", "北京"),
        ("GMT Standard Time", "伦敦"),
        ("Eastern Standard Time", "纽约"),
        ("Pacific Standard Time", "洛杉矶"),
        ("Tokyo Standard Time", "东京"),
        ("AUS Eastern Standard Time", "悉尼"),
        ("Arabian Standard Time", "迪拜"),
        ("Central Europe Standard Time", "柏林"),
    };

    private readonly StackPanel _rows = new();
    private readonly TextBlock _localTime = new();
    private readonly TextBlock _localHint = new();
    private readonly TextBlock _meeting = new();
    private readonly DispatcherTimer _timer;
    private readonly List<(string Id, TimeZoneInfo Zone)> _resolved = new();

    public WorldClockWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.WorldClock, settings, store, 340, 208)
    {
        _localTime.FontSize = 12.5;
        _localTime.FontWeight = FontWeights.SemiBold;
        _localTime.VerticalAlignment = VerticalAlignment.Center;
        _localTime.HorizontalAlignment = HorizontalAlignment.Right;

        _localHint.FontSize = 10;
        _localHint.VerticalAlignment = VerticalAlignment.Center;
        _localHint.HorizontalAlignment = HorizontalAlignment.Right;
        _localHint.Margin = new Thickness(0, 0, 58, 0);

        var header = new Grid { Height = 20 };
        header.Children.Add(Ui.Label("世界时钟", 11, Palette.Tertiary));
        header.Children.Add(_localHint);
        header.Children.Add(_localTime);

        _rows.Margin = new Thickness(0, 6, 0, 0);
        _meeting.FontSize = 9.5;
        _meeting.Margin = new Thickness(0, 4, 0, 0);
        _meeting.TextTrimming = TextTrimming.CharacterEllipsis;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        Grid.SetRow(_rows, 1);
        Grid.SetRow(_meeting, 2);
        root.Children.Add(header);
        root.Children.Add(_rows);
        root.Children.Add(_meeting);

        SetContent(root);
        ApplyInk();
        Resolve();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => UpdateTimes();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { UpdateTimes(); _timer.Start(); } else _timer.Stop(); };
        UpdateTimes();
    }

    private void ApplyInk()
    {
        _localTime.Foreground = Palette.Primary;
        _localHint.Foreground = Palette.Tertiary;
        _meeting.Foreground = Palette.Tertiary;
    }

    private void Resolve()
    {
        _resolved.Clear();
        foreach (var id in Settings.WorldClockZones)
        {
            if (_resolved.Count >= 4) break;
            try
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById(id);
                _resolved.Add((id, zone));
            }
            catch
            {
                // 时区 ID 在旧系统上可能不存在，跳过。
            }
        }

        _rows.Children.Clear();
        foreach (var (id, zone) in _resolved)
        {
            var row = new Grid { Height = 34, Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new GlassSurface { CornerRadius = 12 });

            var name = Ui.Label(DisplayName(id, zone), 11, Palette.Secondary);
            name.Margin = new Thickness(10, 0, 0, 0);
            name.VerticalAlignment = VerticalAlignment.Center;

            var time = new TextBlock
            {
                FontFamily = Ui.DisplayFont,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Palette.Primary,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            time.Tag = zone.Id;
            _rows.Children.Add(row);
            row.Children.Add(name);
            row.Children.Add(time);
        }

        if (_resolved.Count == 0)
        {
            var empty = Ui.Label("在卡片设置里添加时区。", 10.5, Palette.Tertiary);
            empty.Margin = new Thickness(2, 4, 0, 0);
            _rows.Children.Add(empty);
        }
    }

    private static string DisplayName(string id, TimeZoneInfo zone)
    {
        foreach (var (zoneId, name) in Zones)
            if (string.Equals(zoneId, id, StringComparison.OrdinalIgnoreCase)) return name;
        return zone.Id;
    }

    private void UpdateTimes()
    {
        var now = DateTime.Now;
        _localTime.Text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
        _localHint.Text = now.ToString("M月d日", CultureInfo.InvariantCulture) + " 本地";

        int index = 0;
        foreach (var child in _rows.Children)
        {
            if (child is not Grid row || row.Children.Count < 2) continue;
            if (row.Children[1] is not TextBlock time || index >= _resolved.Count) continue;
            var zone = _resolved[index].Zone;
            var local = TimeZoneInfo.ConvertTime(now, zone);
            int dayOffset = local.Date.CompareTo(now.Date);
            time.Text = local.ToString("HH:mm", CultureInfo.InvariantCulture) + (dayOffset switch
            {
                > 0 => " +1",
                < 0 => " -1",
                _ => "",
            });
            time.Foreground = dayOffset == 0 ? Palette.Primary : Palette.Secondary;
            index++;
        }

        UpdateMeeting(now);
    }

    /// <summary>所有已添加城市都在本地 9:00–18:00 的工作时间重叠段。</summary>
    private void UpdateMeeting(DateTime now)
    {
        _meeting.Visibility = Settings.WorldClockMeeting ? Visibility.Visible : Visibility.Collapsed;
        if (!Settings.WorldClockMeeting) return;
        if (_resolved.Count == 0) { _meeting.Text = ""; return; }

        var working = new bool[24];
        for (int hour = 0; hour < 24; hour++)
        {
            var local = new DateTime(now.Year, now.Month, now.Day, hour, 0, 0);
            bool ok = true;
            foreach (var (_, zone) in _resolved)
            {
                int localHour = TimeZoneInfo.ConvertTime(local, zone).Hour;
                if (localHour < 9 || localHour >= 18) { ok = false; break; }
            }
            working[hour] = ok;
        }

        var ranges = new List<string>();
        int start = -1;
        for (int hour = 0; hour <= 24; hour++)
        {
            bool on = hour < 24 && working[hour];
            if (on && start < 0) start = hour;
            if (!on && start >= 0)
            {
                ranges.Add($"{start:00}:00–{hour:00}:00");
                start = -1;
            }
        }

        _meeting.Text = ranges.Count == 0
            ? "这些城市没有共同工作时间（9–18 点）"
            : "共同工作时间 " + string.Join("、", ranges);
        _meeting.ToolTip = "按所有已添加城市的本地 9:00–18:00 计算";
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("显示哪些城市", "最多四个。点一下加入或移除，立刻生效。"));

        foreach (var (id, name) in Zones)
        {
            bool selected = Array.Exists(Settings.WorldClockZones, z => string.Equals(z, id, StringComparison.OrdinalIgnoreCase));
            var row = new Grid { Margin = new Thickness(0, 0, 0, 6), Height = 34 };
            row.Children.Add(new GlassSurface { CornerRadius = 12 });

            var label = Ui.Label(name, 12, Palette.Primary);
            label.Margin = new Thickness(12, 0, 0, 0);
            label.VerticalAlignment = VerticalAlignment.Center;

            var toggle = new GlassToggle { IsChecked = selected, VerticalAlignment = VerticalAlignment.Center };
            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            toggle.Margin = new Thickness(0, 0, 8, 0);
            toggle.Checked += (_, _) => ToggleZone(id, true);
            toggle.Unchecked += (_, _) => ToggleZone(id, false);

            row.Children.Add(label);
            row.Children.Add(toggle);
            page.Children.Add(row);
        }
        page.Children.Add(ui.Toggle("显示共同工作时间", "按所有已添加城市的本地 9–18 点，算出重叠的工作时段。",
            Settings.WorldClockMeeting, value =>
            {
                Settings.WorldClockMeeting = value;
                UpdateTimes();
            }));
    }

    private void ToggleZone(string id, bool add)
    {
        var list = new List<string>(Settings.WorldClockZones);
        if (add)
        {
            if (list.Count >= 4 || list.Exists(z => string.Equals(z, id, StringComparison.OrdinalIgnoreCase))) return;
            list.Add(id);
        }
        else
        {
            list.RemoveAll(z => string.Equals(z, id, StringComparison.OrdinalIgnoreCase));
        }
        Settings.WorldClockZones = list.ToArray();
        Store.SaveSoon();
        Resolve();
        UpdateTimes();
    }
}
