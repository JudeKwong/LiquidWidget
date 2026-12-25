using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 番茄钟：专注 / 休息圆环倒计时。运行状态写进设置，重启后接着走；
/// 每完成一段专注就记进当日统计，供「专注统计」卡片汇总。
/// </summary>
public sealed class PomodoroWidget : WidgetWindow
{
    private readonly RingProgress _ring = new() { Width = 112, Height = 112, Thickness = 7 };
    private readonly ShadowText _time = new() { TextSize = 26, Weight = FontWeights.SemiBold };
    private readonly TextBlock _phaseChip = new();
    private readonly TextBlock _status = new();
    private readonly TextBlock _hint = new();
    private readonly GlassButton _startButton = new() { Height = 32, Pad = 14, Variant = GlassButtonVariant.Primary };
    private readonly DispatcherTimer _tick;
    private DateTime _endAt;
    private double _remaining;
    private bool _running;
    private bool _isBreak;
    private DateTime _lastPersist = DateTime.MinValue;

    public PomodoroWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Pomodoro, settings, store, 340, 208)
    {
        Glass.IdleIntervalMs = 250;
        LoadState();

        _phaseChip.FontSize = 10;
        _phaseChip.HorizontalAlignment = HorizontalAlignment.Right;
        _phaseChip.VerticalAlignment = VerticalAlignment.Center;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("番茄钟", 11, Palette.Tertiary));
        header.Children.Add(_phaseChip);

        _time.HorizontalAlignment = HorizontalAlignment.Center;
        _time.VerticalAlignment = VerticalAlignment.Center;
        var ringLayer = new Grid { Width = 112, Height = 112, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        ringLayer.Children.Add(_ring);
        ringLayer.Children.Add(_time);

        _status.FontSize = 13;
        _status.FontWeight = FontWeights.Medium;
        _hint.FontSize = 10;
        _hint.Margin = new Thickness(0, 3, 0, 0);

        _startButton.Text = "开始";
        _startButton.Margin = new Thickness(0, 10, 0, 0);
        _startButton.Click += (_, _) => ToggleRunning();

        var reset = new GlassButton
        {
            Icon = IconKind.Refresh,
            Variant = GlassButtonVariant.Ghost,
            Width = 32,
            Height = 32,
            Pad = 6,
            Margin = new Thickness(8, 10, 0, 0),
            ToolTip = "重置本轮",
        };
        System.Windows.Automation.AutomationProperties.SetName(reset, "重置番茄钟");
        reset.Click += (_, _) => ResetSession();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        buttons.Children.Add(_startButton);
        buttons.Children.Add(reset);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        info.Children.Add(_status);
        info.Children.Add(_hint);
        info.Children.Add(buttons);

        var body = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(ringLayer, 0);
        Grid.SetColumn(info, 1);
        body.Children.Add(ringLayer);
        body.Children.Add(info);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(body, 1);
        root.Children.Add(header);
        root.Children.Add(body);

        SetContent(root);
        ApplyInk();
        UpdateDisplay();

        _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _tick.Tick += (_, _) => OnTick();
        _tick.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) { OnTick(); _tick.Start(); } else _tick.Stop(); };
    }

    private void ApplyInk()
    {
        _phaseChip.Foreground = Palette.Tertiary;
        _status.Foreground = Palette.Primary;
        _hint.Foreground = Palette.Tertiary;
        _time.Foreground = Palette.Primary;
        _time.Shadow = Palette.Shadow;
    }

    private void LoadState()
    {
        var state = Settings.Pomodoro;
        string today = Today();
        if (!string.Equals(state.Day, today, StringComparison.Ordinal))
        {
            state.Day = today;
            state.CompletedToday = 0;
        }

        _isBreak = state.IsBreak;
        _running = state.Running;
        _remaining = state.Remaining > 0 ? state.Remaining : TotalSeconds;

        if (_running && DateTime.TryParse(state.EndsAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end))
        {
            _endAt = end;
            _remaining = Math.Max(0, (end - DateTime.Now).TotalSeconds);
            if (_remaining <= 0.05) _running = false;
        }
        else
        {
            _running = false;
        }
    }

    private void PersistState()
    {
        var state = Settings.Pomodoro;
        state.Running = _running;
        state.IsBreak = _isBreak;
        state.Remaining = _remaining;
        state.EndsAt = _running ? _endAt.ToString("O", CultureInfo.InvariantCulture) : "";
        state.Day = Today();
        Store.SaveSoon();
        _lastPersist = DateTime.Now;
    }

    private static string Today() => DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void ToggleRunning()
    {
        if (_running)
        {
            Pause();
            return;
        }

        if (_remaining <= 0.05) _remaining = TotalSeconds;
        _endAt = DateTime.Now.AddSeconds(_remaining);
        _running = true;
        PersistState();
        UpdateDisplay();
    }

    private void Pause()
    {
        if (!_running) return;
        _remaining = Math.Max(0, (_endAt - DateTime.Now).TotalSeconds);
        _running = false;
        PersistState();
        UpdateDisplay();
    }

    private void ResetSession()
    {
        _running = false;
        _remaining = TotalSeconds;
        PersistState();
        UpdateDisplay();
    }

    private double TotalSeconds => (_isBreak ? Settings.PomodoroBreak : Settings.PomodoroFocus) * 60.0;

    private void OnTick()
    {
        if (_running)
        {
            _remaining = Math.Max(0, (_endAt - DateTime.Now).TotalSeconds);
            if (_remaining <= 0.01) Complete();
            else if ((DateTime.Now - _lastPersist).TotalSeconds > 10) PersistState();
        }
        UpdateDisplay();
    }

    private void Complete()
    {
        _running = false;
        _remaining = 0;

        string finished = _isBreak
            ? $"休息结束，开始下一轮专注（{Settings.PomodoroFocus} 分钟）。"
            : $"专注完成，休息 {Settings.PomodoroBreak} 分钟。";
        TrayIcon.Current?.Notify("番茄钟", finished);
        App.Notify("番茄钟", finished);
        try { System.Media.SystemSounds.Asterisk.Play(); } catch { }

        if (_isBreak)
        {
            _isBreak = false;
        }
        else
        {
            RecordFocus();
            Settings.Pomodoro.CompletedToday++;
            _isBreak = true;
        }

        _remaining = TotalSeconds;
        if (Settings.PomodoroAutoStart)
        {
            _endAt = DateTime.Now.AddSeconds(_remaining);
            _running = true;
        }
        PersistState();
        UpdateDisplay();
    }

    /// <summary>完成一段专注：写进当日统计，专注统计卡片会读到。</summary>
    private void RecordFocus()
    {
        string today = Today();
        var day = Settings.FocusDays.FirstOrDefault(d => d.Day == today);
        if (day is null)
        {
            day = new FocusDay { Day = today };
            Settings.FocusDays.Insert(0, day);
            if (Settings.FocusDays.Count > 90) Settings.FocusDays.RemoveRange(90, Settings.FocusDays.Count - 90);
        }
        day.Minutes += Settings.PomodoroFocus;
        day.Sessions += 1;
    }

    private void UpdateDisplay()
    {
        double total = TotalSeconds;
        double elapsed = Math.Clamp(1 - _remaining / total, 0, 1);
        _ring.Value = elapsed;

        int seconds = (int)Math.Ceiling(_remaining);
        _time.Text = $"{seconds / 60:00}:{seconds % 60:00}";

        _phaseChip.Text = _isBreak ? "休息" : "专注";
        _startButton.Text = _running ? "暂停" : (_remaining < total - 0.1 ? "继续" : "开始");

        if (_running)
            _status.Text = _isBreak ? "休息中" : "专注中";
        else if (_remaining <= 0.01)
            _status.Text = _isBreak ? "休息结束" : "专注完成";
        else if (_remaining < total - 0.1)
            _status.Text = "已暂停";
        else
            _status.Text = _isBreak ? "准备休息" : "准备开始";

        int completed = Settings.Pomodoro.CompletedToday;
        _hint.Text = _isBreak
            ? (completed > 0 ? $"今日已完成 {completed} 个番茄" : $"{Settings.PomodoroBreak} 分钟休息")
            : $"{Settings.PomodoroFocus} 分钟专注 · 空格开始/暂停";
        if (Settings.PomodoroTask is { Length: > 0 } task)
            _hint.Text = task + " · " + _hint.Text;

        bool wantNoise = _running && !_isBreak && Settings.PomodoroNoise;
        if (wantNoise && !WhiteNoise.IsPlaying) WhiteNoise.Start();
        else if (!wantNoise && WhiteNoise.IsPlaying) WhiteNoise.Stop();
    }

    /// <summary>设置里改了时长/自动开始后调用：没在计时时直接套用新时长。</summary>
    public void ApplySettingsValues()
    {
        if (!_running) _remaining = TotalSeconds;
        UpdateDisplay();
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Space)
        {
            ToggleRunning();
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        if (!_running) _remaining = TotalSeconds;
        UpdateDisplay();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("任务与声音", "可以把这一轮绑定到一个任务名上，专注时显示在卡片里。"));
        page.Children.Add(ui.Text("当前任务", Settings.PomodoroTask, value =>
        {
            Settings.PomodoroTask = value;
            UpdateDisplay();
        }, "例如 写周报 / 复习第三章"));
        page.Children.Add(ui.Toggle("专注时播放白噪音", "内存里生成的低音量棕噪音，暂停或休息时停止。",
            Settings.PomodoroNoise, value =>
            {
                Settings.PomodoroNoise = value;
                UpdateDisplay();
            }));

        page.Children.Add(ui.Section("时长", "改动即时生效；正在计时的一轮不会被重算。"));
        page.Children.Add(ui.Number("专注", 5, 90, Settings.PomodoroFocus, "分钟", value =>
        {
            Settings.PomodoroFocus = value;
            ApplySettingsValues();
        }));
        page.Children.Add(ui.Number("休息", 1, 30, Settings.PomodoroBreak, "分钟", value =>
        {
            Settings.PomodoroBreak = value;
            ApplySettingsValues();
        }));
        page.Children.Add(ui.Toggle("自动开始下一轮", "专注结束自动进入休息，休息结束自动开始专注。",
            Settings.PomodoroAutoStart, value => Settings.PomodoroAutoStart = value));

        page.Children.Add(ui.Section("统计", "完成一段专注会记进「专注统计」卡片，保留 90 天。"));
        int weekMinutes = 0;
        int weekSessions = 0;
        var weekStart = DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var day in Settings.FocusDays)
        {
            if (string.CompareOrdinal(day.Day, weekStart) < 0) continue;
            weekMinutes += day.Minutes;
            weekSessions += day.Sessions;
        }
        page.Children.Add(ui.Note($"本周：{weekMinutes} 分钟 · {weekSessions} 个番茄（最近 7 天）。"));
        page.Children.Add(ui.Buttons(
            ("重置本轮", ResetSession),
            ("清空今日记录", () =>
            {
                Settings.Pomodoro.CompletedToday = 0;
                var today = Today();
                Settings.FocusDays.RemoveAll(d => d.Day == today);
                PersistState();
                UpdateDisplay();
            })));
    }

    public override void Shutdown()
    {
        _tick.Stop();
        WhiteNoise.Stop();
        PersistState();
        base.Shutdown();
    }
}
