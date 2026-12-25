using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace LiquidWidget.Widgets;

/// <summary>
/// 通知未读：通过 UserNotificationListener 读取操作中心里剩下的 Toast 数量与最近两条。
/// 首次使用需要授权；系统不允许时只显示提示，不影响其它卡片。
/// </summary>
public sealed class NotificationsWidget : WidgetWindow
{
    private readonly ShadowText _count = new() { TextSize = 44, Weight = FontWeights.Light };
    private readonly TextBlock _status = new();
    private readonly TextBlock _latest = new();
    private readonly GlassButton _allow = new() { Text = "允许访问通知", Height = 30, Pad = 12, TextSize = 11 };
    private readonly DispatcherTimer _timer;
    private bool _busy;

    public NotificationsWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Notifications, settings, store, 340, 190)
    {
        Glass.IdleIntervalMs = 600;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("通知", 11, Palette.Tertiary));
        _status.FontSize = 10;
        _status.HorizontalAlignment = HorizontalAlignment.Right;
        _status.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(_status);

        _count.VerticalAlignment = VerticalAlignment.Center;
        _count.HorizontalAlignment = HorizontalAlignment.Left;

        _latest.FontSize = 9.5;
        _latest.Margin = new Thickness(2, 4, 0, 0);
        _latest.TextWrapping = TextWrapping.Wrap;
        _latest.MaxHeight = 30;

        _allow.HorizontalAlignment = HorizontalAlignment.Left;
        _allow.VerticalAlignment = VerticalAlignment.Bottom;
        _allow.Visibility = Visibility.Collapsed;
        _allow.Click += async (_, _) => await LoadAsync();

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        body.Children.Add(_count);
        body.Children.Add(_latest);
        Grid.SetRow(header, 0);
        Grid.SetRow(body, 1);
        Grid.SetRow(_allow, 3);
        root.Children.Add(header);
        root.Children.Add(body);
        root.Children.Add(_allow);

        SetContent(root);
        _count.Foreground = Palette.Primary;
        _count.Shadow = Palette.Shadow;
        _status.Foreground = Palette.Tertiary;
        _latest.Foreground = Palette.Secondary;
        _status.Text = "读取中…";

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timer.Tick += async (_, _) => await LoadAsync();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) _ = LoadAsync(); };
        _ = LoadAsync();
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var listener = UserNotificationListener.Current;
            var access = await listener.RequestAccessAsync();
            if (access != UserNotificationListenerAccessStatus.Allowed)
            {
                _allow.Visibility = Visibility.Visible;
                _status.Text = "未授权";
                _count.Text = "—";
                _latest.Text = "需要「通知访问权限」才能统计未读通知。";
                return;
            }

            _allow.Visibility = Visibility.Collapsed;
            var notifications = await listener.GetNotificationsAsync(NotificationKinds.Toast);
            _count.Text = notifications.Count.ToString();
            _status.Text = DateTime.Now.ToString("HH:mm") + " 更新";

            var recent = notifications
                .OrderByDescending(n => n.CreationTime)
                .Take(2)
                .Select(Describe)
                .Where(text => text.Length > 0)
                .ToList();
            _latest.Text = recent.Count == 0 ? "操作中心是空的。" : string.Join("\n", recent);
        }
        catch (Exception ex)
        {
            _status.Text = "不可用";
            _count.Text = "—";
            _latest.Text = "系统不支持通知访问：" + ex.GetType().Name;
        }
        finally
        {
            _busy = false;
        }
    }

    private static string Describe(UserNotification notification)
    {
        try
        {
            string app = notification.AppInfo?.DisplayInfo?.DisplayName ?? "";
            string time = notification.CreationTime.ToLocalTime().ToString("HH:mm");
            return (app.Length > 0 ? app + " · " : "") + time;
        }
        catch
        {
            return "";
        }
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("通知访问", "读取的是操作中心里尚未清掉的 Toast 数量，不会保存通知内容。"));
        page.Children.Add(ui.Buttons(("请求通知权限", async () => await LoadAsync())));
        page.Children.Add(ui.Note("未授权的系统会弹一次确认；拒绝后只能到 Windows 设置 → 隐私 → 通知里再打开。"));
    }

    public override void Shutdown()
    {
        _timer.Stop();
        base.Shutdown();
    }
}
