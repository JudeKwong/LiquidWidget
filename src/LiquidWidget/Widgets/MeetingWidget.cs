using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>会议卡片：从一个 ICS 订阅地址（Outlook / Teams「发布日历」给的 .ics 链接）读下一场会。</summary>
public sealed class MeetingWidget : WidgetWindow
{
    private readonly TextBlock _title = new();
    private readonly TextBlock _when = new();
    private readonly TextBlock _countdown = new();
    private readonly TextBlock _status = new();
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _tickTimer;
    private CancellationTokenSource? _cts;
    private List<IcsEvent> _events = new();
    private bool _loading;

    public MeetingWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Meeting, settings, store, 340, 232)
    {
        Glass.IdleIntervalMs = 400;

        _title.FontSize = 14;
        _title.FontWeight = FontWeights.SemiBold;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;

        _when.FontSize = 10.5;
        _when.Margin = new Thickness(0, 4, 0, 0);

        _countdown.FontSize = 11;
        _countdown.FontWeight = FontWeights.SemiBold;

        _status.FontSize = 9.5;
        _status.HorizontalAlignment = HorizontalAlignment.Right;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("会议", 11, Palette.Tertiary));
        header.Children.Add(_status);

        var countdownRow = new Grid { Height = 20, Margin = new Thickness(0, 6, 0, 0) };
        countdownRow.Children.Add(_countdown);
        var refresh = new GlassButton
        {
            Icon = IconKind.Refresh,
            Width = 24,
            Height = 24,
            Pad = 4,
            Variant = GlassButtonVariant.Ghost,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        System.Windows.Automation.AutomationProperties.SetName(refresh, "刷新会议");
        refresh.Click += (_, _) => _ = LoadAsync(force: true);
        countdownRow.Children.Add(refresh);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        body.Children.Add(_title);
        body.Children.Add(_when);
        Grid.SetRow(body, 1);
        Grid.SetRow(countdownRow, 2);
        root.Children.Add(header);
        root.Children.Add(body);
        root.Children.Add(countdownRow);

        SetContent(root);
        ApplyInk();
        ShowPlaceholder("在卡片设置里填 ICS 地址");

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
        _timer.Tick += (_, _) => _ = LoadAsync();
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _tickTimer.Tick += (_, _) => UpdateCountdown();
        _timer.Start();
        _tickTimer.Start();

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _ = LoadAsync(); _timer.Start(); _tickTimer.Start(); }
            else { _timer.Stop(); _tickTimer.Stop(); }
        };
    }

    private void ApplyInk()
    {
        _title.Foreground = Palette.Primary;
        _when.Foreground = Palette.Secondary;
        _countdown.Foreground = Palette.Accent;
        _status.Foreground = Palette.Tertiary;
    }

    protected override void OnSettingsApplied() => ApplyInk();

    protected override void OnShown() => _ = LoadAsync(force: true);

    private void ShowPlaceholder(string message)
    {
        _title.Text = message;
        _when.Text = "Outlook：日历 → 共享 → 发布 ICS；Teams 日历也能导出";
        _countdown.Text = "";
        _status.Text = "";
    }

    private async System.Threading.Tasks.Task LoadAsync(bool force = false)
    {
        if (_loading) return;
        if (string.IsNullOrWhiteSpace(Settings.MeetingIcsUrl))
        {
            ShowPlaceholder("在卡片设置里填 ICS 地址");
            return;
        }

        _loading = true;
        _status.Text = "更新中…";
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        try
        {
            var events = await IcsService.FetchAllAsync(new[] { Settings.MeetingIcsUrl }, 4, _cts.Token);
            _events = events;
            if (events.Count == 0)
            {
                _title.Text = "近期没有会议";
                _when.Text = "";
                _countdown.Text = "";
                _status.Text = "已更新";
                return;
            }

            var next = events[0];
            _title.Text = next.Title;
            _when.Text = next.When();
            _status.Text = DateTime.Now.ToString("HH:mm") + " 更新";
            UpdateCountdown();
        }
        catch (OperationCanceledException) { }
        catch
        {
            _status.Text = "更新失败";
        }
        finally
        {
            _loading = false;
        }
    }

    private void UpdateCountdown()
    {
        if (_events.Count == 0) return;
        var next = _events[0];
        var delta = next.Start - DateTime.Now;
        if (delta.TotalMinutes < 0)
        {
            _countdown.Text = "进行中";
            return;
        }
        _countdown.Text = delta.TotalHours >= 1
            ? $"还有 {(int)delta.TotalHours} 小时 {delta.Minutes} 分钟"
            : $"还有 {Math.Max(1, (int)delta.TotalMinutes)} 分钟";
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("会议源", "只读 ICS 订阅；Outlook / Teams 的「发布日历」会给出一个 https 链接。"));
        page.Children.Add(ui.Text("ICS 地址", Settings.MeetingIcsUrl, value =>
        {
            Settings.MeetingIcsUrl = value.Trim();
            _ = LoadAsync(force: true);
        }, "https://outlook.office365.com/owa/calendar/…/calendar.ics"));
        page.Children.Add(ui.Note("不会登录账号，也不会上传任何凭据；链接本身相当于只读口令，别发给别人。"));
    }

    public override void Shutdown()
    {
        _cts?.Cancel();
        _timer.Stop();
        _tickTimer.Stop();
        base.Shutdown();
    }
}