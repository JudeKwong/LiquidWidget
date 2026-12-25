using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiquidWidget.Controls;
using LiquidWidget.Core;
using LiquidWidget.Services;
using LiquidWidget.Shell;

namespace LiquidWidget.Widgets;

/// <summary>
/// 音量卡片：系统主音量 + 可选的按应用音量。主音量每秒与系统同步；
/// 应用列表每 2.5 秒刷新，鼠标停在上面时不重建，避免拖动被打断。
/// </summary>
public sealed class VolumeWidget : WidgetWindow
{
    private readonly VolumeService _service = new();
    private readonly AppVolumeService _appService = new();
    private readonly ShadowText _percent = new() { TextSize = 44, Weight = FontWeights.Light };
    private readonly GlassSlider _slider = new() { Minimum = 0, Maximum = 1, SmallChange = 0.01, LargeChange = 0.1 };
    private readonly GlassButton _mute = new() { Icon = IconKind.Volume, Width = 34, Height = 34, Pad = 7, Variant = GlassButtonVariant.Ghost };
    private readonly TextBlock _device = new();
    private readonly StackPanel _appPanel = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly ScrollViewer _appScroller;
    private readonly DispatcherTimer _poll;
    private readonly DispatcherTimer _appPoll;
    private bool _syncing;
    private bool _available;
    private bool _appsAvailable;
    private string _outputName = "";
    private readonly HashSet<string> _restoredApps = new();

    public VolumeWidget(AppSettings settings, SettingsStore store)
        : base(WidgetId.Volume, settings, store, 340, 328)
    {
        Glass.IdleIntervalMs = 250;
        _available = _service.TryInitialize();
        _appsAvailable = _appService.TryInitialize();

        _percent.VerticalAlignment = VerticalAlignment.Bottom;
        _mute.VerticalAlignment = VerticalAlignment.Bottom;
        _mute.HorizontalAlignment = HorizontalAlignment.Right;
        _mute.Click += (_, _) => ToggleMute();
        System.Windows.Automation.AutomationProperties.SetName(_mute, "静音");

        _device.FontSize = 10;
        _device.HorizontalAlignment = HorizontalAlignment.Right;
        _device.VerticalAlignment = VerticalAlignment.Center;
        _device.Text = _available ? "系统主音量" : "无法读取音频设备";
        _device.Cursor = Cursors.Hand;
        _device.Tag = "click";
        _device.ToolTip = "点击切换输出设备";
        _device.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            CycleOutput();
        };

        var header = new Grid { Height = 18 };
        header.Children.Add(Ui.Label("音量", 11, Palette.Tertiary));
        header.Children.Add(_device);

        var top = new Grid { Height = 62, Margin = new Thickness(0, 2, 0, 0) };
        top.Children.Add(_percent);
        top.Children.Add(_mute);

        _slider.Height = 30;
        _slider.Margin = new Thickness(0, 4, 0, 0);
        _slider.ValueChanged += (_, e) =>
        {
            if (_syncing) return;
            _service.SetVolume(e.NewValue);
            UpdatePercent();
        };

