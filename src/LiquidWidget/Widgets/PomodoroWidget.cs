using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>番茄钟：25 分钟专注 / 5 分钟休息，圆环倒计时，结束时托盘提示 + 提示音。</summary>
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
    private int _completedFocusSessions;

    public PomodoroWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Pomodoro, settings, store, 340, 208)
    {
        Glass.IdleIntervalMs = 250;
        _remaining = TotalSeconds;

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

    private void ToggleRunning()
    {
        if (_running)
        {
            Pause();
            return;
        }

        if (_remaining <= 0.05) _remaining = TotalSeconds;
        _endAt = DateTime.UtcNow.AddSeconds(_remaining);
        _running = true;
        UpdateDisplay();
    }

    private void Pause()
    {
        if (!_running) return;
        _remaining = Math.Max(0, (_endAt - DateTime.UtcNow).TotalSeconds);
        _running = false;
        UpdateDisplay();
    }

    private void ResetSession()
    {
        _running = false;
        _remaining = TotalSeconds;
        if (!_isBreak) _completedFocusSessions = 0;
        UpdateDisplay();
    }

    private double TotalSeconds => (_isBreak ? Settings.PomodoroBreak : Settings.PomodoroFocus) * 60.0;

    private void OnTick()
    {
        if (_running)
        {
            _remaining = Math.Max(0, (_endAt - DateTime.UtcNow).TotalSeconds);
            if (_remaining <= 0.01) Complete();
        }
        UpdateDisplay();
    }

    private void Complete()
    {
        _running = false;
        _remaining = 0;
        string finished = _isBreak ? "休息结束，继续专注。" : "专注完成，休息 5 分钟。";
        TrayIcon.Current?.Notify("番茄钟", finished);
        try { System.Media.SystemSounds.Asterisk.Play(); } catch { }

        if (_isBreak)
        {
            _isBreak = false;
        }
        else
        {
            _completedFocusSessions++;
            _isBreak = true;
        }

        _remaining = TotalSeconds;
        if (Settings.PomodoroAutoStart)
        {
            _endAt = DateTime.UtcNow.AddSeconds(_remaining);
            _running = true;
        }
        UpdateDisplay();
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

        _hint.Text = _isBreak
            ? (_completedFocusSessions > 0 ? $"已完成 {_completedFocusSessions} 个番茄" : $"{Settings.PomodoroBreak} 分钟休息")
            : $"{Settings.PomodoroFocus} 分钟专注 · 空格开始/暂停";
    }

    /// <summary>控制中心改了时长/自动开始后调用：没在计时时直接套用新时长。</summary>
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

    protected override void OnSettingsApplied() => ApplyInk();

    public override void Shutdown()
    {
        _tick.Stop();
        base.Shutdown();
    }
}
