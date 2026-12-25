using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Shell;
using Windows.Devices.Radios;

namespace LiquidWidget.Widgets;

/// <summary>
/// 快捷开关：Wi-Fi 与蓝牙的无线电开关（Windows.Devices.Radios），不打开系统设置页。
/// 没有对应硬件或系统拒绝时给出降级文案。
/// </summary>
public sealed class QuickTogglesWidget : WidgetWindow
{
    private readonly GlassToggle _wifiToggle = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly GlassToggle _bluetoothToggle = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _wifiState = new();
    private readonly TextBlock _bluetoothState = new();
    private readonly DispatcherTimer _timer;
    private Radio? _wifi;
    private Radio? _bluetooth;
    private bool _syncing;

    public QuickTogglesWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.QuickToggles, settings, store, 340, 176)
    {
        Glass.IdleIntervalMs = 600;

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("快捷开关", 11, Palette.Tertiary));
        var hint = Ui.Label("直接切无线电，不弹系统面板", 9.5, Palette.Tertiary);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        header.Children.Add(hint);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(header, 0);
        var wifiRow = BuildRow(IconKind.Wifi, "Wi-Fi", _wifiState, _wifiToggle, async value => await SetRadioAsync(true, value));
        var bluetoothRow = BuildRow(IconKind.Toggle, "蓝牙", _bluetoothState, _bluetoothToggle, async value => await SetRadioAsync(false, value));
        Grid.SetRow(wifiRow, 1);
        Grid.SetRow(bluetoothRow, 2);
        root.Children.Add(header);
        root.Children.Add(wifiRow);
        root.Children.Add(bluetoothRow);

        SetContent(root);
        ApplyInk();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timer.Tick += async (_, _) => await LoadAsync();
        _timer.Start();
        IsVisibleChanged += (_, _) => { if (IsVisible) _ = LoadAsync(); };
        _ = LoadAsync();
    }

    private void ApplyInk()
    {
        _wifiState.Foreground = Palette.Tertiary;
        _bluetoothState.Foreground = Palette.Tertiary;
    }

    private FrameworkElement BuildRow(IconKind icon, string label, TextBlock state, GlassToggle toggle, Func<bool, Task> onToggle)
    {
        var row = new Grid { Height = 46, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(new GlassSurface { CornerRadius = 15 });

        var iconView = new IconView
        {
            Kind = icon,
            Width = 20,
            Height = 20,
            Stroke = Palette.Secondary,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0),
        };

        var text = new StackPanel { Margin = new Thickness(40, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Ui.Label(label, 12, Palette.Primary));
        state.FontSize = 9.5;
        state.Text = "正在读取…";
        state.Margin = new Thickness(0, 1, 0, 0);
        text.Children.Add(state);

        toggle.HorizontalAlignment = HorizontalAlignment.Right;
        toggle.VerticalAlignment = VerticalAlignment.Center;
        toggle.Margin = new Thickness(0, 0, 12, 0);
        System.Windows.Automation.AutomationProperties.SetName(toggle, label);
        toggle.Checked += async (_, _) => { if (!_syncing) await onToggle(true); };
        toggle.Unchecked += async (_, _) => { if (!_syncing) await onToggle(false); };

        row.Children.Add(iconView);
        row.Children.Add(text);
        row.Children.Add(toggle);
        return row;
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        try
        {
            var radios = await Radio.GetRadiosAsync();
            _wifi = radios.FirstOrDefault(r => r.Kind == RadioKind.WiFi);
            _bluetooth = radios.FirstOrDefault(r => r.Kind == RadioKind.Bluetooth);

            _syncing = true;
            _wifiToggle.IsEnabled = _wifi is not null;
            _bluetoothToggle.IsEnabled = _bluetooth is not null;
            _wifiToggle.IsChecked = _wifi?.State == RadioState.On;
            _bluetoothToggle.IsChecked = _bluetooth?.State == RadioState.On;
            _syncing = false;

            _wifiState.Text = _wifi is null ? "没有找到 Wi-Fi 无线电" : Describe(_wifi);
            _bluetoothState.Text = _bluetooth is null ? "没有找到蓝牙无线电" : Describe(_bluetooth);
        }
        catch (Exception ex)
        {
            _wifiState.Text = "系统不支持无线电控制";
            _bluetoothState.Text = ex.GetType().Name;
        }
    }

    private static string Describe(Radio radio) => radio.State switch
    {
        RadioState.On => "已开启 · " + radio.Name,
        RadioState.Off => "已关闭",
        _ => "不可用",
    };

    private async System.Threading.Tasks.Task SetRadioAsync(bool wifi, bool on)
    {
        var radio = wifi ? _wifi : _bluetooth;
        if (radio is null) return;
        try
        {
            var state = on ? RadioState.On : RadioState.Off;
            var result = await radio.SetStateAsync(state);
            if (result != RadioAccessStatus.Allowed)
            {
                (wifi ? _wifiState : _bluetoothState).Text = "系统拒绝修改（" + result + "）";
                await LoadAsync();
            }
            else
            {
                (wifi ? _wifiState : _bluetoothState).Text = Describe(radio);
            }
        }
        catch (Exception ex)
        {
            (wifi ? _wifiState : _bluetoothState).Text = "切换失败：" + ex.GetType().Name;
        }
    }

    public override void Shutdown()
    {
        _timer.Stop();
        base.Shutdown();
    }
}
