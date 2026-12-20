using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>计时器：最多六路倒计时并行，各自开始/暂停/删除，结束弹玻璃通知并响一声。</summary>
public sealed class TimersWidget : WidgetWindow
{
    private readonly StackPanel _list = new();
    private readonly TextBlock _status = new();
    private readonly DispatcherTimer _tick;

    public TimersWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Timers, settings, store, 340, 272)
    {
        Glass.IdleIntervalMs = 250;

        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Center;
        _status.VerticalAlignment = VerticalAlignment.Center;

        var add = new GlassButton
        {
            Icon = IconKind.Plus,
            Width = 24,
            Height = 24,
            Pad = 4,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "加一个 10 分钟计时器",
        };
        System.Windows.Automation.AutomationProperties.SetName(add, "添加计时器");
        add.Click += (_, _) => AddTimer(Settings.TimerDefaultMinutes * 60);

        var header = new Grid { Height = 24 };
        header.Children.Add(Ui.Label("计时器", 11, Palette.Tertiary));
        header.Children.Add(_status);
        header.Children.Add(add);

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
        Restore();
        Render();

        _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) _tick.Start(); else _tick.Stop(); };
    }

    private void ApplyInk()
    {
        _status.Foreground = Palette.Tertiary;
    }

    private void Restore()
    {
        foreach (var timer in Settings.Timers)
        {
            if (!timer.Running) continue;
            if (DateTime.TryParse(timer.EndsAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end))
            {
                double remaining = (end - DateTime.Now).TotalSeconds;
                timer.Remaining = Math.Max(0, remaining);
                if (remaining <= 0) timer.Running = false;
            }
            else
            {
                timer.Running = false;
            }
        }
    }

    private void AddTimer(int seconds)
    {
        if (Settings.Timers.Count >= 6) return;
        Settings.Timers.Add(new TimerTask
        {
            Label = $"计时 {Settings.Timers.Count + 1}",
            Seconds = Math.Max(30, seconds),
            Remaining = Math.Max(30, seconds),
            Running = false,
        });
        Store.SaveSoon();
        Render();
    }

    private void Render()
    {
        _list.Children.Clear();

        if (Settings.Timers.Count == 0)
        {
            var empty = Ui.Label("点右上角的 + 加一个 10 分钟计时器。", 10.5, Palette.Tertiary);
            empty.Margin = new Thickness(2, 8, 0, 0);
            empty.TextWrapping = TextWrapping.Wrap;
            _list.Children.Add(empty);
            _status.Text = "";
            return;
        }

        int running = 0;
        foreach (var timer in Settings.Timers)
        {
            if (timer.Running) running++;
            _list.Children.Add(BuildRow(timer));
        }

        _status.Text = running > 0 ? $"{running} 个运行中" : "";
        _status.Foreground = Palette.Tertiary;
    }

    private FrameworkElement BuildRow(TimerTask timer)
    {
        var row = new Grid { Height = 38, Margin = new Thickness(0, 0, 0, 5) };
        row.Children.Add(new GlassSurface { CornerRadius = 12 });

        var label = Ui.Label(timer.Label, 10.5, Palette.Secondary);
        label.Margin = new Thickness(10, 0, 0, 0);
        label.VerticalAlignment = VerticalAlignment.Center;

        int seconds = (int)Math.Ceiling(Math.Max(0, timer.Remaining));
        var timeBlock = new TextBlock
        {
            Text = $"{seconds / 60:00}:{seconds % 60:00}",
            FontFamily = Ui.DisplayFont,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = timer.Remaining <= 0 ? Palette.Danger : Palette.Primary,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(56, 0, 0, 0),
        };

        var toggle = new GlassButton
        {
            Icon = timer.Running ? IconKind.Pause : IconKind.Play,
            Width = 26,
            Height = 26,
            Pad = 5,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 34, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(toggle, timer.Label + " 开始或暂停");
        toggle.Click += (_, _) => ToggleTimer(timer);

        var remove = new GlassButton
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
        System.Windows.Automation.AutomationProperties.SetName(remove, "删除 " + timer.Label);
        remove.Click += (_, _) =>
        {
            Settings.Timers.Remove(timer);
            Store.SaveSoon();
            Render();
        };

        row.Children.Add(label);
        row.Children.Add(timeBlock);
        row.Children.Add(toggle);
        row.Children.Add(remove);
        return row;
    }

    private void ToggleTimer(TimerTask timer)
    {
        if (timer.Running)
        {
            timer.Remaining = Math.Max(0, (timer.EndTime() - DateTime.Now).TotalSeconds);
            timer.Running = false;
            timer.EndsAt = "";
        }
        else
        {
            if (timer.Remaining <= 0.1) timer.Remaining = timer.Seconds;
            timer.Running = true;
            timer.EndsAt = DateTime.Now.AddSeconds(timer.Remaining).ToString("O", CultureInfo.InvariantCulture);
        }
        Store.SaveSoon();
        Render();
    }

    private void OnTick()
    {
        bool changed = false;
        foreach (var timer in Settings.Timers)
        {
            if (!timer.Running) continue;
            double remaining = (timer.EndTime() - DateTime.Now).TotalSeconds;
            timer.Remaining = Math.Max(0, remaining);
            changed = true;
            if (remaining > 0.2) continue;

            timer.Running = false;
            timer.Remaining = 0;
            timer.EndsAt = "";
            TrayIcon.Current?.Notify("计时器", timer.Label + " 时间到。");
            App.Notify("计时器", timer.Label + " 时间到。");
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }

        if (changed) Render();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("新增时长", "点 + 时按这个分钟数创建，之后可以用开始/暂停单独控制每一路。"));
        page.Children.Add(ui.Number("默认分钟", 1, 120, Settings.TimerDefaultMinutes, "分钟", value =>
        {
            Settings.TimerDefaultMinutes = value;
        }));
        page.Children.Add(ui.Note("计时器列表会随配置保存，重启后仍在。"));
    }

    public override void Shutdown()
    {
        _tick.Stop();
        base.Shutdown();
    }
}