        _appScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            Content = _appPanel,
            Margin = new Thickness(0, 4, 0, 0),
        };

        var appsTitle = Ui.Label("应用音量", 10, Palette.Tertiary);
        appsTitle.Margin = new Thickness(0, 8, 0, 0);

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(header, 0);
        Grid.SetRow(top, 1);
        Grid.SetRow(_slider, 2);
        Grid.SetRow(appsTitle, 3);
        Grid.SetRow(_appScroller, 4);
        root.Children.Add(header);
        root.Children.Add(top);
        root.Children.Add(_slider);
        root.Children.Add(appsTitle);
        root.Children.Add(_appScroller);

        SetContent(root);
        ApplyInk();
        RefreshOutputName();
        SyncFromSystem();
        ApplyOptions();

        _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _poll.Tick += (_, _) => SyncFromSystem();
        _poll.Start();

        _appPoll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
        _appPoll.Tick += (_, _) => RefreshApps();
        _appPoll.Start();

        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { SyncFromSystem(); RefreshApps(); _poll.Start(); _appPoll.Start(); }
            else { _poll.Stop(); _appPoll.Stop(); }
        };
    }

    private void ApplyInk()
    {
        _device.Foreground = Palette.Tertiary;
        _percent.Foreground = Palette.Primary;
        _percent.Shadow = Palette.Shadow;
    }

    private void ToggleMute()
    {
        if (!_available) return;
        bool muted = _service.GetMute();
        _service.SetMute(!muted);
        SyncFromSystem();
    }

    private void SyncFromSystem()
    {
        if (!_available) return;
        double volume = _service.GetVolume();
        bool muted = _service.GetMute();

        _syncing = true;
        _slider.Value = volume;
        _syncing = false;

        _mute.Icon = muted ? IconKind.VolumeMute : IconKind.Volume;
        _percent.Text = muted ? "静音" : $"{(int)Math.Round(volume * 100)}%";
        _device.Text = _outputName.Length > 0
            ? (muted ? "静音 · " : "") + _outputName + " ▸"
            : (muted ? "已静音" : "系统主音量");
        ApplyInk();
    }

    private void RefreshOutputName()
    {
        _outputName = "";
        if (!Settings.VolumeDevices) return;
        try
        {
            var endpoints = _service.Endpoints();
            var current = endpoints.Find(e => e.IsDefault);
            if (current is not null)
            {
                string name = current.Name;
                _outputName = name.Length > 16 ? name[..16] : name;
            }
        }
        catch
        {
            // 拿不到名称就不显示。
        }
    }

    private void CycleOutput()
    {
        if (!Settings.VolumeDevices) return;
        var next = _service.CycleDefault();
        if (next is null)
        {
            _device.ToolTip = "没有可切换的输出设备（或系统拒绝切换）";
            return;
        }
        _outputName = next.Length > 16 ? next[..16] : next;
        SyncFromSystem();
    }

    private void UpdatePercent()
    {
        double volume = _service.GetVolume();
        _percent.Text = $"{(int)Math.Round(volume * 100)}%";
    }

    private void ApplyOptions()
    {
        _appScroller.Visibility = Settings.VolumeApps && _appsAvailable ? Visibility.Visible : Visibility.Collapsed;
        if (Settings.VolumeApps && !_appsAvailable)
        {
            _appPanel.Children.Clear();
            var note = Ui.Label("系统不支持按应用音量。", 9.5, Palette.Tertiary);
            _appPanel.Children.Add(note);
            _appScroller.Visibility = Visibility.Visible;
        }
    }

    private void RefreshApps()
    {
        if (!Settings.VolumeApps || _appPanel.IsMouseOver) return;
        if (!_appsAvailable)
        {
            ApplyOptions();
            return;
        }

        var apps = _appService.List();
        if (apps.Count == 0)
        {
            _appPanel.Children.Clear();
            _appPanel.Children.Add(Ui.Label("当前没有正在发声的应用。", 9.5, Palette.Tertiary));
            return;
        }

        _appPanel.Children.Clear();
        foreach (var app in apps)
        {
            if (Settings.VolumeRemember && _restoredApps.Add(app.Name) &&
                Settings.SavedAppVolumes.TryGetValue(app.Name, out double saved) &&
                Math.Abs(saved - app.Volume) > 0.02)
            {
                _appService.SetVolume(app, saved);
                app.Volume = saved;
            }
            _appPanel.Children.Add(BuildAppRow(app));
        }
    }

    private FrameworkElement BuildAppRow(AppVolume app)
    {
        var row = new Grid { Height = 30, Margin = new Thickness(0, 0, 0, 4) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

        var name = Ui.Label(AppVolumeService.Label(app), 9.5, Palette.Secondary);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 0);

        var slider = new GlassSlider
        {
            Minimum = 0,
            Maximum = 1,
            Value = app.Volume,
            Height = 22,
            SmallChange = 0.02,
            LargeChange = 0.1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0),
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, app.Name + " 音量");
        Grid.SetColumn(slider, 1);

        var value = Ui.Label($"{(int)Math.Round(app.Volume * 100)}%", 9, Palette.Tertiary);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(value, 2);

        slider.ValueChanged += (_, e) =>
        {
            app.Volume = e.NewValue;
            _appService.SetVolume(app, e.NewValue);
            value.Text = $"{(int)Math.Round(e.NewValue * 100)}%";
            if (Settings.VolumeRemember)
            {
                Settings.SavedAppVolumes[app.Name] = e.NewValue;
                Store.SaveSoon();
            }
        };

        row.Children.Add(name);
        row.Children.Add(slider);
        row.Children.Add(value);
        return row;
    }

    protected override void OnSettingsApplied()
    {
        ApplyInk();
        RefreshOutputName();
        SyncFromSystem();
        ApplyOptions();
    }

    internal override void BuildSettingsPage(StackPanel page, SettingsUi ui)
    {
        page.Children.Add(ui.Section("按应用音量", "列出当前正在发声的会话，可直接单独调小。"));
        page.Children.Add(ui.Toggle("显示应用音量", "关掉后卡片只留系统主音量，更省资源。",
            Settings.VolumeApps, value =>
            {
                Settings.VolumeApps = value;
                ApplyOptions();
                if (value) RefreshApps();
            }));
        page.Children.Add(ui.Toggle("记住每应用音量", "下次这个应用再出声时自动套用上次调好的音量（按进程名记）。",
            Settings.VolumeRemember, value => Settings.VolumeRemember = value));
        page.Children.Add(ui.Toggle("显示输出设备切换", "点卡片右上角的设备名，在可用播放设备之间循环切换默认输出。",
            Settings.VolumeDevices, value => Settings.VolumeDevices = value));
        page.Children.Add(ui.Note(_appsAvailable
            ? "列表每 2.5 秒刷新一次，鼠标停在卡片上时暂停刷新。"
            : "当前系统没能枚举出音频会话，可能被其他程序独占。"));
    }

    public override void Shutdown()
    {
        _poll.Stop();
        _appPoll.Stop();
        base.Shutdown();
    }
}
